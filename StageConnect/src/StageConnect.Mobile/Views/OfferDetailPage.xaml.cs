using StageConnect.Mobile.Services;
using StageConnect.Shared.Dtos;

namespace StageConnect.Mobile.Views;

public partial class OfferDetailPage : ContentPage
{
    private readonly OffreStageDto _offre;
    private readonly ApiService _api = new();

    public OfferDetailPage(OffreStageDto offre)
    {
        InitializeComponent();
        _offre = offre;

        EntrepriseLabel.Text = offre.Entreprise.ToUpperInvariant();
        TitreLabel.Text = offre.Titre;
        ContratLieuLabel.Text = $"{offre.TypeContrat} • {offre.Localisation}";
        DureeLabel.Text = $"{offre.DureeMois} mois";
        GratificationLabel.Text = $"{offre.Gratification:F0} €/m";
        TeletravailLabel.Text = offre.TeletravailAutorise ? "Hybride" : "Présentiel";
        DescriptionLabel.Text = offre.Description;

        foreach (var badge in offre.BadgesCompetences)
        {
            BadgesFlex.Children.Add(new Border
            {
                Margin = new Thickness(0, 0, 8, 8),
                Padding = new Thickness(12, 6),
                BackgroundColor = Color.FromArgb("#E0F2FE"),
                StrokeThickness = 0,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 },
                Content = new Label
                {
                    Text = badge,
                    TextColor = Color.FromArgb("#0369A1"),
                    FontSize = 13,
                    FontAttributes = FontAttributes.Bold
                }
            });
        }
    }

    private void OnOpenBottomSheetClicked(object sender, EventArgs e) => BottomSheetFrame.IsVisible = true;
    private void OnCloseBottomSheetClicked(object sender, EventArgs e) => BottomSheetFrame.IsVisible = false;

    private async void OnConfirmApplicationClicked(object sender, EventArgs e)
    {
        await _api.PostulerUnClicAsync(new CandidatureDto
        {
            OffreStageId = _offre.Id,
            OffreTitre = _offre.Titre,
            Entreprise = _offre.Entreprise,
            CandidatId = 1,
            CandidatNom = "Thomas Dubois",
            CandidatCvFileName = "thomas_dubois_cv.pdf",
            MessageAccompagnement = MessageOptionnelEntry.Text ?? ""
        });

        BottomSheetFrame.IsVisible = false;
        StickyPostulerBtn.IsEnabled = false;
        StickyPostulerBtn.Text = "✓ Candidature envoyée";
        StickyPostulerBtn.BackgroundColor = Color.FromArgb("#94A3B8");
        FeedbackLabel.Text = $"✅ Candidature transmise à {_offre.Entreprise} ! Vous pouvez suivre son avancement.";
        FeedbackBanner.IsVisible = true;
    }
}