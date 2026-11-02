using System.Collections.ObjectModel;
using System.Windows.Input;
using Microsoft.AspNetCore.SignalR.Client;
using StageConnect.Mobile.Services;
using StageConnect.Shared.Dtos;
namespace StageConnect.Mobile.ViewModels;

public class ChatViewModel : BaseViewModel
{
    private readonly ApiService _api;
    private HubConnection? _hub;
    private string _texteMessage = string.Empty;
    public ObservableCollection<MessageDto> Messages { get; } = new();
    public string TexteMessage { get => _texteMessage; set => SetProperty(ref _texteMessage, value); }
    public ICommand EnvoyerMessageCommand { get; }
    public ICommand AccepterEntretienCommand { get; }
    public ICommand AutreDateEntretienCommand { get; }

    public ChatViewModel(ApiService api)
    {
        _api = api;
        EnvoyerMessageCommand = new Command(async () => await EnvoyerAsync());
        AccepterEntretienCommand = new Command<MessageDto>(async m => await RepondreAsync(m, true));
        AutreDateEntretienCommand = new Command<MessageDto>(async m => await RepondreAsync(m, false));
    }

    public async Task InitialiserChatAsync()
    {
        var hist = await _api.GetMessagesAsync();
        Messages.Clear();
        foreach (var m in hist) Messages.Add(m);
        if (_hub != null) return;
        try
        {
            _hub = new HubConnectionBuilder().WithUrl($"{ApiService.BaseUrl}/chathub").WithAutomaticReconnect().Build();
            _hub.On<MessageDto>("RecevoirMessage", m => MainThread.BeginInvokeOnMainThread(() => Messages.Add(m)));
            await _hub.StartAsync();
        }
        catch { }
    }

    private async Task EnvoyerAsync()
    {
        if (string.IsNullOrWhiteSpace(TexteMessage)) return;
        var dto = new MessageDto { Expediteur = "Thomas Dubois", Destinataire = "ValÃ©rie Perrin (RH)", Contenu = TexteMessage };
        TexteMessage = string.Empty;
        Messages.Add(dto);
        await _api.EnvoyerMessageAsync(dto);
    }

    private async Task RepondreAsync(MessageDto? m, bool accepte)
    {
        if (m == null) return;
        m.StatutEntretien = await _api.RepondreEntretienAsync(m.Id, accepte);
        var idx = Messages.IndexOf(m);
        if (idx >= 0) Messages[idx] = m;
        if (accepte) { TexteMessage = "Bonjour ValÃ©rie, merci beaucoup. C'est notÃ© pour demain Ã  14h00 !"; await EnvoyerAsync(); }
    }
}
