using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using WinRT.Interop;

namespace Unslouch;

public static class WindowExtensions
{
    /// <summary>Puts the window in front of other programs. Activate alone may only flash the taskbar.</summary>
    public static void BringToFront(this Window window)
    {
        window.Activate();
        SetForegroundWindow(WindowNative.GetWindowHandle(window));
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);
}
