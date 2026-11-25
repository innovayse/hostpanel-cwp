using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Domain;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;

/// <summary>
/// Reads the quota and usage figures of an account detail reply: the <c>account_info</c> object under <c>result</c>. The
/// panel reports sizes in megabytes, and a limit of zero or a non numeric limit means the account is not limited (see
/// <see cref="CwpQuota"/>). The domains in use are the entries of the domain list of the reply.
/// </summary>
internal static class CwpUsageReader
{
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
                CwpQuota.Bytes(CwpJson.ReadWholeNumber(info, CwpWireFields.DiskUsed)),
                CwpQuota.ByteLimit(CwpJson.ReadWholeNumber(info, CwpWireFields.DiskQuota)),
                CwpQuota.Bytes(CwpJson.ReadWholeNumber(info, CwpWireFields.BandwidthUsed)),
                CwpQuota.ByteLimit(CwpJson.ReadWholeNumber(info, CwpWireFields.BandwidthQuota)),
                CwpQuota.Count(CwpJson.ReadWholeNumber(info, CwpWireFields.EmailAccountsUsed)),
                CwpQuota.CountLimit(CwpJson.ReadWholeNumber(info, CwpWireFields.EmailAccounts)),
                CwpQuota.Count(CwpJson.ReadWholeNumber(info, CwpWireFields.DatabasesUsed)),
                CwpQuota.CountLimit(CwpJson.ReadWholeNumber(info, CwpWireFields.DatabasesMax)),
                CountDomains(result),
                CwpQuota.CountLimit(CwpJson.ReadWholeNumber(info, CwpWireFields.AddonDomains)));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Counts the domains an account detail lists.</summary>
    /// <param name="result">The <c>result</c> object of the reply.</param>
    /// <returns>The number of entries of the domain list, or <see langword="null"/> when the reply holds no such list.</returns>
    private static int? CountDomains(JsonElement result)
    {
        return result.TryGetProperty(CwpWireFields.Domains, out var domains) && domains.ValueKind == JsonValueKind.Array
            ? domains.GetArrayLength()
            : null;
    }
}
