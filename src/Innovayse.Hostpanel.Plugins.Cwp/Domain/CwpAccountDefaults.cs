using System.Globalization;

namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>The limits the panel's API demands for a new account, and how a saved setting overrides them.</summary>
public static class CwpAccountDefaults
{
    /// <summary>The inode limit given to every new account; 0 means unlimited.</summary>
    public const int InodeLimit = 0;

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
}
