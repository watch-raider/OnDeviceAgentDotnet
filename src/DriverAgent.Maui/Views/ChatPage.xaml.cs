using DriverAgent.Maui.Models;
using DriverAgent.Maui.ViewModels;

namespace DriverAgent.Maui.Views;

public partial class ChatPage : ContentPage
{
	public ChatPage(ChatViewModel viewModel)
	{
		BindingContext = viewModel;
		InitializeComponent();
		viewModel.ScrollRequested += OnScrollRequested;
	}

	private void OnScrollRequested(ChatMessageVm message) =>
		MessagesView.ScrollTo(message, position: ScrollToPosition.End, animate: false);
}
