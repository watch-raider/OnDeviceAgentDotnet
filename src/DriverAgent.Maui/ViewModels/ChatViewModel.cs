using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DriverAgent.Maui.Models;
using DriverAgent.Maui.Services;

namespace DriverAgent.Maui.ViewModels;

public partial class ChatViewModel(
    DriverChatSession chat,
    DriverSession session,
    DriverAgentOptions options,
    AppNavigator navigator) : ObservableObject
{
    private static readonly TimeSpan ScrollInterval = TimeSpan.FromMilliseconds(150);

    private readonly Stopwatch _sinceScroll = Stopwatch.StartNew();
    private CancellationTokenSource? _cts;

    public ObservableCollection<ChatMessageVm> Messages { get; } = [];

    public IReadOnlyList<string> StarterPrompts { get; } =
    [
        "How am I doing today?",
        "List my collections",
        "List my deliveries",
    ];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    private string _input = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SendCommand))]
    [NotifyCanExecuteChangedFor(nameof(ClearCommand))]
    [NotifyCanExecuteChangedFor(nameof(SignOutCommand))]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    public bool IsNotBusy => !IsBusy;

    /// <summary>Raised when the list should scroll to a message that was added or grew.</summary>
    public event Action<ChatMessageVm>? ScrollRequested;

    private bool CanSend() => !IsBusy && !string.IsNullOrWhiteSpace(Input);

    [RelayCommand(CanExecute = nameof(CanSend))]
    private async Task SendAsync()
    {
        var text = Input.Trim();
        Input = "";
        await RunTurnAsync(text);
    }

    [RelayCommand]
    private async Task SendStarterAsync(string prompt)
    {
        if (!IsBusy) await RunTurnAsync(prompt);
    }

    [RelayCommand]
    private void Stop() => _cts?.Cancel();

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private void Clear()
    {
        chat.Clear();
        Messages.Clear();
    }

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private void SignOut() => EndSession(null);

    private async Task RunTurnAsync(string text)
    {
        IsBusy = true;
        _cts = new CancellationTokenSource();
        Add(new ChatMessageVm(MessageKind.User, text));

        ChatMessageVm? current = null;
        void OnToolInvoked(ToolInvocation tool) => OnUi(() =>
        {
            current = null; // text after a tool call starts a new message below the status row
            Add(new ChatMessageVm(MessageKind.Status, Describe(tool.Name)));
        });

        chat.ToolInvoked += OnToolInvoked;
        try
        {
            await foreach (var update in chat.StreamAsync(text, _cts.Token))
            {
                if (string.IsNullOrEmpty(update.Text)) continue;
                if (current is null)
                {
                    current = new ChatMessageVm(MessageKind.Assistant);
                    Add(current);
                }
                current.Text += update.Text;
                RequestScroll(current, throttle: true);
            }
        }
        catch (OperationCanceledException)
        {
            if (current is not null) current.Text += " (stopped)";
            else Add(new ChatMessageVm(MessageKind.Status, "Stopped."));
        }
        catch (DriverAuthenticationException)
        {
            EndSession("Your session has expired. Please sign in again.");
            return;
        }
        catch (Exception ex)
        {
            Add(new ChatMessageVm(MessageKind.Error, DescribeFailure(ex)));
        }
        finally
        {
            chat.ToolInvoked -= OnToolInvoked;
            _cts?.Dispose();
            _cts = null;
            IsBusy = false;
        }
    }

    private void EndSession(string? notice)
    {
        chat.Clear();
        session.SignOut();
        navigator.ShowLogin(notice);
    }

    private void Add(ChatMessageVm message)
    {
        Messages.Add(message);
        RequestScroll(message, throttle: false);
    }

    private void RequestScroll(ChatMessageVm message, bool throttle)
    {
        if (throttle && _sinceScroll.Elapsed < ScrollInterval) return;
        _sinceScroll.Restart();
        ScrollRequested?.Invoke(message);
    }

    private static string Describe(string toolName) => toolName switch
    {
        "get_daily_summary" => "Checking your daily summary…",
        "get_collections" => "Looking up your collections…",
        "update_collection" => "Updating collection…",
        "get_deliveries" => "Looking up your deliveries…",
        "get_collection_by_id" => "Looking up collection…",
        "get_delivery_by_id" => "Looking up delivery…",
        "get_consignments" => "Looking up consignments for selected collection…",
        "get_consignment_by_id" => "Looking up consignment…",
        "create_note" => "Creating note…",
        _ => $"Running {toolName}…",
    };

    private string DescribeFailure(Exception ex) => ex is HttpRequestException or OllamaSharp.Models.Exceptions.OllamaException
        ? $"Can't reach the AI model at {options.OllamaUrl}. Check that Ollama is running and that '{options.Model}' is installed."
        : $"Something went wrong: {ex.Message}";

    private static void OnUi(Action action)
    {
        if (MainThread.IsMainThread) action();
        else MainThread.BeginInvokeOnMainThread(action);
    }
}
