using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.AspNetCore.SignalR.Client;
using StageConnect.Mobile.Services;
using StageConnect.Shared.Dtos;

namespace StageConnect.Mobile.ViewModels;

public class ChatViewModel : BaseViewModel
{
    private readonly ApiService _api;
    private HubConnection? _hubConnection;
    private string _nouveauMessage = string.Empty;
    private string _recruteurSelectionne = "Valérie Perrin (RH - Sopra Steria)";
    private List<MessageDto> _tousLesMessages = new();
    private readonly HashSet<int> _entretiensEnCours = new();

    private string NomEtudiant =>
        ApiService.UtilisateurConnecte?.NomComplet ?? "Étudiant";

    public ObservableCollection<string> Recruteurs { get; } = new()
    {
        "Valérie Perrin (RH - Sopra Steria)",
        "Marc Lefèvre (Tech Lead - Capgemini)",
        "Claire Moreau (Talent - STMicroelectronics)"
    };

    public string RecruteurSelectionne
    {
        get => _recruteurSelectionne;
        set
        {
            if (SetProperty(ref _recruteurSelectionne, value))
                FiltrerConversation();
        }
    }

    public ObservableCollection<MessageDto> Messages { get; } = new();

    public string NouveauMessage
    {
        get => _nouveauMessage;
        set => SetProperty(ref _nouveauMessage, value);
    }

    public ICommand EnvoyerMessageCommand { get; }
    public ICommand ChargerMessagesCommand { get; }
    public ICommand AccepterEntretienCommand { get; }
    public ICommand RefuserEntretienCommand { get; }

    public ChatViewModel(ApiService api)
    {
        _api = api;
        EnvoyerMessageCommand = new Command(async () => await EnvoyerMessageAsync());
        ChargerMessagesCommand = new Command(async () => await ChargerMessagesAsync());
        AccepterEntretienCommand = new Command<MessageDto>(async m => await RepondreEntretienAsync(m, true));
        RefuserEntretienCommand = new Command<MessageDto>(async m => await RepondreEntretienAsync(m, false));
    }

    public Task InitialiserAsync() => InitialiserChatAsync();

