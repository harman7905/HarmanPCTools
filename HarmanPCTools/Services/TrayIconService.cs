using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace HarmanPCTools.Services;

// Explicit session-only notification area icon. No WinForms dependency or startup registration.
public sealed class TrayIconService : IDisposable
{
    private const uint NIM_ADD = 0, NIM_DELETE = 2, NIF_MESSAGE = 1, NIF_ICON = 2, NIF_TIP = 4;
    private const int CallbackMessage = 0x8000 + 710, WM_LBUTTONUP = 0x0202;
    private readonly HwndSource _source;
    private readonly Action _open;
    private readonly int _taskbarCreated;
    private bool _enabled, _disposed;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint Size;
        public IntPtr Window;
        public uint Id, Flags, Callback;
        public IntPtr Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
        public uint State, StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags;
        public Guid Guid;
        public IntPtr BalloonIcon;
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "Shell_NotifyIconW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShellNotifyIcon(uint message, ref NotifyIconData data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "LoadIconW", ExactSpelling = true)]
    private static extern IntPtr LoadIcon(IntPtr instance, IntPtr id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "RegisterWindowMessageW", ExactSpelling = true)]
    private static extern int RegisterWindowMessage(string message);

    public TrayIconService(Window main, Action open)
    {
        var hwnd = new WindowInteropHelper(main).Handle;
        _source = HwndSource.FromHwnd(hwnd) ?? throw new InvalidOperationException("Window is not ready.");
        _open = open;
        _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        _source.AddHook(WndProc);
    }
    private NotifyIconData Data() => new()
    {
        Size = (uint)Marshal.SizeOf<NotifyIconData>(), Window = _source.Handle, Id = 1,
        Flags = NIF_MESSAGE | NIF_ICON | NIF_TIP, Callback = CallbackMessage,
        Icon = LoadIcon(IntPtr.Zero, new IntPtr(32512)), Tip = "Harman PC Toolkit — click to open monitor",
        Info = "", InfoTitle = ""
    };
    public bool Enable()
    {
        if (_disposed) return false;
        if (_enabled) return true;
        var data = Data();
        _enabled = ShellNotifyIcon(NIM_ADD, ref data);
        return _enabled;
    }
    public void Disable()
    {
        if (!_enabled) return;
        var data = Data();
        ShellNotifyIcon(NIM_DELETE, ref data);
        _enabled = false;
    }
    private IntPtr WndProc(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == CallbackMessage && lParam.ToInt64() == WM_LBUTTONUP && _enabled)
        { handled = true; _source.Dispatcher.BeginInvoke(_open); }
        else if (_taskbarCreated != 0 && message == _taskbarCreated && _enabled)
        { _enabled = false; Enable(); }
        return IntPtr.Zero;
    }
    public void Dispose()
    {
        if (_disposed) return;
        Disable();
        _disposed = true;
        try { _source.RemoveHook(WndProc); } catch (InvalidOperationException) { }
    }
}
