namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>
/// What a read of the panel answered: a value, nothing usable, a refusal of the API key itself, or the panel's word that the
/// account does not exist. A refused key is a value of its own so a caller stops at the first call instead of asking the panel
/// again, and a missing account is one so a caller does not look for the account elsewhere.
/// </summary>
/// <typeparam name="T">The kind of value the read returns.</typeparam>
public sealed record CwpAnswer<T>
    where T : class
{
    /// <summary>Initializes a new instance of the <see cref="CwpAnswer{T}"/> class; use <see cref="Of"/>, <see cref="Denied"/> or <see cref="Missing"/>.</summary>
    /// <param name="accessDenied">Whether the panel refused the API key.</param>
    /// <param name="accountMissing">Whether the panel answered that the user does not exist.</param>
    /// <param name="value">The value, or <see langword="null"/>.</param>
    private CwpAnswer(bool accessDenied, bool accountMissing, T? value)
    {
        AccessDenied = accessDenied;
        AccountMissing = accountMissing;
        Value = value;
    }

    /// <summary>Gets the answer for a reply in which the panel refused the API key.</summary>
    public static CwpAnswer<T> Denied { get; } = new(true, false, null);

    /// <summary>Gets the answer for a reply in which the panel said that the user does not exist.</summary>
    public static CwpAnswer<T> Missing { get; } = new(false, true, null);

    /// <summary>Gets a value indicating whether the panel refused the API key.</summary>
    public bool AccessDenied { get; }

    /// <summary>Gets a value indicating whether the panel answered that the user does not exist.</summary>
    public bool AccountMissing { get; }

    /// <summary>
    /// Gets the value, or <see langword="null"/> when the panel refused the call for another reason or the answer holds none.
    /// Always <see langword="null"/> when <see cref="AccessDenied"/> or <see cref="AccountMissing"/> is <see langword="true"/>.
    /// </summary>
    public T? Value { get; }

    /// <summary>Builds the answer for a read the panel neither refused the key for nor reported the account missing for.</summary>
    /// <param name="value">The value, or <see langword="null"/> when the answer holds none.</param>
    /// <returns>The answer.</returns>
    public static CwpAnswer<T> Of(T? value)
    {
        return new CwpAnswer<T>(false, false, value);
    }
}
