using Microsoft.Extensions.DependencyInjection;
using DriverAgent.Maui.Services;

namespace DriverAgent.Maui;

public partial class App : Application
{
	private readonly AppNavigator _navigator;

	public App(AppNavigator navigator)
	{
		_navigator = navigator;
		InitializeComponent();
	}

	protected override Window CreateWindow(IActivationState? activationState) => _navigator.CreateWindow();
}