using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>The limits and switches the panel's API takes for a new account, and how a saved setting overrides them.</summary>
public static class CwpAccountDefaults
{
    /// <summary>The inode limit of a new account when the plugin setting names none; 0 means unlimited.</summary>
    public const int DefaultInodeLimit = 0;

    /// <summary>The most processes a new account may run at once when the plugin setting names none.</summary>
    public const int DefaultProcessLimit = 40;

    /// <summary>The most files a new account may hold open at once when the plugin setting names none.</summary>
    public const int DefaultOpenFileLimit = 150;

    /// <summary>Reads a limit from a saved plugin setting.</summary>
    /// <param name="configured">The saved text, or <see langword="null"/> when the setting is empty.</param>
    /// <param name="fallback">The limit used when the saved text is not a positive whole number.</param>
    /// <returns>The saved limit when it is a whole number above zero, otherwise <paramref name="fallback"/>.</returns>
    public static int Limit(string? configured, int fallback)
    {
        var valid = int.TryParse(configured, NumberStyles.None, CultureInfo.InvariantCulture, out var limit) && limit > 0;
        return valid ? limit : fallback;
    }

    /// <summary>Reads the inode limit from a saved plugin setting. Unlike the other limits, zero is a value: it means unlimited.</summary>
    /// <param name="configured">The saved text, or <see langword="null"/> when the setting is empty.</param>
    /// <returns>The saved limit when it is a whole number of zero or more, otherwise <see cref="DefaultInodeLimit"/>.</returns>
    public static int InodeLimit(string? configured)
    {
        var valid = int.TryParse(configured, NumberStyles.None, CultureInfo.InvariantCulture, out var limit);
        return valid ? limit : DefaultInodeLimit;
    }

    /// <summary>Reads an on or off switch from a saved plugin setting.</summary>
    /// <param name="configured">The saved text, or <see langword="null"/> when the setting is empty.</param>
    /// <returns><see langword="true"/> only when the text is <c>true</c>, in any case; an empty or any other text is off.</returns>
    public static bool Switch(string? configured)
    {
        return bool.TryParse(configured, out var on) && on;
    }
}
