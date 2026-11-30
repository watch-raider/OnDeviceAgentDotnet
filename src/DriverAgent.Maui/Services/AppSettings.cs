using DriverAgent;
#if DEBUG
using Microsoft.Extensions.Configuration;
#endif

namespace DriverAgent.Maui.Services;

/// <summary>
/// Builds <see cref="DriverAgentOptions"/> from, in order of precedence: Preferences, user secrets
/// (Debug builds only), then the defaults in <see cref="DriverAgentOptions"/>.
/// The driver token is never stored here: it lives in memory in <see cref="DriverSession"/> after login.
/// </summary>
public static class AppSettings
{
    public const string ApiBaseKey = "ApiBase";
    public const string OllamaUrlKey = "OllamaUrl";
    public const string ModelKey = "Model";

    public static DriverAgentOptions Load()
    {
        var options = new DriverAgentOptions();
        var secrets = LoadDebugSecrets();

        options.ApiBase = NormalizeBaseUrl(Resolve(ApiBaseKey, "API_BASE", secrets)) ?? options.ApiBase;
        options.OllamaUrl = NormalizeBaseUrl(Resolve(OllamaUrlKey, "OLLAMA_URL", secrets)) ?? options.OllamaUrl;
        options.Model = Resolve(ModelKey, "OLLAMA_MODEL", secrets) ?? options.Model;
        return options;
    }

    public static bool IsValidApiBase(string? apiBase) =>
        Uri.TryCreate(apiBase, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";

    private static string? Resolve(string preferenceKey, string secretKey, IReadOnlyDictionary<string, string?> secrets)
    {
        var fromPreferences = Preferences.Default.Get(preferenceKey, "");
        if (!string.IsNullOrWhiteSpace(fromPreferences)) return fromPreferences.Trim();
        return secrets.TryGetValue(secretKey, out var fromSecrets) && !string.IsNullOrWhiteSpace(fromSecrets)
            ? fromSecrets.Trim()
            : null;
    }

    // A base address without a trailing slash drops its last path segment when a relative URL is appended.
    private static string? NormalizeBaseUrl(string? url) =>
        string.IsNullOrWhiteSpace(url) ? null : url.EndsWith('/') ? url : url + "/";

    private static IReadOnlyDictionary<string, string?> LoadDebugSecrets()
    {
#if DEBUG
        var config = new ConfigurationBuilder().AddUserSecrets(typeof(AppSettings).Assembly, optional: true).Build();
        return new Dictionary<string, string?>
        {
            ["API_BASE"] = config["API_BASE"],
            ["OLLAMA_URL"] = config["OLLAMA_URL"],
            ["OLLAMA_MODEL"] = config["OLLAMA_MODEL"],
        };
#else
        return new Dictionary<string, string?>();
#endif
    }
}
