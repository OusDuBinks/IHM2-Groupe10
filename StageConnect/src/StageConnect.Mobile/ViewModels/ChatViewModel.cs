using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.AspNetCore.SignalR.Client;
using StageConnect.Mobile.Services;
using StageConnect.Shared.Dtos;

namespace StageConnect.Mobile.ViewModels;

public class ChatViewModel : BaseViewModel
{
    private readonly ApiService _api;
    private readonly SemaphoreSlim _signalRLock = new(1, 1);
    private readonly HashSet<int> _entretiensEnCours = new();

    private HubConnection? _hubConnection;
    private int? _connectedUserId;
    private ConversationDto? _conversationActive;
    private string _nouveauMessage = string.Empty;

    private string NomEtudiant =>
        ApiService.UtilisateurConnecte?.NomComplet ?? string.Empty;

    public ObservableCollection<ConversationDto> Conversations { get; } = new();
    public ObservableCollection<MessageDto> Messages { get; } = new();

    public ConversationDto? ConversationActive
    {
        get => _conversationActive;
        set
        {
            if (SetProperty(ref _conversationActive, value))
                _ = ChargerMessagesAsync();
        }
    }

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
        ChargerMessagesCommand = new Command(async () => await InitialiserChatAsync());
        AccepterEntretienCommand = new Command<MessageDto>(async m => await RepondreEntretienAsync(m, true));
        RefuserEntretienCommand = new Command<MessageDto>(async m => await RepondreEntretienAsync(m, false));
        ApiService.SessionDeconnectee += OnSessionDeconnectee;
    }

    public Task InitialiserAsync() => InitialiserChatAsync();

    public async Task InitialiserChatAsync()
    {
        var user = ApiService.UtilisateurConnecte;
        if (user == null)
        {
            ReinitialiserEtat();
            return;
        }

        try
        {
            IsBusy = true;
            StatusMessage = string.Empty;

            var offrePrecedenteId = _conversationActive?.OffreStageId;
            var convs = await _api.GetConversationsAsync(user.EtudiantId);

            MainThread.BeginInvokeOnMainThread(() =>
            {
                Conversations.Clear();
                foreach (var c in convs)
                    Conversations.Add(c);

                _conversationActive = convs.FirstOrDefault(c => c.OffreStageId == offrePrecedenteId)
                                      ?? convs.FirstOrDefault();
                OnPropertyChanged(nameof(ConversationActive));
            });

            await ChargerMessagesAsync();
            await InitialiserSignalRAsync(user);
        }
        catch (Exception ex)
        {
            StatusMessage = $"Erreur de chargement des conversations : {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task ChargerConversationsSeulementAsync()
    {
        var user = ApiService.UtilisateurConnecte;
        if (user == null) return;

        try
        {
            var convs = await _api.GetConversationsAsync(user.EtudiantId);
            MainThread.BeginInvokeOnMainThread(() =>
            {
                var offreActiveId = _conversationActive?.OffreStageId;
                Conversations.Clear();
                foreach (var c in convs)
                    Conversations.Add(c);

                var nouvelleSelection = convs.FirstOrDefault(c => c.OffreStageId == offreActiveId)
                                        ?? convs.FirstOrDefault();

                if (nouvelleSelection?.OffreStageId != offreActiveId)
                    ConversationActive = nouvelleSelection;
                else
                {
                    _conversationActive = nouvelleSelection;
                    OnPropertyChanged(nameof(ConversationActive));
                }
            });
        }
        catch
        {
            // Ignore les erreurs silencieuses de rafraîchissement
        }
    }

    private async Task ChargerMessagesAsync()
    {
        var user = ApiService.UtilisateurConnecte;
        var conv = _conversationActive;

        if (user == null || conv == null)
        {
            MainThread.BeginInvokeOnMainThread(() => Messages.Clear());
            return;
        }

        try
        {
            var offreAttendueId = conv.OffreStageId;
            var bruts = await _api.GetMessagesConversationAsync(offreAttendueId, user.NomComplet);

            MainThread.BeginInvokeOnMainThread(() =>
            {
                if (_conversationActive?.OffreStageId != offreAttendueId)
                    return;

                Messages.Clear();
                foreach (var msg in bruts)
                {
                    NormaliserStatutEntretien(msg);
                    Messages.Add(msg);
                }
            });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Erreur de chargement des messages : {ex.Message}";
        }
    }

    private async Task InitialiserSignalRAsync(LoginResponseDto user)
    {
        await _signalRLock.WaitAsync();
        try
        {
            if (_hubConnection != null &&
                _connectedUserId == user.EtudiantId &&
                _hubConnection.State is HubConnectionState.Connected or HubConnectionState.Connecting or HubConnectionState.Reconnecting)
            {
                return;
            }

            await ArreterSignalRSansVerrouAsync();

            var baseUrl = await _api.GetBaseUrlAsync();
            var conn = new HubConnectionBuilder()
                .WithUrl($"{baseUrl}/chathub")
                .WithAutomaticReconnect()
                .Build();

            conn.On<MessageDto>("RecevoirMessage", msg =>
            {
                var actif = ApiService.UtilisateurConnecte;
                if (actif == null || !AppartientALUtilisateur(msg, actif.NomComplet))
                    return;

                MainThread.BeginInvokeOnMainThread(() =>
                {
                    NormaliserStatutEntretien(msg);

                    if (msg.OffreStageId.HasValue && !Conversations.Any(c => c.OffreStageId == msg.OffreStageId.Value))
                        _ = ChargerConversationsSeulementAsync();

                    var conv = _conversationActive;
                    if (conv == null || msg.OffreStageId != conv.OffreStageId)
                        return;

                    if (!Messages.Any(m => m.Id > 0 && m.Id == msg.Id))
                        Messages.Add(msg);
                });
            });

            conn.On<int, string>("MiseAJourEntretien", (id, statut) =>
            {
                MainThread.BeginInvokeOnMainThread(() => AppliquerStatutEntretien(id, statut));
            });

            _hubConnection = conn;
            _connectedUserId = user.EtudiantId;

            await conn.StartAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Chat temps réel hors ligne : {ex.Message}";
        }
        finally
        {
            _signalRLock.Release();
        }
    }

    public async Task ArreterSignalRAsync()
    {
        await _signalRLock.WaitAsync();
        try
        {
            await ArreterSignalRSansVerrouAsync();
        }
        finally
        {
            _signalRLock.Release();
        }
    }

    private async Task ArreterSignalRSansVerrouAsync()
    {
        var conn = _hubConnection;
        _hubConnection = null;
        _connectedUserId = null;

        if (conn == null) return;

        conn.Remove("RecevoirMessage");
        conn.Remove("MiseAJourEntretien");

        try
        {
            await conn.StopAsync();
        }
        catch { }
        finally
        {
            await conn.DisposeAsync();
        }
    }

    private void OnSessionDeconnectee()
    {
        ReinitialiserEtat();
        _ = ArreterSignalRAsync();
    }

    private void ReinitialiserEtat()
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            Conversations.Clear();
            Messages.Clear();
            _conversationActive = null;
            OnPropertyChanged(nameof(ConversationActive));
            NouveauMessage = string.Empty;
            StatusMessage = string.Empty;
        });
    }

    private static bool AppartientALUtilisateur(MessageDto msg, string nomEtudiant)
    {
        return msg.Expediteur.Equals(nomEtudiant, StringComparison.OrdinalIgnoreCase)
            || msg.Destinataire.Equals(nomEtudiant, StringComparison.OrdinalIgnoreCase);
    }

    private static void NormaliserStatutEntretien(MessageDto msg)
    {
        if (msg.EstInvitationEntretien &&
            (string.IsNullOrWhiteSpace(msg.StatutEntretien)
             || msg.StatutEntretien.StartsWith("En attente", StringComparison.OrdinalIgnoreCase)))
        {
            msg.StatutEntretien = "En attente";
        }
    }

    private static bool EstDejaTraite(MessageDto msg)
    {
        return !string.IsNullOrWhiteSpace(msg.StatutEntretien)
            && !msg.StatutEntretien.StartsWith("En attente", StringComparison.OrdinalIgnoreCase);
    }

    private void AppliquerStatutEntretien(int messageId, string statut)
    {
        var existant = Messages.FirstOrDefault(m => m.Id == messageId);
        if (existant == null) return;

        var copieMiseAJour = new MessageDto
        {
            Id = existant.Id,
            OffreStageId = existant.OffreStageId,
            Expediteur = existant.Expediteur,
            Destinataire = existant.Destinataire,
            Contenu = existant.Contenu,
            Horodatage = existant.Horodatage,
            EstInvitationEntretien = existant.EstInvitationEntretien,
            DateEntretienProposee = existant.DateEntretienProposee,
            LienVisio = existant.LienVisio,
            StatutEntretien = statut
        };

        var idx = Messages.IndexOf(existant);
        if (idx >= 0) Messages[idx] = copieMiseAJour;
    }

    private async Task EnvoyerMessageAsync()
    {
        var conv = _conversationActive;
        if (string.IsNullOrWhiteSpace(NomEtudiant) || conv == null || string.IsNullOrWhiteSpace(NouveauMessage))
            return;

        var texte = NouveauMessage.Trim();
        NouveauMessage = string.Empty;
        StatusMessage = string.Empty;

        try
        {
            var envoye = await _api.EnvoyerMessageAsync(new MessageDto
            {
                OffreStageId = conv.OffreStageId,
                Expediteur = NomEtudiant,
                Destinataire = conv.RecruteurNom,
                Contenu = texte,
                Horodatage = DateTime.UtcNow,
                EstInvitationEntretien = false
            });

            if (envoye != null)
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (_conversationActive?.OffreStageId == conv.OffreStageId &&
                        !Messages.Any(m => m.Id > 0 && m.Id == envoye.Id))
                    {
                        Messages.Add(envoye);
                    }
                });
            }
        }
        catch (Exception ex)
        {
            NouveauMessage = texte;
            StatusMessage = $"Échec de l'envoi : {ex.Message}";
        }
    }

    private async Task RepondreEntretienAsync(MessageDto? msg, bool accepte)
    {
        var conv = _conversationActive;
        if (msg == null || EstDejaTraite(msg) || !_entretiensEnCours.Add(msg.Id))
            return;

        var offreId = msg.OffreStageId ?? conv?.OffreStageId;
        var destinataire = conv?.RecruteurNom ?? msg.Expediteur;
        if (!offreId.HasValue || offreId.Value <= 0)
            return;

        try
        {
            var statutApi = await _api.RepondreEntretienAsync(msg.Id, accepte);
            if (statutApi.StartsWith("Erreur", StringComparison.OrdinalIgnoreCase))
            {
                StatusMessage = statutApi;
                return;
            }

            AppliquerStatutEntretien(msg.Id, statutApi);

            var confirmation = await _api.EnvoyerMessageAsync(new MessageDto
            {
                OffreStageId = offreId.Value,
                Expediteur = NomEtudiant,
                Destinataire = destinataire,
                Contenu = accepte
                    ? $"✅ J'accepte la proposition d'entretien visio ({msg.DateEntretienProposee:dd/MM à HH:mm})."
                    : $"❌ Je ne suis malheureusement pas disponible sur ce créneau ({msg.DateEntretienProposee:dd/MM à HH:mm}).",
                Horodatage = DateTime.UtcNow,
                EstInvitationEntretien = false
            });

            if (confirmation != null)
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    if (_conversationActive?.OffreStageId == offreId.Value &&
                        !Messages.Any(m => m.Id > 0 && m.Id == confirmation.Id))
                    {
                        Messages.Add(confirmation);
                    }
                });
            }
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