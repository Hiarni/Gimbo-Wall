using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using GimboWall.Common.I18n;
using GimboWall.Common.Settings;
using GimboWall.UI.Services;

namespace GimboWall.UI;

public partial class App : System.Windows.Application
{
    static App()
    {
        AppContext.SetSwitch("Switch.System.Windows.Controls.ToolTip.OptOutOfWCAG21ToolTipBehavior", true);
        DpiAwarenessHelper.Initialize();
    }

    public static AppSettings Settings { get; private set; } = null!;

    private static Mutex? _singleInstanceMutex;
    private const string MutexName = "Global\\GimboWall_SingleInstance_Mutex";
    public const string ShowWindowMessageName = "GimboWall_RestoreMainWindowMessage";
    public static readonly uint WM_SHOW_MAIN_WINDOW = RegisterWindowMessage(ShowWindowMessageName);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    public static extern uint RegisterWindowMessage(string lpString);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
    private static readonly IntPtr HWND_BROADCAST = new IntPtr(0xffff);



    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool Process32First(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern bool Process32Next(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct PROCESSENTRY32
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

    private static readonly string ErrorLogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GimboWall", "error.log");
    private const long ErrorLogMaxBytes = 1024 * 1024;
    private static readonly object ErrorLogLock = new();

    /// <summary>
    /// Windows keeps program icons (Start menu, pinned to the taskbar). An update that swaps the icon would
    /// otherwise keep showing the old one: ask once per new version to reload them (like Gimbo Backup and Defragger).
    /// </summary>
    private static void RefreshShellIconsOnce()
    {
        var version = UpdateService.GetCurrentVersionLabel();
        if (Settings is null || Settings.IconsRefreshedFor == version) return;
        Settings.IconsRefreshedFor = version;
        Settings.Save();
        _ = Task.Run(() =>
        {
            try { SHChangeNotify(0x08000000 /* SHCNE_ASSOCCHANGED */, 0, IntPtr.Zero, IntPtr.Zero); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        });
    }

    [System.Runtime.InteropServices.DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    /// <summary>
    /// Restores the firewall policy when the process is about to die. Set by the main window,
    /// which owns the engine; without it the host could stay in default-deny until the
    /// recovery task runs. Like a normal exit, it hands over to a running service instead.
    /// </summary>
    internal static Func<bool>? RestorePolicyOnCrash;

    /// <summary>Appends an error to %ProgramData%\GimboWall\error.log, kept below about 1 MB.</summary>
    internal static void LogError(string source, Exception? exception)
    {
        try
        {
            lock (ErrorLogLock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ErrorLogPath)!);
                var info = new FileInfo(ErrorLogPath);
                if (info.Exists && info.Length > ErrorLogMaxBytes)
                {
                    // Keep the newer half, starting at a line break.
                    var bytes = File.ReadAllBytes(ErrorLogPath);
                    var start = Array.IndexOf(bytes, (byte)'\n', bytes.Length / 2) + 1;
                    File.WriteAllBytes(ErrorLogPath, start > 0 ? bytes[start..] : []);
                }
                File.AppendAllText(ErrorLogPath,
                    $"{DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture)} [{source}] {exception}{Environment.NewLine}",
                    Encoding.UTF8);
            }
        }
        catch { }
    }

    private static void RegisterGlobalErrorHandlers(System.Windows.Application app)
    {
        // Logged only: RenderStabilityManager decides which dispatcher errors are recoverable.
        app.DispatcherUnhandledException += (_, args) => LogError("Dispatcher", args.Exception);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogError("Task", args.Exception);
            args.SetObserved();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            LogError(args.IsTerminating ? "Fatal" : "AppDomain", args.ExceptionObject as Exception);
            if (!args.IsTerminating) return;
            try
            {
                if (RestorePolicyOnCrash?.Invoke() == false)
                    LogError("Fatal", new InvalidOperationException("The firewall policy could not be restored."));
            }
            catch (Exception ex)
            {
                LogError("Fatal", ex);
            }
        };
    }

    private void Refuse(string messageKey)
    {
        System.Windows.MessageBox.Show(Strings.T(messageKey), "Gimbo Wall", MessageBoxButton.OK, MessageBoxImage.Error);
        Shutdown(1);
    }

    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        // The settings are not read yet: a refusal below speaks the system language.
        Strings.Current = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de" ? Lang.De : Lang.En;
#if !DEBUG
        // Debug builds never ship: dev.ps1 runs them elevated from the user's repo folder.
        // shortcut: the logon task starts us elevated with the user's environment, so a profiler set in HKCU\Environment
        // (CORECLR_PROFILER_PATH) is loaded before any of our code runs; refusing then would only switch protection off.
        // Startup hooks are off in the csproj. Real fix: an unelevated UI that talks to the service.
        // Elevated, a swapped GimboWall.Service.exe or DLL in a user-writable folder would run with admin rights.
        if (Environment.IsPrivilegedProcess && !GimboWall.Common.IO.SecureLocation.IsSecure(Environment.ProcessPath ?? ""))
        {
            Refuse("StartupUnsafeLocation");
            return;
        }
#endif
        RegisterGlobalErrorHandlers(this);
        DpiAwarenessHelper.Initialize();
        // Before the first read of the shared data folder; changes nothing without admin rights.
        if (!GimboWall.Common.IO.DataFolderSecurity.Harden())
        {
            Refuse("StartupDataFolderLink");
            return;
        }
        Settings = AppSettings.Load();
        RefreshShellIconsOnce();

        // The installer delegates the startup task to the application so that it does
        // not have to spawn schtasks.exe, which heuristic engines read as suspicious.
        if (e.Args.Any(a => a.Equals("--register-startup", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                Settings.RunAtStartup = true;
                Settings.Save();
                StartupHelper.SetStartupEnabled(true, Settings.StartMinimized);
            }
            catch { }

            base.OnStartup(e);
            Shutdown();
            return;
        }

        bool isStartingMinimized = e.Args.Any(a =>
            a.Equals("--minimized", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--tray", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("-minimized", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("/minimized", StringComparison.OrdinalIgnoreCase));

        // Safety fallback: If launched by Windows Task Scheduler at boot/logon without args,
        // respect the user's StartMinimized preference so the window does not pop up unexpectedly.
        if (!isStartingMinimized && Settings.StartMinimized && IsLaunchedByTaskScheduler())
        {
            isStartingMinimized = true;
        }

        bool createdNew = false;
        try { _singleInstanceMutex = new Mutex(true, MutexName, out createdNew); }
        catch (UnauthorizedAccessException) { } // squatted with a DACL that shuts us out
        catch (WaitHandleCannotBeOpenedException) { } // squatted as another object type

        if (!createdNew)
        {
            // A squatter or a dying instance holds the name: take it if it is free, so the service still sees the UI.
            var heldByOther = true;
            try { heldByOther = _singleInstanceMutex?.WaitOne(0) != true; } catch (AbandonedMutexException) { heldByOther = false; }

            if (StartupHelper.IsAnotherInstanceRunning(heldByOther))
            {
                if (!isStartingMinimized)
                {
                    PostMessage(HWND_BROADCAST, WM_SHOW_MAIN_WINDOW, IntPtr.Zero, IntPtr.Zero);
                }
                Shutdown();
                return;
            }
        }


        Strings.Current = Settings.Language;
        ThemeManager.Apply(Settings.Theme);
        UiScale.Initialize(Settings.UiScale);
        RenderStabilityManager.Instance.Attach(this);

        base.OnStartup(e);

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;

        if (isStartingMinimized)
        {
            mainWindow.CheckForUpdatesOnStartup();
            // Loaded would show it only when the window is first opened, maybe days later.
            mainWindow.Dispatcher.BeginInvoke(mainWindow.WarnAboutFailedPolicyRestore);
            if (Settings.TrafficWidgetVisible)
            {
                // Loaded does not run while MainWindow stays hidden in the tray, so restore
                // the floating widget explicitly when it was left open in the last session.
                mainWindow.SetTrafficWidgetVisible(true);
            }
        }
        else
        {
            mainWindow.Show();
        }

        // Asynchronously self-heal / synchronize the scheduled task to ensure
        // Normal priority (no delayed start) and the correct --minimized arguments.
        Task.Run(() =>
        {
            try
            {
                // The installer no longer creates the allow rules: make sure the
                // application and the service can always reach the network.
                GimboWall.Service.Wfp.RealFirewall.EnsureSelfAllowed();
            }
            catch { }

            try
            {
                if (StartupHelper.RemoveTaskAtUnsafeLocation())
                {
                    mainWindow.Dispatcher.BeginInvoke(mainWindow.ReportUnsafeStartupTaskRemoved);
                }
                else if (Settings.RunAtStartup || StartupHelper.IsStartupEnabled())
                {
                    StartupHelper.EnsureTaskConfigured(Settings.StartMinimized);
                }
            }
            catch { }
        });
    }

    private static bool IsLaunchedByTaskScheduler()
    {
        try
        {
            uint parentPid = GetParentProcessId();
            if (parentPid == 0) return false;

            using var proc = Process.GetProcessById((int)parentPid);
            var name = proc.ProcessName;
            return name.Equals("svchost", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("taskhostw", StringComparison.OrdinalIgnoreCase) ||
                   name.Equals("taskhost", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static uint GetParentProcessId()
    {
        uint currentPid = (uint)Process.GetCurrentProcess().Id;
        IntPtr snapshot = CreateToolhelp32Snapshot(0x00000002 /* TH32CS_SNAPPROCESS */, 0);
        if (snapshot == IntPtr.Zero || snapshot == new IntPtr(-1))
            return 0;

        try
        {
            var pe = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32>() };
            if (Process32First(snapshot, ref pe))
            {
                do
                {
                    if (pe.th32ProcessID == currentPid)
                        return pe.th32ParentProcessID;
                }
                while (Process32Next(snapshot, ref pe));
            }
            return 0;
        }
        finally
        {
            CloseHandle(snapshot);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        RenderStabilityManager.Instance.Detach();
        try
        {
            _singleInstanceMutex?.ReleaseMutex();
            _singleInstanceMutex?.Dispose();
        }
        catch { }
        base.OnExit(e);
    }
}
