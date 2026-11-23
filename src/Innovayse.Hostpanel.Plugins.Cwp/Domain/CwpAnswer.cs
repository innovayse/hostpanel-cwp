namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>
/// What a read of the panel answered: a value, nothing usable, or a refusal of the API key itself. A refused key is a value
/// of its own so a caller stops at the first call instead of asking the panel again.
/// </summary>
/// <typeparam name="T">The kind of value the read returns.</typeparam>
public sealed record CwpAnswer<T>
    where T : class
{
    /// <summary>Initializes a new instance of the <see cref="CwpAnswer{T}"/> class; use <see cref="Of"/> or <see cref="Denied"/>.</summary>
    /// <param name="accessDenied">Whether the panel refused the API key.</param>
    /// <param name="value">The value, or <see langword="null"/>.</param>
    private CwpAnswer(bool accessDenied, T? value)
    {
        AccessDenied = accessDenied;
        Value = value;
    }

    /// <summary>Gets the answer for a reply in which the panel refused the API key.</summary>
    public static CwpAnswer<T> Denied { get; } = new(true, null);

    /// <summary>Gets a value indicating whether the panel refused the API key.</summary>
    public bool AccessDenied { get; }

    /// <summary>
    /// Gets the value, or <see langword="null"/> when the panel refused the call for another reason or the answer holds none.
    /// Always <see langword="null"/> when <see cref="AccessDenied"/> is <see langword="true"/>.
    /// </summary>
    public T? Value { get; }

    /// <summary>Builds the answer for a read the panel did not refuse the key for.</summary>
    /// <param name="value">The value, or <see langword="null"/> when the answer holds none.</param>
    /// <returns>The answer.</returns>
    public static CwpAnswer<T> Of(T? value)
    {
        return new CwpAnswer<T>(false, value);
    }
}
