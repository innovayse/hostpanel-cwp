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
/// neither is written to a log. The exceptions are a refusal of the API key and an account action answered without a
/// verdict: the sentence says why, and it is logged shortened and with the key masked.
/// </remarks>
internal sealed class CwpApiClient : ICwpApi
{
    /// <summary>The largest answer the plugin reads, in bytes; a list of sessions stays well below it.</summary>
    private const int MaxBodyBytes = 8 * 1024 * 1024;

    /// <summary>How long the panel may take to answer an ordinary call, and then to send the body.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long the panel may take to answer a create. It sets up the home directory, the web server, mail and the certificate
    /// before it answers, which regularly takes longer than an ordinary call. Shorter than the 120 seconds the host allows a
    /// create, so the plugin's own fault reaches the host.
    /// </summary>
    private static readonly TimeSpan CreateTimeout = TimeSpan.FromSeconds(110);

    /// <summary>
    /// How many hours a sign-in session stays valid. The panel counts the timer in hours and keeps a session for 15 hours when
    /// none is sent, so one hour is the shortest it can be asked for. The link is handed to the client at once.
    /// </summary>
    private const int SessionTimerHours = 1;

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
                AutoSsl = account.AutoSsl,
                Backup = account.Backup,
            },
            ct,
            CreateTimeout);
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
    /// <remarks>
    /// The user name is only a filter the panel may apply. The answer is searched for the account anyway, ignoring case, so a
    /// panel that returns every account still gives the right one.
    /// </remarks>
    public async Task<CwpAccountLookup> FindAccountAsync(CwpConnection connection, string username, CancellationToken ct)
    {
        var answer = await ReadAccountListAsync(connection, username, ct);
        if (answer.AccessDenied)
        {
            return CwpAccountLookup.AccessDenied;
        }

        if (answer.Value is null)
        {
            return CwpAccountLookup.Unknown;
        }

        var account = answer.Value.FirstOrDefault(entry => string.Equals(entry.User, username, StringComparison.OrdinalIgnoreCase));
        var lookup = account is null ? CwpAccountLookup.NotFound : CwpAccountLookup.Found(account);

        _logger.LogDebug("CWP account lookup answered {Outcome}.", lookup.Outcome);
        return lookup;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The session route, not an auto login route: the panel serves no such route and answers its login form for it. This
    /// call also breaks the shape every other call returns, so it has its own reader.
    /// </remarks>
    public async Task<CwpAnswer<string>> CreateSessionUrlAsync(CwpConnection connection, string username, CancellationToken ct)
    {
        var reply = await PostAsync(
            connection,
            CwpEndpoints.UserSession,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.List, User = username, TimerHours = SessionTimerHours },
            ct);
        var answer = Read(reply, body => CwpSessionReader.ReadUrl(body, username));

        // A missing account is an answer the caller reports as not found, so it is not a fault to warn about.
        if (answer.Value is null && !answer.AccessDenied && !answer.AccountMissing)
        {
            // A session body holds live sign-in tokens, possibly for other accounts, so only its size is logged, with the sentence
            // of an error reply, shortened and with the key masked: it is what tells an operator why no session was issued.
            _logger.LogWarning(
                "CWP issued no session for the account; body length {Length}: {PanelMessage}",
                reply.Body.Length,
                CwpReplyReader.ReadErrorExcerpt(reply.Body, connection.ApiKey));
        }

        return answer;
    }

    /// <inheritdoc/>
    public async Task<CwpAnswer<IReadOnlyList<CwpPackage>>> ListPackagesAsync(CwpConnection connection, CancellationToken ct)
    {
        var reply = await PostAsync(
            connection,
            CwpEndpoints.Packages,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.List },
            ct);
        var answer = Read(reply, CwpPackageListReader.Read);

        if (!answer.AccessDenied)
        {
            _logger.LogDebug("CWP package list answered {Count} packages.", answer.Value?.Count);
        }

        return answer;
    }

    /// <inheritdoc/>
    public async Task<CwpAnswer<CwpUsage>> ReadUsageAsync(CwpConnection connection, string username, CancellationToken ct)
    {
        var reply = await PostAsync(
            connection,
            CwpEndpoints.AccountDetail,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.List, User = username },
            ct);
        return Read(reply, CwpUsageReader.Read);
    }

    /// <inheritdoc/>
    public Task<CwpReplyKind> TestConnectionAsync(CwpConnection connection, CancellationToken ct)
    {
        return SendAsync(connection, CwpEndpoints.TestConnection, new CwpAccountForm { Key = connection.ApiKey }, ct);
    }

    /// <inheritdoc/>
    public Task<CwpAnswer<IReadOnlyList<CwpAccountDetail>>> ListAccountsAsync(CwpConnection connection, CancellationToken ct)
    {
        return ReadAccountListAsync(connection, null, ct);
    }

    /// <summary>Posts the account list call, optionally filtered to one user name, and reads the list.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name to filter by, or <see langword="null"/> for every account.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The accounts (none for a panel that holds none), nothing when the panel refused the call, or a refusal of the API key.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty, was not the panel's API or held something that is not a list.</exception>
    private async Task<CwpAnswer<IReadOnlyList<CwpAccountDetail>>> ReadAccountListAsync(
        CwpConnection connection,
        string? username,
        CancellationToken ct)
    {
        var reply = await PostAsync(
            connection,
            CwpEndpoints.Account,
            new CwpAccountForm { Key = connection.ApiKey, Action = CwpAction.List, User = username },
            ct);

        if (!reply.AccessRefused && !CwpAccountListReader.IsRecognised(reply.Body))
        {
            // Logged before the body is read, so a reply that cannot be read at all is explained too: the panel's sentence, short
            // and with the key masked, is what tells an operator what the panel sent in place of the list. The documented empty
            // reply is recognised by the reader and never gets here, because an empty server is normal and not a warning.
            _logger.LogWarning(
                "CWP answered the account list with something that is not a list; body length {Length}: {PanelMessage}",
                reply.Body.Length,
                CwpReplyReader.ReadSentenceExcerpt(reply.Body, connection.ApiKey));
        }

        var answer = Read(reply, CwpAccountListReader.Read);

        if (!answer.AccessDenied)
        {
            _logger.LogDebug("CWP account list answered {Count} accounts.", answer.Value?.Count);
        }

        return answer;
    }

    /// <summary>
    /// Reads the body of a reply, unless the panel refused the API key or said that the user does not exist, which are answers
    /// of their own.
    /// </summary>
    /// <typeparam name="T">The kind of value the reader returns.</typeparam>
    /// <param name="reply">The reply of the panel.</param>
    /// <param name="read">The reader of the body.</param>
    /// <returns>A refusal of the key, a missing account, or what the reader made of the body.</returns>
    private static CwpAnswer<T> Read<T>(CwpReply reply, Func<string, T?> read)
        where T : class
    {
        if (reply.AccessRefused)
        {
            return CwpAnswer<T>.Denied;
        }

        return reply.AccountMissing ? CwpAnswer<T>.Missing : CwpAnswer<T>.Of(read(reply.Body));
    }

    /// <summary>Posts a form and reads the verdict of the answer.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="path">The path of the endpoint, appended to the API address.</param>
    /// <param name="form">The form fields.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="answerTimeout">How long the panel may take to answer, or <see langword="null"/> for <see cref="RequestTimeout"/>.</param>
    /// <returns>Whether the panel accepted, refused, or refused the API key itself.</returns>
    /// <exception cref="HttpRequestException">The request failed or the panel answered an error status.</exception>
    /// <exception cref="InvalidOperationException">The answer was empty or was not the panel's API.</exception>
    private async Task<CwpReplyKind> SendAsync(
        CwpConnection connection,
        string path,
        CwpAccountForm form,
        CancellationToken ct,
        TimeSpan? answerTimeout = null)
    {
        var reply = await PostAsync(connection, path, form, ct, answerTimeout);
        if (reply.AccessRefused)
        {
            // Already logged once by PostAsync, with the panel's message.
            return CwpReplyKind.AccessDenied;
        }

        CwpReplyKind kind;
        try
        {
            kind = reply.AccountMissing ? CwpReplyKind.AccountMissing : CwpReplyReader.ReadKind(reply.Body);
        }
        catch (InvalidOperationException)
        {
            // The panel runs the action before it answers, and a delete answers in no form the plugin knows even though it
            // did the work. The caller settles such an answer against what the panel holds, so it is not a fault here; the
            // size and the panel's sentence, when it sent one, tell an operator what came instead of a verdict.
            _logger.LogWarning(
                "CWP {Path} answered without a verdict; body length {Length}: {PanelMessage}",
                path,
                reply.Body.Length,
                CwpReplyReader.ReadSentenceExcerpt(reply.Body, connection.ApiKey));
            return CwpReplyKind.Unreadable;
        }

        _logger.LogDebug("CWP {Path} answered {Kind}.", path, kind);
        return kind;
    }

    /// <summary>
    /// Posts a form on a client from the transport and reads the answer. A refusal of the API key itself, HTTP 401 or 403 or
    /// the panel's own error reply about the key, is an answer, not a fault, and is logged with the panel's short sentence.
    /// </summary>
    /// <param name="connection">Where and how to reach the panel; its server decides how a certificate is treated.</param>
    /// <param name="path">The path of the endpoint, appended to the API address; the address is never logged.</param>
    /// <param name="form">The form fields.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <param name="answerTimeout">How long the panel may take to answer, or <see langword="null"/> for <see cref="RequestTimeout"/>.</param>
    /// <returns>The response body, and whether the panel refused the key.</returns>
    /// <exception cref="HttpRequestException">The request failed, timed out or the panel answered an error.</exception>
    /// <exception cref="InvalidOperationException">The answer came from another host or was over the limit.</exception>
    private async Task<CwpReply> PostAsync(
        CwpConnection connection,
        string path,
        CwpAccountForm form,
        CancellationToken ct,
        TimeSpan? answerTimeout = null)
    {
        // The client is not disposed: the host owns the connection pool behind it. It is asked for with the server, so
        // the operator's "accept a self signed certificate" setting applies to this panel.
        var client = _transport.CreateClient(connection.Server);
        var address = new Uri(connection.ApiUrl + path);
        using var content = form.ToFormContent();
        using var request = new HttpRequestMessage(HttpMethod.Post, address) { Content = content };
        try
        {
            using var response = await _http.SendAsync(client, request, answerTimeout ?? RequestTimeout, ct);
            PluginHttp.EnsureFinalHost(response, address);
            if (!CwpReplyReader.IsAccessStatus(response.StatusCode))
            {
                response.EnsureSuccessStatusCode();
            }

            var bytes = await _http.ReadBoundedAsync(response, MaxBodyBytes, RequestTimeout, ct);
            var body = Encoding.UTF8.GetString(bytes);
            if (!CwpReplyReader.TryReadAccessRefusal(response.StatusCode, body, connection.ApiKey, out var excerpt))
            {
                return new CwpReply(body, false, CwpReplyReader.IsAccountMissing(body));
            }

            // The panel's sentence is logged only here, only for a refused key, shortened and without the key: it is the one
            // thing that tells an operator the key was refused rather than the account state being unknown.
            _logger.LogWarning(
                "CWP server {ServerId} refused the API key on {Endpoint} (HTTP {Status}): {PanelMessage}",
                connection.Server.ServerId,
                path,
                (int)response.StatusCode,
                excerpt);
            return new CwpReply(body, true, false);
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
