namespace StageConnect.Mobile.Views;
public partial class LoginPage : ContentPage
{
    public LoginPage() => InitializeComponent();
    private async void OnLoginClicked(object sender, EventArgs e)
    {
        if (!(EmailEntry.Text ?? "").Contains("@")) { ErrorLabel.Text = "E-mail invalide"; ErrorLabel.IsVisible = true; return; }
        await Shell.Current.GoToAsync("//FeedPage");
    }
}
