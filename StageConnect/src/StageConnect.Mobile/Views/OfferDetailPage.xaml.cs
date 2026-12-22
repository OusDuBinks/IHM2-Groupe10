using Microsoft.Extensions.DependencyInjection;
using StageConnect.Mobile.Services;
using StageConnect.Shared.Dtos;

namespace StageConnect.Mobile.Views;

[QueryProperty(nameof(Offre), "Offre")]
public partial class OfferDetailPage : ContentPage
{
    private readonly ApiService _api;
    private OffreStageDto? _offre;

    public OffreStageDto? Offre
    {
        get => _offre;
        set
        {
            _offre = value;
            if (_offre != null)
            {
                EntrepriseLabel.Text = $"{_offre.Entreprise} • {_offre.TypeContrat}";
                TitreLabel.Text = _offre.Titre;
                MetaLabel.Text = $"📍 {_offre.Localisation}  •  ⏳ {_offre.DureeMois} mois  •  💶 {_offre.Gratification:F0} €/mois";
                DescriptionLabel.Text = _offre.Description;

                MessageEditor.Text = string.Empty;
                MessageEditor.IsEnabled = true;
                PostulerButton.IsEnabled = true;
                PostulerButton.Text = "⚡ Envoyer ma candidature 1-Clic";
                StatusLabel.Text = string.Empty;
                StatusLabel.IsVisible = false;
            }
        }
    }

    public OfferDetailPage() : this(
        IPlatformApplication.Current?.Services.GetService<ApiService>()
        ?? new ApiService())
    {
    }

    public OfferDetailPage(ApiService api)
    {
        InitializeComponent();
        _api = api;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await VerifierSiDejaPostuleAsync();
    }

    private async Task VerifierSiDejaPostuleAsync()
    {
        var user = ApiService.UtilisateurConnecte;
        if (_offre == null || user == null || user.EtudiantId <= 0) return;

        try
        {
            var existante = await _api.GetCandidatureExistanteAsync(user.EtudiantId, _offre.Id);
            if (existante != null)
            {
                MessageEditor.IsEnabled = false;
                PostulerButton.IsEnabled = false;
                PostulerButton.Text = "✓ Déjà postulé";
                StatusLabel.TextColor = Color.FromArgb("#059669");
                StatusLabel.Text = $"✓ Candidature déjà envoyée (statut : {existante.StatutKanban}).";
                StatusLabel.IsVisible = true;
            }
        }
        catch
        {
            // En cas de coupure réseau temporaire, la vérification 409 serveur protège quand même
        }
    }

    private async void OnPostulerClicked(object sender, EventArgs e)
    {
        if (_offre == null) return;

        var user = ApiService.UtilisateurConnecte;
        if (user == null || user.EtudiantId <= 0)
        {
            StatusLabel.TextColor = Color.FromArgb("#DC2626");
            StatusLabel.Text = "Session expirée. Veuillez vous reconnecter pour postuler.";
            StatusLabel.IsVisible = true;
            return;
        }

        PostulerButton.IsEnabled = false;
        var verrouillerBouton = false;

        try
        {
            var cvName = string.IsNullOrWhiteSpace(user.CvPdfFileName) || user.CvPdfFileName == "Aucun CV importé"
                ? Preferences.Default.Get($"Cv_{user.EtudiantId}", "Aucun CV importé")
                : user.CvPdfFileName;

            await _api.PostulerUnClicAsync(new CandidatureDto
            {
                OffreStageId = _offre.Id,
                OffreTitre = _offre.Titre,
                CandidatId = user.EtudiantId,
                CandidatNom = user.NomComplet,
                CandidatCvFileName = cvName,
                CandidatBadges = user.BadgesTechniques ?? new List<string>(),
                MessageAccompagnement = MessageEditor.Text?.Trim() ?? string.Empty,
                StatutKanban = "Nouvelles",
                DateEnvoi = DateTime.UtcNow
            });

            verrouillerBouton = true;
            MessageEditor.IsEnabled = false;
            PostulerButton.Text = "✓ Candidature envoyée";
            StatusLabel.TextColor = Color.FromArgb("#059669");
            StatusLabel.Text = "✅ Candidature envoyée avec succès ! Le recruteur a été notifié.";
            StatusLabel.IsVisible = true;
        }
        catch (Exception ex)
        {
            StatusLabel.TextColor = Color.FromArgb("#DC2626");
            StatusLabel.Text = ex.Message;
            StatusLabel.IsVisible = true;

            if (ex.Message.Contains("déjà postulé", StringComparison.OrdinalIgnoreCase))
            {
                verrouillerBouton = true;
                MessageEditor.IsEnabled = false;
                PostulerButton.Text = "✓ Déjà postulé";
            }
        }
        finally
        {
            PostulerButton.IsEnabled = !verrouillerBouton;
        }
    }
}