    public async Task InitialiserChatAsync()
    {
        await ChargerMessagesAsync();

        if (_hubConnection != null && _hubConnection.State == HubConnectionState.Connected)
            return;

        try
        {
            _hubConnection = new HubConnectionBuilder()
                .WithUrl($"{ApiService.ActiveBaseUrl}/chathub")
                .WithAutomaticReconnect()
                .Build();

            _hubConnection.On<MessageDto>("RecevoirMessage", msg =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (!AppartientALUtilisateurConnecte(msg))
                        return;

                    NormaliserStatutEntretien(msg);
                    _tousLesMessages.Add(msg);
                    AjouterRecruteurSiInconnu(msg);

                    if (EstDansConversationActive(msg))
                        Messages.Add(msg);
                });
            });

            _hubConnection.On<int, string>("MiseAJourEntretien", (id, statut) =>
            {
                MainThread.BeginInvokeOnMainThread(() => AppliquerStatutEntretien(id, statut));
            });

            await _hubConnection.StartAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Chat temps réel hors ligne : {ex.Message}";
        }
    }

    private async Task ChargerMessagesAsync()
    {
        try
        {
            IsBusy = true;
            StatusMessage = string.Empty;

            var bruts = await _api.GetMessagesAsync(NomEtudiant);
            _tousLesMessages = bruts.Where(AppartientALUtilisateurConnecte).ToList();

            foreach (var msg in _tousLesMessages)
            {
                NormaliserStatutEntretien(msg);
                AjouterRecruteurSiInconnu(msg);
            }

            FiltrerConversation();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Erreur de chargement des messages : {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool AppartientALUtilisateurConnecte(MessageDto msg)
    {
        return msg.Expediteur.Equals(NomEtudiant, StringComparison.OrdinalIgnoreCase)
            || msg.Destinataire.Equals(NomEtudiant, StringComparison.OrdinalIgnoreCase);
    }

    private static void NormaliserStatutEntretien(MessageDto msg)
    {
        if (msg.EstInvitationEntretien && string.IsNullOrWhiteSpace(msg.StatutEntretien))
            msg.StatutEntretien = "En attente";
    }

    private static bool EstDejaTraite(MessageDto msg)
    {
        return !string.IsNullOrWhiteSpace(msg.StatutEntretien)
            && !msg.StatutEntretien.Equals("En attente", StringComparison.OrdinalIgnoreCase);
    }

    private void AjouterRecruteurSiInconnu(MessageDto msg)
    {
        if (!AppartientALUtilisateurConnecte(msg))
            return;

        var recruteur = msg.Expediteur.Equals(NomEtudiant, StringComparison.OrdinalIgnoreCase)
            ? msg.Destinataire
            : msg.Expediteur;

        if (!string.IsNullOrWhiteSpace(recruteur)
            && !recruteur.Equals(NomEtudiant, StringComparison.OrdinalIgnoreCase)
            && !Recruteurs.Contains(recruteur))
        {
            Recruteurs.Add(recruteur);
        }
    }

    private bool EstDansConversationActive(MessageDto msg)
    {
        if (!AppartientALUtilisateurConnecte(msg) || string.IsNullOrWhiteSpace(RecruteurSelectionne))
            return false;

        return msg.Expediteur.Equals(RecruteurSelectionne, StringComparison.OrdinalIgnoreCase)
            || msg.Destinataire.Equals(RecruteurSelectionne, StringComparison.OrdinalIgnoreCase);
    }

    private void FiltrerConversation()
    {
        Messages.Clear();
        foreach (var m in _tousLesMessages.Where(EstDansConversationActive))
            Messages.Add(m);
    }

    private void AppliquerStatutEntretien(int messageId, string statut)
    {
        var global = _tousLesMessages.FirstOrDefault(m => m.Id == messageId);
        var existant = Messages.FirstOrDefault(m => m.Id == messageId);
        var source = existant ?? global;
        if (source == null) return;

        var copieMiseAJour = new MessageDto
        {
            Id = source.Id,
            Expediteur = source.Expediteur,
            Destinataire = source.Destinataire,
            Contenu = source.Contenu,
            Horodatage = source.Horodatage,
            EstInvitationEntretien = source.EstInvitationEntretien,
            DateEntretienProposee = source.DateEntretienProposee,
            StatutEntretien = statut
        };

        if (global != null)
        {
            var gIdx = _tousLesMessages.IndexOf(global);
            if (gIdx >= 0) _tousLesMessages[gIdx] = copieMiseAJour;
        }

        if (existant != null)
        {
            var idx = Messages.IndexOf(existant);
            if (idx >= 0) Messages[idx] = copieMiseAJour;
        }
    }

    private async Task EnvoyerMessageAsync()
    {
        if (string.IsNullOrWhiteSpace(NouveauMessage) || string.IsNullOrWhiteSpace(RecruteurSelectionne))
            return;

        var texte = NouveauMessage.Trim();
        NouveauMessage = string.Empty;

        try
        {
            await _api.EnvoyerMessageAsync(new MessageDto
            {
                Expediteur = NomEtudiant,
                Destinataire = RecruteurSelectionne,
                Contenu = texte,
                Horodatage = DateTime.Now,
                EstInvitationEntretien = false
            });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Échec de l'envoi : {ex.Message}";
        }
    }

    private async Task RepondreEntretienAsync(MessageDto? msg, bool accepte)
    {
        if (msg == null || EstDejaTraite(msg) || !_entretiensEnCours.Add(msg.Id))
            return;

        try
        {
            var statutApi = await _api.RepondreEntretienAsync(msg.Id, accepte);
            var statutFinal = accepte
                ? (string.IsNullOrWhiteSpace(statutApi) || statutApi.StartsWith("Erreur") ? "Accepté" : statutApi)
                : "Refusé";

            AppliquerStatutEntretien(msg.Id, statutFinal);

            await _api.EnvoyerMessageAsync(new MessageDto
            {
                Expediteur = NomEtudiant,
                Destinataire = RecruteurSelectionne,
                Contenu = accepte
                    ? $"✅ J'accepte la proposition d'entretien visio ({msg.DateEntretienProposee:dd/MM à HH:mm})."
                    : $"❌ Je ne suis malheureusement pas disponible sur ce créneau ({msg.DateEntretienProposee:dd/MM à HH:mm}).",
                Horodatage = DateTime.Now,
                EstInvitationEntretien = false
            });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Erreur lors de la réponse visio : {ex.Message}";
        }
        finally
        {
            _entretiensEnCours.Remove(msg.Id);
        }
    }
}