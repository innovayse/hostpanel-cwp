using System.Globalization;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Enums;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

/// <summary>
/// The form fields of one call to the panel's API. The panel reads form encoded bodies and names every field in lower case.
/// A class rather than a record, so no generated <c>ToString</c> can print the key or a password.
/// </summary>
internal sealed class CwpAccountForm
{
    /// <summary>Gets the API key of the server.</summary>
    public required string Key { get; init; }

    /// <summary>Gets the action the panel is asked to perform, or <see langword="null"/> for a call that takes none.</summary>
    public CwpAction? Action { get; init; }

    /// <summary>Gets the primary domain of the account.</summary>
    public string? Domain { get; init; }

    /// <summary>Gets the user name of the account.</summary>
    public string? User { get; init; }

    /// <summary>Gets the account password.</summary>
    public string? Pass { get; init; }

    /// <summary>Gets the hosting package, by name, assigned on creation or moved to by an update.</summary>
    public string? Package { get; init; }

    /// <summary>Gets the contact address of the account.</summary>
    public string? Email { get; init; }

    /// <summary>Gets the inode limit, 0 for unlimited.</summary>
    public int? Inode { get; init; }

    /// <summary>Gets the process limit.</summary>
    public int? LimitNproc { get; init; }

    /// <summary>Gets the open files limit.</summary>
    public int? LimitNofile { get; init; }

    /// <summary>Gets the server address the account is bound to.</summary>
    public string? ServerIps { get; init; }

    /// <summary>Gets a value indicating whether the panel is asked for a free SSL certificate on creation.</summary>
    public bool AutoSsl { get; init; }

    /// <summary>Gets a value indicating whether backup is switched on on creation.</summary>
    public bool Backup { get; init; }

    /// <summary>Gets how many hours a sign-in session stays valid, or <see langword="null"/> to leave it to the panel's default.</summary>
    public int? TimerHours { get; init; }

    /// <summary>Converts the form into URL encoded content for a POST body; the fields that are not set are left out.</summary>
    /// <returns>Form content ready to send as the request body.</returns>
    public FormUrlEncodedContent ToFormContent()
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new("key", Key),
        };

        AddIfSet(fields, "action", Action is { } action ? WireAction(action) : null);
        AddIfSet(fields, "domain", Domain);
        AddIfSet(fields, "user", User);
        AddIfSet(fields, "pass", Pass);
        AddIfSet(fields, "package", Package);
        AddIfSet(fields, "email", Email);
        AddIfSet(fields, "inode", Number(Inode));
        AddIfSet(fields, "limit_nproc", Number(LimitNproc));
        AddIfSet(fields, "limit_nofile", Number(LimitNofile));
        AddIfSet(fields, "server_ips", ServerIps);
        AddIfSet(fields, "autossl", AutoSsl ? "1" : null);
        AddIfSet(fields, "backup", Backup ? "on" : null);
        AddIfSet(fields, "timer", Number(TimerHours));

        return new FormUrlEncodedContent(fields);
    }

    /// <summary>Adds a field when it has a value.</summary>
    /// <param name="fields">The fields collected so far.</param>
    /// <param name="name">The field name on the wire.</param>
    /// <param name="value">The value, or <see langword="null"/> to leave the field out.</param>
    private static void AddIfSet(List<KeyValuePair<string, string>> fields, string name, string? value)
    {
        if (value is not null)
        {
            fields.Add(new KeyValuePair<string, string>(name, value));
        }
    }

    /// <summary>Writes a limit as a culture independent number.</summary>
    /// <param name="value">The limit, or <see langword="null"/> when it is not set.</param>
    /// <returns>The digits, or <see langword="null"/> when the limit is not set.</returns>
    private static string? Number(int? value)
    {
        return value?.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>Gives the spelling the panel's API uses for an action.</summary>
    /// <param name="action">The action.</param>
    /// <returns>The value of the <c>action</c> field.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The action is not defined.</exception>
    private static string WireAction(CwpAction action)
    {
        return action switch
        {
            CwpAction.Add => "add",
            CwpAction.Suspend => "susp",
            CwpAction.Unsuspend => "unsp",
            CwpAction.Delete => "del",
            CwpAction.Update => "udp",
            CwpAction.List => "list",
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "The action has no wire spelling."),
        };
    }
}
