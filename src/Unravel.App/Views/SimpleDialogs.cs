using System.Windows;
using System.Windows.Controls;

namespace Unravel.App.Views;

internal static class Ui
{
    public static Button Button(string text, RoutedEventHandler click, bool isDefault = false, bool isCancel = false)
    {
        var b = new Button { Content = text, Style = (Style)Application.Current.FindResource("DialogButton"), IsDefault = isDefault, IsCancel = isCancel };
        b.Click += click;
        System.Windows.Automation.AutomationProperties.SetName(b, text);
        return b;
    }

    public static TextBlock Text(string text, double size = 16, bool bold = false, bool wrap = true) => new()
    {
        Text = text, FontSize = size, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
        TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap, Margin = new Thickness(0, 4, 0, 4),
    };

    public static StackPanel Buttons(params UIElement[] buttons)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        foreach (var b in buttons) p.Children.Add(b);
        return p;
    }
}

/// <summary>Edit the personal note attached to a word.</summary>
public sealed class NoteWindow : GlossyWindow
{
    private readonly TextBox _box;
    public string NoteText => _box.Text;

    public NoteWindow(string word, string? current)
    {
        Title = $"My note — {word}";
        Width = 620;
        Height = 460;
        MinWidth = 420;
        MinHeight = 320;
        ResizeMode = ResizeMode.CanResize;
        _box = new TextBox
        {
            Text = current ?? "", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontSize = 19,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MinHeight = 160, Padding = new Thickness(8),
        };
        System.Windows.Automation.AutomationProperties.SetName(_box, "Note text");
        var root = new DockPanel();
        var hint = Ui.Text("Notes are stored only on this computer and survive dictionary updates.", 14);
        DockPanel.SetDock(hint, Dock.Top);
        var buttons = Ui.Buttons(
            Ui.Button("Delete note", (_, _) => { _box.Text = ""; DialogResult = true; }),
            Ui.Button("Cancel", (_, _) => DialogResult = false, isCancel: true),
            Ui.Button("Save", (_, _) => DialogResult = true, isDefault: false));
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(hint);
        root.Children.Add(buttons);
        root.Children.Add(_box);
        Content = root;
        Loaded += (_, _) => { _box.Focus(); _box.CaretIndex = _box.Text.Length; };
    }
}

/// <summary>Asks for a single line of text.</summary>
public sealed class InputWindow : GlossyWindow
{
    private readonly TextBox _box;

    private InputWindow(string title, string prompt, string value)
    {
        Title = title;
        Width = 520;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        _box = new TextBox { Text = value, FontSize = 19, Padding = new Thickness(6), Margin = new Thickness(0, 6, 0, 0) };
        System.Windows.Automation.AutomationProperties.SetName(_box, prompt);
        var p = new StackPanel();
        p.Children.Add(Ui.Text(prompt));
        p.Children.Add(_box);
        p.Children.Add(Ui.Buttons(Ui.Button("Cancel", (_, _) => DialogResult = false, isCancel: true), Ui.Button("OK", (_, _) => DialogResult = true, isDefault: true)));
        Content = p;
        Loaded += (_, _) => { _box.Focus(); _box.SelectAll(); };
    }

    public static string? Ask(Window owner, string title, string prompt, string value)
    {
        var w = new InputWindow(title, prompt, value) { Owner = owner };
        return w.ShowDialog() == true ? w._box.Text.Trim() : null;
    }
}

/// <summary>Simple glossy message box.</summary>
public sealed class MessageWindow : GlossyWindow
{
    private MessageWindow(string title, string message, bool askYesNo)
    {
        Title = title;
        Width = 560;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        var p = new StackPanel();
        p.Children.Add(Ui.Text(message, 17));
        p.Children.Add(askYesNo
            ? Ui.Buttons(Ui.Button("No", (_, _) => DialogResult = false, isCancel: true), Ui.Button("Yes", (_, _) => DialogResult = true, isDefault: true))
            : Ui.Buttons(Ui.Button("OK", (_, _) => DialogResult = true, isDefault: true, isCancel: true)));
        Content = p;
    }

    public static void Show(Window? owner, string title, string message)
    {
        var w = new MessageWindow(title, message, false);
        if (owner != null && owner.IsVisible) w.Owner = owner; else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        w.ShowDialog();
    }

    public static bool Confirm(Window? owner, string title, string message)
    {
        var w = new MessageWindow(title, message, true);
        if (owner != null && owner.IsVisible) w.Owner = owner; else w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return w.ShowDialog() == true;
    }
}
