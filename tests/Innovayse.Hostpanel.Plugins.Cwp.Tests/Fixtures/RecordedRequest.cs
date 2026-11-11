namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

/// <summary>A request the stand-in panel received.</summary>
/// <param name="Url">The absolute address the request was sent to.</param>
/// <param name="Path">The path of the address.</param>
/// <param name="Body">The form encoded body.</param>
public sealed record RecordedRequest(string Url, string Path, string Body)
{
    /// <summary>Gets the form fields of the body, decoded.</summary>
    public IReadOnlyDictionary<string, string> Form =>
        Body.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(parts => Decode(parts[0]), parts => parts.Length > 1 ? Decode(parts[1]) : string.Empty);

    /// <summary>Decodes one form encoded value.</summary>
    /// <param name="value">The encoded text.</param>
    /// <returns>The decoded text.</returns>
    private static string Decode(string value)
    {
        return Uri.UnescapeDataString(value.Replace('+', ' '));
    }
}
