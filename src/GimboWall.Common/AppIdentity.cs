using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace GimboWall.Common;

public sealed record AppIdentityInfo(
    string FileName,
    string ProductName,
    string? Publisher,
    bool IsSigned);

public static class AppIdentity
{
    private static readonly ConcurrentDictionary<string, ((long Usn, long Length, DateTime WriteTime)? Key, string FileName, string ProductName)> Names = new(StringComparer.OrdinalIgnoreCase);

    // Keyed on the NTFS USN: no user can set it, unlike size, times (SetFileTime) or ChangeTime (SetFileInformationByHandle).
    // shortcut: without a USN (FAT/exFAT, network share, journal off) only size + write time remain, which a user who
    // can write the file forges; upgrade to a content hash there if that ever matters.
    private static readonly ConcurrentDictionary<string, ((long Usn, long Length, DateTime WriteTime) Key, bool Signed, string? Publisher)> Signatures = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Includes the verified signature, which hashes the whole file; lists use <see cref="ResolveName"/>.</summary>
    public static AppIdentityInfo Resolve(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return new AppIdentityInfo("unknown", "unknown", null, false);

        try
        {
            var (fileName, productName) = CurrentNames(path);
            var (signed, publisher) = GetSignature(path);
            return new AppIdentityInfo(fileName, productName, publisher, signed);
        }
        catch
        {
            var fn = DisplayFileName(path);
            return new AppIdentityInfo(fn, fn, null, false);
        }
    }

    /// <summary>Display name of a program, without the signature check.</summary>
    public static string ResolveName(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "unknown";
        try
        {
            if (Names.TryGetValue(path, out var known)) return known.ProductName;
            var (file, product) = ReadNames(path);
            // A program whose drive is not there yet (locked, unplugged) gets its name once it is. A share out of reach is asked once only.
            if (IO.NetworkPath.IsRemote(path) || File.Exists(path)) Names.TryAdd(path, (null, file, product));
            return product;
        }
        catch
        {
            return DisplayFileName(path);
        }
    }

    /// <summary>Like <see cref="ResolveName"/>, but read again when another file sits at the path now; opens the file, so not for lists.</summary>
    public static string ResolveCurrentName(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return "unknown";
        try { return CurrentNames(path).ProductName; }
        catch { return DisplayFileName(path); }
    }

    private static (string FileName, string ProductName) CurrentNames(string path)
    {
        var key = TryGetChangeKey(path);
        // A file that is gone keeps the name known.
        if (Names.TryGetValue(path, out var known) && (key is null || (key is { Usn: not 0 } && known.Key == key)))
            return (known.FileName, known.ProductName);
        var (fileName, productName) = ReadNames(path);
        Names[path] = (key, fileName, productName);
        return (fileName, productName);
    }

    /// <summary>The file name for display, cleaned like the metadata names: NTFS allows line separators and direction overrides in it.</summary>
    public static string DisplayFileName(string? path) => Clean(Path.GetFileName(path)) ?? "unknown";

    /// <summary>Needed after an in-place update, which changes publisher, signature and product name.</summary>
    public static void Invalidate(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        Names.TryRemove(path, out _);
        Signatures.TryRemove(path, out _);
    }

