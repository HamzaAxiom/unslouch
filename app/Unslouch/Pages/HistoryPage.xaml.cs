using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Unslouch.History;

namespace Unslouch.Pages;

/// <summary>One line in the "Time by posture" list.</summary>
public record PostureRow(string Name, string Time, string Share, bool IsGood)
{
    public bool IsBad => !IsGood;
}

/// <summary>Shows one saved day. The timeline itself is drawn by Controls/DayTimeline.</summary>
public sealed partial class HistoryPage : Page
{
    private static readonly TimeSpan RefreshEvery = TimeSpan.FromSeconds(5);

    private DateOnly _day = Today;
    private DateTimeOffset _lastRefresh;

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public HistoryPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        App.Posture.Changed += RefreshToday;
        ShowDay(Today);
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e) => App.Posture.Changed -= RefreshToday;

    private void PreviousDayButton_Click(object sender, RoutedEventArgs e) => ShowDay(_day.AddDays(-1));

    private void NextDayButton_Click(object sender, RoutedEventArgs e) => ShowDay(_day.AddDays(1));

    private void DayPicker_DateChanged(CalendarDatePicker sender, CalendarDatePickerDateChangedEventArgs args)
    {
        // Clicking the chosen day again clears the picker, so put the day back.
        DateOnly picked = args.NewDate is { } date ? DateOnly.FromDateTime(date.LocalDateTime) : _day;
        if (picked != _day || args.NewDate is null)
        {
            ShowDay(picked);
        }
    }

    /// <summary>Only today can still change.</summary>
    private void RefreshToday()
    {
        if (_day == Today && DateTimeOffset.Now - _lastRefresh >= RefreshEvery)
        {
            ShowDay(_day);
        }
    }

    private void ShowDay(DateOnly day)
    {
        _day = day;
        _lastRefresh = DateTimeOffset.Now;
        // Noon, so the date stays the same whatever the time zone does.
        DayPicker.MaxDate = NoonOf(Today);
        DayPicker.Date = NoonOf(day);
        NextDayButton.IsEnabled = day < Today;

        List<Segment> segments = App.History.ReadDay(day);
        bool empty = segments.Count == 0;
        EmptyText.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        DayDetails.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        if (empty)
        {
            return;
        }

        DaySummary summary = App.History.Summarize(day);
        TimeSpan paused = Total(segments.Where(segment => segment.Kind == SegmentKind.Paused));
        SummaryText.Text =
            $"{TimeText.Duration(summary.Tracked)} tracked · {TimeText.Duration(paused)} paused · " +
            (summary.Reminders == 1 ? "1 reminder" : $"{summary.Reminders} reminders");
        AutomationProperties.SetName(DayBar, $"Day timeline. {SummaryText.Text}");
        DayBar.Show(segments);

        // Sitting well first, then the postures that took the most time.
        PostureList.ItemsSource = Enum.GetValues<Posture>()
            .Select(posture => (Name: posture.Name(), Time: Total(segments.Where(s => s.Postures.Contains(posture)))))
            .OrderByDescending(item => item.Time)
            .Select(item => Row(item.Name, item.Time, isGood: false))
            .Prepend(Row("Sitting well", summary.SittingWell, isGood: true))
            .ToList();

        PostureRow Row(string name, TimeSpan time, bool isGood) => new(
            name,
            TimeText.Duration(time),
            summary.Tracked > TimeSpan.Zero ? $"{time / summary.Tracked:P0}" : "0%",
            isGood);
    }

    private static TimeSpan Total(IEnumerable<Segment> segments) =>
        segments.Aggregate(TimeSpan.Zero, (sum, segment) => sum + segment.Length);

    private static DateTimeOffset NoonOf(DateOnly day) => new(day.ToDateTime(new TimeOnly(12, 0)));
}
