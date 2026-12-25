namespace Unslouch.Tray;

/// <summary>Keeps the tray icon up to date, and opens its popup and menu.</summary>
public sealed class TrayService : IDisposable
{
    private readonly FakePostureSource _source;
    private readonly TrayIcon _icon = new();
    private readonly TrayPopup _popup = new();

    public event Action? OpenRequested;

    public event Action? QuitRequested;

    public TrayService(FakePostureSource source)
    {
        _source = source;
        _source.Changed += Refresh;
        _icon.Clicked += () => _popup.Toggle(_icon.FindPosition());
        _icon.MenuRequested += ShowMenu;
        _popup.OpenRequested += () => OpenRequested?.Invoke();
        Refresh();
    }

    /// <summary>False if Windows refused the icon. Then closing the window must quit the app.</summary>
    public bool IsShown => _icon.IsShown;

    public void Dispose()
    {
        _source.Changed -= Refresh;
        _icon.Dispose();
        _popup.Close();
    }

    private void Refresh()
    {
        PostureReading reading = _source.Latest;
        TrayState state =
            _source.IsPaused ? TrayState.Paused
            : reading.Active.Count == 0 ? TrayState.Good
            : TrayState.Bad;
        _icon.Update(state, $"Unslouch: {(_source.IsPaused ? "Paused" : reading.Describe())}");
    }

    private void ShowMenu()
    {
        switch (_icon.ShowMenu("Open Unslouch", _source.IsPaused ? "Resume" : "Pause", "Quit"))
        {
            case 0:
                OpenRequested?.Invoke();
                break;
            case 1:
                _source.TogglePause();
                break;
            case 2:
                QuitRequested?.Invoke();
                break;
        }
    }
}
