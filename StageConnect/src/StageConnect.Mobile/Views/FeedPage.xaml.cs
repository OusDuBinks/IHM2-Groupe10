using StageConnect.Mobile.ViewModels;
using StageConnect.Shared.Dtos;
namespace StageConnect.Mobile.Views;
public partial class FeedPage : ContentPage
{
    private readonly FeedViewModel _vm;
    public FeedPage(FeedViewModel vm) { InitializeComponent(); BindingContext = _vm = vm; }
    protected override async void OnAppearing() { base.OnAppearing(); await _vm.ChargerFluxAsync(); }
    private async void OnSelectOfferClicked(object sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: OffreStageDto offre })
            await Navigation.PushAsync(new OfferDetailPage(offre));
    }
}
