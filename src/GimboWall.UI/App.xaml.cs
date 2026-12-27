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
    // Opened by every instance before the mutex: a click while the running one has no window yet (its start waiting on
    // settings.json) is kept here, where a broadcast found no window and was lost.
    private static EventWaitHandle? _showRequested;
    private const string ShowRequestedName = "Global\\GimboWall_ShowRequested";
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

    /// <summary>Windows caches program icons (Start menu, taskbar pins): after an update that swaps the icon, ask once per new version to reload them.</summary>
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

    /// <summary>Restores the firewall policy when the process is about to die; without it the host could stay in default-deny until the recovery task runs.
    /// Set by the main window, which owns the engine. Like a normal exit, it hands over to a running service instead.</summary>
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
        Controls.ComboBoxWheel.Register();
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
        // Before the first read of the shared data folder; changes nothing without admin rights.
        if (!GimboWall.Common.IO.DataFolderSecurity.Harden())
        {
            Refuse("StartupDataFolderLink");
            return;
        }
        // Taken before another account plants it: the uninstaller deletes this folder with everything in it.
        GimboWall.Common.IO.DataFolderSecurity.CopiesDirectory();
        Settings = AppSettings.Load();
        // The self-check and every enable lay the Windows service rules too: from the live switches, not the file a failed save left behind.
        // Unknown while the file was unreadable: the defaults would open what the user closed, so the rules stay as they are.
        GimboWall.Service.Wfp.RealFirewall.WindowsServiceSwitches = () =>
            Settings.LoadFailed ? null : (Settings.AllowWindowsUpdate, Settings.AllowMicrosoftAccount);
        RefreshShellIconsOnce();

        // The installer leaves the startup task to the app: spawning schtasks.exe looks suspicious to heuristic engines.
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

        var minimizedByArgument = e.Args.Any(a =>
            a.Equals("--minimized", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("--tray", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("-minimized", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("/minimized", StringComparison.OrdinalIgnoreCase));

        // Started by the Task Scheduler without args: honour StartMinimized so the window does not pop up unexpectedly.
        var isStartingMinimized = minimizedByArgument || Settings.StartMinimized && IsLaunchedByTaskScheduler();

        try { _showRequested = new EventWaitHandle(false, EventResetMode.AutoReset, ShowRequestedName); } catch { }
        // A click on the icon while the app runs shows its window at once, not after the wait below.
        if (RunningInstanceShown(isStartingMinimized)) return;

        // A scanner or backup holding the file at logon: up to half a minute before the session falls back to defaults, whose
        // "Ask" would loosen a lockdown for the whole session. Before the mutex: the service sees no UI and keeps protecting meanwhile.
        var readUntil = Environment.TickCount64 + 30_000;
        while (Settings.LoadFailed && Environment.TickCount64 < readUntil)
        {
            Thread.Sleep(1000);
            Settings = AppSettings.Load();
        }
        if (Settings.LoadFailed)
            LogError("Settings", new IOException("settings.json could not be read; defaults are used this session and not saved over it."));
        // Judged above from the first try, whose defaults say minimized: the file read now decides, either way.
        isStartingMinimized = minimizedByArgument || Settings.StartMinimized && IsLaunchedByTaskScheduler();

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
                if (!isStartingMinimized) RequestShow();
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
        try { if (isStartingMinimized && _showRequested?.WaitOne(0) == true) isStartingMinimized = false; } catch { }

        if (isStartingMinimized)
        {
            mainWindow.CheckForUpdatesOnStartup();
            // Loaded would show it only when the window is first opened, maybe days later.
            mainWindow.Dispatcher.BeginInvoke(mainWindow.WarnAboutFailedPolicyRestore);
            if (Settings.TrafficWidgetVisible)
            {
                // Loaded does not run while MainWindow stays in the tray: restore the floating widget left open last session.
                mainWindow.SetTrafficWidgetVisible(true);
            }
        }
        else
        {
            mainWindow.Show();
        }

        // Self-heal the scheduled task: Normal priority (no delayed start) and the --minimized argument.
        Task.Run(() =>
        {
            try
            {
                // The installer creates no allow rules: make sure the app and the service can always reach the network.
                GimboWall.Service.Wfp.RealFirewall.EnsureSelfAllowed();
            }
            catch { }

            try
            {
                if (StartupHelper.RemoveTaskAtUnsafeLocation())
                {
                    mainWindow.Dispatcher.BeginInvoke(mainWindow.ReportUnsafeStartupTaskRemoved);
                }
                // Not from defaults standing in for an unreadable file: they would bring back a logon task the user removed.
                else if (!Settings.LoadFailed)
                {
                    StartupHelper.EnsureTaskWhileOn(Settings);
                }
            }
            catch { }
        });
    }

    /// <summary>An instance already holding the mutex is asked to show its window, and this one ends.</summary>
    private bool RunningInstanceShown(bool isStartingMinimized)
    {
        bool heldByOther;
        try
        {
            if (!Mutex.TryOpenExisting(MutexName, out var running)) return false;
            using (running)
            {
                try { heldByOther = !running.WaitOne(0); }
                catch (AbandonedMutexException) { heldByOther = false; }
                if (!heldByOther) running.ReleaseMutex();
            }
        }
        catch { return false; } // squatted under another type or DACL: the check after the wait handles it
        if (!StartupHelper.IsAnotherInstanceRunning(heldByOther)) return false;
        if (!isStartingMinimized) RequestShow();
        Shutdown();
        return true;
    }

    private static void RequestShow()
    {
        PostMessage(HWND_BROADCAST, WM_SHOW_MAIN_WINDOW, IntPtr.Zero, IntPtr.Zero);
        try { _showRequested?.Set(); } catch { }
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

    /// <summary>Set as the main window closes: taking the rules back can take a while, and a click on the icon meanwhile starts the app again after it.</summary>
    private static bool _reopenWhenAsked;

    internal static void ReopenWhenAskedWhileClosing()
    {
        // Earlier clicks only showed the window.
        try { _showRequested?.Reset(); _reopenWhenAsked = true; } catch { }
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
        try
        {
            if (_reopenWhenAsked && _showRequested?.WaitOne(0) == true && Environment.ProcessPath is { } exe)
                Process.Start(exe)?.Dispose();
        }
        catch { }
        base.OnExit(e);
    }
}
