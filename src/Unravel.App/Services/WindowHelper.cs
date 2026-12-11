using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Unravel.App.Services;

public static class WindowHelper
{
    /// <summary>Makes a borderless window maximise to the monitor's work area (so the taskbar stays visible).</summary>
    public static void EnableWorkAreaMaximize(Window w)
    {
        var src = HwndSource.FromHwnd(new WindowInteropHelper(w).EnsureHandle());
        src?.AddHook((IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) =>
        {
            if (msg == Native.WM_GETMINMAXINFO)
            {
                var mmi = Marshal.PtrToStructure<Native.MINMAXINFO>(lParam);
                var mon = Native.MonitorFromWindow(hwnd, 2);
                if (mon != IntPtr.Zero)
                {
                    var mi = new Native.MONITORINFO { cbSize = Marshal.SizeOf<Native.MONITORINFO>() };
                    if (Native.GetMonitorInfo(mon, ref mi))
                    {
                        if (!(w.Tag is string t && t == "fullscreen"))
                        {
                            mmi.ptMaxPosition.X = mi.rcWork.Left - mi.rcMonitor.Left;
                            mmi.ptMaxPosition.Y = mi.rcWork.Top - mi.rcMonitor.Top;
                            mmi.ptMaxSize.X = mi.rcWork.Right - mi.rcWork.Left;
                            mmi.ptMaxSize.Y = mi.rcWork.Bottom - mi.rcWork.Top;
                        }
                        else
                        {
                            mmi.ptMaxPosition.X = 0;
                            mmi.ptMaxPosition.Y = 0;
                            mmi.ptMaxSize.X = mi.rcMonitor.Right - mi.rcMonitor.Left;
                            mmi.ptMaxSize.Y = mi.rcMonitor.Bottom - mi.rcMonitor.Top;
                        }
                        Marshal.StructureToPtr(mmi, lParam, true);
                    }
                }
            }
            return IntPtr.Zero;
        });
    }

    /// <summary>Work area (in device-independent pixels) of the monitor that contains the given DIP point, or of the primary monitor.</summary>
    public static Rect WorkAreaAt(Window w, Point dipPoint)
    {
        var screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(
            (int)(dipPoint.X * DpiScale(w)), (int)(dipPoint.Y * DpiScale(w))));
        var s = DpiScale(w);
        var wa = screen.WorkingArea;
        return new Rect(wa.Left / s, wa.Top / s, wa.Width / s, wa.Height / s);
    }

    public static IEnumerable<Rect> AllWorkAreas(Window w)
    {
        var s = DpiScale(w);
        foreach (var sc in System.Windows.Forms.Screen.AllScreens)
            yield return new Rect(sc.WorkingArea.Left / s, sc.WorkingArea.Top / s, sc.WorkingArea.Width / s, sc.WorkingArea.Height / s);
    }

    public static double DpiScale(Visual v)
    {
        try { return VisualTreeHelper.GetDpi(v).DpiScaleX; }
        catch { return 1.0; }
    }

    /// <summary>
    /// Default size: about five times the reading area of the classic pocket dictionary window —
    /// roughly 1000 × 900 logical pixels, reduced to fit the available work area.
    /// </summary>
    public static Size DefaultSize(Rect workArea) => new(
        Math.Max(560, Math.Min(1000, workArea.Width * 0.92)),
        Math.Max(560, Math.Min(900, workArea.Height * 0.94)));

    /// <summary>True when the rectangle is mostly visible on some monitor (used to restore saved positions safely).</summary>
    public static bool IsOnScreen(Window w, Rect r) =>
        AllWorkAreas(w).Any(a => { var i = Rect.Intersect(a, r); return !i.IsEmpty && i.Width > 120 && i.Height > 80; });

    /// <summary>Renders a window (including its transparent rounded corners) to a PNG file.</summary>
    public static void SavePng(FrameworkElement element, string path, double scale = 1.0)
    {
        element.UpdateLayout();
        int w = (int)Math.Ceiling(element.ActualWidth * scale), h = (int)Math.Ceiling(element.ActualHeight * scale);
        if (w <= 0 || h <= 0) return;
        var rtb = new RenderTargetBitmap(w, h, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        rtb.Render(element);
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(rtb));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var fs = File.Create(path);
        enc.Save(fs);
    }

    /// <summary>Captures the real screen (all monitors' primary screen area) — shows other programs too.</summary>
    public static void CaptureScreen(string path, System.Drawing.Rectangle? area = null)
    {
        var r = area ?? System.Windows.Forms.Screen.PrimaryScreen!.Bounds;
        using var bmp = new System.Drawing.Bitmap(r.Width, r.Height);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
            g.CopyFromScreen(r.Left, r.Top, 0, 0, bmp.Size);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }
}
