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
    /// <returns>Whether the panel accepted or refused.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty or was not the panel's API.</exception>
    Task<CwpReplyKind> CreateAccountAsync(CwpConnection connection, CwpNewAccount account, CancellationToken ct);

    /// <summary>Asks the panel to suspend an account.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel accepted or refused.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty or was not the panel's API.</exception>
    Task<CwpReplyKind> SuspendAccountAsync(CwpConnection connection, string username, CancellationToken ct);

    /// <summary>Asks the panel to re-activate a suspended account.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel accepted or refused.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty or was not the panel's API.</exception>
    Task<CwpReplyKind> UnsuspendAccountAsync(CwpConnection connection, string username, CancellationToken ct);

    /// <summary>Asks the panel to delete an account and its data.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel accepted or refused.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty or was not the panel's API.</exception>
    Task<CwpReplyKind> TerminateAccountAsync(CwpConnection connection, string username, CancellationToken ct);

    /// <summary>Asks the panel to set the password of an account.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="newPassword">The new password. Secret.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel accepted or refused.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty or was not the panel's API.</exception>
    Task<CwpReplyKind> ChangePasswordAsync(CwpConnection connection, string username, string newPassword, CancellationToken ct);

    /// <summary>Asks the panel to move an account to another package.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="package">The new package name.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel accepted or refused.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty or was not the panel's API.</exception>
    Task<CwpReplyKind> ChangePackageAsync(CwpConnection connection, string username, string package, CancellationToken ct);

    /// <summary>Asks the panel whether an account exists and in what state. Read only.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The account when the panel reports it, "not found" when the panel answers successfully without it, and "unknown"
    /// for any answer that cannot be relied on.
    /// </returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    Task<CwpAccountLookup> FindAccountAsync(CwpConnection connection, string username, CancellationToken ct);

    /// <summary>Asks the panel for a time limited sign-in address for an account.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The address, or <see langword="null"/> when the panel issued no session for exactly this account.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    Task<string?> CreateSessionUrlAsync(CwpConnection connection, string username, CancellationToken ct);

    /// <summary>
    /// Lists the hosting packages of the server. The panel has no version call, so this read only call is also the check
    /// that the address is reachable and the key is accepted.
    /// </summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The packages, or <see langword="null"/> when the panel refused the call, which is also how it answers a key it does not accept.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty, was not the panel's API or held no list.</exception>
    Task<IReadOnlyList<CwpPackage>?> ListPackagesAsync(CwpConnection connection, CancellationToken ct);

    /// <summary>Asks the panel for the quota and usage figures of an account. Read only.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The figures, or <see langword="null"/> when the answer holds none: a refusal, a missing account or a reply without them.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    Task<CwpUsage?> ReadUsageAsync(CwpConnection connection, string username, CancellationToken ct);

    /// <summary>Asks the panel for every account the key can see. Read only.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The accounts, or <see langword="null"/> when the panel refused the call.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty, was not the panel's API or held no list.</exception>
    Task<IReadOnlyList<CwpAccountDetail>?> ListAccountsAsync(CwpConnection connection, CancellationToken ct);

    /// <summary>
    /// Asks the panel for the account list filtered to one user name and picks that account, with the server address the
    /// list carries and the account detail does not. Read only.
    /// </summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The account when the list holds it, "not found" when the list answers successfully without it, and
    /// <see langword="null"/> when the panel refused the call.
    /// </returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty, was not the panel's API or held no list.</exception>
    Task<CwpAccountLookup?> ReadAccountAsync(CwpConnection connection, string username, CancellationToken ct);
}
