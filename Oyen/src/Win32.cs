using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Oyen;

static class Win32
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int Size; public RECT Monitor, Work; public int Flags; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
    [StructLayout(LayoutKind.Sequential)] struct ICONINFO { public int IsIcon, HotX, HotY; public IntPtr Mask, Color; }

    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT p, int flags);
    [DllImport("user32.dll")] public static extern bool GetMonitorInfoW(IntPtr m, ref MONITORINFO info);
    [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr m, int type, out int x, out int y);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int t, int flags);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pos, ref Size size, IntPtr src, ref POINT srcPos, int key, ref BLEND blend, int flags);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();
    [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SetSystemCursor(IntPtr cursor, int id);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfoW(int action, int p, IntPtr v, int ini);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr CreateIconIndirect(ref ICONINFO info);
    [DllImport("gdi32.dll")] static extern IntPtr CreateBitmap(int w, int h, int planes, int bits, byte[] data);

    [StructLayout(LayoutKind.Sequential)] struct RAWINPUTDEVICE { public ushort Page, Usage; public int Flags; public IntPtr Target; }
    [StructLayout(LayoutKind.Sequential)] struct CURSORINFO { public int Size, Flags; public IntPtr Cursor; public POINT Pos; }
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(ref RAWINPUTDEVICE d, int count, int size);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref CURSORINFO i);
    [DllImport("user32.dll")] static extern IntPtr LoadCursorW(IntPtr module, IntPtr id);

    const int ArrowId = 32512, SPI_SETCURSORS = 0x57;
    static readonly IntPtr WaitCursor = LoadCursorW(IntPtr.Zero, 32514), StartingCursor = LoadCursorW(IntPtr.Zero, 32650);
    static readonly byte[] RawBuffer = new byte[48 * 256];

    [DllImport("user32.dll", SetLastError = true)] static extern int GetRawInputBuffer(byte[] data, ref int size, int headerSize);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateWindowExW(int ex, string cls, string name, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr module, IntPtr param);
    [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr h);

    /// Makes an invisible window that receives a copy of input events from all apps: the mouse, and
    /// key presses only while ListenToKeys is on. Nothing is blocked or delayed. Read it from the thread that made it.
    public static IntPtr CreateMouseListener()
    {
        IntPtr window = CreateWindowExW(0, "STATIC", null, 0, 0, 0, 0, 0, new IntPtr(-3), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (window == IntPtr.Zero) throw new Win32Exception();
        return window;
    }

    public static void ListenToMouse(IntPtr window, bool on) => Listen(window, 2, on);

    /// Off unless the user switched on "Type along".
    public static void ListenToKeys(IntPtr window, bool on) { _heldKey = 0; Listen(window, 6, on); }

    static void Listen(IntPtr window, ushort usage, bool on)
    {
        var d = new RAWINPUTDEVICE { Page = 1, Usage = usage, Flags = on ? 0x100 : 1, Target = on ? window : IntPtr.Zero };
        if (!RegisterRawInputDevices(ref d, 1, Marshal.SizeOf<RAWINPUTDEVICE>())) throw new Win32Exception();
    }

    /// Collects everything since the last call in one go, instead of waking for every tiny movement.
    /// Buttons: 1/2 left down/up, 4/8 right, 16/32 middle, 64/128 back, 256/512 forward.
    /// Key presses are reported without saying which key it was.
    public static void ReadInput(Action<int, float> report, Action keyPressed)
    {
        while (true)
        {
            int size = RawBuffer.Length;
            int count = GetRawInputBuffer(RawBuffer, ref size, 24);
            if (count <= 0) return;
            for (int i = 0, at = 0; i < count; i++)
            {
                int flags = BitConverter.ToUInt16(RawBuffer, at + 28), type = BitConverter.ToInt32(RawBuffer, at);
                if (type == 1 && IsNewPress(BitConverter.ToUInt16(RawBuffer, at + 30), (RawBuffer[at + 26] & 1) != 0)) keyPressed();
                if (type == 0 && (flags & 0x7FF) != 0)
                {
                    float wheel = (flags & 0x400) != 0 ? BitConverter.ToInt16(RawBuffer, at + 30) / 120f : 0;
                    int buttons = flags & 0x3FF;
                    if (GetSystemMetrics(23) != 0) buttons = (buttons & 0x3F0) | (buttons & 3) << 2 | (buttons & 12) >> 2; // swapped buttons
                    report(buttons, wheel);
                }
                at += BitConverter.ToInt32(RawBuffer, at + 4) + 7 & ~7;
            }
        }
    }

    // The key being held, only to tell a new press from Windows repeating a held key.
    // PRIVACY: this must stay the only trace of a key. It is overwritten by the next press,
    // cleared on release, and never logged, saved or passed on.
    static int _heldKey;

    static bool IsNewPress(int key, bool up)
    {
        if (key is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or >= 0xA0 and <= 0xB7 or 0xFF) return false; // Shift, Ctrl, Alt, Windows, volume and media keys
        if (up) { if (key == _heldKey) _heldKey = 0; return false; }
        if (key == _heldKey) return false;
        _heldKey = key;
        return true;
    }

    [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, int flags, IntPtr extra);

    /// For the self-test: presses F24, which no keyboard has and nothing reacts to.
    public static void PressTestKey(bool down) => keybd_event(0x87, 0, down ? 0 : 2, IntPtr.Zero);

    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

    /// The button used for normal clicks, also when the user has swapped the buttons.
    public static bool IsMainButtonDown() => GetAsyncKeyState(GetSystemMetrics(23) != 0 ? 2 : 1) < 0;

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint process);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int index);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, int flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, char[] name, int length);
    static readonly char[] ClassName = new char[64];

    /// True when the active window covers the whole monitor the pointer is on, such as a game,
    /// a video or a slideshow. The desktop and maximised windows do not count.
    public static bool IsFullscreenAppActive()
    {
        IntPtr w = GetForegroundWindow();
        if (w == IntPtr.Zero || !GetWindowRect(w, out var r)) return false;
        GetWindowThreadProcessId(w, out uint owner);
        if (owner == (uint)Environment.ProcessId) return false; // the cat house itself, on the whole screen
        const int Caption = 0xC00000;
        if (IsZoomed(w) && (GetWindowLongW(w, -16) & Caption) == Caption) return false;
        IntPtr monitor = MonitorFromWindow(w, 2);
        GetCursorPos(out var p);
        if (MonitorFromPoint(p, 2) != monitor) return false;
        var info = new MONITORINFO { Size = 40 };
        GetMonitorInfoW(monitor, ref info);
        var m = info.Monitor;
        if (r.Left > m.Left || r.Top > m.Top || r.Right < m.Right || r.Bottom < m.Bottom) return false;
        string name = new(ClassName, 0, GetClassNameW(w, ClassName, ClassName.Length));
        // Parts of Windows itself: desktop, Start and search, task view and Alt+Tab, lock screen.
        return name is not ("Progman" or "WorkerW" or "Shell_TrayWnd" or "Windows.UI.Core.CoreWindow" or "XamlExplorerHostIslandWindow" or "MultitaskingViewFrame" or "ForegroundStaging");
    }

    // ---- Being told, instead of asking again and again ----

    delegate void WinEventProc(IntPtr hook, uint what, IntPtr window, int item, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEventProc call, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [StructLayout(LayoutKind.Sequential)] struct APPBARDATA { public int Size; public IntPtr Window; public uint Message; public uint Edge; public RECT Area; public IntPtr Param; }
    [DllImport("shell32.dll")] static extern UIntPtr SHAppBarMessage(uint what, ref APPBARDATA data);

    static WinEventProc _onForeground; // kept, so it is not collected while Windows still calls it
    static IntPtr _foregroundHook;
    public const int ShellMessage = 0x8000 + 0x51; // sent to the window given to WatchWindows

    /// Calls back on this thread when another window comes to the front, and sends ShellMessage
    /// (with 2 as its first value) to the window when an app goes fullscreen or leaves it.
    /// Nothing runs in between: this is what lets a hidden cat use no processor time at all.
    public static void WatchWindows(IntPtr window, Action changed)
    {
        _onForeground = (_, _, _, _, _, _, _) => changed();
        _foregroundHook = SetWinEventHook(3, 3, IntPtr.Zero, _onForeground, 0, 0, 2); // foreground changes, not our own
        var bar = new APPBARDATA { Size = Marshal.SizeOf<APPBARDATA>(), Window = window, Message = ShellMessage };
        SHAppBarMessage(0, ref bar);
    }

    public static void StopWatchingWindows(IntPtr window)
    {
        if (_foregroundHook != IntPtr.Zero) UnhookWinEvent(_foregroundHook);
        _foregroundHook = IntPtr.Zero;
        var bar = new APPBARDATA { Size = Marshal.SizeOf<APPBARDATA>(), Window = window };
        SHAppBarMessage(1, ref bar);
    }

    public static bool IsBusyCursor()
    {
        var i = new CURSORINFO { Size = Marshal.SizeOf<CURSORINFO>() };
        return GetCursorInfo(ref i) && i.Cursor != IntPtr.Zero && (i.Cursor == WaitCursor || i.Cursor == StartingCursor);
    }

    /// Reloads the user's own cursor scheme from the registry. Safe to call at any time.
    public static bool RestoreCursors() => SystemParametersInfoW(SPI_SETCURSORS, 0, IntPtr.Zero, 0);

    /// Replaces only the normal arrow. Text, hand and resize cursors stay as they are.
    public static void UseDotCursor(float dpiScale)
    {
        int size = (int)MathF.Round(32 * dpiScale), hot = size / 2;
        using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float r = 5.5f * dpiScale, q = 3.6f * dpiScale, c = hot + 0.5f;
            using var rim = new SolidBrush(Color.FromArgb(255, 249, 238));
            using var dot = new SolidBrush(Color.FromArgb(46, 32, 28));
            g.FillEllipse(rim, c - r, c - r, 2 * r, 2 * r);
            g.FillEllipse(dot, c - q, c - q, 2 * q, 2 * q);
        }
        IntPtr color = bmp.GetHbitmap(Color.FromArgb(0));
        IntPtr mask = CreateBitmap(size, size, 1, 1, new byte[(size + 15) / 16 * 2 * size]);
        try
        {
            var info = new ICONINFO { HotX = hot, HotY = hot, Mask = mask, Color = color };
            IntPtr cursor = CreateIconIndirect(ref info);
            // On success Windows takes ownership of the cursor.
            if (cursor == IntPtr.Zero || !SetSystemCursor(cursor, ArrowId)) throw new Win32Exception();
        }
        finally { DeleteObject(color); DeleteObject(mask); }
    }
}
