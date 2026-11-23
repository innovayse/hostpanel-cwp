namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure;

/// <summary>What one call to the panel answered, before any reader looks at the body.</summary>
/// <param name="Body">The response body.</param>
/// <param name="AccessRefused"><see langword="true"/> when the panel refused the API key itself, by HTTP status or by its own error reply.</param>
internal sealed record CwpReply(string Body, bool AccessRefused);
