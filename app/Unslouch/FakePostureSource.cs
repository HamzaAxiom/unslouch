using Microsoft.UI.Xaml;

namespace Unslouch;

/// <summary>
/// Plays a fixed loop of made-up postures, one update per second.
/// The Python service will replace this later.
/// </summary>
public class FakePostureSource
{
    private static readonly (Posture[] Active, int Seconds)[] Script =
    [
        ([], 8),
        ([Posture.ForwardHead], 8),
        ([], 5),
        ([Posture.LateralLean, Posture.ShoulderAsymmetry], 8),
        ([Posture.SlouchingDown], 8),
        ([Posture.ForwardTorsoLean], 100), // long enough to trigger the reminders
    ];

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private int _step;
    private int _seconds;

    /// <summary>Raised after every update, pause and resume.</summary>
    public event Action? Changed;

    public PostureReading Latest => new(Script[_step].Active, TimeSpan.FromSeconds(_seconds));

    public bool IsPaused => !_timer.IsEnabled;

    public FakePostureSource()
    {
        _timer.Tick += (_, _) => Advance();
    }

    public void Start()
    {
        _timer.Start();
        Changed?.Invoke();
    }

    public void Pause()
    {
        _timer.Stop();
        Changed?.Invoke();
    }

    public void TogglePause()
    {
        if (IsPaused)
        {
            Start();
        }
        else
        {
            Pause();
        }
    }

    /// <summary>Pretends the current pose is now neutral, by restarting the loop.</summary>
    public void SetNeutral()
    {
        _step = 0;
        _seconds = 0;
        Changed?.Invoke();
    }

    private void Advance()
    {
        _seconds++;
        if (_seconds >= Script[_step].Seconds)
        {
            _step = (_step + 1) % Script.Length;
            _seconds = 0;
        }
        Changed?.Invoke();
    }
}
