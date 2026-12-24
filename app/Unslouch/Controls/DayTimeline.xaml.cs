using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Shapes;
using Unslouch.History;

namespace Unslouch.Controls;

/// <summary>Draws one day as a colored bar. Bad posture is also taller, so color is not the only clue.</summary>
public sealed partial class DayTimeline : UserControl
{
    private const double BarHeight = 48;

    private IReadOnlyList<Segment> _segments = [];

    public DayTimeline()
    {
        InitializeComponent();
    }

    public void Show(IReadOnlyList<Segment> segments)
    {
        _segments = segments;
        Draw();
    }

    private void DayTimeline_SizeChanged(object sender, SizeChangedEventArgs e) => Draw();

    private void DayTimeline_ActualThemeChanged(FrameworkElement sender, object args) => Draw();

    private void Draw()
    {
        Bars.Children.Clear();
        HourLabels.Children.Clear();
        int columns = (int)ActualWidth;
        if (columns < 1 || _segments.Count == 0)
        {
            return;
        }

        Timeline timeline = Timeline.Build(_segments, columns);
        foreach (TimelineBlock block in timeline.Blocks)
        {
            Rectangle sample = block.State switch
            {
                TimelineState.Good => GoodSample,
                TimelineState.Bad => BadSample,
                _ => PausedSample,
            };
            // The samples are half size.
            var bar = new Rectangle { Width = block.Width, Height = sample.Height * 2, Fill = sample.Fill };
            Canvas.SetLeft(bar, block.Column);
            Canvas.SetTop(bar, BarHeight - bar.Height);
            Bars.Children.Add(bar);
        }
        AxisLabels.Draw(
            HourLabels,
            columns,
            (int)Math.Round((timeline.To - timeline.From).TotalHours),
            [1, 2, 3, 4, 6, 12, 24],
            hour => timeline.From.AddHours(hour).ToLocalTime().ToString("t"));
    }
}
