using System.Text.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Domain;
using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;

/// <summary>
/// Reads the reply to the package list call: a list of package entries under <c>msj</c>. An entry without a name is
/// skipped, because a package the plugin cannot name is one an admin cannot pick, and a name the list already holds is
/// listed once. Sizes are megabytes in the reply, and a limit of zero or a non numeric limit means the package has none.
/// </summary>
internal static class CwpPackageListReader
{
    /// <summary>The fixed phrase for a body that is not the panel's list; the body itself is never repeated.</summary>
    private const string NotAList = "The panel answered something that is not its package list.";

    /// <summary>Reads a package list body.</summary>
    /// <param name="raw">The response body.</param>
    /// <returns>The packages, or <see langword="null"/> when the panel refused the call.</returns>
    /// <exception cref="InvalidOperationException">The body is not JSON, or an accepted reply holds no list.</exception>
    public static IReadOnlyList<CwpPackage>? Read(string raw)
    {
        if (CwpReplyReader.ReadKind(raw) == CwpReplyKind.Refused)
        {
            return null;
        }

        using var document = JsonDocument.Parse(raw);
        if (!document.RootElement.TryGetProperty(CwpWireFields.Message, out var payload) || payload.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException(NotAList);
        }

        var packages = new List<CwpPackage>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in payload.EnumerateArray())
        {
            var name = entry.ValueKind == JsonValueKind.Object ? CwpJson.ReadString(entry, CwpWireFields.PackageName) : null;
            if (string.IsNullOrWhiteSpace(name) || !names.Add(name))
            {
                continue;
            }

            packages.Add(new CwpPackage(
                name,
                CwpQuota.ByteLimit(CwpJson.ReadWholeNumber(entry, CwpWireFields.PackageDiskQuota)),
                CwpQuota.ByteLimit(CwpJson.ReadWholeNumber(entry, CwpWireFields.BandwidthQuota)),
                CwpQuota.CountLimit(CwpJson.ReadWholeNumber(entry, CwpWireFields.EmailAccounts)),
                CwpQuota.CountLimit(CwpJson.ReadWholeNumber(entry, CwpWireFields.PackageDatabases)),
                CwpQuota.CountLimit(CwpJson.ReadWholeNumber(entry, CwpWireFields.AddonDomains))));
        }

        return packages;
    }
}
