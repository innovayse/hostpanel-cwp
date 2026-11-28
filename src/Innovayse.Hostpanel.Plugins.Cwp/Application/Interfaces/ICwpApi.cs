using Innovayse.Hostpanel.Plugins.Cwp.Domain;
using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Cwp.Application.Interfaces;

/// <summary>
/// The panel's REST API as the plugin uses it: one method per call, each answering a typed value. The panel answers a
/// refusal with a normal reply, so a refusal is a <see cref="CwpReplyKind"/>, not an exception. An exception means the
/// state of the panel is not known: the request failed, or the answer was not the panel's API.
/// </summary>
public interface ICwpApi
{
    /// <summary>Asks the panel to create an account.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="account">The account to create.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel accepted, refused, said the user does not exist, refused the API key itself, or answered without a verdict.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer came from another host or was over the limit.</exception>
    Task<CwpReplyKind> CreateAccountAsync(CwpConnection connection, CwpNewAccount account, CancellationToken ct);

    /// <summary>Asks the panel to suspend an account.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel accepted, refused, said the user does not exist, refused the API key itself, or answered without a verdict.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer came from another host or was over the limit.</exception>
    Task<CwpReplyKind> SuspendAccountAsync(CwpConnection connection, string username, CancellationToken ct);

    /// <summary>Asks the panel to re-activate a suspended account.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel accepted, refused, said the user does not exist, refused the API key itself, or answered without a verdict.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer came from another host or was over the limit.</exception>
    Task<CwpReplyKind> UnsuspendAccountAsync(CwpConnection connection, string username, CancellationToken ct);

    /// <summary>Asks the panel to delete an account and its data.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel accepted, refused, said the user does not exist, refused the API key itself, or answered without a verdict.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer came from another host or was over the limit.</exception>
    Task<CwpReplyKind> TerminateAccountAsync(CwpConnection connection, string username, CancellationToken ct);

    /// <summary>Asks the panel to set the password of an account.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="newPassword">The new password. Secret.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel accepted, refused, said the user does not exist, refused the API key itself, or answered without a verdict.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer came from another host or was over the limit.</exception>
    Task<CwpReplyKind> ChangePasswordAsync(CwpConnection connection, string username, string newPassword, CancellationToken ct);

    /// <summary>Asks the panel to move an account to another package.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="package">The new package name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel accepted, refused, said the user does not exist, refused the API key itself, or answered without a verdict.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer came from another host or was over the limit.</exception>
    Task<CwpReplyKind> ChangePackageAsync(CwpConnection connection, string username, string package, CancellationToken ct);

    /// <summary>
    /// Asks the panel whether an account exists and in what state: the account list filtered to one user name, searched for
    /// that account. The list is the one call that names the user, the domain, the package, the state and the server address
    /// of an account. Read only.
    /// </summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The account when the list holds it, "not found" when the list answers successfully without it, "access denied" when
    /// the panel refuses the API key, and "unknown" when the panel refused the call for another reason.
    /// </returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty, was not the panel's API or held something that is not a list.</exception>
    Task<CwpAccountLookup> FindAccountAsync(CwpConnection connection, string username, CancellationToken ct);

    /// <summary>Asks the panel for a time limited sign-in address for an account.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The address, nothing when the panel issued no session for exactly this account, a missing account when the panel said the user does not exist, or a refusal of the API key.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    Task<CwpAnswer<string>> CreateSessionUrlAsync(CwpConnection connection, string username, CancellationToken ct);

    /// <summary>
    /// Lists the hosting packages of the server. The panel has no version call, so this read only call is also the check
    /// that the address is reachable and the key is accepted.
    /// </summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The packages, nothing when the panel refused the call, or a refusal of the API key.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty, was not the panel's API or held no list.</exception>
    Task<CwpAnswer<IReadOnlyList<CwpPackage>>> ListPackagesAsync(CwpConnection connection, CancellationToken ct);

    /// <summary>Asks the panel for the quota and usage figures of an account. Read only.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The figures, nothing when the answer holds none (a refusal or a reply without them), a missing account when the panel said the user does not exist, or a refusal of the API key.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    Task<CwpAnswer<CwpUsage>> ReadUsageAsync(CwpConnection connection, string username, CancellationToken ct);

    /// <summary>Asks the panel for every account the key can see. Read only.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The accounts (none for a panel that holds none), nothing when the panel refused the call, or a refusal of the API key.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty, was not the panel's API or held something that is not a list.</exception>
    Task<CwpAnswer<IReadOnlyList<CwpAccountDetail>>> ListAccountsAsync(CwpConnection connection, CancellationToken ct);

    /// <summary>Asks the panel to check that the API key is accepted from the caller's address. Takes no action and needs no permission on the key.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel accepted, refused, said the user does not exist, refused the API key itself, or answered without a verdict.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer came from another host or was over the limit.</exception>
    Task<CwpReplyKind> TestConnectionAsync(CwpConnection connection, CancellationToken ct);
}
