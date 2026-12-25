using System.Diagnostics;
using System.Text.Json;

namespace Unslouch;

/// <summary>
/// Your live posture, for all pages, the reminders and the tray. The Python service does the
/// checking. This class remembers what you asked for, and what the service said last.
/// </summary>
public sealed class PostureSource : IDisposable
{
    // A longer gap between updates means the laptop was asleep.
    private static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan MaxAnswerTime = TimeSpan.FromSeconds(5);

    private readonly PostureClient _client = new();
    private readonly Stopwatch _held = new();
    private readonly Stopwatch _sinceUpdate = new();
    private TaskCompletionSource<bool>? _neutralAnswer;
    private int _previewers;

    /// <summary>Raised about once a second while checking, and after every pause and resume.</summary>
    public event Action? Changed;

    /// <summary>A live camera picture, as JPEG. Only while a page asked for it.</summary>
    public event Action<byte[]>? PictureReceived;

    public SetupSettings Setup { get; } = SetupSettings.Load();

    /// <summary>False if the last change could not be written to disk.</summary>
    public bool IsSetupSaved { get; private set; } = true;

    public PostureStatus Status { get; private set; }

    /// <summary>True means the camera is off.</summary>
    public bool IsPaused { get; private set; } = true;

    public PostureSource()
    {
        Status = OffStatus;
        _client.Connected += () =>
        {
            // The service forgets everything when it stops.
            Send(new { command = "preview", on = _previewers > 0 });
            if (!IsPaused)
            {
                SendStart();
            }
        };
        _client.Lost += problem =>
        {
            _neutralAnswer?.TrySetResult(false);
            if (!IsPaused)
            {
                Show(PostureStatus.Failed(problem));
            }
        };
        _client.MessageReceived += Receive;
        _client.PictureReceived += picture =>
        {
            if (!IsPaused)
            {
                PictureReceived?.Invoke(picture);
            }
        };
    }

    private PostureStatus OffStatus => Setup.IsDone ? PostureStatus.Paused : PostureStatus.NotSetUp;

    /// <summary>Starts the service. The camera only turns on if you did the setup before.</summary>
    public void Open()
    {
        _client.Run();
        if (Setup.IsDone)
        {
            Start();
        }
    }

    public void Start()
    {
        IsPaused = false;
        SendStart();
        Show(PostureStatus.Starting);
    }

    public void Pause()
    {
        IsPaused = true;
        _neutralAnswer?.TrySetResult(false);
        Send(new { command = "stop" });
        Show(OffStatus);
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

    /// <summary>The neutral pose belongs to one camera, so it must be set again after this.</summary>
    public void UseCamera(string? id)
    {
        if (id == Setup.CameraId)
        {
            return;
        }
        Setup.CameraId = id;
        Setup.Neutral = null;
        IsSetupSaved = Setup.Save();
        if (IsPaused)
        {
            Show(OffStatus);
        }
        else
        {
            Start();
        }
    }

    /// <summary>
    /// Makes how you sit right now your neutral pose, and saves it. Returns false if the
    /// camera is off or does not see you well enough.
    /// </summary>
    public async Task<bool> SetNeutralAsync()
    {
        if (IsPaused || _neutralAnswer is not null)
        {
            return false;
        }
        _neutralAnswer = new TaskCompletionSource<bool>();
        try
        {
            Send(new { command = "set_neutral" });
            return await _neutralAnswer.Task.WaitAsync(MaxAnswerTime);
        }
        catch (TimeoutException)
        {
            return false;
        }
        finally
        {
            _neutralAnswer = null;
        }
    }

    /// <summary>Call this once with true and once with false for everything that shows the picture.</summary>
    public void ShowPreview(bool show)
    {
        bool before = _previewers > 0;
        _previewers += show ? 1 : -1;
        if (_previewers > 0 != before)
        {
            Send(new { command = "preview", on = _previewers > 0 });
        }
    }

    public void Dispose() => _client.Dispose();

    private void SendStart() => Send(new { command = "start", camera = Setup.CameraId, neutral = Setup.Neutral });

    private void Send(object command) => _ = _client.SendAsync(command);

    private void Receive(JsonElement message)
    {
        if (message.GetProperty("type").GetString() == "neutral")
        {
            // An answer that comes too late must not change anything any more.
            if (_neutralAnswer is not null)
            {
                Dictionary<string, double>? values =
                    message.GetProperty("values").Deserialize<Dictionary<string, double>>();
                if (values is not null)
                {
                    Setup.Neutral = values;
                    IsSetupSaved = Setup.Save();
                }
                _neutralAnswer.TrySetResult(values is not null);
            }
            return;
        }
        if (IsPaused)
        {
            return; // sent just before the camera went off
        }
        Show(message.GetProperty("state").GetString() switch
        {
            "starting" => PostureStatus.Starting,
            "no_neutral" => PostureStatus.NoNeutral,
            "no_person" => PostureStatus.NoPerson,
            "checking" => PostureStatus.Checking(ReadPostures(message)),
            _ => PostureStatus.Failed(message.GetProperty("message").GetString() ?? ""),
        });
    }

    private PostureReading ReadPostures(JsonElement message)
    {
        // The service writes "forward_head" where C# has ForwardHead.
        List<Posture> active = message.GetProperty("active").EnumerateArray()
            .Select(name => Enum.Parse<Posture>(name.GetString()!.Replace("_", ""), ignoreCase: true))
            .ToList();

        bool same = Status.Reading is { } last && last.Active.SequenceEqual(active);
        if (!same || _sinceUpdate.Elapsed > MaxGap)
        {
            _held.Restart();
        }
        _sinceUpdate.Restart();
        return new PostureReading(active, _held.Elapsed);
    }

    private void Show(PostureStatus status)
    {
        Status = status;
        Changed?.Invoke();
    }
}
