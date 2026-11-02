using StageConnect.Mobile.Services;
using StageConnect.Mobile.ViewModels;
using StageConnect.Mobile.Views;
namespace StageConnect.Mobile;
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        builder.Services.AddSingleton<ApiService>();
        builder.Services.AddSingleton<FeedViewModel>();
        builder.Services.AddSingleton<ProfileViewModel>();
        builder.Services.AddSingleton<ChatViewModel>();
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<FeedPage>();
        builder.Services.AddTransient<ProfilePage>();
        builder.Services.AddTransient<ChatPage>();
        return builder.Build();
    }
}
