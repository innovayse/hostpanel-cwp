using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure;

/// <summary>
/// Hides a secret in a text that is about to be logged. The one place the plugin masks a secret: the secret as it is, trimmed
/// and URL encoded, and any run of <see cref="MinFragmentLength"/> or more characters taken from it.
/// </summary>
internal static class CwpSecretMask
{
    /// <summary>The shortest run of the secret that is masked on its own.</summary>
    public const int MinFragmentLength = 8;

    /// <summary>What replaces the secret.</summary>
    public const string Mask = "[key]";

    /// <summary>Masks a secret in a text.</summary>
    /// <param name="text">The text.</param>
    /// <param name="secret">The secret to hide.</param>
    /// <returns>The text with every form of the secret replaced by <see cref="Mask"/>.</returns>
    public static string Apply(string text, string secret)
    {
        if (string.IsNullOrEmpty(secret))
        {
            return text;
        }

        // Longest form first, so a form that contains another is replaced whole.
        var forms = new[] { secret, secret.Trim(), Uri.EscapeDataString(secret), WebUtility.UrlEncode(secret) }
            .Where(form => form.Length > 0)
            .Distinct()
            .OrderByDescending(form => form.Length);
        foreach (var form in forms)
        {
            text = text.Replace(form, Mask, StringComparison.OrdinalIgnoreCase);
        }

        return MaskFragments(text, secret);
    }

    /// <summary>Replaces every run of at least <see cref="MinFragmentLength"/> characters that is a part of the secret.</summary>
    /// <param name="text">The text.</param>
    /// <param name="secret">The secret.</param>
    /// <returns>The text without such runs.</returns>
    private static string MaskFragments(string text, string secret)
    {
        var result = new StringBuilder(text.Length);
        var position = 0;
        while (position < text.Length)
        {
            var length = LongestFragment(text, position, secret);
            if (length >= MinFragmentLength)
            {
                result.Append(Mask);
                position += length;
            }
            else
            {
                result.Append(text[position]);
                position++;
            }
        }

        return result.ToString();
    }

    /// <summary>Measures the longest run that starts at a position of the text and is a part of the secret.</summary>
    /// <param name="text">The text.</param>
    /// <param name="start">Where the run starts.</param>
    /// <param name="secret">The secret.</param>
    /// <returns>The length of the run, zero when the character at the position is not in the secret.</returns>
    private static int LongestFragment(string text, int start, string secret)
    {
        var length = 0;
        while (start + length < text.Length
            && secret.AsSpan().IndexOf(text.AsSpan(start, length + 1), StringComparison.OrdinalIgnoreCase) >= 0)
        {
            length++;
        }

        return length;
    }
}
