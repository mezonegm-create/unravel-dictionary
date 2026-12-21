using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Text;
using System.Windows.Interop;
using System.Windows.Threading;
using Unravel.Core;

namespace Unravel.App.Services;

public enum LookupSource { Hotkey, Clipboard, Hover, DoubleClick }

/// <summary>
/// Floating lookup in other programs, using only documented Windows mechanisms:
///  * a global keyboard shortcut (RegisterHotKey) that reads the selected text through UI Automation,
///    falling back to a simulated Ctrl+C (the previous clipboard text is restored);
///  * optional clipboard lookup (AddClipboardFormatListener) — off by default;
///  * optional Ctrl+hover lookup via UI Automation text ranges — off by default;
///  * optional double-click lookup (low-level mouse hook, reads the selection via UI Automation only) — off by default.
/// No keystrokes are recorded and nothing leaves the computer.
/// </summary>
public sealed class GlobalLookup : IDisposable
{
    private const int HotkeyId = 0x5A11;
    private readonly HwndSource _source;
    private readonly Dispatcher _dispatcher;
    private bool _hotkeyRegistered;
    private bool _clipboardListening;
    // Clearing, copying and restoring the clipboard each raise an update; ignore all of them for a short while
    // (a single flag only skipped the first one, so the restored text could open a second lookup).
    private DateTime _ignoreClipboardUntil = DateTime.MinValue;
    private void IgnoreClipboardBriefly() => _ignoreClipboardUntil = DateTime.UtcNow.AddMilliseconds(1500);
    private DispatcherTimer? _hoverTimer;
    private Native.POINT _hoverPos;
    private DateTime _hoverSince;
    private string? _lastHoverWord;
    private IntPtr _mouseHook = IntPtr.Zero;
    private Native.LowLevelMouseProc? _mouseProc;
    private long _lastClickTick;
    private Native.POINT _lastClickPos;

    public event Action<string, LookupSource>? LookupRequested;
    public string? LastError { get; private set; }
    public string LastMethod { get; private set; } = "";

    public GlobalLookup(Window window)
    {
        var helper = new WindowInteropHelper(window);
        _source = HwndSource.FromHwnd(helper.EnsureHandle())!;
        _source.AddHook(WndProc);
        _dispatcher = window.Dispatcher;
    }

    public static (uint Mods, uint Vk) ParseHotkey(string modifiers, string key)
    {
        uint m = 0;
        foreach (var part in modifiers.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            m |= part.ToLowerInvariant() switch
            {
                "ctrl" or "control" => Native.MOD_CONTROL,
                "alt" => Native.MOD_ALT,
                "shift" => Native.MOD_SHIFT,
                "win" => Native.MOD_WIN,
                _ => 0u,
            };
        uint vk = 0;
        if (key.Length == 1 && char.IsLetterOrDigit(key[0])) vk = char.ToUpperInvariant(key[0]);
        else if (key.StartsWith("F", StringComparison.OrdinalIgnoreCase) && int.TryParse(key[1..], out var f) && f is >= 1 and <= 12) vk = (uint)(0x70 + f - 1);
        else if (key.Equals("Space", StringComparison.OrdinalIgnoreCase)) vk = 0x20;
        return (m, vk);
    }

    public bool ApplySettings(AppSettings s)
    {
        LastError = null;
        if (_hotkeyRegistered) { Native.UnregisterHotKey(_source.Handle, HotkeyId); _hotkeyRegistered = false; }
        if (s.HotkeyEnabled)
        {
            var (m, vk) = ParseHotkey(s.HotkeyModifiers, s.HotkeyKey);
            if (m == 0 || vk == 0) LastError = "The keyboard shortcut needs at least one modifier key and one letter or function key.";
            else if (!Native.RegisterHotKey(_source.Handle, HotkeyId, m | Native.MOD_NOREPEAT, vk))
                LastError = $"The shortcut {s.HotkeyModifiers}+{s.HotkeyKey} is already used by another program. Choose another one in Settings.";
            else _hotkeyRegistered = true;
        }
        if (s.ClipboardLookup && !_clipboardListening) _clipboardListening = Native.AddClipboardFormatListener(_source.Handle);
        else if (!s.ClipboardLookup && _clipboardListening) { Native.RemoveClipboardFormatListener(_source.Handle); _clipboardListening = false; }

        if (s.HoverLookup && _hoverTimer == null)
        {
            _hoverTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(200), DispatcherPriority.Background, (_, _) => HoverTick(), _dispatcher);
            _hoverTimer.Start();
        }
        else if (!s.HoverLookup && _hoverTimer != null) { _hoverTimer.Stop(); _hoverTimer = null; }

        if (s.DoubleClickLookup && _mouseHook == IntPtr.Zero)
        {
            _mouseProc = MouseHook;
            _mouseHook = Native.SetWindowsHookEx(Native.WH_MOUSE_LL, _mouseProc, Native.GetModuleHandle(null), 0);
        }
        else if (!s.DoubleClickLookup && _mouseHook != IntPtr.Zero) { Native.UnhookWindowsHookEx(_mouseHook); _mouseHook = IntPtr.Zero; }
        return LastError == null;
    }