    private static (string FileName, string ProductName) ReadNames(string path)
    {
        var fileName = DisplayFileName(path);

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

    /// <summary>Null when the check failed (locked, unreadable); unlike <see cref="Resolve"/> a failure never reads as unsigned.</summary>
    public static (bool Signed, string? Publisher)? TryGetSignature(string path)
    {
        try { return File.Exists(path) ? GetSignature(path) : null; }
        catch { return null; }
    }

    private static readonly ConcurrentDictionary<string, ((long Usn, long Length, DateTime WriteTime) Key, string Hash)> Hashes = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>SHA-256 of the file in hex, or null when it cannot be read. Hashed again only after the file changed.</summary>
    public static string? TryGetFileHash(string path)
    {
        try
        {
            // Without a change journal (FAT/exFAT) size and time can be faked back: then the file is always hashed again.
            if (TryGetChangeKey(path) is { Usn: not 0 } key && Hashes.TryGetValue(path, out var cached) && cached.Key == key) return cached.Hash;
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var fileKey = GetChangeKey(file.SafeFileHandle);
            var hash = Convert.ToHexString(SHA256.HashData(file));
            Hashes[path] = (fileKey, hash);
            return hash;
        }
        catch { return null; }
    }

    /// <summary>Changes whenever the file does (USN 0 without a journal); opened for attributes only, so no share mode blocks it.</summary>
    public static (long Usn, long Length, DateTime WriteTime)? TryGetChangeKey(string path)
    {
        try
        {
            using var handle = CreateFileW(Win32Path(path), FILE_READ_ATTRIBUTES, FileShare.ReadWrite | FileShare.Delete, IntPtr.Zero, FileMode.Open, 0, IntPtr.Zero);
            return handle.IsInvalid ? null : GetChangeKey(handle);
        }
        catch { return null; }
    }

    private static (long Usn, long Length, DateTime WriteTime) GetChangeKey(SafeFileHandle handle)
    {
        long usn = 0;
        var record = new byte[1024]; // a USN record with a file name of up to 255 characters
        if (DeviceIoControl(handle, FSCTL_READ_FILE_USN_DATA, IntPtr.Zero, 0, record, record.Length, out _, IntPtr.Zero))
            usn = BitConverter.ToInt64(record, BitConverter.ToUInt16(record, 4) == 2 ? 24 : 40); // USN_RECORD_V2 or V3
        return (usn, RandomAccess.GetLength(handle), File.GetLastWriteTimeUtc(handle));
    }

    private static (bool Signed, string? Publisher) GetSignature(string path)
    {
        if (!File.Exists(path)) return (false, null);
        // Without a change journal (FAT/exFAT sticks) size and time can be faked back: then the signer is always read again.
        if (TryGetChangeKey(path) is { Usn: not 0 } key && Signatures.TryGetValue(path, out var cached) && cached.Key == key)
        {
            return (cached.Signed, cached.Publisher);
        }

        // No write or delete sharing: the file that is verified is the one whose signer is read.
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        var fileKey = GetChangeKey(file.SafeFileHandle);
        var signed = HasTrustedEmbeddedSignature(path, file.SafeFileHandle);
        string? publisher;
        if (signed)
        {
            publisher = TryExtractSigner(path);
        }
        else
        {
            // Most Windows files carry no signature of their own; a signed system catalog vouches for their hash.
            var catalog = FindTrustedCatalog(path, file.SafeFileHandle);
            signed = catalog != null;
            publisher = catalog != null ? TryExtractSigner(catalog) : null;
        }
        // One name for the Windows signer, embedded or via catalog, so a file moving between the two is no signer change.
        if (string.Equals(publisher, "Microsoft Windows Publisher", StringComparison.OrdinalIgnoreCase)) publisher = "Microsoft Windows";
        // "Signed, signer unreadable" gives no verdict either way: kept, one lucky read would hold it until the file changes.
        if (!signed || publisher != null) Signatures[path] = (fileKey, signed, publisher);
        return (signed, publisher);
    }

    /// <summary>Offline (no revocation or URL fetch); catalog-signed files report false, <see cref="FindTrustedCatalog"/> covers them.</summary>
    internal static bool HasTrustedEmbeddedSignature(string path, SafeFileHandle handle, Func<string, bool>? untrustedRoot = null)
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

            return Verify(WTD_CHOICE_FILE, fileInfoPtr, untrustedRoot);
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

    /// <param name="untrustedRoot">Told the thumbprint of the root; true rejects the signature. Only the tests pass their own.</param>
    private static bool Verify(uint unionChoice, IntPtr info, Func<string, bool>? untrustedRoot = null)
    {
        var data = new WINTRUST_DATA
        {
            cbStruct = (uint)Marshal.SizeOf<WINTRUST_DATA>(),
            dwUIChoice = WTD_UI_NONE,
            fdwRevocationChecks = WTD_REVOKE_NONE,
            dwUnionChoice = unionChoice,
            pFile = info,
            dwStateAction = WTD_STATEACTION_VERIFY,
            dwProvFlags = WTD_REVOCATION_CHECK_NONE | WTD_CACHE_ONLY_URL_RETRIEVAL,
        };
        var action = WINTRUST_ACTION_GENERIC_VERIFY_V2;
        try
        {
            return WinVerifyTrust(IntPtr.Zero, ref action, ref data) == 0
                && !(RootOf(data.hWVTStateData) is { } root && (untrustedRoot ?? (r => IsUsersOwnRoot(r, InUserStore, InMachineStore)))(root));
        }
        finally
        {
            data.dwStateAction = WTD_STATEACTION_CLOSE;
            WinVerifyTrust(IntPtr.Zero, ref action, ref data);
        }
    }

    /// <summary>A root certificate only this user account trusts: any program without admin rights can put one there and sign as anybody.</summary>
    internal static bool IsUsersOwnRoot(string thumbprint, Func<string, bool> inUserStore, Func<string, bool> inMachineStore) =>
        inUserStore(thumbprint) && !inMachineStore(thumbprint);

    private static bool InUserStore(string thumbprint) => new[] { "Root", "AuthRoot", "SmartCardRoot" }.Any(store =>
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey($@"Software\Microsoft\SystemCertificates\{store}\Certificates\{thumbprint}");
        return key != null;
    });

