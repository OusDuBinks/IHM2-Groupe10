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

    private async void OnPostulerClicked(object sender, EventArgs e)
    {
        if (_offre == null) return;

        try
        {
            var user = ApiService.UtilisateurConnecte;
            await _api.PostulerUnClicAsync(new CandidatureDto
            {
                OffreStageId = _offre.Id,
                OffreTitre = _offre.Titre,
                CandidatId = user?.EtudiantId ?? 1,
                CandidatNom = user?.NomComplet ?? "Étudiant",
                CandidatCvFileName = user != null
                    ? Preferences.Default.Get($"Cv_{user.EtudiantId}", user.CvPdfFileName)
                    : "cv_etudiant.pdf",
                CandidatBadges = user?.BadgesTechniques ?? ["C#", ".NET MAUI", "SQL"],
                MessageAccompagnement = MessageEditor.Text ?? string.Empty,
                StatutKanban = "Nouvelles",
                DateEnvoi = DateTime.Now
            });
        }
        catch (Exception ex)
        {
            StatusLabel.TextColor = Color.FromArgb("#EF4444");
            StatusLabel.Text = $"Erreur lors de l'envoi : {ex.Message}";
        }
    }
}