using Microsoft.Extensions.DependencyInjection;
using StageConnect.Mobile.Services;
using StageConnect.Mobile.ViewModels;

namespace StageConnect.Mobile.Views;

public partial class ChatPage : ContentPage
{
    private readonly ChatViewModel _vm;

    public ChatPage() : this(
        IPlatformApplication.Current?.Services.GetService<ChatViewModel>()
        ?? new ChatViewModel(new ApiService()))
    {
    }

    public ChatPage(ChatViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;

        _vm.DemanderMotifRefus = () => MainThread.InvokeOnMainThreadAsync(() =>
            DisplayPromptAsync(
                "Proposer un autre créneau",
                "Indiquez vos disponibilités ou un court motif pour le recruteur (optionnel) :",
                accept: "Envoyer",
                cancel: "Annuler",
                placeholder: "Ex. : Indisponible mardi, libre jeudi après-midi",
                maxLength: 300));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.InitialiserChatAsync();
    }
}