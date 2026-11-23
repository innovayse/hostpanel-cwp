using System.Text;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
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
    /// <summary>The largest answer the plugin reads, in bytes; a list of sessions stays well below it.</summary>
    private const int MaxBodyBytes = 8 * 1024 * 1024;

    /// <summary>How long one call may take, from the first byte sent to the last byte of the answer read.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The host's transport; it hands out a fresh client for each call.</summary>
    private readonly IPanelTransport _transport;

    /// <summary>Sends the requests and reads the answers with a deadline, a size limit and one kind of fault.</summary>
    private readonly PluginHttp _http;

    /// <summary>Structured logger for the outcome of each call.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="CwpApiClient"/> class.</summary>
    /// <param name="transport">The host's transport.</param>
    /// <param name="http">Sends the requests and reads the answers with a deadline and a size limit.</param>
    /// <param name="logger">Logger for the outcome of each call.</param>
    public CwpApiClient(IPanelTransport transport, PluginHttp http, ILogger logger)
    {
        _transport = transport;
        _http = http;
        _logger = logger;
    }

    /// <inheritdoc/>
    public Task<CwpReplyKind> CreateAccountAsync(CwpConnection connection, CwpNewAccount account, CancellationToken ct)
    {
        return SendAsync(
            connection,
            CwpEndpoints.Account,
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
            connection,
            CwpEndpoints.Account,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.Suspend, User = username },
            ct);
    }

    /// <inheritdoc/>
    public Task<CwpReplyKind> UnsuspendAccountAsync(CwpConnection connection, string username, CancellationToken ct)
    {
        return SendAsync(
            connection,
            CwpEndpoints.Account,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.Unsuspend, User = username },
            ct);
    }

    /// <inheritdoc/>
    public Task<CwpReplyKind> TerminateAccountAsync(CwpConnection connection, string username, CancellationToken ct)
    {
        return SendAsync(
            connection,
            CwpEndpoints.Account,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.Delete, User = username },
            ct);
    }

    /// <inheritdoc/>
    public Task<CwpReplyKind> ChangePasswordAsync(CwpConnection connection, string username, string newPassword, CancellationToken ct)
    {
        return SendAsync(
            connection,
            CwpEndpoints.ChangePassword,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.Update, User = username, Pass = newPassword },
            ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The account update route, not the package change route: the panel documents the latter as taking a package id and
    /// answering an error for a name, while an update takes the name the host holds and needs no other field.
    /// </remarks>
    public Task<CwpReplyKind> ChangePackageAsync(CwpConnection connection, string username, string package, CancellationToken ct)
    {
        return SendAsync(
            connection,
            CwpEndpoints.Account,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.Update, User = username, Package = package },
            ct);
    }

    /// <inheritdoc/>
    public async Task<CwpAccountLookup> FindAccountAsync(CwpConnection connection, string username, CancellationToken ct)
    {
        var raw = await PostAsync(
            connection,
            CwpEndpoints.AccountDetail,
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
            connection,
            CwpEndpoints.UserSession,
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
    public async Task<IReadOnlyList<CwpPackage>?> ListPackagesAsync(CwpConnection connection, CancellationToken ct)
    {
        var raw = await PostAsync(
            connection,
            CwpEndpoints.Packages,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.List },
            ct);
        var packages = CwpPackageListReader.Read(raw);

        _logger.LogDebug("CWP package list answered {Count} packages.", packages?.Count);
        return packages;
    }

    /// <inheritdoc/>
    public async Task<CwpUsage?> ReadUsageAsync(CwpConnection connection, string username, CancellationToken ct)
    {
        var raw = await PostAsync(
            connection,
            CwpEndpoints.AccountDetail,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.List, User = username },
            ct);
        return CwpUsageReader.Read(raw);
    }

    /// <inheritdoc/>
    public Task<IReadOnlyList<CwpAccountDetail>?> ListAccountsAsync(CwpConnection connection, CancellationToken ct)
    {
        return ReadAccountListAsync(connection, null, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The user name is only a filter the panel may apply. The answer is searched for the account anyway, ignoring case like
    /// the account detail lookup does, so a panel that returns every account still gives the right one.
    /// </remarks>
    public async Task<CwpAccountLookup?> ReadAccountAsync(CwpConnection connection, string username, CancellationToken ct)
    {
        var accounts = await ReadAccountListAsync(connection, username, ct);
        if (accounts is null)
        {
            return null;
        }

        var account = accounts.FirstOrDefault(entry => string.Equals(entry.User, username, StringComparison.OrdinalIgnoreCase));
        return account is null ? CwpAccountLookup.NotFound : CwpAccountLookup.Found(account);
    }

    /// <summary>Posts the account list call, optionally filtered to one user name, and reads the list.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name to filter by, or <see langword="null"/> for every account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The accounts, or <see langword="null"/> when the panel refused the call.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty, was not the panel's API or held no list.</exception>
    private async Task<IReadOnlyList<CwpAccountDetail>?> ReadAccountListAsync(
        CwpConnection connection,
        string? username,
        CancellationToken ct)
    {
        var raw = await PostAsync(
            connection,
            CwpEndpoints.Account,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.List, User = username },
            ct);
        var accounts = CwpAccountListReader.Read(raw);

        _logger.LogDebug("CWP account list answered {Count} accounts.", accounts?.Count);
        return accounts;
    }

    /// <summary>Posts a form and reads the verdict of the answer.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="path">The path of the endpoint, appended to the API address.</param>
    /// <param name="form">The form fields.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Whether the panel accepted or refused.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty or was not the panel's API.</exception>
    private async Task<CwpReplyKind> SendAsync(
        CwpConnection connection,
        string path,
        CwpAccountForm form,
        CancellationToken ct)
    {
        var raw = await PostAsync(connection, path, form, ct);
        var kind = CwpReplyReader.ReadKind(raw);

        _logger.LogDebug("CWP {Action} answered {Kind}.", form.Action, kind);
        return kind;
    }

    /// <summary>Posts a form on a client from the transport and reads the body of the answer.</summary>
    /// <param name="connection">Where and how to reach the panel; its server decides how a certificate is treated.</param>
    /// <param name="path">The path of the endpoint, appended to the API address; the address is never logged.</param>
    /// <param name="form">The form fields.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The response body.</returns>
    /// <exception cref="HttpRequestException">The request failed, timed out or the panel answered an error.</exception>
    /// <exception cref="InvalidOperationException">The answer came from another host or was over the limit.</exception>
    private async Task<string> PostAsync(
        CwpConnection connection,
        string path,
        CwpAccountForm form,
        CancellationToken ct)
    {
        // The client is not disposed: the host owns the connection pool behind it. It is asked for with the server, so
        // the operator's "accept a self signed certificate" setting applies to this panel.
        var client = _transport.CreateClient(connection.Server);
        var address = new Uri(connection.ApiUrl + path);
        using var content = form.ToFormContent();
        using var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = content };
        try
        {
            using var response = await _http.SendAsync(client, request, RequestTimeout, ct);
            PluginHttp.EnsureFinalHost(response, address);
            response.EnsureSuccessStatusCode();

            var bytes = await _http.ReadBoundedAsync(response, MaxBodyBytes, RequestTimeout, ct);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (PluginHttpException ex)
        {
            throw Failure(ex);
        }
    }

    /// <summary>
    /// Turns a fault <see cref="PluginHttp"/> reported into the exception the port documents. The fault is dropped and
    /// only its fixed message is kept, because it holds no address, query or header.
    /// </summary>
    /// <param name="fault">The fault.</param>
    /// <returns>An <see cref="HttpRequestException"/> for a request that did not complete, otherwise an
    /// <see cref="InvalidOperationException"/> for an answer that is not the panel's.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The fault is not a known kind.</exception>
    private static Exception Failure(PluginHttpException fault)
    {
        return fault.Fault switch
        {
            PluginHttpFault.Transport or PluginHttpFault.TimedOut => new HttpRequestException(fault.Message),
            PluginHttpFault.TooLarge or PluginHttpFault.UnexpectedHost => new InvalidOperationException(fault.Message),
            _ => throw new ArgumentOutOfRangeException(nameof(fault), fault.Fault, "Unknown plugin HTTP fault."),
        };
    }
}
