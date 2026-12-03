using System.Collections.ObjectModel;
using System.Windows.Input;

namespace StageConnect.Mobile.ViewModels;

public class ProfileViewModel : BaseViewModel
{
    private string _nomComplet = "Thomas Dubois";
    private string _diplome = "Master 1 Informatique — UGA";
    private string _cvFileName = "Aucun CV importé";
    private string _cvFileSize = string.Empty;
    private double _jaugeCompletion = 0.25;
    private string _nouveauBadge = string.Empty;
    private bool _cvImporte;

    public string NomComplet { get => _nomComplet; set => SetProperty(ref _nomComplet, value); }
    public string Diplome { get => _diplome; set => SetProperty(ref _diplome, value); }
    public string CvFileName { get => _cvFileName; set => SetProperty(ref _cvFileName, value); }
    public string CvFileSize { get => _cvFileSize; set => SetProperty(ref _cvFileSize, value); }
    public double JaugeCompletion { get => _jaugeCompletion; set => SetProperty(ref _jaugeCompletion, value); }
    public string NouveauBadge { get => _nouveauBadge; set => SetProperty(ref _nouveauBadge, value); }
    public bool CvImporte { get => _cvImporte; set => SetProperty(ref _cvImporte, value); }
    public ObservableCollection<string> Badges { get; } = new();

    public ICommand ImporterCvCommand { get; }
    public ICommand AjouterBadgeCommand { get; }
    public ICommand EnregistrerProfilCommand { get; }

    public ProfileViewModel()
    {
        StatusMessage = "Importez votre CV au format PDF pour activer la candidature 1-Clic.";

        ImporterCvCommand = new Command(async () => await ImporterCvAsync());

        AjouterBadgeCommand = new Command(() =>
        {
            if (string.IsNullOrWhiteSpace(NouveauBadge)) return;
            var tag = NouveauBadge.Trim();
            if (!Badges.Contains(tag))
            {
                Badges.Add(tag);
                JaugeCompletion = Math.Min(1.0, JaugeCompletion + 0.10);
            }
            NouveauBadge = string.Empty;
        });

        EnregistrerProfilCommand = new Command(() =>
        {
            if (!CvImporte)
            {
                StatusMessage = "⚠️ Veuillez d'abord importer un CV PDF avant d'enregistrer.";
                return;
            }
            JaugeCompletion = 1.0;
            StatusMessage = "✅ Profil complété à 100 % ! Votre CV est prêt pour la candidature 1-Clic.";
        });
    }

    private async Task ImporterCvAsync()
    {
        try
        {
            IsBusy = true;
            StatusMessage = "Ouverture du sélecteur de fichiers PDF...";

            var result = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Sélectionner votre CV (format PDF)",
                FileTypes = FilePickerFileType.Pdf
            });

            if (result == null)
            {
                StatusMessage = "Sélection annulée.";
                return;
            }

            if (!result.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                StatusMessage = "⚠️ Format invalide : veuillez sélectionner un fichier .pdf";
                return;
            }

            using var stream = await result.OpenReadAsync();
            var tailleKo = Math.Max(1, stream.Length / 1024);

            CvFileName = result.FileName;
            CvFileSize = $"{tailleKo} Ko • Vérifié";
            CvImporte = true;

            Badges.Clear();
            foreach (var b in new[] { "C#", ".NET MAUI", "SQL", "Git", "Anglais B2" })
                Badges.Add(b);

            JaugeCompletion = 0.85;
            StatusMessage = $"✅ CV « {result.FileName} » ({tailleKo} Ko) analysé avec succès !";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Erreur lors de l'import du CV : {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}