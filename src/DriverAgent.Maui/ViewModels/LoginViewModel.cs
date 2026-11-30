using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DriverAgent.Maui.Services;

namespace DriverAgent.Maui.ViewModels;

public partial class LoginViewModel(
    DriverApiClient api,
    DriverSession session,
    DriverAgentOptions options,
    DeviceIdentity device,
    AppNavigator navigator) : ObservableObject
{
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    private string _driverNumber = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    private string _password = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotice))]
    private string? _notice;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SignInCommand))]
    [NotifyCanExecuteChangedFor(nameof(UseDevTokenCommand))]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public bool HasNotice => !string.IsNullOrEmpty(Notice);
    public bool IsNotBusy => !IsBusy;

    /// <summary>True only in Debug builds with DRIVER_TOKEN in user secrets.</summary>
    public bool HasDevToken => AppSettings.DevToken is not null;

    private bool CanSignIn() =>
        !IsBusy && !string.IsNullOrWhiteSpace(DriverNumber) && !string.IsNullOrEmpty(Password);

    [RelayCommand(CanExecute = nameof(CanSignIn))]
    private async Task SignInAsync()
    {
        ErrorMessage = null;
        Notice = null;

        if (!long.TryParse(DriverNumber.Trim(), out var number))
        {
            ErrorMessage = "The driver number must be a number.";
            return;
        }
        if (!AppSettings.IsValidApiBase(options.ApiBase))
        {
            ErrorMessage = "The driver service address is not configured.";
            return;
        }

        IsBusy = true;
        try
        {
            await api.LoginAsync(number, Password, device.DeviceId, device.AppVersion);
            Password = "";
            navigator.ShowChat();
        }
        catch (DriverConnectionException)
        {
            ErrorMessage = "Can't reach the driver service. Check your connection and try again.";
        }
        catch (DriverApiException ex)
        {
            ErrorMessage = ex is DriverAuthenticationException ? ex.Message : $"Sign in failed. {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private void UseDevToken()
    {
        if (AppSettings.DevToken is not { } token) return;
        session.Token = token;
        navigator.ShowChat();
    }
}
