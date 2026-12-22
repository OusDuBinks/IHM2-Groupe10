using System.Collections.ObjectModel;
using System.Windows.Input;
using StageConnect.Mobile.Services;
using StageConnect.Shared.Dtos;

namespace StageConnect.Mobile.ViewModels;

public class ProfileViewModel : BaseViewModel
{
    private readonly ApiService _api;
    private string _nomComplet = string.Empty;
    private string _emailUniversitaire = string.Empty;
    private string _diplome = string.Empty;
    private string _etablissement = string.Empty;
    private string _cvPdfFileName = "Aucun CV importé";
    private int _tauxCompletion = 70;
    private string _nouveauBadge = string.Empty;
    private string _messageSucces = string.Empty;

    public string NomComplet
    {
        get => _nomComplet;
        set
        {
            if (SetProperty(ref _nomComplet, value))
                OnPropertyChanged(nameof(Initiales));
        }
    }

    public string Initiales
    {
        get
        {
            if (string.IsNullOrWhiteSpace(NomComplet)) return "ET";
            var parts = NomComplet.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length >= 2
                ? $"{parts[0][0]}{parts[1][0]}".ToUpper()
                : parts[0][..Math.Min(2, parts[0].Length)].ToUpper();
        }
    }

    public string EmailUniversitaire
    {
        get => _emailUniversitaire;
        set => SetProperty(ref _emailUniversitaire, value);
    }

    public string Diplome
    {
        get => _diplome;
        set => SetProperty(ref _diplome, value);
    }

    public string Etablissement
    {
        get => _etablissement;
        set => SetProperty(ref _etablissement, value);
    }

    public string CvPdfFileName
    {
        get => _cvPdfFileName;
        set => SetProperty(ref _cvPdfFileName, value);
    }

    public int TauxCompletion
    {
        get => _tauxCompletion;
        set
        {
            if (SetProperty(ref _tauxCompletion, value))
                OnPropertyChanged(nameof(ProgressionRatio));
        }
    }

    public double ProgressionRatio => Math.Clamp(TauxCompletion / 100.0, 0.0, 1.0);

    public string NouveauBadge
    {
        get => _nouveauBadge;
        set => SetProperty(ref _nouveauBadge, value);
    }

    public string MessageSucces
    {
        get => _messageSucces;
        set => SetProperty(ref _messageSucces, value);
    }

    public ObservableCollection<string> Badges { get; } = new();

    public ICommand AjouterBadgeCommand { get; }
    public ICommand SupprimerBadgeCommand { get; }
    public ICommand EnregistrerProfilCommand { get; }
    public ICommand OuvrirCvCommand { get; }

    public ProfileViewModel() : this(new ApiService())
    {
    }

    public ProfileViewModel(ApiService api)
    {
        _api = api;
        AjouterBadgeCommand = new Command(AjouterBadge);
        SupprimerBadgeCommand = new Command<string>(SupprimerBadge);
        EnregistrerProfilCommand = new Command(async () => await EnregistrerProfilAsync());
        OuvrirCvCommand = new Command(async () => await OuvrirCvAsync());
        ChargerDepuisSession();
    }

    public void ChargerDepuisSession()
    {
        StatusMessage = string.Empty;
        MessageSucces = string.Empty;
        var user = ApiService.UtilisateurConnecte;
        if (user == null) return;

        NomComplet = user.NomComplet;
        EmailUniversitaire = user.Email;
        Diplome = user.Diplome;
        Etablissement = user.Etablissement;
        CvPdfFileName = string.IsNullOrWhiteSpace(user.CvPdfFileName)
            ? "Aucun CV importé"
            : user.CvPdfFileName;
        TauxCompletion = user.TauxCompletion;

        Badges.Clear();
        foreach (var b in user.BadgesTechniques)
            Badges.Add(b);
    }

    private void AjouterBadge()
    {
        var badge = NouveauBadge?.Trim();
        if (string.IsNullOrWhiteSpace(badge)) return;

        if (!Badges.Any(b => b.Equals(badge, StringComparison.OrdinalIgnoreCase)))
            Badges.Add(badge);

        NouveauBadge = string.Empty;
    }

    private void SupprimerBadge(string? badge)
    {
        if (string.IsNullOrWhiteSpace(badge)) return;
        Badges.Remove(badge);
    }

    public async Task EnregistrerProfilAsync()
    {
        var user = ApiService.UtilisateurConnecte;
        if (user == null) return;

        StatusMessage = string.Empty;
        MessageSucces = string.Empty;
        IsBusy = true;

        try
        {
            var maj = await _api.MettreAJourProfilAsync(user.EtudiantId, new UpdateProfileRequestDto
            {
                NomComplet = NomComplet,
                Email = EmailUniversitaire,
                Diplome = Diplome,
                Etablissement = Etablissement,
                BadgesTechniques = Badges.ToList()
            });

            if (maj != null)
            {
                NomComplet = maj.NomComplet;
                EmailUniversitaire = maj.Email;
                Diplome = maj.Diplome;
                Etablissement = maj.Etablissement;
                CvPdfFileName = string.IsNullOrWhiteSpace(maj.CvPdfFileName)
                    ? "Aucun CV importé"
                    : maj.CvPdfFileName;
                TauxCompletion = maj.TauxCompletion;
                MessageSucces = "✅ Profil enregistré avec succès !";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task OuvrirCvAsync()
    {
        var user = ApiService.UtilisateurConnecte;
        if (user == null) return;

        if (string.IsNullOrWhiteSpace(CvPdfFileName) || CvPdfFileName == "Aucun CV importé")
        {
            StatusMessage = "Aucun CV PDF n'est encore enregistré sur ce profil.";
            return;
        }

        StatusMessage = string.Empty;
        try
        {
            var localPath = await _api.TelechargerCvPdfAsync(user.EtudiantId, CvPdfFileName);
            await Launcher.Default.OpenAsync(new OpenFileRequest
            {
                Title = "Aperçu du CV",
                File = new ReadOnlyFile(localPath)
            });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Impossible d'ouvrir le CV : {ex.Message}";
        }
    }
}