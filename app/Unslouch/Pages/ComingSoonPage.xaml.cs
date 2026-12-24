using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Unslouch.Pages;

/// <summary>Stands in for pages that are not built yet. The title is passed in by the menu.</summary>
public sealed partial class ComingSoonPage : Page
{
    public ComingSoonPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e) => PageTitle.Text = e.Parameter as string;
}
