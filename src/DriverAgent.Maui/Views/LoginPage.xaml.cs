using DriverAgent.Maui.ViewModels;

namespace DriverAgent.Maui.Views;

public partial class LoginPage : ContentPage
{
	public LoginPage(LoginViewModel viewModel)
	{
		BindingContext = viewModel;
		InitializeComponent();
	}
}
