namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;

/// <summary>
/// The one place the panel's quota figures are turned into the units the host uses. The panel counts sizes in megabytes and
/// reads a limit of zero as "no limit"; a figure that does not fit the target type is dropped instead of wrapping.
/// </summary>
internal static class CwpQuota
{
    /// <summary>The number of bytes in a megabyte as the panel counts them.</summary>
    private const long BytesPerMegabyte = 1024 * 1024;

    /// <summary>Converts megabytes to bytes.</summary>
    /// <param name="megabytes">The figure, or <see langword="null"/> when the panel sent none.</param>
    /// <returns>The bytes, or <see langword="null"/> when there was no figure or it is too large to hold in bytes.</returns>
    public static long? Bytes(long? megabytes)
    {
        return megabytes <= long.MaxValue / BytesPerMegabyte ? megabytes * BytesPerMegabyte : null;
    }

    /// <summary>Converts a size limit in megabytes to bytes, reading zero as "no limit".</summary>
    /// <param name="megabytes">The limit, or <see langword="null"/> when the panel sent none or a word such as unlimited.</param>
    /// <returns>The bytes, or <see langword="null"/> when the account is not limited.</returns>
    public static long? ByteLimit(long? megabytes)
    {
        return megabytes is > 0 ? Bytes(megabytes) : null;
    }

    /// <summary>Narrows a count figure to the size the host uses.</summary>
    /// <param name="count">The figure, or <see langword="null"/> when the panel sent none.</param>
    /// <returns>The count, or <see langword="null"/> when there was no figure or it does not fit.</returns>
    public static int? Count(long? count)
    {
        return count <= int.MaxValue ? (int?)count : null;
    }

    /// <summary>Narrows a count limit to the size the host uses, reading zero as "no limit".</summary>
    /// <param name="count">The limit, or <see langword="null"/> when the panel sent none or a word such as unlimited.</param>
    /// <returns>The limit, or <see langword="null"/> when the account is not limited.</returns>
    public static int? CountLimit(long? count)
    {
        return count is > 0 ? Count(count) : null;
    }
}
