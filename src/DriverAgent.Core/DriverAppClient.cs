using System.Globalization;
using System.Net;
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

    public bool IsSignedIn => !string.IsNullOrWhiteSpace(Token);

    public void SignOut() => Token = null;
}

public sealed class DriverApiClient(HttpClient http, DriverSession session)
{
    public DriverSession Session => session;

    /// <summary>GET /Driver. Call this from your app, NOT as an AI tool
    /// (it takes a password and returns the session token).</summary>
    /// <exception cref="DriverAuthenticationException">The credentials were rejected.</exception>
    /// <exception cref="DriverConnectionException">The service could not be reached.</exception>
    public async Task<string> LoginAsync(long number, string password, string deviceId, double appVersion, CancellationToken ct = default)
    {
        JsonNode? node;
        try
        {
            node = await SendAsync("Driver", new()
            {
                ["number"] = number, ["password"] = password,
                ["deviceID"] = deviceId, ["appVersion"] = appVersion,
            }, ct);
        }
        catch (DriverAuthenticationException ex)
        {
            throw new DriverAuthenticationException("Invalid driver number or password.", ex, ex.StatusCode);
        }

        if (node is not JsonObject obj || obj["token"] is not JsonValue value
            || !value.TryGetValue<string>(out var token) || string.IsNullOrWhiteSpace(token))
            throw new DriverAuthenticationException("Invalid driver number or password.");

        session.Token = token;
        return token;
    }

    /// <exception cref="DriverAuthenticationException">Not signed in, or the session token was rejected.</exception>
    /// <exception cref="DriverConnectionException">The service could not be reached.</exception>
    public async Task<JsonNode?> GetAsync(string path, Dictionary<string, object?>? query = null, CancellationToken ct = default)
    {
        if (!session.IsSignedIn)
            throw new DriverAuthenticationException("Not signed in.");
        return await SendAsync(path, query, ct);
    }

    private async Task<JsonNode?> SendAsync(string path, Dictionary<string, object?>? query, CancellationToken ct)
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

        HttpStatusCode status;
        bool success;
        string? reason;
        string body;
        try
        {
            using var resp = await http.GetAsync($"{path}?{string.Join('&', parts)}", ct);
            status = resp.StatusCode;
            success = resp.IsSuccessStatusCode;
            reason = resp.ReasonPhrase;
            body = await resp.Content.ReadAsStringAsync(ct);
        }
        catch (HttpRequestException ex)
        {
            throw new DriverConnectionException("Cannot reach the driver service.", ex);
        }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested)
        {
            throw new DriverConnectionException("The driver service did not respond in time.", ex);
        }

        if (success)
            return string.IsNullOrWhiteSpace(body) ? null : JsonNode.Parse(body);

        // The API reports errors as HTTP 500 with the fault text as the first line of the body.
        var fault = body.Split('\n', 2)[0].Trim();
        if (fault.Length > 200) fault = fault[..200];

        // An unknown or expired token comes back as a 500 "Unknown driver" fault rather than a 401.
        if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
            || fault.Contains("Unknown driver", StringComparison.OrdinalIgnoreCase))
            throw new DriverAuthenticationException($"The driver session was rejected (HTTP {(int)status}). Sign in again.", statusCode: status);

        throw new DriverApiException(
            fault.Length == 0 ? $"HTTP {(int)status} {reason}" : $"HTTP {(int)status} {reason}: {fault}",
            statusCode: status);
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