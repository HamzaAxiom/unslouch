using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace Unslouch.Controls;

/// <summary>
/// The live camera picture with your skeleton. It only asks for pictures while you can see it,
/// so not when the window is hidden or minimized.
/// </summary>
public sealed partial class CameraPreview : UserControl
{
    private readonly PostureSource _source = App.Posture;
    private XamlRoot? _root;
    private bool _asked;
    private bool _drawing;

    public CameraPreview()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            _root = XamlRoot;
            _root.Changed += Root_Changed;
            _source.PictureReceived += Draw;
            _source.Changed += Refresh;
            Ask(_root.IsHostVisible);
            Refresh();
        };
        Unloaded += (_, _) =>
        {
            _root!.Changed -= Root_Changed;
            _source.PictureReceived -= Draw;
            _source.Changed -= Refresh;
            Ask(false);
        };
    }

    private void Root_Changed(XamlRoot sender, XamlRootChangedEventArgs args) => Ask(sender.IsHostVisible);

    private void Ask(bool pictures)
    {
        if (pictures != _asked)
        {
            _asked = pictures;
            _source.ShowPreview(pictures);
        }
    }

    private void Refresh()
    {
        bool live = _source.Status.State
            is PostureState.Checking or PostureState.NoNeutral or PostureState.NoPerson;
        if (!live)
        {
            Picture.Source = null; // never leave an old picture on screen
        }
        Placeholder.Visibility = Picture.Source is null ? Visibility.Visible : Visibility.Collapsed;
        PlaceholderText.Text = _source.IsPaused ? "Camera is off" : live ? "" : _source.Status.Title;
    }

    private async void Draw(byte[] jpeg)
    {
        if (_drawing)
        {
            return; // skip a picture instead of falling behind
        }
        _drawing = true;
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            await stream.WriteAsync(jpeg.AsBuffer());
            stream.Seek(0);
            var picture = new BitmapImage();
            await picture.SetSourceAsync(stream);
            if (!_source.IsPaused)
            {
                Picture.Source = picture;
                Placeholder.Visibility = Visibility.Collapsed;
            }
        }
        catch (COMException)
        {
            // A damaged picture. The next one comes right away.
        }
        finally
        {
            _drawing = false;
        }
    }
}
