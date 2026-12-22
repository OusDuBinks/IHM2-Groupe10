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
    private string? _connectedUserEmail;
    private string? _connectedToken;
    private ConversationDto? _conversationActive;
    private string _nouveauMessage = string.Empty;
    private bool _estConversationCloturee;
    private string _messageCloture = string.Empty;

    private string NomEtudiant =>
        ApiService.UtilisateurConnecte?.NomComplet ?? string.Empty;

    public Func<Task<string?>>? DemanderMotifRefus { get; set; }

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
        set
        {
            if (SetProperty(ref _nouveauMessage, value))
                OnPropertyChanged(nameof(PeutEnvoyerMessage));
        }
    }

    public bool EstConversationCloturee
    {
        get => _estConversationCloturee;
        private set
        {
            if (SetProperty(ref _estConversationCloturee, value))
                OnPropertyChanged(nameof(PeutEnvoyerMessage));
        }
    }

    public string MessageCloture
    {
        get => _messageCloture;
        private set => SetProperty(ref _messageCloture, value);
    }

    public bool PeutEnvoyerMessage =>
        !EstConversationCloturee &&
        _conversationActive != null &&
        !string.IsNullOrWhiteSpace(NouveauMessage);

    public ICommand EnvoyerMessageCommand { get; }
    public ICommand ChargerMessagesCommand { get; }
    public ICommand AccepterEntretienCommand { get; }
    public ICommand RefuserEntretienCommand { get; }
    public ICommand OuvrirIcsCommand { get; }

    public ChatViewModel(ApiService api)
    {
        _api = api;
        EnvoyerMessageCommand = new Command(async () => await EnvoyerMessageAsync());
        ChargerMessagesCommand = new Command(async () => await InitialiserChatAsync());
        AccepterEntretienCommand = new Command<MessageDto>(async m => await RepondreEntretienAsync(m, true));
        RefuserEntretienCommand = new Command<MessageDto>(async m => await RepondreEntretienAsync(m, false));
        OuvrirIcsCommand = new Command<MessageDto>(async m => await OuvrirIcsAsync(m));
        ApiService.SessionDeconnectee += OnSessionDeconnectee;
    }

    public Task InitialiserAsync() => InitialiserChatAsync();

    public async Task InitialiserChatAsync()
    {
        ApiService.SessionDeconnectee -= OnSessionDeconnectee;
        ApiService.SessionDeconnectee += OnSessionDeconnectee;

        var user = ApiService.UtilisateurConnecte;
        if (user == null)
        {
            ReinitialiserEtat();
            await ArreterSignalRAsync();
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
                OnPropertyChanged(nameof(PeutEnvoyerMessage));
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
                    OnPropertyChanged(nameof(PeutEnvoyerMessage));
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
            MainThread.BeginInvokeOnMainThread(() =>
            {
                Messages.Clear();
                EstConversationCloturee = false;
                MessageCloture = string.Empty;
                OnPropertyChanged(nameof(PeutEnvoyerMessage));
            });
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
                    NormaliserMessage(msg);
                    Messages.Add(msg);
                }

                EvaluerClotureConversation(user.NomComplet);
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
            var token = await _api.GetAccessTokenAsync();
            if (string.IsNullOrWhiteSpace(token))
            {
                await ArreterSignalRSansVerrouAsync();
                return;
            }

            if (_hubConnection != null &&
                _connectedUserId == user.EtudiantId &&
                string.Equals(_connectedUserEmail, user.Email, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(_connectedToken, token, StringComparison.Ordinal) &&
                _hubConnection.State is HubConnectionState.Connected or HubConnectionState.Connecting or HubConnectionState.Reconnecting)
            {
                return;
            }

            await ArreterSignalRSansVerrouAsync();

            var baseUrl = await _api.GetBaseUrlAsync();
            var conn = new HubConnectionBuilder()
                .WithUrl($"{baseUrl}/chathub", options =>
                {
                    options.AccessTokenProvider = () => _api.GetAccessTokenAsync();
                })
                .WithAutomaticReconnect()
                .Build();

            conn.On<MessageDto>("RecevoirMessage", msg =>
            {
                var actif = ApiService.UtilisateurConnecte;
                if (actif == null || !AppartientALUtilisateur(msg, actif.NomComplet))
                    return;

                MainThread.BeginInvokeOnMainThread(() =>
                {
                    NormaliserMessage(msg);

                    if (msg.OffreStageId.HasValue && !Conversations.Any(c => c.OffreStageId == msg.OffreStageId.Value))
                        _ = ChargerConversationsSeulementAsync();

                    var conv = _conversationActive;
                    if (conv == null || msg.OffreStageId != conv.OffreStageId)
                        return;

                    if (!Messages.Any(m => m.Id > 0 && m.Id == msg.Id))
                        Messages.Add(msg);

                    EvaluerClotureConversation(actif.NomComplet);
                });
            });

            conn.On<int, string>("MiseAJourEntretien", (id, statut) =>
            {
                MainThread.BeginInvokeOnMainThread(() => AppliquerStatutEntretien(id, statut));
            });

            _hubConnection = conn;
            _connectedUserId = user.EtudiantId;
            _connectedUserEmail = user.Email;
            _connectedToken = token;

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
        _connectedUserEmail = null;
        _connectedToken = null;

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
        ApiService.SessionDeconnectee -= OnSessionDeconnectee;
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
            EstConversationCloturee = false;
            MessageCloture = string.Empty;
            StatusMessage = string.Empty;
            OnPropertyChanged(nameof(PeutEnvoyerMessage));
        });
    }

    private void EvaluerClotureConversation(string nomEtudiant)
    {
        var estRefusee = Messages.Any(m =>
            !m.Expediteur.Equals(nomEtudiant, StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(m.Contenu) &&
            (m.Contenu.Contains("ne pouvons malheureusement pas donner suite", StringComparison.OrdinalIgnoreCase) ||
             m.Contenu.Contains("candidature n'a pas été retenue", StringComparison.OrdinalIgnoreCase) ||
             m.Contenu.Contains("candidature refusée", StringComparison.OrdinalIgnoreCase)));

        EstConversationCloturee = estRefusee;
        MessageCloture = estRefusee
            ? "Cette candidature a été refusée par le recruteur. L'échange est clôturé (lecture seule)."
            : string.Empty;
    }

    private static bool AppartientALUtilisateur(MessageDto msg, string nomEtudiant)
    {
        return msg.Expediteur.Equals(nomEtudiant, StringComparison.OrdinalIgnoreCase)
            || msg.Destinataire.Equals(nomEtudiant, StringComparison.OrdinalIgnoreCase);
    }

    private static DateTime VersHeureLocale(DateTime dt) =>
        dt.Kind == DateTimeKind.Utc ? dt.ToLocalTime() : dt;

    private static void NormaliserMessage(MessageDto msg)
    {
        msg.Horodatage = VersHeureLocale(msg.Horodatage);
        if (msg.DateEntretienProposee.HasValue)
            msg.DateEntretienProposee = VersHeureLocale(msg.DateEntretienProposee.Value);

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
            EstLu = existant.EstLu,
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
        if (EstConversationCloturee || string.IsNullOrWhiteSpace(NomEtudiant) || conv == null || string.IsNullOrWhiteSpace(NouveauMessage))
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
                NormaliserMessage(envoye);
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

    private async Task<string?> SaisirMotifRefusAsync()
    {
        if (DemanderMotifRefus != null)
            return await DemanderMotifRefus.Invoke();

        var page = Shell.Current?.CurrentPage ?? Application.Current?.Windows.FirstOrDefault()?.Page;
        if (page == null)
            return string.Empty;

        return await MainThread.InvokeOnMainThreadAsync(() =>
            page.DisplayPromptAsync(
                "Proposer un autre créneau",
                "Indiquez vos disponibilités ou un court motif pour le recruteur (optionnel) :",
                accept: "Envoyer",
                cancel: "Annuler",
                placeholder: "Ex. : Indisponible mardi, libre jeudi après-midi",
                maxLength: 300));
    }

    private async Task RepondreEntretienAsync(MessageDto? msg, bool accepte)
    {
        var conv = _conversationActive;
        if (EstConversationCloturee || msg == null || EstDejaTraite(msg) || !_entretiensEnCours.Add(msg.Id))
            return;

        var offreId = msg.OffreStageId ?? conv?.OffreStageId;
        if (!offreId.HasValue || offreId.Value <= 0)
        {
            _entretiensEnCours.Remove(msg.Id);
            return;
        }

        try
        {
            string? motifPropre = null;
            if (!accepte)
            {
                var saisi = await SaisirMotifRefusAsync();
                if (saisi == null) // L'utilisateur a appuyé sur Annuler
                    return;

                motifPropre = string.IsNullOrWhiteSpace(saisi) ? null : saisi.Trim();
            }

            var statutApi = await _api.RepondreEntretienAsync(msg.Id, accepte, motifPropre);
            if (statutApi.StartsWith("Erreur", StringComparison.OrdinalIgnoreCase))
            {
                StatusMessage = statutApi;
                return;
            }

            AppliquerStatutEntretien(msg.Id, statutApi);

            // Recharge la conversation pour afficher uniquement le message officiel généré par l'API (sans doublon)
            await ChargerMessagesAsync();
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

    private async Task OuvrirIcsAsync(MessageDto? msg)
    {
        if (msg == null || !msg.EstInvitationEntretien) return;

        try
        {
            StatusMessage = string.Empty;
            var localPath = await _api.TelechargerIcsAsync(msg.Id);
            await Launcher.Default.OpenAsync(new OpenFileRequest
            {
                Title = "Ajouter l'entretien au calendrier",
                File = new ReadOnlyFile(localPath)
            });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Impossible d'ouvrir l'invitation calendrier : {ex.Message}";
        }
    }
}