namespace StageConnect.Mobile.Views;

public partial class LoginPage : ContentPage
{
    public LoginPage() => InitializeComponent();

    private async void OnLoginClicked(object sender, EventArgs e)
    {
        if (!(EmailEntry.Text ?? "").Contains("@"))
        {
            ErrorLabel.Text = "E-mail invalide";
            ErrorBanner.IsVisible = true;
            return;
        }
        ErrorBanner.IsVisible = false;
        await Shell.Current.GoToAsync("//FeedPage");
    }
}