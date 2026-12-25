using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Graphics;

namespace Unslouch.Tray;

public enum TrayState
{
    Good,
    Bad,
    Paused,
}

/// <summary>
/// The icon next to the clock. WinUI has no tray icon of its own, so this talks to Windows
/// directly. Windows reports clicks as messages to a window, so there is a hidden one.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const string ClassName = "UnslouchTray";
    private const uint IconId = 1;

    private readonly WindowProcedure _procedure; // in a field, so it is not cleaned up while in use
    private readonly nint _window;
    private readonly uint _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
    private readonly Dictionary<TrayState, nint> _icons = [];
    private TrayState _state = TrayState.Good;
    private string _text = "Unslouch";

    public event Action? Clicked;

    public event Action? MenuRequested;

    /// <summary>False if Windows refused the icon.</summary>
    public bool IsShown { get; private set; }

    public TrayIcon()
    {
        _procedure = HandleMessage;
        nint module = GetModuleHandle(null);
        var windowClass = new WindowClass
        {
            Size = (uint)Marshal.SizeOf<WindowClass>(),
            Procedure = _procedure,
            Module = module,
            ClassName = ClassName,
        };
        RegisterClassEx(ref windowClass);
        _window = CreateWindowEx(0, ClassName, "", 0, 0, 0, 0, 0, 0, 0, module, 0);
        if (_window == 0)
        {
            throw new Win32Exception();
        }

        int size = GetSystemMetricsForDpi(SmallIconWidth, GetDpiForSystem());
        foreach (TrayState state in Enum.GetValues<TrayState>())
        {
            string file = Path.Combine(AppContext.BaseDirectory, "Assets", $"tray-{state.ToString().ToLowerInvariant()}.ico");
            _icons[state] = LoadImage(0, file, ImageIcon, size, size, LoadFromFile);
        }
        Add();
    }

    public void Update(TrayState state, string text)
    {
        if (state == _state && text == _text)
        {
            return;
        }
        _state = state;
        _text = text;
        if (IsShown)
        {
            IconData data = Data();
            ShellNotifyIcon(ModifyIcon, ref data);
        }
    }

    /// <summary>Where the icon is on screen, or null if Windows does not say.</summary>
    public RectInt32? FindPosition()
    {
        var id = new IconIdentifier { Size = (uint)Marshal.SizeOf<IconIdentifier>(), Window = _window, Id = IconId };
        return ShellNotifyIconGetRect(ref id, out Rect rect) == 0
            ? new RectInt32(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top)
            : null;
    }

    /// <summary>Shows a menu at the mouse. Returns the chosen item's position, or null if none was picked.</summary>
    public int? ShowMenu(params string[] items)
    {
        nint menu = CreatePopupMenu();
        for (int i = 0; i < items.Length; i++)
        {
            AppendMenu(menu, 0, (nuint)(i + 1), items[i]); // 0 means "nothing picked", so count from 1
        }
        GetCursorPos(out Point mouse);
        SetForegroundWindow(_window); // otherwise the menu stays open when you click elsewhere
        int picked = TrackPopupMenuEx(menu, ReturnChoice | RightButton, mouse.X, mouse.Y, _window, 0);
        DestroyMenu(menu);
        return picked == 0 ? null : picked - 1;
    }

    public void Dispose()
    {
        IconData data = Data();
        ShellNotifyIcon(DeleteIcon, ref data);
        IsShown = false;
        DestroyWindow(_window);
        foreach (nint icon in _icons.Values)
        {
            DestroyIcon(icon);
        }
    }

    private void Add()
    {
        IconData data = Data();
        IsShown = ShellNotifyIcon(AddIcon, ref data);
        ShellNotifyIcon(SetVersion, ref data);
    }

    private IconData Data() => new()
    {
        Size = (uint)Marshal.SizeOf<IconData>(),
        Window = _window,
        Id = IconId,
        Flags = HasMessage | HasIcon | HasText | ShowText,
        Message = IconMessage,
        Icon = _icons[_state],
        Text = _text,
        Info = "",
        InfoTitle = "",
        Version = 4,
    };

    private nint HandleMessage(nint window, uint message, nint wParam, nint lParam)
    {
        if (message == IconMessage)
        {
            switch ((uint)(lParam & 0xFFFF))
            {
                case IconSelected or IconSelectedByKey:
                    Clicked?.Invoke();
                    break;
                case ContextMenu:
                    MenuRequested?.Invoke();
                    break;
            }
            return 0;
        }
        if (message == _taskbarCreated)
        {
            // The taskbar restarted and forgot all icons.
            Add();
        }
        return DefWindowProc(window, message, wParam, lParam);
    }

    // Everything below describes Windows functions, with names and numbers from its documentation.

    private const uint IconMessage = 0x8000 + 1; // WM_APP + 1, any free number works
    private const uint IconSelected = 0x0400; // NIN_SELECT
    private const uint IconSelectedByKey = 0x0401; // NIN_KEYSELECT
    private const uint ContextMenu = 0x007B; // WM_CONTEXTMENU
    private const uint AddIcon = 0, ModifyIcon = 1, DeleteIcon = 2, SetVersion = 4; // NIM_...
    private const uint HasMessage = 1, HasIcon = 2, HasText = 4, ShowText = 0x80; // NIF_...
    private const uint ReturnChoice = 0x0100, RightButton = 0x0002; // TPM_...
    private const uint ImageIcon = 1, LoadFromFile = 0x0010;
    private const int SmallIconWidth = 49; // SM_CXSMICON

    private delegate nint WindowProcedure(nint window, uint message, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WindowClass
    {
        public uint Size;
        public uint Style;
        public WindowProcedure Procedure;
        public int ClassExtra;
        public int WindowExtra;
        public nint Module;
        public nint Icon;
        public nint Cursor;
        public nint Background;
        public string? MenuName;
        public string ClassName;
        public nint SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct IconData
    {
        public uint Size;
        public nint Window;
        public uint Id;
        public uint Flags;
        public uint Message;
        public nint Icon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text;
        public uint State;
        public uint StateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
        public uint Version;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
        public uint InfoFlags;
        public Guid Guid;
        public nint BalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IconIdentifier
    {
        public uint Size;
        public nint Window;
        public uint Id;
        public Guid Guid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X, Y;
    }

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode)]
    private static extern bool ShellNotifyIcon(uint action, ref IconData data);

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconGetRect")]
    private static extern int ShellNotifyIconGetRect(ref IconIdentifier id, out Rect rect);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern nint GetModuleHandle(string? name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern ushort RegisterClassEx(ref WindowClass windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern nint CreateWindowEx(
        uint extraStyle, string className, string title, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint module, nint parameter);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint DefWindowProc(nint window, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(nint window);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint LoadImage(nint module, string file, uint type, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint icon);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern nint CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenu(nint menu, uint flags, nuint id, string text);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint window, nint parameters);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(nint menu);
}
