using DriverAgent.Maui.Services;
using DriverAgent.Maui.ViewModels;
using DriverAgent.Maui.Views;
﻿using Microsoft.Extensions.Logging;

namespace DriverAgent.Maui;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

#if DEBUG
		builder.Logging.AddDebug();
#endif

		RegisterDriverServices(builder.Services);

		return builder.Build();
	}

	private static void RegisterDriverServices(IServiceCollection services)
	{
		var options = AppSettings.Load();
		services.AddSingleton(options);
		services.AddSingleton<DeviceIdentity>();

		// Token and coordinates live here, never in the model's reach. The token is set by login and kept in memory only.
		services.AddSingleton(new DriverSession { Latitude = 0.0, Longitude = 0.0 });

		services.AddSingleton(sp =>
		{
			// An unset or invalid API_BASE leaves BaseAddress null; the login page checks AppSettings.IsValidApiBase first.
			var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
			if (AppSettings.IsValidApiBase(options.ApiBase))
				http.BaseAddress = new Uri(options.ApiBase);
			return new DriverApiClient(http, sp.GetRequiredService<DriverSession>());
		});

		services.AddSingleton(sp => new DriverTools(sp.GetRequiredService<DriverApiClient>()));
		services.AddSingleton(sp => DriverChatSession.Create(options, sp.GetRequiredService<DriverTools>().Create()));

		services.AddSingleton<AppNavigator>();
		services.AddTransient<LoginViewModel>();
		services.AddTransient<ChatViewModel>();
		services.AddTransient<LoginPage>();
		services.AddTransient<ChatPage>();
	}
}
