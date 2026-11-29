using System.Globalization;
using System.Text.Json.Nodes;

namespace DriverAgent;

/// <summary>
/// Host-owned state. The model never sees or supplies these values:
/// token, latitude and longitude are appended to every API call automatically.
/// </summary>
public sealed class DriverSession
{
    public string? Token { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
}

public sealed class DriverApiClient(HttpClient http, DriverSession session)
{
    public DriverSession Session => session;

    /// <summary>GET /Driver. Call this from your app at start-up, NOT as an AI tool
    /// (it takes a password and returns the session token).</summary>
    public async Task<string?> LoginAsync(long number, string password, string deviceId, double appVersion, CancellationToken ct = default)
    {
        var node = await GetAsync("Driver", new()
        {
            ["number"] = number, ["password"] = password,
            ["deviceID"] = deviceId, ["appVersion"] = appVersion,
        }, ct);
        session.Token = node?["token"]?.GetValue<string>();
        return session.Token;
    }

    public async Task<JsonNode?> GetAsync(string path, Dictionary<string, object?>? query = null, CancellationToken ct = default)
    {
        var parts = new List<string>();
        void Add(string key, object? value)
        {
            if (value is null) return;
            var s = Convert.ToString(value, CultureInfo.InvariantCulture)!;
            parts.Add($"{key}={Uri.EscapeDataString(s)}");
        }

        // Injected for every call (matches the swagger: token, Latitude, Longitude)
        Add("token", session.Token);
        Add("Latitude", session.Latitude);
        Add("Longitude", session.Longitude);
        if (query is not null) foreach (var (k, v) in query) Add(k, v);

        using var resp = await http.GetAsync($"{path}?{string.Join('&', parts)}", ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new HttpRequestException($"HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}");
        return string.IsNullOrWhiteSpace(body) ? null : JsonNode.Parse(body);
    }
}

/// <summary>
/// Shrinks API payloads before they go back into a 3B model's context:
/// allow-list fields, drop nulls/empties, cap list length, emit compact JSON.
/// </summary>
public static class ToolOutput
{
    public static string Shape(JsonNode? node, string[]? fields = null, int maxItems = 10)
    {
        switch (node)
        {
            case null:
                return "No data returned.";

            case JsonArray arr:
                if (arr.Count == 0) return "No results.";
                var items = new JsonArray();
                foreach (var item in arr.Take(maxItems))
                    items.Add(item is JsonObject o ? Project(o, fields) : item?.DeepClone());
                var wrapper = new JsonObject { ["total"] = arr.Count, ["items"] = items };
                if (arr.Count > maxItems) wrapper["note"] = $"Showing first {maxItems} of {arr.Count}.";
                return wrapper.ToJsonString();

            case JsonObject obj:
                return Project(obj, fields).ToJsonString();

            default:
                return node.ToJsonString();
        }
    }

    private static JsonObject Project(JsonObject src, string[]? fields)
    {
        var result = new JsonObject();
        foreach (var (key, value) in src)
        {
            if (fields is not null && !fields.Contains(key, StringComparer.OrdinalIgnoreCase)) continue;
            if (value is null) continue;
            if (value is JsonValue v && v.TryGetValue<string>(out var s) && string.IsNullOrWhiteSpace(s)) continue;
            result[key] = value.DeepClone();
        }
        return result;
    }
}