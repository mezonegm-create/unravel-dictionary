using System.Net.Http;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Unravel.App.Services;
using Unravel.Core.Updates;

namespace Unravel.App.Views;

/// <summary>Optional updates from GitHub Releases (application and dictionary database are separate).</summary>
public sealed class UpdateWindow : GlossyWindow
{
    private readonly MainWindow _main;
    private readonly TextBlock _info = new() { FontSize = 16, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _status = new() { FontSize = 15, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0) };
    private readonly TextBox _notes = new() { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MinHeight = 120, MaxHeight = 240, FontSize = 14, Margin = new Thickness(0, 6, 0, 0) };
    private readonly ProgressBar _progress = new() { Height = 14, Minimum = 0, Maximum = 1, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
    private readonly Button _check, _installDb, _installApp, _rollback;
    private UpdateCheckResult? _result;
    private CancellationTokenSource? _cts;

    public UpdateWindow(MainWindow main)
    {
        _main = main;
        Title = "Check for updates";
        Width = 700;
        Height = 700;
        MinHeight = 480;
        ResizeMode = ResizeMode.CanResize;
        _check = Ui.Button("Check now", async (_, _) => await CheckAsync(), isDefault: true);
        _installDb = Ui.Button("Install dictionary update", async (_, _) => await InstallDbAsync());
        _installApp = Ui.Button(AppServices.Paths.IsPortable ? "Get portable update" : "Download app update", async (_, _) => await InstallAppAsync());
        _rollback = Ui.Button("Undo last dictionary update", (_, _) => Rollback());
        _installDb.IsEnabled = _installApp.IsEnabled = false;
        var p = new StackPanel();
        p.Children.Add(Ui.Text("Updates are optional. Unravel keeps working offline whether or not you update. Your favorites, notes, lists, history and progress are stored separately and are never changed by an update.", 14));
        p.Children.Add(_info);
        p.Children.Add(_notes);
        p.Children.Add(_progress);
        p.Children.Add(_status);
        var wrap = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        foreach (var b in new[] { _check, _installDb, _installApp, _rollback, Ui.Button("Close", (_, _) => Close(), isCancel: true) }) wrap.Children.Add(b);
        p.Children.Add(wrap);
        Content = new ScrollViewer { Content = p, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        ShowInfo();
        Closed += (_, _) => _cts?.Cancel();
    }

    private Version? CurrentDb => Version.TryParse(AppServices.Dictionary?.Info.DbVersion, out var v) ? v : null;

    private void ShowInfo()
    {
        var info = AppServices.Dictionary?.Info;
        var lines = new List<string>
        {
            $"Current application version: {AppServices.AppVersionText}",
            $"Current dictionary database: {info?.DbVersion ?? "none"} ({info?.Headwords ?? 0:N0} headwords)",
        };
        var m = _result?.Manifest;
        if (m != null)
        {
            if (m.App != null) lines.Add($"Available application version: {m.App.Version}  ({m.App.Size / 1048576.0:0.0} MB){(_result!.AppUpdateAvailable ? "  — update available" : "  — you have the latest")}");
            if (m.Database != null)
            {
                var added = m.Database.AddedHeadwords > 0 ? $", {m.Database.AddedHeadwords:N0} new headwords" : "";
                lines.Add($"Available dictionary database: {m.Database.Version}  ({m.Database.Size / 1048576.0:0.0} MB, {m.Database.Headwords:N0} headwords{added}){(_result!.DbUpdateAvailable ? "  — update available" : "  — you have the latest")}");
            }
            lines.Add(_result!.SignatureVerified ? "Release information is signed and the signature was verified." : "Release information is not signed.");
            _notes.Text = string.Join("\n\n", new[] { m.App?.Notes, m.Database?.Notes }.Where(n => !string.IsNullOrWhiteSpace(n)));
        }
        _info.Text = string.Join("\n", lines);
        _installDb.IsEnabled = _result?.DbUpdateAvailable == true;
        _installApp.IsEnabled = _result?.AppUpdateAvailable == true;
        _rollback.IsEnabled = File.Exists(Path.Combine(AppServices.Paths.UpdatedDictionaryDirectory, DatabaseInstaller.DbFileName));
        _notes.Visibility = _notes.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public async Task CheckAsync()
    {
        _check.IsEnabled = false;
        _status.Text = "Contacting GitHub…";
        try
        {
            _cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            _result = await new UpdateService().CheckAsync(AppServices.AppVersion, CurrentDb, _cts.Token);
            AppServices.Settings.LastUpdateCheckUtc = DateTime.UtcNow;
            AppServices.Settings.Save();
            _status.Text = _result.AppUpdateAvailable || _result.DbUpdateAvailable ? "Updates are available." : "Unravel is up to date.";
        }
        catch (HttpRequestException) { _status.Text = "Could not reach GitHub. You may be offline — Unravel keeps working normally."; }
        catch (TaskCanceledException) { _status.Text = "GitHub did not answer in time. Try again later."; }
        catch (Exception ex) { _status.Text = "Update check failed: " + ex.Message; }
        finally { _check.IsEnabled = true; ShowInfo(); }
    }

    private async Task InstallDbAsync()
    {
        var a = _result?.Manifest?.Database;
        if (a == null) return;
        if (!MessageWindow.Confirm(this, "Install dictionary update", $"Download {a.Size / 1048576.0:0.0} MB and install dictionary {a.Version}? The current dictionary is kept as a backup so the update can be undone.")) return;
        _installDb.IsEnabled = false;
        _progress.Visibility = Visibility.Visible;
        try
        {
            _status.Text = "Downloading and verifying…";
            _cts = new CancellationTokenSource();
            var file = await new UpdateService().DownloadVerifiedAsync(a, AppServices.Paths.DownloadDirectory, new Progress<double>(v => _progress.Value = v), _cts.Token);
            _status.Text = "Checksum verified. Installing…";
            await Task.Run(() => DatabaseInstaller.Install(file, AppServices.Paths.UpdatedDictionaryDirectory));
            File.Delete(file);
            await ReloadDictionaryAsync();
            _status.Text = $"Dictionary {a.Version} installed. {AppServices.Dictionary?.Info.Headwords:N0} headwords are available.";
        }
        catch (Exception ex)
        {
            _status.Text = "The dictionary was not changed: " + ex.Message;
            await ReloadDictionaryAsync();
        }
        finally { _progress.Visibility = Visibility.Collapsed; ShowInfo(); }
    }

    private async Task ReloadDictionaryAsync()
    {
        AppServices.OpenDictionary();
        await Task.Run(AppServices.LoadSearchIndex);
        _main.ApplyAppearance();
        var i = AppServices.Dictionary?.Info;
        if (i != null) _main.SetStatus($"{i.Headwords:N0} headwords · database {i.DbVersion} · works offline");
    }

    private async Task InstallAppAsync()
    {
        var a = _result?.Manifest?.App;
        if (a == null) return;
        if (AppServices.Paths.IsPortable)
        {
            // The installer would add a second, installed copy that keeps its data elsewhere; the portable
            // edition is updated by unzipping the new portable package and moving the UserData folder into it.
            var page = _result?.Manifest?.ReleaseUrl;
            bool pageOk = Uri.TryCreate(page, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase);
            if (MessageWindow.Confirm(this, "Update the portable edition",
                    $"This is the portable edition. To update it, download Unravel-Portable-{a.Version}.zip from the release page, unzip it, and copy your UserData folder (next to this Unravel.exe) into the new folder. Open the release page now?") && pageOk)
            {
                try { Process.Start(new ProcessStartInfo(u!.AbsoluteUri) { UseShellExecute = true }); } catch { }
            }
            _status.Text = $"Portable edition: download Unravel-Portable-{a.Version}.zip and copy your UserData folder into it.";
            return;
        }
        if (!MessageWindow.Confirm(this, "Download application update", $"Download the Unravel {a.Version} installer ({a.Size / 1048576.0:0.0} MB)? After the download is verified you can choose to run it.")) return;
        _installApp.IsEnabled = false;
        _progress.Visibility = Visibility.Visible;
        try
        {
            _cts = new CancellationTokenSource();
            var file = await new UpdateService().DownloadVerifiedAsync(a, AppServices.Paths.DownloadDirectory, new Progress<double>(v => _progress.Value = v), _cts.Token);
            _status.Text = "Installer downloaded and checksum verified: " + file;
            if (MessageWindow.Confirm(this, "Run installer", "Close Unravel and run the installer now? Your personal data is kept."))
            {
                Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
                _main.ExitApp();
            }
        }
        catch (Exception ex) { _status.Text = "Download failed: " + ex.Message; }
        finally { _progress.Visibility = Visibility.Collapsed; ShowInfo(); }
    }

    private async void Rollback()
    {
        if (!MessageWindow.Confirm(this, "Undo dictionary update", "Go back to the previous dictionary database?")) return;
        var dir = AppServices.Paths.UpdatedDictionaryDirectory;
        try
        {
            AppServices.Dictionary?.Dispose();
            if (!DatabaseInstaller.Rollback(dir))
            {
                Unravel.Core.Data.DictionaryDatabase.ReleaseFileHandles();
                File.Delete(Path.Combine(dir, DatabaseInstaller.DbFileName));
            }
            _status.Text = "The previous dictionary was restored.";
        }
        catch (Exception ex) { _status.Text = "Could not undo: " + ex.Message; }
        await ReloadDictionaryAsync();
        ShowInfo();
    }
}
