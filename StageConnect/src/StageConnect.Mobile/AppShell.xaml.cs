using StageConnect.Mobile.Views;

namespace StageConnect.Mobile;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();
        Routing.RegisterRoute(nameof(OfferDetailPage), typeof(OfferDetailPage));
    }
}