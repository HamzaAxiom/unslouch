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

    private readonly PostureSource _source = App.Posture;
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

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        _timer.Stop();
        if (!_source.IsPaused && !_source.Setup.IsDone)
        {
            _source.Pause(); // you left without finishing, so the camera goes off again
        }
    }

    /// <summary>Only reads the names. It does not turn a camera on.</summary>
    private async Task FindCamerasAsync()
    {
        _ready = false;
        DeviceInformationCollection found = await DeviceInformation.FindAllAsync(DeviceClass.VideoCapture);
        List<Camera> cameras = found.Select(device => new Camera(device.Id, device.Name)).ToList();

        CameraBox.ItemsSource = cameras;
        CameraBox.SelectedItem = cameras.Find(camera => camera.Id == _source.Setup.CameraId) ?? cameras.FirstOrDefault();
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
            ShowCountdown(false);
            SavedMessage.IsOpen = false;
            UseChosenCamera();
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
        ProblemMessage.IsOpen = false;
        UseChosenCamera();
        if (_source.IsPaused)
        {
            _source.Start();
        }
        ShowCountdown(true);
    }

    private async void CountDown()
    {
        PostureStatus status = _source.Status;
        if (status.State is PostureState.Failed or PostureState.Paused)
        {
            ShowCountdown(false);
            ShowProblem(status.Detail);
            return;
        }
        if (status.State == PostureState.Starting)
        {
            return; // the countdown starts when the camera does
        }
        if (_count > 0)
        {
            CountdownHint.Text = "Hold your pose";
            CountdownText.Text = _count.ToString();
            _count--;
            return;
        }
        ShowCountdown(false);

        StartButton.IsEnabled = false;
        bool saved = await _source.SetNeutralAsync();
        StartButton.IsEnabled = true;
        SavedMessage.IsOpen = saved;
        SaveFailedMessage.IsOpen = !_source.IsSetupSaved;
        if (!saved)
        {
            ShowProblem(PostureStatus.NoPerson.Detail);
        }
    }

    private void ShowProblem(string message)
    {
        ProblemMessage.Message = message;
        ProblemMessage.IsOpen = true;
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
        CountdownText.Text = "";
        CountdownHint.Text = "Turning on the camera";
        Countdown.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
        StartText.Text = running ? "Cancel" : $"Start {CountFrom}-second countdown";
    }

    private void UseChosenCamera()
    {
        _source.UseCamera((CameraBox.SelectedItem as Camera)?.Id);
        SaveFailedMessage.IsOpen = !_source.IsSetupSaved;
    }

    private async void LookAgainButton_Click(object sender, RoutedEventArgs e) => await FindCamerasAsync();

    private void OpenNowButton_Click(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(NowPage));

    private record Camera(string Id, string Name)
    {
        // The list shows this text.
        public override string ToString() => Name;
    }
}
