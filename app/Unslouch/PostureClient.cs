using System.ComponentModel;
using System.Diagnostics;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Unslouch;

/// <summary>
/// Starts the Python service (service/server.py) and exchanges messages with it. If the
/// service stops, it is started again. Everything here runs on the UI thread.
/// </summary>
public sealed class PostureClient : IDisposable
{
    private static readonly TimeSpan RestartAfter = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan MaxStartTime = TimeSpan.FromSeconds(60);

    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _sending = new(1);
    private Process? _process;
    private ClientWebSocket? _socket;

    public event Action? Connected;

    /// <summary>The text explains what went wrong.</summary>
    public event Action<string>? Lost;

    public event Action<JsonElement>? MessageReceived;

    /// <summary>A live camera picture, as JPEG.</summary>
    public event Action<byte[]>? PictureReceived;

    /// <summary>Keeps the service running until this is disposed.</summary>
    public async void Run()
    {
        while (!_stop.IsCancellationRequested)
        {
            string problem = "The posture service stopped. Trying again.";
            try
            {
                await ConnectAsync();
                Connected?.Invoke();
                await ReceiveAsync();
            }
            catch (FileNotFoundException e)
            {
                problem = e.Message;
            }
            catch (Exception e) when (e is WebSocketException or IOException or Win32Exception
                or InvalidOperationException or OperationCanceledException or JsonException)
            {
                // Try again below. The reason is usually in service.log.
            }
            StopService();
            if (_stop.IsCancellationRequested)
            {
                return;
            }
            Lost?.Invoke(problem);
            try
            {
                await Task.Delay(RestartAfter, _stop.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    /// <summary>Does nothing if the service is not running. It gets the latest state when it is back.</summary>
    public async Task SendAsync(object command)
    {
        // A WebSocket can only send one message at a time.
        await _sending.WaitAsync();
        try
        {
            if (_socket is { State: WebSocketState.Open } socket)
            {
                await socket.SendAsync(
                    JsonSerializer.SerializeToUtf8Bytes(command), WebSocketMessageType.Text, true, _stop.Token);
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            // Run notices the lost connection too, and starts over.
        }
        finally
        {
            _sending.Release();
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        StopService();
    }

    private async Task ConnectAsync()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        timeout.CancelAfter(MaxStartTime);

        // Without this secret any web page could connect, because it can reach local ports too.
        string token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        _process = StartService(token);

        // The first line it prints is the port it listens on.
        string? line = await _process.StandardOutput.ReadLineAsync(timeout.Token);
        if (!int.TryParse(line, out int port))
        {
            throw new IOException("The service did not start.");
        }
        _socket = new ClientWebSocket();
        _socket.Options.SetRequestHeader("Authorization", $"Bearer {token}");
        await _socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}"), timeout.Token);
    }

    private static Process StartService(string token)
    {
        string root = FindProjectFolder();
        string python = Path.Combine(root, ".venv", "Scripts", "python.exe");
        if (!File.Exists(python))
        {
            throw new FileNotFoundException("Python is not set up yet. The README says how to do that.");
        }
        // Tests use their own script with a pretend camera.
        string script = Environment.GetEnvironmentVariable("UNSLOUCH_SERVICE")
            ?? Path.Combine(root, "service", "server.py");

        var process = new Process
        {
            StartInfo = new ProcessStartInfo(python, [script])
            {
                CreateNoWindow = true,
                RedirectStandardInput = true, // the service stops when this closes, even after a crash
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardErrorEncoding = Encoding.UTF8,
                Environment = { ["UNSLOUCH_TOKEN"] = token, ["PYTHONUTF8"] = "1" },
            },
        };
        process.Start();
        _ = WriteLogAsync(process.StandardError);
        return process;
    }

    /// <summary>Keeps the errors of the last start, for when something does not work.</summary>
    private static async Task WriteLogAsync(StreamReader errors)
    {
        // Must be read to the end in any case, or the service would get stuck.
        Stream log = Stream.Null;
        try
        {
            string path = AppFolder.PathTo("service.log");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            log = File.Create(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Then there is just no log.
        }
        await using (log)
        {
            try
            {
                await errors.BaseStream.CopyToAsync(log);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException)
            {
                // The service was stopped.
            }
        }
    }

    /// <summary>The app runs from app\Unslouch\bin\..., somewhere inside the project folder.</summary>
    private static string FindProjectFolder()
    {
        for (DirectoryInfo? folder = new(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "service", "server.py")))
            {
                return folder.FullName;
            }
        }
        throw new FileNotFoundException("The posture service was not found. Run Unslouch from its project folder.");
    }

    /// <summary>Returns when the service closes the connection.</summary>
    private async Task ReceiveAsync()
    {
        var chunk = new byte[64 * 1024];
        using var message = new MemoryStream();
        while (true)
        {
            WebSocketReceiveResult part = await _socket!.ReceiveAsync(chunk, _stop.Token);
            if (part.MessageType == WebSocketMessageType.Close)
            {
                return;
            }
            message.Write(chunk, 0, part.Count);
            if (!part.EndOfMessage)
            {
                continue;
            }
            byte[] bytes = message.ToArray();
            message.SetLength(0);
            if (part.MessageType == WebSocketMessageType.Binary)
            {
                PictureReceived?.Invoke(bytes);
            }
            else
            {
                MessageReceived?.Invoke(JsonSerializer.Deserialize<JsonElement>(bytes));
            }
        }
    }

    private void StopService()
    {
        _socket?.Dispose();
        _socket = null;
        if (_process is null)
        {
            return;
        }
        try
        {
            _process.StandardInput.Close();
            if (!_process.WaitForExit(TimeSpan.FromSeconds(2)))
            {
                _process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception e) when (e is InvalidOperationException or IOException or Win32Exception)
        {
            // It had already stopped.
        }
        _process.Dispose();
        _process = null;
    }
}
