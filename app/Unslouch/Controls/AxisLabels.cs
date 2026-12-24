using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Unslouch.Controls;

/// <summary>Writes the labels under a chart, leaving some out if they would touch.</summary>
public static class AxisLabels
{
    private const double Gap = 16;

    /// <param name="units">How many hours or days the chart covers.</param>
    /// <param name="steps">Label every 1st, 2nd, 3rd... unit. The first step that fits is used.</param>
    /// <param name="textAt">The label for a unit, counted from the left edge.</param>
    public static void Draw(Canvas canvas, double width, int units, int[] steps, Func<int, string> textAt)
    {
        canvas.Children.Clear();
        foreach (int step in steps)
        {
            var labels = new List<(TextBlock Text, double Left)>();
            bool fits = true;
            double previousEnd = double.NegativeInfinity;
            for (int unit = 0; unit <= units; unit += step)
            {
                var text = new TextBlock { Text = textAt(unit) };
                text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Size size = text.DesiredSize;

                // Centered under its position, but kept inside the edges.
                double left = Math.Clamp(width * unit / units - size.Width / 2, 0, Math.Max(0, width - size.Width));
                fits &= left >= previousEnd + Gap;
                previousEnd = left + size.Width;
                canvas.Height = size.Height;
                labels.Add((text, left));
            }
            if (!fits && step != steps[^1])
            {
                continue;
            }

            foreach ((TextBlock text, double left) in labels)
            {
                Canvas.SetLeft(text, left);
                canvas.Children.Add(text);
            }
            return;
        }
    }
}
