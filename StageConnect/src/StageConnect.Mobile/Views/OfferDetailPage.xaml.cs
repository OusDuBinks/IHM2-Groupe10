using StageConnect.Mobile.Services;
using StageConnect.Shared.Dtos;
namespace StageConnect.Mobile.Views;
public partial class OfferDetailPage : ContentPage
{
    private readonly OffreStageDto _offre;
    private readonly ApiService _api = new();
    public OfferDetailPage(OffreStageDto offre)
    {
        InitializeComponent(); _offre = offre;
        TitreLabel.Text = offre.Titre; EntrepriseLabel.Text = $"{offre.Entreprise} â€¢ {offre.Localisation}"; DescriptionLabel.Text = offre.Description;
    }
    private void OnOpenBottomSheetClicked(object sender, EventArgs e) => BottomSheetFrame.IsVisible = true;
    private async void OnConfirmApplicationClicked(object sender, EventArgs e)
    {
        await _api.PostulerUnClicAsync(new CandidatureDto { OffreStageId = _offre.Id, OffreTitre = _offre.Titre, Entreprise = _offre.Entreprise, CandidatId = 1, CandidatNom = "Thomas Dubois", CandidatCvFileName = "thomas_dubois_cv.pdf", MessageAccompagnement = MessageOptionnelEntry.Text ?? "" });
        BottomSheetFrame.IsVisible = false; StickyPostulerBtn.IsEnabled = false;
        FeedbackBanner.Text = $"âœ… Candidature envoyÃ©e avec succÃ¨s Ã  {_offre.Entreprise} !"; FeedbackBanner.IsVisible = true;
    }
}
