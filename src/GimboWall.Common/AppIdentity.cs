using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace GimboWall.Common;

public sealed record AppIdentityInfo(
    string FileName,
    string ProductName,
    string? Publisher,
    bool IsSigned,
    bool IsMicrosoft,
    bool IsSystemPath);

public static class AppIdentity
{
    private static readonly ConcurrentDictionary<string, (string FileName, string ProductName)> Names = new(StringComparer.OrdinalIgnoreCase);

    // shortcut: keyed on path + write time + size like Explorer; a user who can write the file could
    // forge both, upgrade to a content hash if that ever matters.
    private static readonly ConcurrentDictionary<string, (DateTime WriteTime, long Length, bool Signed, string? Publisher)> Signatures = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The folders only Windows can write to. %WINDIR% itself is not one of them (Temp, Tasks…).</summary>
    private static readonly string[] SystemFolders = BuildSystemFolders();

    /// <summary>
    /// Full identity including the verified signature. Checking the signature hashes the
    /// whole file, so lists use <see cref="ResolveName"/> instead.
    /// </summary>
    public static AppIdentityInfo Resolve(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return new AppIdentityInfo("unknown", "unknown", null, false, false, false);

        try
        {
            var (fileName, productName) = Names.GetOrAdd(path, ReadNames);
            var systemPath = IsWindowsSystemPath(path);
            var (signed, publisher) = GetSignature(path);
            return new AppIdentityInfo(fileName, productName, publisher, signed, signed && IsMicrosoftSigner(publisher), systemPath);
        }
        catch
        {
            var fn = Path.GetFileName(path);
            if (string.IsNullOrEmpty(fn)) fn = path;
            return new AppIdentityInfo(fn, fn, null, false, false, false);
        }
    }

    /// <summary>Display name of a program, without the signature check.</summary>
    public static string ResolveName(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "unknown";
        try
        {
            return Names.GetOrAdd(path, ReadNames).ProductName;
        }
        catch
        {
            var fn = Path.GetFileName(path);
            return string.IsNullOrEmpty(fn) ? path : fn;
        }
    }

    /// <summary>
    /// Drops the cached identity of a program. Needed after an in-place update, where
    /// the publisher, signature and product name of the executable change.
    /// </summary>
    public static void Invalidate(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        Names.TryRemove(path, out _);
        Signatures.TryRemove(path, out _);
    }

    private static (string FileName, string ProductName) ReadNames(string path)
    {
        var fileName = Path.GetFileName(path);
        if (string.IsNullOrEmpty(fileName)) fileName = path;

        string? description = null;
        string? product = null;
        try
        {
            if (File.Exists(path))
            {
                var info = FileVersionInfo.GetVersionInfo(path);
                description = Clean(info.FileDescription);
                product = Clean(info.ProductName);
            }
        }
        catch { }

        return (fileName, PickHero(fileName, description, product));
    }

    /// <summary>
    /// Verified signature of a file, or null when it could not be checked (locked by an
    /// installer, unreadable). Unlike <see cref="Resolve"/> a failed check never reads as unsigned.
    /// </summary>
    public static (bool Signed, string? Publisher)? TryGetSignature(string path)
    {
        try { return File.Exists(path) ? GetSignature(path) : null; }
        catch { return null; }
    }

    private static (bool Signed, string? Publisher) GetSignature(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists) return (false, null);
        if (Signatures.TryGetValue(path, out var cached) &&
            cached.WriteTime == info.LastWriteTimeUtc && cached.Length == info.Length)
        {
            return (cached.Signed, cached.Publisher);
        }

