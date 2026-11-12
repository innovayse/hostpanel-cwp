using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;
using Hostpanel.Sdk.Plugins.Provisioning;

namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>Where and how the plugin reaches one panel server.</summary>
/// <param name="ApiUrl">The base address of the panel's API including the port, for example <c>https://cwp.example.com:2304</c>.</param>
/// <param name="ApiKey">The API key of the server. Secret.</param>
/// <param name="UserPanelUrl">
/// The base address of the panel's sign-in page for account owners, for example <c>https://cwp.example.com:2083</c>. It is
/// a different port from <paramref name="ApiUrl"/> and is a plain login page, never a sign-in link.
/// </param>
/// <param name="Server">
/// The server the host saved. The transport needs it to create the client for this one server, so the operator's
/// self signed certificate setting applies. It is not printed.
/// </param>
public sealed record CwpConnection(string ApiUrl, string ApiKey, string UserPanelUrl, PanelServerConnection Server)
{
    /// <summary>Prints the record without its secret member, so the generated <c>ToString</c> never reveals it.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("ApiUrl = ").Append(ApiUrl);
        builder.Append(", ApiKey = ").Append(SecretMask.Text);
        builder.Append(", UserPanelUrl = ").Append(UserPanelUrl);
        return true;
    }
}
