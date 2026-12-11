using System.IO;
using System.Reflection;
using Unravel.Core;
using Unravel.Core.Data;
using Unravel.Core.Search;
using Unravel.Core.Speech;
using Unravel.Core.UserData;

namespace Unravel.App.Services;

/// <summary>Shared application services (created once at start-up).</summary>
public static class AppServices
{
    public static AppPaths Paths { get; private set; } = null!;
    public static AppSettings Settings { get; private set; } = null!;
    public static UserDatabase User { get; private set; } = null!;
    public static DictionaryDatabase? Dictionary { get; private set; }
    public static SearchEngine? Search { get; private set; }
    public static PiperEngine Speech { get; private set; } = null!;
    public static AudioService Audio { get; private set; } = null!;
    public static string? DictionaryError { get; private set; }
    public static Version AppVersion { get; } = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
    public static string AppVersionText => $"{AppVersion.Major}.{AppVersion.Minor}.{AppVersion.Build}";
    public static TimeSpan IndexLoadTime { get; private set; }

    public static void Initialize(string? dataDirectoryOverride = null)
    {
        Paths = new AppPaths(AppContext.BaseDirectory, dataDirectoryOverride);
        Directory.CreateDirectory(Paths.DataDirectory);
        Settings = AppSettings.Load(Paths.SettingsFile);
        User = new UserDatabase(Paths.UserDatabase);
        Speech = new PiperEngine(Paths.SpeechDirectory, Paths.AudioCache);
        Audio = new AudioService(Speech);
        OpenDictionary();
    }

    public static void OpenDictionary()
    {
        DictionaryError = null;
        Dictionary?.Dispose();
        Dictionary = null;
        Search = null;
        try
        {
            var path = Paths.ActiveDictionary;
            Dictionary = new DictionaryDatabase(path);
        }
        catch (Exception ex)
        {
            DictionaryError = ex.Message;
            Log("Dictionary open failed: " + ex);
        }
    }

    /// <summary>Loads the in-memory headword index (a few hundred milliseconds); run off the UI thread.</summary>
    public static void LoadSearchIndex()
    {
        if (Dictionary == null) return;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        Search = new SearchEngine(Dictionary);
        IndexLoadTime = sw.Elapsed;
    }

    public static void Log(string message)
    {
        try
        {
            if (Paths == null) return;
            var f = Paths.LogFile;
            if (File.Exists(f) && new FileInfo(f).Length > 1_000_000) File.Delete(f);
            File.AppendAllText(f, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
        }
        catch { }
    }
}
