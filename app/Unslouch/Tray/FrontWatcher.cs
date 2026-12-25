using System.Runtime.InteropServices;

namespace Unslouch.Tray;

/// <summary>
/// Reports when you switch to another window, in any program. WinUI's own Deactivated event
/// is not used, because it can come too early or not at all when focus moves inside a window.
/// </summary>
public sealed class FrontWatcher(nint window)
{
    private FrontHandler? _handler; // in a field, so it is not cleaned up while in use
    private nint _hook;

    public event Action? OtherWindowInFront;

    public void Start()
    {
        _handler ??= (_, _, _, _, _, _, _) => Check();
        if (_hook == 0)
        {
            _hook = SetWinEventHook(FrontChanged, FrontChanged, 0, _handler, 0, 0, 0);
        }
    }

    public void Stop()
    {
        if (_hook != 0)
        {
            UnhookWinEvent(_hook);
            _hook = 0;
        }
    }

    private void Check()
    {
        // Look at what is in front now, since the event may be a little old. It is 0 for a
        // moment while Windows switches, and then another event follows.
        nint front = GetForegroundWindow();
        if (front != 0 && GetAncestor(front, TopLevel) != window)
        {
            OtherWindowInFront?.Invoke();
        }
    }

    private const uint FrontChanged = 3; // EVENT_SYSTEM_FOREGROUND
    private const uint TopLevel = 2; // GA_ROOT

    private delegate void FrontHandler(
        nint hook, uint change, nint changed, int part, int child, uint thread, uint time);

    [DllImport("user32.dll")]
    private static extern nint SetWinEventHook(
        uint first, uint last, nint module, FrontHandler handler, uint process, uint thread, uint flags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(nint hook);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern nint GetAncestor(nint window, uint which);
}