    public bool HotkeyActive => _hotkeyRegistered;

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == Native.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            _ = OnHotkeyAsync();
        }
        else if (msg == Native.WM_CLIPBOARDUPDATE)
        {
            if (DateTime.UtcNow < _ignoreClipboardUntil) return IntPtr.Zero;
            if (IsOwnForeground()) return IntPtr.Zero;
            _dispatcher.BeginInvoke(() =>
            {
                try
                {
                    if (!System.Windows.Clipboard.ContainsText()) return;
                    var t = TextNormalizer.TidySelection(System.Windows.Clipboard.GetText(), 200);
                    if (t.Length is > 0 and <= 60 && t.Split(' ').Length <= 5) LookupRequested?.Invoke(t, LookupSource.Clipboard);
                }
                catch (COMException) { }
            });
        }
        return IntPtr.Zero;
    }

    private static bool IsOwnForeground()
    {
        Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out var pid);
        return pid == (uint)Environment.ProcessId;
    }

    private async Task OnHotkeyAsync()
    {
        var text = await GetSelectedTextAsync();
        if (!string.IsNullOrWhiteSpace(text)) LookupRequested?.Invoke(text!, LookupSource.Hotkey);
        else LookupRequested?.Invoke("", LookupSource.Hotkey);
    }

    /// <summary>Reads the selection of the focused program: UI Automation first, then Ctrl+C with clipboard restore.</summary>
    public async Task<string?> GetSelectedTextAsync()
    {
        var viaUia = await Task.Run(ReadSelectionViaUia);
        if (!string.IsNullOrWhiteSpace(viaUia)) { LastMethod = "UI Automation"; return TextNormalizer.TidySelection(viaUia); }
        if (IsOwnForeground()) return null;
        var viaCopy = await ReadSelectionViaCopyAsync();
        if (!string.IsNullOrWhiteSpace(viaCopy)) LastMethod = "Copy (Ctrl+C)";
        return string.IsNullOrWhiteSpace(viaCopy) ? null : TextNormalizer.TidySelection(viaCopy);
    }

    private static string? ReadSelectionViaUia()
    {
        try
        {
            var el = AutomationElement.FocusedElement;
            if (el == null) return null;
            if (el.Current.ProcessId == Environment.ProcessId) return null;
            if (el.TryGetCurrentPattern(TextPattern.Pattern, out var p) && p is TextPattern tp)
            {
                var sel = tp.GetSelection();
                if (sel.Length > 0)
                {
                    var t = sel[0].GetText(300);
                    if (!string.IsNullOrWhiteSpace(t)) return t;
                }
            }
        }
        catch { }
        return null;
    }

    private async Task<string?> ReadSelectionViaCopyAsync()
    {
        // wait (max 1.2 s) until the user releases the shortcut keys, otherwise Ctrl+C becomes Ctrl+Alt+C
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < 1200 && (Native.IsDown(Native.VK_MENU) || Native.IsDown(Native.VK_SHIFT) || Native.IsDown(Native.VK_LWIN) || Native.IsDown(Native.VK_RWIN)))
            await Task.Delay(30);
        System.Windows.IDataObject? saved = null;
        try { saved = SnapshotClipboard(); } catch { }
        string? result = null;
        try
        {
            IgnoreClipboardBriefly();
            System.Windows.Clipboard.Clear();
            Native.SendKeyChord(Native.VK_CONTROL, Native.VK_C);
            for (int i = 0; i < 12 && result == null; i++)
            {
                await Task.Delay(50);
                try { if (System.Windows.Clipboard.ContainsText()) result = System.Windows.Clipboard.GetText(); } catch (COMException) { }
            }
        }
        catch (COMException) { }
        finally
        {
            try
            {
                IgnoreClipboardBriefly();
                if (saved != null) System.Windows.Clipboard.SetDataObject(saved, true);
                else System.Windows.Clipboard.Clear();
            }
            catch { }
        }
        return result;
    }

    private static System.Windows.IDataObject? SnapshotClipboard()
    {
        var src = System.Windows.Clipboard.GetDataObject();
        if (src == null) return null;
        var copy = new System.Windows.DataObject();
        bool any = false;
        foreach (var f in src.GetFormats(false))
        {
            try
            {
                var d = src.GetData(f, false);
                if (d is System.IO.Stream st and not System.IO.MemoryStream)
                {
                    // Other streams are only readable now; keep a copy so the format survives the restore.
                    var ms = new System.IO.MemoryStream();
                    st.CopyTo(ms);
                    ms.Position = 0;
                    d = ms;
                }
                if (d is string or System.IO.MemoryStream or string[] or byte[] or System.Windows.Media.Imaging.BitmapSource
                    or System.Collections.Specialized.StringCollection)
                {
                    copy.SetData(f, d);
                    any = true;
                }
            }
            catch { }
        }
        return any ? copy : null;
    }

    private void HoverTick()
    {
        if (!Native.IsDown(Native.VK_CONTROL)) { _lastHoverWord = null; return; }
        Native.GetCursorPos(out var pt);
        if (Math.Abs(pt.X - _hoverPos.X) > 3 || Math.Abs(pt.Y - _hoverPos.Y) > 3)
        {
            _hoverPos = pt;
            _hoverSince = DateTime.UtcNow;
            return;
        }
        if ((DateTime.UtcNow - _hoverSince).TotalMilliseconds < 500) return;
        var p = pt;
        Task.Run(() => WordAtPoint(p)).ContinueWith(t =>
        {
            var w = t.Result;
            if (!string.IsNullOrWhiteSpace(w) && w != _lastHoverWord)
            {
                _lastHoverWord = w;
                LookupRequested?.Invoke(w!, LookupSource.Hover);
            }
        }, TaskScheduler.FromCurrentSynchronizationContext());
        _hoverSince = DateTime.UtcNow.AddSeconds(5);
    }

    private static string? WordAtPoint(Native.POINT pt)
    {
        try
        {
            var point = new Point(pt.X, pt.Y);
            var el = AutomationElement.FromPoint(point);
            if (el == null || el.Current.ProcessId == Environment.ProcessId) return null;
            for (var e = el; e != null; e = TreeWalker.ControlViewWalker.GetParent(e))
            {
                if (e.TryGetCurrentPattern(TextPattern.Pattern, out var p) && p is TextPattern tp)
                {
                    var range = tp.RangeFromPoint(point);
                    range.ExpandToEnclosingUnit(TextUnit.Word);
                    var t = TextNormalizer.TidySelection(range.GetText(60));
                    return t.Length > 1 ? t : null;
                }
            }
        }
        catch { }
        return null;
    }

    private IntPtr MouseHook(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && wParam.ToInt32() == Native.WM_LBUTTONDOWN)
        {
            var info = Marshal.PtrToStructure<Native.MSLLHOOKSTRUCT>(lParam);
            long now = Environment.TickCount64;
            bool dbl = now - _lastClickTick <= Native.GetDoubleClickTime()
                       && Math.Abs(info.pt.X - _lastClickPos.X) < 6 && Math.Abs(info.pt.Y - _lastClickPos.Y) < 6;
            _lastClickTick = dbl ? 0 : now;
            _lastClickPos = info.pt;
            if (dbl && !IsOwnForeground())
            {
                _dispatcher.BeginInvoke(async () =>
                {
                    await Task.Delay(180);
                    var t = await Task.Run(ReadSelectionViaUia);
                    t = TextNormalizer.TidySelection(t);
                    if (!string.IsNullOrWhiteSpace(t) && t.Split(' ').Length <= 4) LookupRequested?.Invoke(t, LookupSource.DoubleClick);
                });
            }
        }
        return Native.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_hotkeyRegistered) Native.UnregisterHotKey(_source.Handle, HotkeyId);
        if (_clipboardListening) Native.RemoveClipboardFormatListener(_source.Handle);
        _hoverTimer?.Stop();
        if (_mouseHook != IntPtr.Zero) Native.UnhookWindowsHookEx(_mouseHook);
        _source.RemoveHook(WndProc);
    }
}
