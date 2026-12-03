using StageConnect.Mobile.Services;
using StageConnect.Mobile.ViewModels;
using StageConnect.Mobile.Views;

namespace StageConnect.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // Services
        builder.Services.AddSingleton<ApiService>();

        // ViewModels
        builder.Services.AddTransient<FeedViewModel>();
        builder.Services.AddTransient<ChatViewModel>();
        builder.Services.AddTransient<ProfileViewModel>();

        // Shell & Pages
        builder.Services.AddTransient<AppShell>();
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<FeedPage>();
        builder.Services.AddTransient<OfferDetailPage>();
        builder.Services.AddTransient<ProfilePage>();
        builder.Services.AddTransient<ChatPage>();

        return builder.Build();
    }
}