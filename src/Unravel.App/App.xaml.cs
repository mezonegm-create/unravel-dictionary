using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Unravel.App.Services;
using Unravel.App.Views;

namespace Unravel.App;

public partial class App : Application
{
    private Mutex? _single;
    private EventWaitHandle? _showSignal;
    public static new App Current => (App)Application.Current;
    public bool IsSelfTest { get; private set; }
    public bool IsDemo { get; private set; }
    public bool ShuttingDown { get; private set; }
    public string? SelfTestDir { get; private set; }
    public Stopwatch StartupClock { get; } = Stopwatch.StartNew();
    public TimeSpan? StartupTime { get; private set; }
    public MainWindow? MainWin { get; private set; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var args = e.Args;
        string? dataDir = null;
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--selftest" && i + 1 < args.Length) { IsSelfTest = true; SelfTestDir = args[++i]; }
            else if (args[i] == "--demo") IsDemo = true;
            else if (args[i] == "--data-dir" && i + 1 < args.Length) dataDir = args[++i];
        }
        DispatcherUnhandledException += OnUnhandled;
        if (!IsSelfTest && !IsDemo)
        {
            _single = new Mutex(true, "Unravel.Dictionary.SingleInstance", out bool created);
            _showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, "Unravel.Dictionary.Show");
            if (!created)
            {
                _showSignal.Set();
                Shutdown();
                return;
            }
            var t = new Thread(() =>
            {
                while (_showSignal.WaitOne())
                {
                    if (ShuttingDown) return;
                    Dispatcher.BeginInvoke(() => MainWin?.ShowFromTray());
                }
            }) { IsBackground = true };
            t.Start();
        }
        try
        {
            AppServices.Initialize(dataDir);
        }
        catch (Exception ex)
        {
            MessageWindow.Show(null, "Unravel could not start", ex.Message);
            Shutdown(1);
            return;
        }
        MainWin = new MainWindow();
        if (IsSelfTest) MainWin.Loaded += (_, _) => { };
        bool hidden = AppServices.Settings.StartMinimizedToTray && !IsSelfTest && !IsDemo && args.Contains("--tray");
        if (!hidden) MainWin.Show();
        if (IsSelfTest) _ = new SelfTest(MainWin, SelfTestDir!).RunAsync();
        if (IsDemo) _ = new DemoTour(MainWin).RunAsync();
    }

    public void MarkShuttingDown() => ShuttingDown = true;

    public void NotifyStartupComplete()
    {
        StartupTime ??= StartupClock.Elapsed;
        AppServices.Log($"Startup complete in {StartupTime.Value.TotalMilliseconds:F0} ms (index {AppServices.IndexLoadTime.TotalMilliseconds:F0} ms)");
    }

    private void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        AppServices.Log("Unhandled: " + e.Exception);
        if (IsSelfTest) { SelfTest.RecordCrash(e.Exception); e.Handled = true; return; }
        e.Handled = true;
        try { MessageWindow.Show(MainWin, "Something went wrong", e.Exception.Message + "\n\nDetails were written to " + AppServices.Paths?.LogFile); } catch { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ShuttingDown = true;
        try { AppServices.Settings?.Save(); } catch { }
        AppServices.User?.Dispose();
        _showSignal?.Set();
        _single?.Dispose();
        base.OnExit(e);
    }
}
