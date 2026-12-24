using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Shapes;
using Unslouch.History;
using Windows.Foundation;

namespace Unslouch.Controls;

/// <summary>Draws one day as a colored bar. Bad posture is also taller, so color is not the only clue.</summary>
public sealed partial class DayTimeline : UserControl
{
    private const double BarHeight = 48;
    private const double LabelGap = 16;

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
        DrawHours(timeline, columns);
    }

    /// <summary>Labels every hour, or every few hours if they would not fit.</summary>
    private void DrawHours(Timeline timeline, double width)
    {
        double hours = (timeline.To - timeline.From).TotalHours;
        foreach (int step in new[] { 1, 2, 3, 4, 6, 12, 24 })
        {
            var labels = new List<(TextBlock Text, double Left, Size Size)>();
            bool fits = true;
            double previousEnd = double.NegativeInfinity;
            for (int hour = 0; hour <= hours; hour += step)
            {
                var text = new TextBlock { Text = timeline.From.AddHours(hour).ToLocalTime().ToString("t") };
                text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Size size = text.DesiredSize;

                // Centered under its hour, but kept inside the edges.
                double left = Math.Clamp(width * hour / hours - size.Width / 2, 0, Math.Max(0, width - size.Width));
                fits &= left >= previousEnd + LabelGap;
                previousEnd = left + size.Width;
                labels.Add((text, left, size));
            }
            if (!fits && step < 24)
            {
                continue;
            }

            foreach ((TextBlock text, double left, _) in labels)
            {
                Canvas.SetLeft(text, left);
                HourLabels.Children.Add(text);
            }
            HourLabels.Height = labels.Max(label => label.Size.Height);
            return;
        }
    }
}
