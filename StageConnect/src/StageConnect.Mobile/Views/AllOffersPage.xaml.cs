using Microsoft.Extensions.DependencyInjection;
using StageConnect.Mobile.Services;
using StageConnect.Shared.Dtos;

namespace StageConnect.Mobile.Views;

public partial class AllOffersPage : ContentPage
{
    private readonly ApiService _api;
    private List<OffreStageDto> _toutesLesOffres = [];

    public AllOffersPage()
    {
        InitializeComponent();
        _api = IPlatformApplication.Current?.Services.GetService<ApiService>() ?? new ApiService();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            _toutesLesOffres = await _api.GetOffresAsync();
            OffersCollectionView.ItemsSource = _toutesLesOffres;
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Erreur", $"Impossible de charger les offres : {ex.Message}", "OK");
        }
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        var query = e.NewTextValue?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(query))
        {
            OffersCollectionView.ItemsSource = _toutesLesOffres;
            return;
        }

        OffersCollectionView.ItemsSource = _toutesLesOffres
            .Where(o => o.Titre.Contains(query, StringComparison.OrdinalIgnoreCase)
                     || o.Entreprise.Contains(query, StringComparison.OrdinalIgnoreCase)
                     || o.Localisation.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();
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
}