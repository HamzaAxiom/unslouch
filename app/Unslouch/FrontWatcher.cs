using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;

namespace Unslouch;

/// <summary>
/// Reports when you switch to another window, in any program. It simply looks 10 times per
/// second, because the events from Windows and WinUI for this can come too early or not at all.
/// </summary>
public sealed class FrontWatcher
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private readonly nint _window;
    private nint _inFront;

    public event Action? OtherWindowInFront;

    public FrontWatcher(nint window)
    {
        _window = window;
        _timer.Tick += (_, _) => Check();
    }

    public void Start()
    {
        _inFront = GetForegroundWindow();
        _timer.Start();
    }

    public void Stop() => _timer.Stop();

    private void Check()
    {
        nint front = GetForegroundWindow();
        // It is 0 for a moment while Windows switches.
        if (front == 0 || front == _inFront)
        {
            return;
        }
        _inFront = front;
        if (front != _window)
        {
            OtherWindowInFront?.Invoke();
        }
    }

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();
}
