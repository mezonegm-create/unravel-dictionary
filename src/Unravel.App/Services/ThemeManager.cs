using System.Windows;
using System.Windows.Media;

namespace Unravel.App.Services;

/// <summary>Colour themes. "Classic" is the default glossy blue look; the others are reading aids.</summary>
public static class ThemeManager
{
    public static readonly string[] Themes = { "Classic", "DarkReading", "Warm", "HighContrast" };

    public static string DisplayName(string theme) => theme switch
    {
        "DarkReading" => "Dark reading",
        "Warm" => "Warm paper",
        "HighContrast" => "High contrast",
        _ => "Classic blue (default)",
    };

    private static SolidColorBrush B(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }

    private static LinearGradientBrush Frame(params string[] stops)
    {
        var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        for (int i = 0; i < stops.Length; i++)
            g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(stops[i]), i / (double)(stops.Length - 1)));
        g.Freeze();
        return g;
    }

    public static void Apply(string theme)
    {
        var r = Application.Current.Resources;
        void Set(string key, object value) => r[key] = value;
        switch (theme)
        {
            case "DarkReading":
                Set("FrameBrush", Frame("#FF3E6EA8", "#FF27528A", "#FF1C3F6E", "#FF132E52"));
                Set("FrameBorderBrush", B("#FF0B1F3A"));
                Set("FrameTextBrush", B("#FFE6EEF9"));
                Set("ReadingBackground", B("#FF1B1E24"));
                Set("ReadingForeground", B("#FFE4E6EA"));
                Set("HeadwordBrush", B("#FF8DB8FF"));
                Set("ExampleBrush", B("#FFCFD4DC"));
                Set("MutedBrush", B("#FFA2AAB6"));
                Set("LinkBrush", B("#FFE4E6EA"));
                Set("LinkHoverBrush", B("#FF8DB8FF"));
                Set("BandBrush", B("#FF3A3420"));
                Set("BandTextBrush", B("#FFF7E7B4"));
                Set("SectionBrush", B("#FF2C2A22"));
                Set("RuleBrush", B("#FF3B414B"));
                Set("ExampleBarBrush", B("#FF59606C"));
                Set("NoteBrush", B("#FF23303F"));
                Set("SearchBackground", B("#FF20242B"));
                Set("SearchForeground", B("#FFF0F2F5"));
                break;
            case "Warm":
                SetClassicFrame(Set);
                Set("ReadingBackground", B("#FFFBF3E2"));
                Set("ReadingForeground", B("#FF2A2118"));
                Set("HeadwordBrush", B("#FF1B44B8"));
                Set("ExampleBrush", B("#FF3B3026"));
                Set("MutedBrush", B("#FF6E5E4C"));
                Set("LinkBrush", B("#FF2A2118"));
                Set("LinkHoverBrush", B("#FF1B44B8"));
                Set("BandBrush", B("#FFF6DFA0"));
                Set("BandTextBrush", B("#FF2A1F10"));
                Set("SectionBrush", B("#FFF5E6C0"));
                Set("RuleBrush", B("#FFD9C9A8"));
                Set("ExampleBarBrush", B("#FFC7B48E"));
                Set("NoteBrush", B("#FFF1E8D2"));
                Set("SearchBackground", B("#FFFFFBF2"));
                Set("SearchForeground", B("#FF20180F"));
                break;
            case "HighContrast":
                Set("FrameBrush", Frame("#FF000000", "#FF000000"));
                Set("FrameBorderBrush", B("#FFFFFF00"));
                Set("FrameTextBrush", B("#FFFFFFFF"));
                Set("ReadingBackground", B("#FF000000"));
                Set("ReadingForeground", B("#FFFFFFFF"));
                Set("HeadwordBrush", B("#FFFFFF00"));
                Set("ExampleBrush", B("#FFFFFFFF"));
                Set("MutedBrush", B("#FFE0E0E0"));
                Set("LinkBrush", B("#FFFFFFFF"));
                Set("LinkHoverBrush", B("#FF00FFFF"));
                Set("BandBrush", B("#FF000000"));
                Set("BandTextBrush", B("#FFFFFF00"));
                Set("SectionBrush", B("#FF1A1A1A"));
                Set("RuleBrush", B("#FFFFFFFF"));
                Set("ExampleBarBrush", B("#FF00FFFF"));
                Set("NoteBrush", B("#FF101010"));
                Set("SearchBackground", B("#FF000000"));
                Set("SearchForeground", B("#FFFFFFFF"));
                break;
            default:
                SetClassicFrame(Set);
                Set("ReadingBackground", B("#FFFFFFFF"));
                Set("ReadingForeground", B("#FF14161A"));
                Set("HeadwordBrush", B("#FF1A3FD6"));
                Set("ExampleBrush", B("#FF2B2F36"));
                Set("MutedBrush", B("#FF5A6270"));
                Set("LinkBrush", B("#FF14161A"));
                Set("LinkHoverBrush", B("#FF1A3FD6"));
                Set("BandBrush", B("#FFFCE6A6"));
                Set("BandTextBrush", B("#FF1B1B1B"));
                Set("SectionBrush", B("#FFFDF1CC"));
                Set("RuleBrush", B("#FFC9CFD8"));
                Set("ExampleBarBrush", B("#FFB8BEC8"));
                Set("NoteBrush", B("#FFEAF3FF"));
                Set("SearchBackground", B("#FFFFFFFF"));
                Set("SearchForeground", B("#FF0B1730"));
                break;
        }
    }

    private static void SetClassicFrame(Action<string, object> set)
    {
        set("FrameBrush", Frame("#FF7DB4EC", "#FF4C8ED8", "#FF3778C6", "#FF2A63AE"));
        set("FrameBorderBrush", B("#FF1D4E92"));
        set("FrameTextBrush", B("#FF0E2A55"));
    }
}
