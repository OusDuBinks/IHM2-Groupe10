using Microsoft.Extensions.DependencyInjection;
using StageConnect.Mobile.Services;
using StageConnect.Mobile.ViewModels;
using StageConnect.Shared.Dtos;

namespace StageConnect.Mobile.Views;

public partial class FeedPage : ContentPage
{
    private readonly FeedViewModel _vm;

    public FeedPage() : this(
        IPlatformApplication.Current?.Services.GetService<FeedViewModel>()
        ?? new FeedViewModel(new ApiService()))
    {
    }

    public FeedPage(FeedViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.ChargerFluxAsync();
    }

    private async void OnSelectOfferClicked(object sender, EventArgs e)
    {
        if (sender is Button btn && btn.CommandParameter is OffreStageDto offre)
        {
            await Shell.Current.GoToAsync(nameof(OfferDetailPage), new Dictionary<string, object>
            {
                ["Offre"] = offre
            });
        }
    }

    private async void OnVoirToutesOffresClicked(object sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//AllOffersPage");
    }
}