using System.Windows;
using WinForms = System.Windows.Forms;

namespace Unravel.App.Services;

/// <summary>Notification-area (system tray) icon with a small menu.</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly WinForms.NotifyIcon _icon;
    private readonly MainWindow _main;

    public TrayIcon(MainWindow main)
    {
        _main = main;
        var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/unravel.ico"))!.Stream;
        _icon = new WinForms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(stream, WinForms.SystemInformation.SmallIconSize),
            Text = "Unravel — Advanced English Dictionary",
            Visible = true,
        };
        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("Open Unravel", null, (_, _) => Ui(() => _main.ShowFromTray()));
        menu.Items.Add("Look up selected text", null, (_, _) => Ui(() => _ = _main.LookupSelectionAsync()));
        menu.Items.Add("Word of the Day", null, (_, _) => Ui(() => { _main.ShowFromTray(); _ = _main.ShowWordOfTheDayAsync(); }));
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Settings…", null, (_, _) => Ui(() => { _main.ShowFromTray(); _main.OpenSettings(); }));
        menu.Items.Add("About Unravel", null, (_, _) => Ui(() => { _main.ShowFromTray(); _main.OpenAbout(); }));
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("Exit", null, (_, _) => Ui(() => _main.ExitApp()));
        _icon.ContextMenuStrip = menu;
        _icon.MouseClick += (_, e) => { if (e.Button == WinForms.MouseButtons.Left) Ui(() => _main.ShowFromTray()); };
    }

    private void Ui(Action a) => _main.Dispatcher.BeginInvoke(a);

    public void ShowHint(string text)
    {
        try { _icon.ShowBalloonTip(5000, "Unravel", text, WinForms.ToolTipIcon.Info); } catch { }
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
