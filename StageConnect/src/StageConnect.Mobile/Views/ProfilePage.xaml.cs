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
            var user = ApiService.UtilisateurConnecte;
            if (user == null || user.EtudiantId <= 0)
            {
                await DisplayAlertAsync("Session expirée", "Veuillez vous reconnecter avant d'importer votre CV.", "OK");
                return;
            }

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

            var remplacer = await DisplayAlertAsync(
                "Compétences du CV",
                "Souhaitez-vous remplacer vos badges actuels par ceux détectés dans ce PDF ou les fusionner ?",
                "Remplacer",
                "Fusionner");

            var (maj, nbDetectees) = await _api.UploadCvAsync(user.EtudiantId, result, remplacer);
            if (maj == null) return;

            Preferences.Default.Set($"Cv_{user.EtudiantId}", maj.CvPdfFileName);

            _vm.ChargerDepuisSession();
            _vm.CvPdfFileName = maj.CvPdfFileName;
            _vm.TauxCompletion = maj.TauxCompletion;
            _vm.Badges.Clear();
            foreach (var badge in maj.BadgesTechniques)
                _vm.Badges.Add(badge);

            var msg = nbDetectees > 0
                ? $"« {maj.CvPdfFileName} » enregistré.\n{nbDetectees} compétence(s) détectée(s) automatiquement dans votre CV."
                : $"« {maj.CvPdfFileName} » enregistré.\nAucun mot-clé texte détecté (PDF scanné ou image ?) : vous pouvez ajouter vos badges manuellement.";

            await DisplayAlertAsync("CV importé", msg, "OK");
        }
        catch (Exception ex)
        {
            await DisplayAlertAsync("Erreur d'import", ex.Message, "OK");
        }
    }

    private async void OnDeconnexionClicked(object sender, EventArgs e)
    {
        var confirmer = await DisplayAlertAsync(
            "Déconnexion",
            "Voulez-vous vraiment vous déconnecter de votre compte ?",
            "Se déconnecter",
            "Annuler");

        if (!confirmer) return;

        var chatVm = IPlatformApplication.Current?.Services.GetService<ChatViewModel>();
        if (chatVm != null)
            await chatVm.ArreterSignalRAsync();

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