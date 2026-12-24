using System.Runtime.InteropServices.WindowsRuntime;
using System.Text;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage.Streams;

namespace Unslouch.Reminders;

/// <summary>A soft two-note chime, made in code so no sound file is needed.</summary>
public sealed class Chime : IDisposable
{
    private readonly MediaPlayer _player = new() { AudioCategory = MediaPlayerAudioCategory.Alerts };

    public Chime()
    {
        // Keep it out of the Windows media controls.
        _player.CommandManager.IsEnabled = false;
    }

    /// <param name="volume">0 to 100.</param>
    public async Task PlayAsync(int volume)
    {
        var stream = new InMemoryRandomAccessStream();
        await stream.WriteAsync(CreateWav().AsBuffer());
        stream.Seek(0);

        _player.Volume = volume / 100.0;
        _player.Source = MediaSource.CreateFromStream(stream, "audio/wav");
        _player.Play();
    }

    public void Dispose() => _player.Dispose();

    private static byte[] CreateWav()
    {
        const int sampleRate = 44100;
        const double noteSeconds = 0.45;
        double[] notes = [659.25, 523.25]; // E5, then C5

        var samples = new List<short>();
        foreach (double frequency in notes)
        {
            for (int i = 0; i < sampleRate * noteSeconds; i++)
            {
                double t = (double)i / sampleRate;
                double fadeIn = Math.Min(1, t / 0.01);
                double fadeOut = Math.Exp(-7 * t) * Math.Min(1, (noteSeconds - t) / 0.02);
                double wave = Math.Sin(2 * Math.PI * frequency * t);
                samples.Add((short)(wave * fadeIn * fadeOut * 0.8 * short.MaxValue));
            }
        }

        int dataSize = samples.Count * sizeof(short);
        using var memory = new MemoryStream();
        using var writer = new BinaryWriter(memory);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataSize);
        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);                         // size of the format part
        writer.Write((short)1);                   // plain, uncompressed sound
        writer.Write((short)1);                   // mono
        writer.Write(sampleRate);
        writer.Write(sampleRate * sizeof(short)); // bytes per second
        writer.Write((short)sizeof(short));       // bytes per sample
        writer.Write((short)16);                  // bits per sample
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(dataSize);
        samples.ForEach(writer.Write);
        return memory.ToArray();
    }
}
