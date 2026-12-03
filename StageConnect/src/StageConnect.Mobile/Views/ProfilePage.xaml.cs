using Microsoft.Extensions.DependencyInjection;
using StageConnect.Mobile.Services;
using StageConnect.Mobile.ViewModels;

namespace StageConnect.Mobile.Views;

public partial class ProfilePage : ContentPage
{
    private readonly ProfileViewModel _vm;
    private readonly ApiService _api;

    public ProfilePage() : this(
        IPlatformApplication.Current?.Services.GetService<ProfileViewModel>()
        ?? new ProfileViewModel(new ApiService()))
    {
    }

    public ProfilePage(ProfileViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
        _api = IPlatformApplication.Current?.Services.GetService<ApiService>() ?? new ApiService();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _vm.ChargerDepuisSession();
    }

    private async void OnImporterCvClicked(object sender, EventArgs e)
    {
        try
        {
            var pdfType = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                { DevicePlatform.Android, new[] { "application/pdf" } },
                { DevicePlatform.WinUI, new[] { ".pdf" } }
            });

            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Choisir votre CV (PDF)",
                FileTypes = pdfType
            });

            if (result == null) return;

            var user = ApiService.UtilisateurConnecte;
            if (user != null)
            {
                Preferences.Default.Set($"Cv_{user.EtudiantId}", result.FileName);
                await _api.MettreAJourCvAsync(user.EtudiantId, result.FileName);
            }

            _vm.CvPdfFileName = result.FileName;
            _vm.TauxCompletion = 100;

            await DisplayAlert(
                "CV importé",
                $"Le fichier « {result.FileName} » a bien été enregistré sur votre profil.",
                "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlert("Erreur d'import", ex.Message, "OK");
        }
    }

    private async void OnDeconnexionClicked(object sender, EventArgs e)
    {
        var confirmer = await DisplayAlert(
            "Déconnexion",
            "Voulez-vous vraiment vous déconnecter de votre compte ?",
            "Se déconnecter",
            "Annuler");

        if (!confirmer) return;

        ApiService.Deconnecter();

        var loginPage = IPlatformApplication.Current?.Services.GetService<LoginPage>()
                        ?? new LoginPage();

        if (Application.Current?.Windows.Count > 0)
        {
            Application.Current.Windows[0].Page = loginPage;
        }
        else if (Window != null)
        {
            Window.Page = loginPage;
        }
    }
}