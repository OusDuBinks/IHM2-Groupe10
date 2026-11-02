using System.Collections.ObjectModel;
using System.Windows.Input;
namespace StageConnect.Mobile.ViewModels;

public class ProfileViewModel : BaseViewModel
{
    private string _nomComplet = "Thomas Dubois";
    private string _diplome = "Master 1 Informatique â€” UGA";
    private string _cvFileName = "Aucun CV importÃ©";
    private double _jaugeCompletion = 0.10;
    private string _nouveauBadge = string.Empty;
    private bool _cvImporte;

    public string NomComplet { get => _nomComplet; set => SetProperty(ref _nomComplet, value); }
    public string Diplome { get => _diplome; set => SetProperty(ref _diplome, value); }
    public string CvFileName { get => _cvFileName; set => SetProperty(ref _cvFileName, value); }
    public double JaugeCompletion { get => _jaugeCompletion; set => SetProperty(ref _jaugeCompletion, value); }
    public string NouveauBadge { get => _nouveauBadge; set => SetProperty(ref _nouveauBadge, value); }
    public bool CvImporte { get => _cvImporte; set => SetProperty(ref _cvImporte, value); }
    public ObservableCollection<string> Badges { get; } = new();

    public ICommand ImporterCvCommand { get; }
    public ICommand AjouterBadgeCommand { get; }
    public ICommand EnregistrerProfilCommand { get; }

    public ProfileViewModel()
    {
        ImporterCvCommand = new Command(async () =>
        {
            IsBusy = true; StatusMessage = "Analyse de votre CV en cours...";
            await Task.Delay(500);
            CvFileName = "thomas_dubois_cv.pdf"; CvImporte = true;
            Badges.Clear();
            foreach (var b in new[] { "C#", "SQL", "Anglais", "Figma", ".NET MAUI" }) Badges.Add(b);
            JaugeCompletion = 0.85; IsBusy = false;
            StatusMessage = "CompÃ©tences C#, SQL, Anglais, Figma et .NET MAUI extraites.";
        });
        AjouterBadgeCommand = new Command(() =>
        {
            if (string.IsNullOrWhiteSpace(NouveauBadge)) return;
            Badges.Add(NouveauBadge.Trim()); NouveauBadge = string.Empty;
            JaugeCompletion = Math.Min(1.0, JaugeCompletion + 0.15);
        });
        EnregistrerProfilCommand = new Command(() =>
        {
            JaugeCompletion = 1.0;
            StatusMessage = "âœ… Profil complÃ©tÃ© Ã  100% ! Vous Ãªtes prÃªt Ã  postuler.";
        });
    }
}
