using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Domain;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;

/// <summary>
/// Reads the quota and usage figures of an account detail reply: the <c>account_info</c> object under <c>result</c>. The
/// panel reports them in megabytes, and a limit of zero or a non numeric limit means the account is not limited.
/// </summary>
internal static class CwpUsageReader
{
    /// <summary>The number of bytes in a megabyte as the panel counts them.</summary>
    private const long BytesPerMegabyte = 1024 * 1024;

    /// <summary>Reads the figures of an account detail body.</summary>
    /// <param name="raw">The response body.</param>
    /// <returns>The figures, or <see langword="null"/> when the body holds none: a refusal, an error page or a missing account.</returns>
    public static CwpUsage? Read(string raw)
    {
        try
        {
            using var document = JsonDocument.Parse(raw);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty(CwpWireFields.Status, out var status)
                || status.ValueKind != JsonValueKind.String
                || !CwpReplyReader.IsOk(status.GetString())
                || !root.TryGetProperty(CwpWireFields.Result, out var result)
                || result.ValueKind != JsonValueKind.Object
                || !result.TryGetProperty(CwpWireFields.AccountInfo, out var info)
                || info.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            return new CwpUsage(
                Bytes(CwpJson.ReadWholeNumber(info, CwpWireFields.DiskUsed)),
                Limit(CwpJson.ReadWholeNumber(info, CwpWireFields.DiskQuota)),
                Bytes(CwpJson.ReadWholeNumber(info, CwpWireFields.BandwidthUsed)),
                Limit(CwpJson.ReadWholeNumber(info, CwpWireFields.BandwidthQuota)));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Converts megabytes to bytes.</summary>
    /// <param name="megabytes">The figure, or <see langword="null"/> when the panel sent none.</param>
    /// <returns>The bytes, or <see langword="null"/> when there was no figure.</returns>
    private static long? Bytes(long? megabytes)
    {
        return megabytes * BytesPerMegabyte;
    }

    /// <summary>Converts a limit in megabytes to bytes, reading zero as "no limit".</summary>
    /// <param name="megabytes">The limit, or <see langword="null"/> when the panel sent none or a word such as unlimited.</param>
    /// <returns>The bytes, or <see langword="null"/> when the account is not limited.</returns>
    private static long? Limit(long? megabytes)
    {
        return megabytes is > 0 ? Bytes(megabytes) : null;
    }
}
