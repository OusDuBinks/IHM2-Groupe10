using System.ComponentModel;
using System.Runtime.CompilerServices;
namespace StageConnect.Mobile.ViewModels;

public class BaseViewModel : INotifyPropertyChanged
{
    private bool _isBusy;
    private string _statusMessage = string.Empty;
    public bool IsBusy { get => _isBusy; set => SetProperty(ref _isBusy, value); }
    public string StatusMessage { get => _statusMessage; set => SetProperty(ref _statusMessage, value); }
    public event PropertyChangedEventHandler? PropertyChanged;
    protected bool SetProperty<T>(ref T store, T value, [CallerMemberName] string name = "")
    {
        if (EqualityComparer<T>.Default.Equals(store, value)) return false;
        store = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }
}
