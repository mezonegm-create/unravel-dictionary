using System.Text.Json;
using System.Text.Json.Serialization;

namespace Unravel.Core;

public sealed class WindowPlacement
{
    public double Left { get; set; } = double.NaN;
    public double Top { get; set; } = double.NaN;
    public double Width { get; set; } = double.NaN;
    public double Height { get; set; } = double.NaN;
    public bool Maximized { get; set; }
}

/// <summary>User preferences, saved as JSON in the user's local application data folder.</summary>
public sealed class AppSettings
{
    // Appearance and reading
    public string Theme { get; set; } = "Classic";          // Classic, DarkReading, Warm, HighContrast
    public double ReadingFontSize { get; set; } = 23;         // 14–40 logical pixels (definitions)
    public double InterfaceZoom { get; set; } = 1.0;          // 0.75–2.0
    public double LineSpacing { get; set; } = 1.5;            // multiple of font size
    public double ReadingWidth { get; set; } = 0;             // 0 = fill the window, else max width in px
    public bool CompactMode { get; set; }
    public bool AlwaysOnTop { get; set; }
    public WindowPlacement Window { get; set; } = new();
    public WindowPlacement CompactWindow { get; set; } = new();

    // Pronunciation
    public double SpeechSpeed { get; set; } = 1.0;            // 0.5–1.5
    public string ExampleAccent { get; set; } = "UK";
    public bool AutoPronounce { get; set; }
    public string AutoPronounceAccent { get; set; } = "UK";

    // Floating lookup (all off unless the user enables them, except the hotkey)
    public bool HotkeyEnabled { get; set; } = true;
    public string HotkeyModifiers { get; set; } = "Ctrl+Alt";
    public string HotkeyKey { get; set; } = "D";
    public string HotkeyAction { get; set; } = "Popup";       // Popup or Full
    public bool ClipboardLookup { get; set; }
    public bool HoverLookup { get; set; }                     // Ctrl + rest the mouse over a word
    public bool DoubleClickLookup { get; set; }
    public bool KeepInTray { get; set; } = true;
    public bool StartMinimizedToTray { get; set; }

    // Updates and privacy
    public bool AutoCheckUpdates { get; set; }
    public DateTime? LastUpdateCheckUtc { get; set; }
    /// <summary>Version last announced by the automatic check, so the same notice is not repeated every start.</summary>
    public string? LastAnnouncedUpdate { get; set; }
    public bool RecordHistory { get; set; } = true;

    [JsonIgnore] public string? FilePath { get; private set; }

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals };

    public static AppSettings Load(string path)
    {
        AppSettings s;
        try { s = File.Exists(path) ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Options) ?? new() : new(); }
        catch { s = new(); }
        s.FilePath = path;
        s.Clamp();
        return s;
    }

    public void Clamp()
    {
        ReadingFontSize = Math.Clamp(ReadingFontSize, 14, 40);
        InterfaceZoom = Math.Clamp(InterfaceZoom, 0.75, 2.0);
        LineSpacing = Math.Clamp(LineSpacing, 1.1, 2.4);
        SpeechSpeed = Math.Clamp(SpeechSpeed, 0.5, 1.5);
        if (ReadingWidth != 0) ReadingWidth = Math.Clamp(ReadingWidth, 480, 2400);
        if (Theme is not ("Classic" or "DarkReading" or "Warm" or "HighContrast")) Theme = "Classic";
    }

    public void Save()
    {
        if (FilePath == null) return;
        Clamp();
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(this, Options));
        if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null);
        else File.Move(tmp, FilePath);
    }
}

/// <summary>Where Unravel keeps its files.</summary>
public sealed class AppPaths
{
    public string AppDirectory { get; }
    public string DataDirectory { get; }

    public AppPaths(string appDirectory, string? dataDirectory = null)
    {
        AppDirectory = appDirectory;
        DataDirectory = dataDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Unravel");
        // Portable mode: a file named "portable.txt" next to the program keeps all data beside it.
        if (dataDirectory == null && File.Exists(Path.Combine(appDirectory, "portable.txt")))
        {
            DataDirectory = Path.Combine(appDirectory, "UserData");
            IsPortable = true;
        }
    }

    /// <summary>True for the portable edition (portable.txt next to Unravel.exe).</summary>
    public bool IsPortable { get; }

    public string SettingsFile => Path.Combine(DataDirectory, "settings.json");
    public string UserDatabase => Path.Combine(DataDirectory, "userdata.db");
    public string AudioCache => Path.Combine(DataDirectory, "audio-cache");
    public string UpdatedDictionaryDirectory => Path.Combine(DataDirectory, "dictionary");
    public string DownloadDirectory => Path.Combine(DataDirectory, "downloads");
    public string BundledDictionary => Path.Combine(AppDirectory, "data", Updates.DatabaseInstaller.DbFileName);
    public string SpeechDirectory => Path.Combine(AppDirectory, "speech");
    public string LogFile => Path.Combine(DataDirectory, "unravel.log");

    /// <summary>An updated dictionary (downloaded through Check for Updates) wins over the bundled one.</summary>
    public string ActiveDictionary
    {
        get
        {
            var updated = Path.Combine(UpdatedDictionaryDirectory, Updates.DatabaseInstaller.DbFileName);
            var a = File.Exists(updated) ? Updates.DatabaseInstaller.ReadVersion(updated) : null;
            if (a != null)
            {
                var b = File.Exists(BundledDictionary) ? Updates.DatabaseInstaller.ReadVersion(BundledDictionary) : null;
                if (b != null && Version.TryParse(a, out var va) && Version.TryParse(b, out var vb) && va < vb) return BundledDictionary;
                return updated;
            }
            return BundledDictionary;
        }
    }
}
