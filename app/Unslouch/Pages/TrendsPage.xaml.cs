using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Unslouch.History;

namespace Unslouch.Pages;

/// <summary>Answers "am I improving?". The math is in History/TrendReport.</summary>
public sealed partial class TrendsPage : Page
{
    // Smaller changes than this are just normal ups and downs.
    private const int NoticeablePoints = 2;

    private readonly DateOnly _today = DateOnly.FromDateTime(DateTime.Now);
    private readonly TrendReport _report;

    public TrendsPage()
    {
        _report = App.History.ReadTrends(_today);
        InitializeComponent();

        ShowHeadline();
        ChartCard.Visibility = _report.Days.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowChart();
        CompareCard.Visibility = _report.LastWeek is null ? Visibility.Collapsed : Visibility.Visible;
        if (_report is { FirstWeek: { } first, LastWeek: { } last })
        {
            ShowComparison(first, last);
        }
    }

    private void RangeBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args) => ShowChart();

    private void ShowHeadline()
    {
        if (_report is { FirstWeek: { } first, LastWeek: { } last })
        {
            int before = Percent(first.GoodShare);
            int now = Percent(last.GoodShare);
            string change = (now - before) switch
            {
                >= NoticeablePoints => $"up from {before}% in your first week",
                <= -NoticeablePoints => $"down from {before}% in your first week",
                _ => "about the same as your first week",
            };
            HeadlineText.Text = $"Sitting well {now}% of the time, {change}.";
            ExplanationText.Text = "This compares your last 7 days with your first 7 days.";
            return;
        }

        HeadlineText.Text = "Not enough data yet";
        ExplanationText.Text = _report.ReadyOn is { } readyOn && _today >= readyOn
            ? $"Use Unslouch on at least {TrendReport.MinimumDaysPerWeek} days in a week to compare it with your first week."
            : "Trends compares your last 7 days with your first 7 days, so it needs two weeks." +
              (_report.ReadyOn is { } date ? $" Check back on {date:MMMM d}." : "");
    }

    private void ShowChart()
    {
        if (_report.Days.Count == 0)
        {
            return;
        }
        DateOnly from =
            RangeBar.SelectedItem == WeekItem ? _today.AddDays(-6)
            : RangeBar.SelectedItem == AllTimeItem ? _report.Days[0].Day
            : _today.AddDays(-29);
        Chart.Show(_report.Days, from, _today, _report.FirstWeek?.GoodShare);

        List<DayStats> shown = _report.Days.Where(day => day.Day >= from).ToList();
        AutomationProperties.SetName(Chart, shown.Count == 0
            ? "Line chart. No days in this period."
            : $"Line chart. Sitting well {shown[0].GoodShare:P0} on {shown[0].Day:MMMM d}, " +
              $"{shown[^1].GoodShare:P0} on {shown[^1].Day:MMMM d}.");
    }

    private void ShowComparison(WeekStats first, WeekStats last)
    {
        Posture improved = first.Shares.Keys.MaxBy(posture => first.Shares[posture] - last.Shares[posture]);
        (int before, int now) = (Percent(first.Shares[improved]), Percent(last.Shares[improved]));
        bool anyImproved = before - now >= NoticeablePoints;
        ImprovedText.Text = anyImproved ? improved.Name() : "Nothing yet";
        ImprovedDetail.Text = anyImproved
            ? $"Down from {before}% to {now}% of the time"
            : "No posture has clearly dropped since your first week";

        // This can be the same posture: it may have improved and still be the biggest problem.
        Posture work = last.Shares.Keys.MaxBy(posture => last.Shares[posture]);
        int workShare = Percent(last.Shares[work]);
        WorkText.Text = workShare > 0 ? work.Name() : "Nothing stands out";
        WorkDetail.Text = $"{workShare}% of the time in the last 7 days";

        CorrectionText.Text = last.CorrectionTime is { } time ? TimeText.Duration(time) : "No reminders";
        CorrectionDetail.Text =
            last.CorrectionTime is null ? "None were shown in the last 7 days"
            : first.CorrectionTime is { } old ? $"The middle value of the last 7 days. In your first week: {TimeText.Duration(old)}"
            : "The middle value of the last 7 days";
    }

    private static int Percent(double share) => (int)Math.Round(share * 100);
}
