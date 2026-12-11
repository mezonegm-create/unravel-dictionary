using System.Windows;
using System.Windows.Input;
using System.Windows.Shell;

namespace Unravel.App.Views;

/// <summary>Base class for Unravel's secondary windows: glossy blue frame, draggable, Esc closes.</summary>
public class GlossyWindow : Window
{
    public GlossyWindow()
    {
        Style = (Style)Application.Current.FindResource("GlossyWindowStyle");
        WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(8), GlassFrameThickness = new Thickness(0), UseAeroCaptionButtons = false });
        CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand, (_, _) => Close()));
        MouseLeftButtonDown += (_, e) =>
        {
            if (e.OriginalSource is FrameworkElement fe && (fe.Name == "PART_TitleBar" || fe.TemplatedParent == this || fe is System.Windows.Controls.TextBlock { Parent: System.Windows.Controls.Grid { Name: "PART_TitleBar" } }))
            {
                try { DragMove(); } catch (InvalidOperationException) { }
            }
        };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } };
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ShowInTaskbar = false;
        Icon = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/Assets/unravel.ico"));
    }
}
