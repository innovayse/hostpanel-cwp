using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Cwp.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Cwp.Domain;
using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Enums;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure;

/// <summary>
/// The panel's REST API over the host's transport. Every call is a form encoded POST on a client from
/// <see cref="IPanelTransport"/>, so the host's address guard, timeouts and no retry rule apply. A retry is the plugin's
/// decision, made through the idempotency its operations promise.
/// </summary>
/// <remarks>
/// Logs carry action names and sizes only. The panel's own sentence and the request addresses can echo account data, so
/// neither is written to a log.
/// </remarks>
internal sealed class CwpApiClient : ICwpApi
{
    /// <summary>The host's transport; it hands out a fresh client for each call.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>Structured logger for the outcome of each call.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="CwpApiClient"/> class.</summary>
    /// <param name="transport">The host's transport.</param>
    /// <param name="logger">Logger for the outcome of each call.</param>
    public CwpApiClient(IPanelTransport transport, ILogger logger)
    {
        _transport = transport;
        _logger = logger;
    }

    /// <inheritdoc/>
    public Task<CwpReplyKind> CreateAccountAsync(CwpConnection connection, CwpNewAccount account, CancellationToken ct)
    {
        return SendAsync(
            connection.ApiUrl + CwpEndpoints.Account,
            new CwpAccountForm
            {
                Key = connection.ApiKey,
                Action = CwpAction.Add,
                Domain = account.Domain,
                User = account.Username,
                Pass = account.Password,
                Package = account.Package,
                Email = account.Email,
                Inode = account.InodeLimit,
                LimitNproc = account.ProcessLimit,
                LimitNofile = account.OpenFileLimit,
                ServerIps = account.ServerIp,
            },
            ct);
    }

    /// <inheritdoc/>
    public Task<CwpReplyKind> SuspendAccountAsync(CwpConnection connection, string username, CancellationToken ct)
    {
        return SendAsync(
            connection.ApiUrl + CwpEndpoints.Account,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.Suspend, User = username },
            ct);
    }

    /// <inheritdoc/>
    public Task<CwpReplyKind> UnsuspendAccountAsync(CwpConnection connection, string username, CancellationToken ct)
    {
        return SendAsync(
            connection.ApiUrl + CwpEndpoints.Account,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.Unsuspend, User = username },
            ct);
    }

    /// <inheritdoc/>
    public Task<CwpReplyKind> TerminateAccountAsync(CwpConnection connection, string username, string email, CancellationToken ct)
    {
        return SendAsync(
            connection.ApiUrl + CwpEndpoints.Account,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.Delete, User = username, Email = email },
            ct);
    }

    /// <inheritdoc/>
    public Task<CwpReplyKind> ChangePasswordAsync(CwpConnection connection, string username, string newPassword, CancellationToken ct)
    {
        return SendAsync(
            connection.ApiUrl + CwpEndpoints.ChangePassword,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.Update, User = username, Pass = newPassword },
            ct);
    }

    /// <inheritdoc/>
    public Task<CwpReplyKind> ChangePackageAsync(
        CwpConnection connection,
        string username,
        string email,
        string package,
        CancellationToken ct)
    {
        return SendAsync(
            connection.ApiUrl + CwpEndpoints.ChangePackage,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.Update, User = username, Email = email, NewPackage = package },
            ct);
    }

    /// <inheritdoc/>
    public async Task<CwpAccountLookup> FindAccountAsync(CwpConnection connection, string username, CancellationToken ct)
    {
        var raw = await PostAsync(
            connection.ApiUrl + CwpEndpoints.AccountDetail,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.List, User = username },
            ct);
        var lookup = CwpAccountLookupReader.Read(raw, username);

        _logger.LogDebug("CWP account lookup answered {Outcome}.", lookup.Outcome);
        return lookup;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The session route, not an auto login route: the panel serves no such route and answers its login form for it. This
    /// call also breaks the shape every other call returns, so it has its own reader.
    /// </remarks>
    public async Task<string?> CreateSessionUrlAsync(CwpConnection connection, string username, CancellationToken ct)
    {
        var raw = await PostAsync(
            connection.ApiUrl + CwpEndpoints.UserSession,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.List, User = username },
            ct);
        var url = CwpSessionReader.ReadUrl(raw, username);
        if (url is null)
        {
            // Only the size is logged: a session body holds live sign-in tokens, possibly for other accounts.
            _logger.LogWarning("CWP issued no session for the account; body length {Length}.", raw.Length);
        }

        return url;
    }

    /// <inheritdoc/>
    public Task<CwpReplyKind> ListPackagesAsync(CwpConnection connection, CancellationToken ct)
    {
        return SendAsync(
            connection.ApiUrl + CwpEndpoints.Packages,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.List },
            ct);
    }

    /// <summary>Posts a form and reads the verdict of the answer.</summary>
    /// <param name="url">The absolute address of the endpoint; never logged.</param>
    /// <param name="form">The form fields.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel accepted or refused.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty or was not the panel's API.</exception>
    private async Task<CwpReplyKind> SendAsync(string url, CwpAccountForm form, CancellationToken ct)
    {
        var raw = await PostAsync(url, form, ct);
        var kind = CwpReplyReader.ReadKind(raw);

        _logger.LogDebug("CWP {Action} answered {Kind}.", form.Action, kind);
        return kind;
    }

    /// <summary>Posts a form on a client from the transport and reads the body of the answer.</summary>
    /// <param name="url">The absolute address of the endpoint; never logged.</param>
    /// <param name="form">The form fields.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The response body.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    private async Task<string> PostAsync(string url, CwpAccountForm form, CancellationToken ct)
    {
        // The client is not disposed: the host owns the connection pool behind it.
        var client = _transport.CreateClient();
        using var content = form.ToFormContent();
        using var response = await client.PostAsync(url, content, ct);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadAsStringAsync(ct);
    }
}
