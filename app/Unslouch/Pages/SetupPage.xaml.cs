using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.Devices.Enumeration;
using Windows.UI.ViewManagement;

namespace Unslouch.Pages;

/// <summary>Picks the camera and saves your neutral pose. The app opens here the first time.</summary>
public sealed partial class SetupPage : Page
{
    private const int CountFrom = 3;

    // Two columns need this much width at normal text size.
    private const double WideWidth = 600;

    private readonly FakePostureSource _source = App.Posture;
    private readonly SetupSettings _settings = SetupSettings.Load();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly double _textScale = new UISettings().TextScaleFactor;
    private int _count;

    // While the page fills in the list, its change event must not save anything.
    private bool _ready;

    public SetupPage()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => CountDown();
        ShowCountdown(false);
        SizeChanged += (_, e) =>
            VisualStateManager.GoToState(this, e.NewSize.Width >= WideWidth * _textScale ? "Wide" : "Stacked", false);
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e) => await FindCamerasAsync();

    protected override void OnNavigatedFrom(NavigationEventArgs e) => _timer.Stop();

    /// <summary>Only reads the names. It does not turn a camera on.</summary>
    private async Task FindCamerasAsync()
    {
        _ready = false;
        DeviceInformationCollection found = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
        List<Camera> cameras = found.Select(device => new Camera(device.Id, device.Name)).ToList();

        CameraBox.ItemsSource = cameras;
        CameraBox.SelectedItem = cameras.Find(camera => camera.Id == _settings.CameraId) ?? cameras.FirstOrDefault();
        CameraBox.PlaceholderText = "No camera";
        CameraBox.IsEnabled = cameras.Count > 0;
        StartButton.IsEnabled = cameras.Count > 0;
        NoCameraMessage.IsOpen = cameras.Count == 0;
        _ready = true;
    }

    private void CameraBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_ready)
        {
            Save();
        }
    }

    private void StartButton_Click(object sender, RoutedEventArgs e)
    {
        if (_timer.IsEnabled)
        {
            ShowCountdown(false); // the button says Cancel now
            return;
        }
        _count = CountFrom;
        SavedMessage.IsOpen = false;
        ShowCountdown(true);
    }

    private void CountDown()
    {
        _count--;
        if (_count > 0)
        {
            CountdownText.Text = _count.ToString();
            return;
        }
        ShowCountdown(false);

        if (_source.IsPaused)
        {
            _source.Start(); // a pose can only be measured while the camera is on
        }
        _source.SetNeutral();
        _settings.IsDone = true;
        SavedMessage.IsOpen = true;
        Save();
    }

    private void ShowCountdown(bool running)
    {
        if (running)
        {
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
        CountdownText.Text = _count.ToString();
        Countdown.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        StartText.Text = running ? "Cancel" : $"Start {CountFrom}-second countdown";
    }

    private void Save()
    {
        _settings.CameraId = (CameraBox.SelectedItem as Camera)?.Id;
        SaveFailedMessage.IsOpen = !_settings.Save();
    }

    private async void LookAgainButton_Click(object sender, RoutedEventArgs e) => await FindCamerasAsync();

    private void OpenNowButton_Click(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(NowPage));

    private record Camera(string Id, string Name)
    {
        // The list shows this text.
        public override string ToString() => Name;
    }
}
