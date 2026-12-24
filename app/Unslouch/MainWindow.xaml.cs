using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Unslouch.Pages;

namespace Unslouch;

/// <summary>The window frame: title bar, menu, and the page you picked.</summary>
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Let our own title bar replace the standard one.
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        Root.Loaded += (_, _) => SetWindowSize(width: 1100, height: 720);
        Menu.SelectedItem = NowItem;
    }

    // The menu button lives in the title bar, so it never covers the page.
    private void AppTitleBar_PaneToggleRequested(TitleBar sender, object args) =>
        Menu.IsPaneOpen = !Menu.IsPaneOpen;

    private void Menu_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is not string name)
        {
            return;
        }
        if (name == "Now")
        {
            PageFrame.Navigate(typeof(NowPage));
        }
        else if (name == "History")
        {
            PageFrame.Navigate(typeof(HistoryPage));
        }
        else if (name == "Reminders")
        {
            PageFrame.Navigate(typeof(RemindersPage));
        }
        else
        {
            PageFrame.Navigate(typeof(ComingSoonPage), name);
        }
    }

    /// <summary>
    /// Centers the window. Sizes are in real pixels, so multiply by the screen's scaling,
    /// and never grow larger than the screen.
    /// </summary>
    private void SetWindowSize(int width, int height)
    {
        double scale = Root.XamlRoot.RasterizationScale;
        var screen = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Nearest).WorkArea;
        int w = Math.Min((int)(width * scale), screen.Width);
        int h = Math.Min((int)(height * scale), screen.Height);
        AppWindow.MoveAndResize(new(
            screen.X + (screen.Width - w) / 2,
            screen.Y + (screen.Height - h) / 2,
            w,
            h));

        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = (int)(480 * scale);
            presenter.PreferredMinimumHeight = (int)(480 * scale);
        }
    }
}