    private static bool InMachineStore(string thumbprint)
    {
        using var store = new X509Store(StoreName.Root, StoreLocation.LocalMachine);
        store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
        return store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false).Count > 0;
    }

    /// <summary>Thumbprint of the certificate the verified signature leads up to, or null.</summary>
    private static string? RootOf(IntPtr state)
    {
        var provider = WTHelperProvDataFromStateData(state);
        var signer = provider == IntPtr.Zero ? IntPtr.Zero : WTHelperGetProvSignerFromChain(provider, 0, false, 0);
        if (signer == IntPtr.Zero) return null;
        // CRYPT_PROVIDER_SGNR: cbStruct, sftVerifyAsOf (8 bytes), csCertChain. CRYPT_PROVIDER_CERT: cbStruct, pCert.
        var count = Marshal.ReadInt32(signer, 12);
        var last = count > 0 ? WTHelperGetProvCertFromChain(signer, (uint)count - 1) : IntPtr.Zero;
        var context = last == IntPtr.Zero ? IntPtr.Zero : Marshal.ReadIntPtr(last, IntPtr.Size);
        if (context == IntPtr.Zero) return null;
        using var certificate = new X509Certificate2(context);
        return certificate.Thumbprint;
    }

    /// <summary>A trusted system catalog listing the file's hash, or null; SHA256 catalogs first, then SHA1.</summary>
    internal static string? FindTrustedCatalog(string path, SafeFileHandle handle)
    {
        // A catalog service that is not ready yet (early at boot) is no proof of "unsigned"; such a result must not be cached.
        var uncertain = false;
        foreach (var algorithm in new[] { "SHA256", "SHA1" })
        {
            IntPtr admin = IntPtr.Zero, catInfo = IntPtr.Zero;
            try
            {
                if (!CryptCATAdminAcquireContext2(out admin, IntPtr.Zero, algorithm, IntPtr.Zero, 0)) { uncertain = true; continue; }
                uint size = 0;
                CryptCATAdminCalcHashFromFileHandle2(admin, handle, ref size, null, 0);
                // Unhashable: a file that cannot be read (a byte-range lock, an offline cloud file) is not proven unsigned, but a
                // readable one is, as a malformed header would otherwise keep a swapped program's allow.
                if (size == 0) { if (!ReadsToEnd(handle)) uncertain = true; continue; }
                var hash = new byte[size];
                if (!CryptCATAdminCalcHashFromFileHandle2(admin, handle, ref size, hash, 0)) { if (!ReadsToEnd(handle)) uncertain = true; continue; }

                var prev = IntPtr.Zero;
                catInfo = CryptCATAdminEnumCatalogFromHash(admin, hash, size, 0, ref prev);
                if (catInfo == IntPtr.Zero)
                {
                    if (Marshal.GetLastPInvokeError() != ErrorNotFound) uncertain = true;
                    continue;
                }
                var cat = new CATALOG_INFO { cbStruct = (uint)Marshal.SizeOf<CATALOG_INFO>() };
                if (!CryptCATCatalogInfoFromContext(catInfo, ref cat, 0)) continue;

                if (VerifyCatalogMember(cat.wszCatalogFile, path, handle, hash, admin)) return cat.wszCatalogFile;
            }
            catch
            {
                // Unreadable file or missing catalog service: not proven, try the next algorithm.
                uncertain = true;
            }
            finally
            {
                if (catInfo != IntPtr.Zero) CryptCATAdminReleaseCatalogContext(admin, catInfo, 0);
                if (admin != IntPtr.Zero) CryptCATAdminReleaseContext(admin, 0);
            }
        }
        if (uncertain) throw new IOException("The catalog database could not be searched.");
        return null;
    }

    private const int ErrorNotFound = 1168;

    private static bool ReadsToEnd(SafeFileHandle handle)
    {
        try
        {
            var buffer = new byte[64 * 1024];
            var length = RandomAccess.GetLength(handle);
            for (long offset = 0; offset < length;)
            {
                var read = RandomAccess.Read(handle, buffer, offset);
                if (read == 0) return false;
                offset += read;
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private static bool VerifyCatalogMember(string catalogPath, string path, SafeFileHandle handle, byte[] hash, IntPtr admin)
    {
        var catPtr = Marshal.StringToHGlobalUni(catalogPath);
        var tagPtr = Marshal.StringToHGlobalUni(Convert.ToHexString(hash));
        var pathPtr = Marshal.StringToHGlobalUni(path);
        var hashPtr = Marshal.AllocHGlobal(hash.Length);
        var infoPtr = IntPtr.Zero;
        var added = false;
        try
        {
            handle.DangerousAddRef(ref added);
            Marshal.Copy(hash, 0, hashPtr, hash.Length);
            var info = new WINTRUST_CATALOG_INFO
            {
                cbStruct = (uint)Marshal.SizeOf<WINTRUST_CATALOG_INFO>(),
                pcwszCatalogFilePath = catPtr,
                pcwszMemberTag = tagPtr,
                pcwszMemberFilePath = pathPtr,
                hMemberFile = handle.DangerousGetHandle(),
                pbCalculatedFileHash = hashPtr,
                cbCalculatedFileHash = (uint)hash.Length,
                hCatAdmin = admin,
            };
            infoPtr = Marshal.AllocHGlobal(Marshal.SizeOf<WINTRUST_CATALOG_INFO>());
            Marshal.StructureToPtr(info, infoPtr, false);
            return Verify(WTD_CHOICE_CATALOG, infoPtr);
        }
        finally
        {
            if (infoPtr != IntPtr.Zero) Marshal.FreeHGlobal(infoPtr);
            Marshal.FreeHGlobal(hashPtr);
            Marshal.FreeHGlobal(pathPtr);
            Marshal.FreeHGlobal(tagPtr);
            Marshal.FreeHGlobal(catPtr);
            if (added) handle.DangerousRelease();
        }
    }

    /// <summary>The path for a direct Windows call: from 260 characters with the long-path prefix, which .NET adds itself but a
    /// P/Invoke does not. Without it the signer of a deep program (node_modules) stayed unknown and nothing was cached.</summary>
    internal static string Win32Path(string path)
    {
        if (path.Length < 260 || path.StartsWith(@"\\?\", StringComparison.Ordinal)) return path;
        // The prefix turns off Windows' own clean-up (".." and "/"), so the path is made full first.
        var full = Path.GetFullPath(path);
        return full.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + full[2..] : @"\\?\" + full;
    }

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
                Win32Path(path),
                CERT_QUERY_CONTENT_FLAG_PKCS7_SIGNED_EMBED | CERT_QUERY_CONTENT_FLAG_PKCS7_SIGNED | CERT_QUERY_CONTENT_FLAG_CTL,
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

    private const int MaxNameLength = 100;

    /// <summary>Names come from the program's own metadata: invisible characters could forge lines or reverse text on the prompt card, a huge name push the buttons away.</summary>
    internal static string? Clean(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var sb = new StringBuilder(Math.Min(value.Length, MaxNameLength * 2));
        foreach (var c in value)
        {
            var visible = !char.IsControl(c) && char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format && !char.IsWhiteSpace(c);
            if (visible) sb.Append(c);
            else if (sb.Length > 0 && sb[^1] != ' ') sb.Append(' ');
            if (sb.Length > MaxNameLength) break;
        }
        var cleaned = sb.ToString().Trim();
        if (cleaned.Length > MaxNameLength) cleaned = cleaned[..(MaxNameLength - 1)].TrimEnd() + "…";
        return cleaned.Length == 0 ? null : cleaned;
    }

    /// <summary>A path for display: invisible and direction characters (allowed in NTFS names) are shown as their code.</summary>
    public static string ShowPath(string path)
    {
        path = OnDiskCase(path);
        var sb = new StringBuilder(path.Length);
        foreach (var c in path)
        {
            // WPF also breaks lines at U+2028/U+2029; any whitespace but the plain space is shown as its code.
            if (char.IsControl(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format || (char.IsWhiteSpace(c) && c != ' ')) sb.Append($"<U+{(int)c:X4}>");
            else sb.Append(c);
        }
        return sb.ToString();
    }

    private static readonly ConcurrentDictionary<string, string> DiskCase = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Windows often reports paths in lower case. Fixed drives only (a network path could stall the UI); any doubt keeps the path as given.</summary>
    internal static string OnDiskCase(string path)
    {
        if (path.Length < 4 || !char.IsAsciiLetter(path[0]) || path[1] != ':' || path[2] != '\\' || path.IndexOfAny(['*', '?']) >= 0) return path;
        // shortcut: one entry per program path for the app's lifetime; fine for the few hundred programs a PC talks with.
        if (DiskCase.TryGetValue(path, out var known)) return known;
        var shown = ReadDiskCase(path);
        // Not while the file is missing: its drive may only be locked or unplugged.
        if (File.Exists(path)) DiskCase.TryAdd(path, shown);
        return shown;
    }

    private static string ReadDiskCase(string p)
    {
        try
        {
            if (new DriveInfo(p[..1]).DriveType != DriveType.Fixed) return p;
            var result = char.ToUpperInvariant(p[0]) + @":\";
            foreach (var part in p[3..].Split('\\', StringSplitOptions.RemoveEmptyEntries))
            {
                var matches = new DirectoryInfo(result).EnumerateFileSystemInfos(part).Take(2).ToArray();
                if (matches.Length != 1 || !matches[0].Name.Equals(part, StringComparison.OrdinalIgnoreCase)) return p;
                result = Path.Combine(result, matches[0].Name);
            }
            return result;
        }
        catch { return p; }
    }

    #region WinVerifyTrust P/Invoke
    private static readonly Guid WINTRUST_ACTION_GENERIC_VERIFY_V2 = new("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
    private const uint WTD_UI_NONE = 2;
    private const uint WTD_REVOKE_NONE = 0;
    private const uint WTD_CHOICE_FILE = 1;
    private const uint WTD_CHOICE_CATALOG = 2;
    private const uint WTD_STATEACTION_VERIFY = 1;
    private const uint WTD_STATEACTION_CLOSE = 2;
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

    [StructLayout(LayoutKind.Sequential)]
    private struct WINTRUST_CATALOG_INFO
    {
        public uint cbStruct;
        public uint dwCatalogVersion;
        public IntPtr pcwszCatalogFilePath;
        public IntPtr pcwszMemberTag;
        public IntPtr pcwszMemberFilePath;
        public IntPtr hMemberFile;
        public IntPtr pbCalculatedFileHash;
        public uint cbCalculatedFileHash;
        public IntPtr pcCatalogContext;
        public IntPtr hCatAdmin;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CATALOG_INFO
    {
        public uint cbStruct;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string wszCatalogFile;
    }

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern int WinVerifyTrust(IntPtr hwnd, ref Guid pgActionID, ref WINTRUST_DATA pWVTData);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern IntPtr WTHelperProvDataFromStateData(IntPtr hStateData);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern IntPtr WTHelperGetProvSignerFromChain(IntPtr pProvData, uint idxSigner, bool fCounterSigner, uint idxCounterSigner);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern IntPtr WTHelperGetProvCertFromChain(IntPtr pSgnr, uint idxCert);

    [DllImport("wintrust.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptCATAdminAcquireContext2(out IntPtr phCatAdmin, IntPtr pgSubsystem, string pwszHashAlgorithm, IntPtr pStrongHashPolicy, uint dwFlags);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern bool CryptCATAdminCalcHashFromFileHandle2(IntPtr hCatAdmin, SafeFileHandle hFile, ref uint pcbHash, byte[]? pbHash, uint dwFlags);

    [DllImport("wintrust.dll", ExactSpelling = true, SetLastError = true)]
    private static extern IntPtr CryptCATAdminEnumCatalogFromHash(IntPtr hCatAdmin, byte[] pbHash, uint cbHash, uint dwFlags, ref IntPtr phPrevCatInfo);

    [DllImport("wintrust.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern bool CryptCATCatalogInfoFromContext(IntPtr hCatInfo, ref CATALOG_INFO psCatInfo, uint dwFlags);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern bool CryptCATAdminReleaseCatalogContext(IntPtr hCatAdmin, IntPtr hCatInfo, uint dwFlags);

    [DllImport("wintrust.dll", ExactSpelling = true)]
    private static extern bool CryptCATAdminReleaseContext(IntPtr hCatAdmin, uint dwFlags);
    #endregion

    #region Change key P/Invoke
    private const uint FILE_READ_ATTRIBUTES = 0x80;
    private const uint FSCTL_READ_FILE_USN_DATA = 0x900EB;

    [DllImport("kernel32.dll", ExactSpelling = true, CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFileW(string lpFileName, uint dwDesiredAccess, FileShare dwShareMode, IntPtr lpSecurityAttributes, FileMode dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern bool DeviceIoControl(SafeFileHandle hDevice, uint dwIoControlCode, IntPtr lpInBuffer, int nInBufferSize, byte[] lpOutBuffer, int nOutBufferSize, out int lpBytesReturned, IntPtr lpOverlapped);
    #endregion

    #region Win32 Crypto P/Invoke
    private const int CERT_QUERY_OBJECT_FILE = 1;
    private const int CERT_QUERY_CONTENT_FLAG_PKCS7_SIGNED_EMBED = 1 << 10;
    private const int CERT_QUERY_CONTENT_FLAG_PKCS7_SIGNED = 1 << 8;
    private const int CERT_QUERY_CONTENT_FLAG_CTL = 1 << 5;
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
