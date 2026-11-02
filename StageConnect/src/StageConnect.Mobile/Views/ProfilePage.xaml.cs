using StageConnect.Mobile.ViewModels;
namespace StageConnect.Mobile.Views;
public partial class ProfilePage : ContentPage
{
    public ProfilePage(ProfileViewModel vm) { InitializeComponent(); BindingContext = vm; }
}
