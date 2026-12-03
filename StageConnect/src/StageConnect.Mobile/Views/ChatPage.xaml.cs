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
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.InitialiserChatAsync();
    }
}