using System.Net;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

/// <summary>One answer the stand-in panel gives to a request: a status, a body, or a connection that fails.</summary>
/// <param name="Status">The HTTP status.</param>
/// <param name="Body">The response body.</param>
/// <param name="MediaType">The content type of the body.</param>
/// <param name="Unreachable"><see langword="true"/> when the request fails before any answer, as an unreachable server does.</param>
public sealed record StubReply(HttpStatusCode Status, string Body, string MediaType, bool Unreachable)
{
    /// <summary>Builds a JSON answer with status 200, which is how the panel answers success and refusal alike.</summary>
    /// <param name="body">The JSON body.</param>
    /// <returns>The reply.</returns>
    public static StubReply Json(string body)
    {
        return new StubReply(HttpStatusCode.OK, body, "application/json", false);
    }

    /// <summary>Builds an HTML page with status 200, as the panel answers some errors.</summary>
    /// <param name="body">The HTML body.</param>
    /// <returns>The reply.</returns>
    public static StubReply Html(string body)
    {
        return new StubReply(HttpStatusCode.OK, body, "text/html", false);
    }

    /// <summary>Builds an answer with an error status.</summary>
    /// <param name="status">The HTTP status.</param>
    /// <returns>The reply.</returns>
    public static StubReply Error(HttpStatusCode status)
    {
        return new StubReply(status, string.Empty, "text/plain", false);
    }

    /// <summary>Builds an answer with the status 403 and a JSON body, as the panel answers a key it does not accept.</summary>
    /// <param name="body">The JSON body.</param>
    /// <returns>The reply.</returns>
    public static StubReply Forbidden(string body)
    {
        return new StubReply(HttpStatusCode.Forbidden, body, "application/json", false);
    }

    /// <summary>Builds the failure of a server that cannot be reached.</summary>
    /// <returns>The reply.</returns>
    public static StubReply Down()
    {
        return new StubReply(HttpStatusCode.OK, string.Empty, "text/plain", true);
    }
}