        // No write or delete sharing: the file that is verified is the one whose signer is read.
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var writeTime = File.GetLastWriteTimeUtc(file.SafeFileHandle);
        var length = file.Length;
        var signed = HasTrustedEmbeddedSignature(path, file.SafeFileHandle);
        var publisher = signed ? TryExtractSigner(path) : null;
        Signatures[path] = (writeTime, length, signed, publisher);
        return (signed, publisher);
    }

    /// <summary>
    /// WinVerifyTrust on the embedded Authenticode signature, offline (no revocation or URL
    /// fetch). Catalog-signed Windows files report false here; they are shown via the system path.
    /// </summary>
    internal static bool HasTrustedEmbeddedSignature(string path, SafeFileHandle handle)
    {
        var pathPtr = Marshal.StringToHGlobalUni(path);
        var fileInfoPtr = IntPtr.Zero;
        var added = false;
        try
        {
            handle.DangerousAddRef(ref added);
            var fileInfo = new WINTRUST_FILE_INFO
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_FILE_INFO>(),
                pcwszFilePath = pathPtr,
                hFile = handle.DangerousGetHandle(),
            };
            fileInfoPtr = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_FILE_INFO>());
            Marshal.StructureToPtr(fileInfo, fileInfoPtr, false);

            var data = new WINTRUST_DATA
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
                dwUIChoice = WTD_UI_NONE,
                fdwRevocationChecks = WTD_REVOKE_NONE,
                dwUnionChoice = WTD_CHOICE_FILE,
                pFile = fileInfoPtr,
                dwStateAction = WTD_STATEACTION_IGNORE,
                dwProvFlags = WTD_REVOCATION_CHECK_NONE | WTD_CACHE_ONLY_URL_RETRIEVAL,
            };
            var action = WINTRUST_ACTION_GENERIC_VERIFY_V2;
            return WinVerifyTrust(IntPtr.Zero, ref action, ref data) == 0;
        }
        catch
        {
            return false;
        }
        finally
        {
            if (fileInfoPtr != IntPtr.Zero) Marshal.FreeHGlobal(fileInfoPtr);
            Marshal.FreeHGlobal(pathPtr);
            if (added) handle.DangerousRelease();
        }
    }

    private static bool IsMicrosoftSigner(string? publisher) =>
        string.Equals(publisher, "Microsoft Corporation", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(publisher, "Microsoft Windows", StringComparison.OrdinalIgnoreCase);

    private static string? TryExtractSigner(string path)
    {
        IntPtr hCertStore = IntPtr.Zero;
        IntPtr hMsg = IntPtr.Zero;
        IntPtr pCertContext = IntPtr.Zero;
        IntPtr pSignerCertInfo = IntPtr.Zero;

        try
        {
            bool ok = CryptQueryObject(
                CERT_QUERY_OBJECT_FILE,
                path,
                CERT_QUERY_CONTENT_FLAG_PKCS7_SIGNED_EMBED,
                CERT_QUERY_FORMAT_FLAG_ALL,
                0,
                out _, out _, out _,
                out hCertStore,
                out hMsg,
                out _);

            if (!ok || hMsg == IntPtr.Zero || hCertStore == IntPtr.Zero)
                return null;

            int cbData = 0;
            if (!CryptMsgGetParam(hMsg, CMSG_SIGNER_CERT_INFO_PARAM, 0, IntPtr.Zero, ref cbData) || cbData <= 0)
                return null;

            pSignerCertInfo = Marshal.AllocHGlobal(cbData);
            if (!CryptMsgGetParam(hMsg, CMSG_SIGNER_CERT_INFO_PARAM, 0, pSignerCertInfo, ref cbData))
                return null;

            pCertContext = CertFindCertificateInStore(
                hCertStore,
                X509_ASN_ENCODING | PKCS_7_ASN_ENCODING,
                0,
                CERT_FIND_CERT_INFO,
                pSignerCertInfo,
                IntPtr.Zero);

            if (pCertContext == IntPtr.Zero)
                return null;

            var sb = new StringBuilder(256);
            int len = CertGetNameString(pCertContext, CERT_NAME_SIMPLE_DISPLAY_TYPE, 0, IntPtr.Zero, sb, sb.Capacity);
            return len > 1 ? Clean(sb.ToString()) : null;
        }
        catch
        {
            return null;
        }
        finally
        {
            if (pSignerCertInfo != IntPtr.Zero) Marshal.FreeHGlobal(pSignerCertInfo);
            if (pCertContext != IntPtr.Zero) CertFreeCertificateContext(pCertContext);
            if (hCertStore != IntPtr.Zero) CertCloseStore(hCertStore, 0);
            if (hMsg != IntPtr.Zero) CryptMsgClose(hMsg);
        }
    }

    private static string PickHero(string fileName, string? description, string? product)
    {
        if (fileName.Equals("git-remote-https.exe", StringComparison.OrdinalIgnoreCase) ||
            fileName.Equals("git-remote-http.exe", StringComparison.OrdinalIgnoreCase))
        {
            return $"Git ({fileName})";
        }

        if (!string.IsNullOrEmpty(description) &&
            !description.Equals(fileName, StringComparison.OrdinalIgnoreCase) &&
            !description.Equals(Path.GetFileNameWithoutExtension(fileName), StringComparison.OrdinalIgnoreCase))
        {
            return description;
        }

        if (!string.IsNullOrEmpty(product) && !IsGenericProduct(product) &&
            !product.Equals(fileName, StringComparison.OrdinalIgnoreCase))
        {
            return product;
        }

        return fileName;
    }

    private static bool IsGenericProduct(string product) =>
        product.Equals("Microsoft", StringComparison.OrdinalIgnoreCase) ||
        product.Equals("Microsoft Corporation", StringComparison.OrdinalIgnoreCase) ||
        product.Equals("Microsoft Windows Operating System", StringComparison.OrdinalIgnoreCase) ||
        product.Equals("Microsoft® Windows® Operating System", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// True only below System32, SysWOW64 or WinSxS. A plain substring test would also match
    /// C:\Users\x\Windows\System32\, and %WINDIR% as a whole includes writable folders like Temp.
    /// </summary>
    internal static bool IsWindowsSystemPath(string path)
    {
        string full;
        try { full = Path.GetFullPath(path); }
        catch { return false; }
        foreach (var folder in SystemFolders)
        {
            if (full.StartsWith(folder, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static string[] BuildSystemFolders()
    {
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var folders = new List<string>();
        foreach (var dir in new[]
                 {
                     Environment.SystemDirectory,
                     string.IsNullOrEmpty(windows) ? "" : Path.Combine(windows, "SysWOW64"),
                     string.IsNullOrEmpty(windows) ? "" : Path.Combine(windows, "WinSxS"),
                 })
        {
            if (string.IsNullOrEmpty(dir)) continue;
            folders.Add(Path.TrimEndingDirectorySeparator(Path.GetFullPath(dir)) + Path.DirectorySeparatorChar);
        }
        return folders.ToArray();
    }

    private static string? Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length == 0 ? null : trimmed;
    }

    #region WinVerifyTrust P/Invoke
    private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
    private const uint WTD_UI_NONE = 2;
    private const uint WTD_REVOKE_NONE = 0;
    private const uint WTD_CHOICE_FILE = 1;
    private const uint WTD_STATEACTION_IGNORE = 0;
    private const uint WTD_REVOCATION_CHECK_NONE = 0x10;
    private const uint WTD_CACHE_ONLY_URL_RETRIEVAL = 0x1000;

    [StructLayout(LayoutKind.Sequential)]
    private struct WINTRUST_FILE_INFO
    {
        public uint cbStruct;
        public IntPtr pcwszFilePath;
        public IntPtr hFile;
        public IntPtr pgKnownSubject;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WINTRUST_DATA
    {
        public uint cbStruct;
        public IntPtr pPolicyCallbackData;
        public IntPtr pSIPClientData;
        public uint dwUIChoice;
        public uint fdwRevocationChecks;
        public uint dwUnionChoice;
        public IntPtr pFile;
        public uint dwStateAction;
        public IntPtr hWVTStateData;
        public IntPtr pwszURLReference;
        public uint dwProvFlags;
        public uint dwUIContext;
        public IntPtr pSignatureSettings;
    }

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid pgActionID, ref WINTRUST_DATA pWVTData);
    #endregion

    #region Win32 Crypto P/Invoke
    private const int CERT_QUERY_OBJECT_FILE = 1;
    private const int CERT_QUERY_CONTENT_FLAG_PKCS7_SIGNED_EMBED = 1 << 10;
    private const int CERT_QUERY_FORMAT_FLAG_ALL = 0x0E;
    private const int CMSG_SIGNER_CERT_INFO_PARAM = 7;
    private const int X509_ASN_ENCODING = 0x00000001;
    private const int PKCS_7_ASN_ENCODING = 0x00010000;
    private const int CERT_FIND_CERT_INFO = 11 << 16;
    private const int CERT_NAME_SIMPLE_DISPLAY_TYPE = 4;

    [DllImport("crypt32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool CryptQueryObject(
        int dwObjectType,
        [MarshalAs(UnmanagedType.LPWStr)] string pvObject,
        int dwExpectedContentTypeFlags,
        int dwExpectedFormatTypeFlags,
        int dwFlags,
        out int pdwMsgAndCertEncodingType,
        out int pdwContentType,
        out int pdwFormatType,
        out IntPtr phCertStore,
        out IntPtr phMsg,
        out IntPtr ppvContext);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern bool CryptMsgGetParam(
        IntPtr hCryptMsg,
        int dwParamType,
        int dwIndex,
        IntPtr pvData,
        ref int pcbData);

    [DllImport("crypt32.dll", SetLastError = true)]
    private static extern IntPtr CertFindCertificateInStore(
        IntPtr hCertStore,
        int dwCertEncodingType,
        int dwFindFlags,
        int dwFindType,
        IntPtr pvFindPara,
        IntPtr pPrevCertContext);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern int CertGetNameString(
        IntPtr pCertContext,
        int dwType,
        int dwFlags,
        IntPtr pvTypePara,
        StringBuilder pszNameString,
        int cchNameString);

    [DllImport("crypt32.dll")]
    private static extern bool CertCloseStore(IntPtr hCertStore, int dwFlags);

    [DllImport("crypt32.dll")]
    private static extern bool CryptMsgClose(IntPtr hCryptMsg);

    [DllImport("crypt32.dll")]
    private static extern bool CertFreeCertificateContext(IntPtr pCertContext);
    #endregion
}
