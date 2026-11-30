using System.Net;

namespace DriverAgent;

/// <summary>The driver API returned an error status.</summary>
public class DriverApiException(string message, Exception? inner = null, HttpStatusCode? statusCode = null)
    : HttpRequestException(message, inner, statusCode);

/// <summary>
/// The driver is not signed in, the credentials were rejected, or the session token is no longer valid
/// (HTTP 401/403). Hosts should send the driver back to the login page.
/// </summary>
public sealed class DriverAuthenticationException(string message, Exception? inner = null, HttpStatusCode? statusCode = null)
    : DriverApiException(message, inner, statusCode);

/// <summary>The driver API could not be reached, or did not answer in time.</summary>
public sealed class DriverConnectionException(string message, Exception inner)
    : DriverApiException(message, inner);
