using System.Text;
using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Hostpanel.Plugins.Cwp.Domain;

/// <summary>The account a panel server is asked to create.</summary>
/// <param name="Domain">The primary domain of the account.</param>
/// <param name="Username">The user name to create; the host chose it and keeps it as the reference.</param>
/// <param name="Password">The initial password. Secret.</param>
/// <param name="Package">The hosting package name.</param>
/// <param name="Email">The contact address of the account.</param>
/// <param name="InodeLimit">The inode limit; 0 means unlimited.</param>
/// <param name="ProcessLimit">The most processes the account may run at once.</param>
/// <param name="OpenFileLimit">The most files the account may hold open at once.</param>
/// <param name="ServerIp">The server address the account is bound to.</param>
/// <param name="AutoSsl">Whether the panel is asked for a free SSL certificate for the domain.</param>
/// <param name="Backup">Whether backup is switched on for the account.</param>
public sealed record CwpNewAccount(
    string Domain,
    string Username,
    string Password,
    string Package,
    string Email,
    int InodeLimit,
    int ProcessLimit,
    int OpenFileLimit,
    string ServerIp,
    bool AutoSsl,
    bool Backup)
{
    /// <summary>Prints the record without its secret member, so the generated <c>ToString</c> never reveals it.</summary>
    /// <param name="builder">The builder the generated <c>ToString</c> is assembling.</param>
    /// <returns>Always <see langword="true"/>: members are written.</returns>
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Domain = ").Append(Domain);
        builder.Append(", Username = ").Append(Username);
        builder.Append(", Password = ").Append(SecretMask.Text);
        builder.Append(", Package = ").Append(Package);
        builder.Append(", Email = ").Append(Email);
        builder.Append(", InodeLimit = ").Append(InodeLimit);
        builder.Append(", ProcessLimit = ").Append(ProcessLimit);
        builder.Append(", OpenFileLimit = ").Append(OpenFileLimit);
        builder.Append(", ServerIp = ").Append(ServerIp);
        builder.Append(", AutoSsl = ").Append(AutoSsl);
        builder.Append(", Backup = ").Append(Backup);
        return true;
    }
}
