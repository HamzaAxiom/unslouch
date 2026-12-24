using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Unslouch.History;
using Windows.Foundation;

namespace Unslouch.Controls;

/// <summary>A line chart of the share of time you sat well each day.</summary>
public sealed partial class TrendChart : UserControl
{
    private const double DotSize = 8;

    private IReadOnlyList<DayStats> _days = [];
    private DateOnly _from;
    private DateOnly _to;
    private double? _firstWeekShare;

    public TrendChart()
    {
        InitializeComponent();
    }

    public void Show(IReadOnlyList<DayStats> days, DateOnly from, DateOnly to, double? firstWeekShare)
    {
        // At least two dates, so there is a line to draw along.
        _from = from < to ? from : to.AddDays(-1);
        _to = to;
        _days = days.Where(day => day.Day >= _from && day.Day <= _to).ToList();
        _firstWeekShare = firstWeekShare;
        FirstWeekLegend.Visibility = firstWeekShare is null ? Visibility.Collapsed : Visibility.Visible;
        FirstWeekText.Text = $"Your first week: {firstWeekShare:P0}";
        Draw();
    }

    private void Plot_SizeChanged(object sender, SizeChangedEventArgs e) => Draw();

    private void TrendChart_ActualThemeChanged(FrameworkElement sender, object args) => Draw();

    private void Draw()
    {
        double width = Plot.ActualWidth;
        Plot.Children.Clear();
        if (width < 1 || _to == default)
        {
            return;
        }

        DrawPercentLines(width);
        if (_firstWeekShare is { } share)
        {
            AddLine(width, share, FirstWeekSample.Stroke, FirstWeekSample.StrokeThickness, new DoubleCollection { 3, 2 });
        }

        int length = _to.DayNumber - _from.DayNumber;
        var line = new Polyline { Stroke = DaySample.Stroke, StrokeThickness = DaySample.StrokeThickness };
        Plot.Children.Add(line);
        foreach (DayStats day in _days)
        {
            var point = new Point(width * (day.Day.DayNumber - _from.DayNumber) / length, HeightOf(day.GoodShare));
            line.Points.Add(point);

            var dot = new Ellipse { Width = DotSize, Height = DotSize, Fill = DaySample.Stroke };
            ToolTipService.SetToolTip(dot, $"{day.Day:MMM d}: {day.GoodShare:P0}");
            Canvas.SetLeft(dot, point.X - DotSize / 2);
            Canvas.SetTop(dot, point.Y - DotSize / 2);
            Plot.Children.Add(dot);
        }

        AxisLabels.Draw(
            DateLabels,
            width,
            length,
            [1, 2, 3, 5, 7, 10, 14, 30, 60, 90, 180, 365, length],
            day => _from.AddDays(day).ToString("MMM d"));
    }

    private void DrawPercentLines(double width)
    {
        PercentLabels.Children.Clear();
        foreach (double share in new[] { 0, 0.5, 1 })
        {
            AddLine(width, share, GridSample.Stroke, 1, null);

            var text = new TextBlock { Text = $"{share:P0}" };
            text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetTop(text, HeightOf(share) - text.DesiredSize.Height / 2);
            PercentLabels.Children.Add(text);
        }
    }

    private void AddLine(double width, double share, Brush color, double thickness, DoubleCollection? dashes)
    {
        double y = HeightOf(share);
        Plot.Children.Add(new Line
        {
            X2 = width, Y1 = y, Y2 = y, Stroke = color, StrokeThickness = thickness, StrokeDashArray = dashes,
        });
    }

    private double HeightOf(double share) => Plot.Height * (1 - share);
}
