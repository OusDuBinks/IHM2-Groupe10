using System.Collections.ObjectModel;
using System.Windows.Input;
using StageConnect.Mobile.Services;
using StageConnect.Shared.Dtos;

namespace StageConnect.Mobile.ViewModels;

public class FeedViewModel : BaseViewModel
{
    private readonly ApiService _api;
    private string _recherche = string.Empty;
    private int _dureeFiltre = 6;
    private bool _teletravailFiltre;

    public ObservableCollection<OffreStageDto> Offres { get; } = new();
    public ObservableCollection<AlumniPostDto> PostsAlumni { get; } = new();

    public string Recherche
    {
        get => _recherche;
        set { if (SetProperty(ref _recherche, value)) _ = ChargerFluxAsync(); }
    }

    public int DureeFiltre
    {
        get => _dureeFiltre;
        set { if (SetProperty(ref _dureeFiltre, value)) _ = ChargerFluxAsync(); }
    }

    public bool TeletravailFiltre
    {
        get => _teletravailFiltre;
        set { if (SetProperty(ref _teletravailFiltre, value)) _ = ChargerFluxAsync(); }
    }

    public ICommand ChargerFluxCommand { get; }
    public ICommand LikeAlumniCommand { get; }

    public FeedViewModel(ApiService api)
    {
        _api = api;
        ChargerFluxCommand = new Command(async () => await ChargerFluxAsync());

        LikeAlumniCommand = new Command<AlumniPostDto>(p =>
        {
            if (p == null) return;
            p.EstLike = !p.EstLike;
            p.Likes += p.EstLike ? 1 : -1;

            var idx = PostsAlumni.IndexOf(p);
            if (idx >= 0) PostsAlumni[idx] = p;
        });

        PostsAlumni.Add(new AlumniPostDto
        {
            Id = 1,
            AuteurNom = "Julien Moreau (Alumni UGA)",
            Titre = "Mon retour d'expérience après 6 mois de stage chez Sopra Steria.",
            Contenu = "Super accompagnement agile sur l'écosystème .NET et la BI.",
            Likes = 24
        });
    }

    public async Task ChargerFluxAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var list = await _api.GetOffresAsync(Recherche, DureeFiltre, TeletravailFiltre ? true : null);
            Offres.Clear();
            foreach (var item in list) Offres.Add(item);
        }
        finally
        {
            IsBusy = false;
        }
    }
}