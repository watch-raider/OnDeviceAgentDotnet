using DriverAgent.Maui.ViewModels;
using DriverAgent.Maui.Views;

namespace DriverAgent.Maui.Services;

/// <summary>
/// Moves between the login and chat pages by swapping the window's page. Shell isn't used:
/// the app only has these two pages.
/// </summary>
public sealed class AppNavigator(IServiceProvider services, DriverSession session)
{
    private Window? _window;

    public Window CreateWindow()
    {
        _window = new Window(session.IsSignedIn ? CreateChatPage() : CreateLoginPage(null))
        {
            Title = "Driver Assistant",
            Width = 900,
            Height = 720,
            MinimumWidth = 480,
            MinimumHeight = 560,
        };
        return _window;
    }

    public void ShowLogin(string? notice = null) => OnUi(() => _window!.Page = CreateLoginPage(notice));

    public void ShowChat() => OnUi(() => _window!.Page = CreateChatPage());

    private LoginPage CreateLoginPage(string? notice)
    {
        var page = services.GetRequiredService<LoginPage>();
        ((LoginViewModel)page.BindingContext).Notice = notice;
        return page;
    }

    private ChatPage CreateChatPage() => services.GetRequiredService<ChatPage>();

    private static void OnUi(Action action)
    {
        if (MainThread.IsMainThread) action();
        else MainThread.BeginInvokeOnMainThread(action);
    }
}
