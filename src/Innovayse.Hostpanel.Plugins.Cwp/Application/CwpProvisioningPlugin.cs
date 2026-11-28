using System.Globalization;
using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;
using Hostpanel.Sdk.Plugins.Results;
using Innovayse.Hostpanel.Plugins.Cwp.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Cwp.Domain;
using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Cwp.Application;

/// <summary>
/// Control Web Panel (CWP) hosting provisioning plugin: the entry point named in <c>plugin.json</c>. It implements the
/// account operations of <see cref="IProvisioningPanelPlugin"/>, the account read, the login details and the package listing against
/// <see cref="ICwpApi"/> and is the one place that composes the Infrastructure client, since the host builds the plugin
/// from its configuration and its transport.
/// </summary>
/// <remarks>
/// A refusal is not always a failure. A retry after a lost answer meets the account the first attempt already made, and a
/// suspend, unsuspend or terminate can find the account already in the wanted state. After a refusal the plugin asks the
/// panel about the account and answers from what it finds. The panel's own sentence is never returned, and it is logged only for a
/// refused API key, shortened and with the key masked. A refused key is answered with the reason
/// <see cref="PanelRefusalReason.AccessDenied"/> without reading the account, and a secret never reaches a result or a log line.
/// </remarks>
public sealed class CwpProvisioningPlugin :
    ProvisioningProviderBase,
    IProvisioningPanelLoginPlugin,
    IProvisioningPanelPackagesPlugin,
    IProvisioningPanelAccountPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "cwp";

    /// <summary>The fixed phrase for a state the panel's answers did not settle; no panel text is repeated.</summary>
    private const string UnknownState = "The state of the account on the panel could not be established.";

    /// <summary>The fixed phrase for a server saved without an API key.</summary>
    private const string NoApiKey = "The server has no API key saved.";

    /// <summary>The most accounts one page of the account list holds.</summary>
    private const int ListPageSize = 50;

    /// <summary>The panel's API as the operations use it.</summary>
    private readonly ICwpApi _api;

    /// <summary>Structured logger.</summary>
    private readonly ILogger<CwpProvisioningPlugin> _logger;

    /// <summary>The clock that stamps the usage figures.</summary>
    private readonly TimeProvider _time;

    /// <summary>Initializes the plugin; the host builds it from its configuration and its transport.</summary>
    /// <param name="configuration">Composed configuration carrying the plugin settings.</param>
    /// <param name="logger">Structured logger, also used by the panel client.</param>
    /// <param name="transport">The host's transport, the only way the plugin reaches a panel.</param>
    public CwpProvisioningPlugin(IConfiguration configuration, ILogger<CwpProvisioningPlugin> logger, IPanelTransport transport)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _time = TimeProvider.System;
        _api = new CwpApiClient(transport, new PluginHttp(_time), logger);
    }

    /// <inheritdoc/>
    public async Task<PanelCreateResult> CreateAccountAsync(PanelCreateAccountContext context, CancellationToken ct)
    {
        // The plugin does not create reseller accounts yet. An ordinary account made in its place would be the wrong kind of
        // account, so a reseller create is refused before any call to the panel.
        if (context.Level == PanelAccountLevel.Reseller)
        {
            _logger.LogWarning("CWP does not create reseller accounts; refused for service {ServiceId}.", context.Service.ServiceId);
            return PanelCreateResult.Refused(PanelRefusalReason.Other);
        }

        var connection = Connect(context.Server);
        if (connection is null)
        {
            return PanelCreateResult.Refused(PanelRefusalReason.Other);
        }

        // The panel demands a contact address and a server address on a create. Neither is invented: a hostname is not an
        // address, and a made up mailbox would receive the panel's mail, so a create without them is refused up front.
        if (string.IsNullOrWhiteSpace(context.Client.Email) || string.IsNullOrWhiteSpace(context.Server.IpAddress))
        {
            _logger.LogWarning("CWP create for service {ServiceId} needs the client's email and the server's IP address.", context.Service.ServiceId);
            return PanelCreateResult.Refused(PanelRefusalReason.Other);
        }

        var account = new CwpNewAccount(
            context.DomainName,
            context.Username,
            context.Password,
            context.Package.Name,
            context.Client.Email,
            CwpAccountDefaults.InodeLimit(GetConfig(CwpConfigKeys.InodeLimit)),
            CwpAccountDefaults.Limit(GetConfig(CwpConfigKeys.ProcessLimit), CwpAccountDefaults.DefaultProcessLimit),
            CwpAccountDefaults.Limit(GetConfig(CwpConfigKeys.OpenFileLimit), CwpAccountDefaults.DefaultOpenFileLimit),
            context.Server.IpAddress,
            CwpAccountDefaults.Switch(GetConfig(CwpConfigKeys.AutoSslOnCreate)),
            CwpAccountDefaults.Switch(GetConfig(CwpConfigKeys.BackupOnCreate)));

        var reply = await _api.CreateAccountAsync(connection, account, ct);
        if (reply == CwpReplyKind.Accepted)
        {
            _logger.LogInformation("CWP account created for service {ServiceId}.", context.Service.ServiceId);
            return PanelCreateResult.Created(context.Username, connection.UserPanelUrl);
        }

        // A refused key stands: the panel would refuse the read of the account just the same.
        if (reply == CwpReplyKind.AccessDenied)
        {
            return PanelCreateResult.Refused(PanelRefusalReason.AccessDenied);
        }

        // The panel refuses a repeat of a create it already did, so a refusal is read against what the panel holds.
        var lookup = await _api.FindAccountAsync(connection, context.Username, ct);
        switch (lookup.Outcome)
        {
            case CwpLookupOutcome.Found:
                _logger.LogInformation("CWP account for service {ServiceId} already exists.", context.Service.ServiceId);
                var existing = lookup.Account!;

                // The reference is the user name the host chose, not the panel's spelling of it, so it stays stable across retries.
                return PanelCreateResult.AlreadyExists(
                    context.Username,
                    existing.ReportedDomain,
                    connection.UserPanelUrl);
            case CwpLookupOutcome.NotFound:
                _logger.LogWarning("CWP create was refused for service {ServiceId}.", context.Service.ServiceId);
                return PanelCreateResult.Refused(PanelRefusalReason.Other);
            case CwpLookupOutcome.AccessDenied:
                return PanelCreateResult.Refused(PanelRefusalReason.AccessDenied);
            default:
                throw new InvalidOperationException(UnknownState);
        }
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> SuspendAccountAsync(PanelSuspendContext context, CancellationToken ct)
    {
        var username = Reference(context.Service);
        if (username is null)
        {
            return PanelActionResult.NotFound();
        }

        var connection = Connect(context.Server);
        if (connection is null)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var reply = await _api.SuspendAccountAsync(connection, username, ct);
        if (reply == CwpReplyKind.Accepted)
        {
            _logger.LogInformation("CWP account suspended for service {ServiceId}.", context.Service.ServiceId);
            return PanelActionResult.Done();
        }

        return await AfterRefusalAsync(
            CwpOperation.Suspend,
            context.Service,
            reply,
            connection,
            username,
            PanelActionResult.NotFound(),
            account => account.Suspended ? PanelActionResult.AlreadyDone() : null,
            ct);
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> UnsuspendAccountAsync(PanelAccountContext context, CancellationToken ct)
    {
        var username = Reference(context.Service);
        if (username is null)
        {
            return PanelActionResult.NotFound();
        }

        var connection = Connect(context.Server);
        if (connection is null)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var reply = await _api.UnsuspendAccountAsync(connection, username, ct);
        if (reply == CwpReplyKind.Accepted)
        {
            _logger.LogInformation("CWP account unsuspended for service {ServiceId}.", context.Service.ServiceId);
            return PanelActionResult.Done();
        }

        return await AfterRefusalAsync(
            CwpOperation.Unsuspend,
            context.Service,
            reply,
            connection,
            username,
            PanelActionResult.NotFound(),
            account => account.Suspended ? null : PanelActionResult.AlreadyDone(),
            ct);
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> TerminateAccountAsync(PanelTerminateContext context, CancellationToken ct)
    {
        var username = Reference(context.Service);
        if (username is null)
        {
            // No account was ever made for this service, so the wanted state, no account, is already reached.
            return PanelActionResult.AlreadyDone();
        }

        var connection = Connect(context.Server);
        if (connection is null)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var reply = await _api.TerminateAccountAsync(connection, username, ct);
        if (reply == CwpReplyKind.Accepted)
        {
            _logger.LogInformation("CWP account terminated for service {ServiceId}.", context.Service.ServiceId);
            return PanelActionResult.Done();
        }

        return await AfterRefusalAsync(CwpOperation.Terminate, context.Service, reply, connection, username, PanelActionResult.AlreadyDone(), _ => null, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A refusal is read against the package the panel reports for the account: an account already on the package is
    /// already applied. A panel that sends no package leaves that undecided, and the refusal then stands.
    /// </remarks>
    public async Task<PanelActionResult> ChangePackageAsync(PanelChangePackageContext context, CancellationToken ct)
    {
        var username = Reference(context.Service);
        if (username is null)
        {
            return PanelActionResult.NotFound();
        }

        var connection = Connect(context.Server);
        if (connection is null)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var reply = await _api.ChangePackageAsync(connection, username, context.Package.Name, ct);
        if (reply == CwpReplyKind.Accepted)
        {
            _logger.LogInformation("CWP package changed for service {ServiceId}.", context.Service.ServiceId);
            return PanelActionResult.Done();
        }

        return await AfterRefusalAsync(
            CwpOperation.ChangePackage,
            context.Service,
            reply,
            connection,
            username,
            PanelActionResult.NotFound(),
            account => string.Equals(account.Package, context.Package.Name, StringComparison.OrdinalIgnoreCase)
                ? PanelActionResult.AlreadyDone()
                : null,
            ct);
    }

    /// <inheritdoc/>
    public async Task<PanelActionResult> ChangePasswordAsync(PanelChangePasswordContext context, CancellationToken ct)
    {
        var username = Reference(context.Service);
        if (username is null)
        {
            return PanelActionResult.NotFound();
        }

        var connection = Connect(context.Server);
        if (connection is null)
        {
            return PanelActionResult.Refused(PanelRefusalReason.Other);
        }

        var reply = await _api.ChangePasswordAsync(connection, username, context.NewPassword, ct);
        if (reply == CwpReplyKind.Accepted)
        {
            _logger.LogInformation("CWP password changed for service {ServiceId}.", context.Service.ServiceId);
            return PanelActionResult.Done();
        }

        return await AfterRefusalAsync(CwpOperation.ChangePassword, context.Service, reply, connection, username, PanelActionResult.NotFound(), _ => null, ct);
    }

    /// <inheritdoc/>
    /// <remarks>The panel binds a session to no address, so <see cref="PanelSsoContext.CallerIp"/> is not used.</remarks>
    public async Task<PanelSsoResult> CreateSsoLinkAsync(PanelSsoContext context, CancellationToken ct)
    {
        var username = Reference(context.Service);
        if (username is null)
        {
            return PanelSsoResult.NotFound();
        }

        var connection = Connect(context.Server);
        if (connection is null)
        {
            return PanelSsoResult.Refused(PanelRefusalReason.Other);
        }

        var session = await _api.CreateSessionUrlAsync(connection, username, ct);

        // A refused key stops here: the client already logged it, and the account read would be refused the same way.
        if (session.AccessDenied)
        {
            return PanelSsoResult.Refused(PanelRefusalReason.AccessDenied);
        }

        // The panel said the user does not exist: the account is not there, whatever the account list would add.
        if (session.AccountMissing)
        {
            return PanelSsoResult.NotFound();
        }

        if (session.Value is { } url)
        {
            // The address is the panel's answer, and a client is sent to it: it is handed over only on the server's own host.
            if (CwpAddress.IsOwnSessionUrl(url, context.Server.Hostname, context.Server.IpAddress))
            {
                return PanelSsoResult.Issued(url);
            }

            _logger.LogWarning("CWP returned a sign-in link on another host for service {ServiceId}.", context.Service.ServiceId);
            return PanelSsoResult.Refused(PanelRefusalReason.Other);
        }

        var lookup = await _api.FindAccountAsync(connection, username, ct);
        switch (lookup.Outcome)
        {
            case CwpLookupOutcome.NotFound:
                return PanelSsoResult.NotFound();
            case CwpLookupOutcome.Found:
                _logger.LogWarning("CWP issued no sign-in link for service {ServiceId}.", context.Service.ServiceId);
                return PanelSsoResult.Refused(PanelRefusalReason.Other);
            case CwpLookupOutcome.AccessDenied:
                return PanelSsoResult.Refused(PanelRefusalReason.AccessDenied);
            default:
                throw new InvalidOperationException(UnknownState);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The figures come from the account detail the panel reports. A reply that holds none is checked against the account:
    /// a missing account is not found, and an account the panel cannot report on leaves the state unknown.
    /// </remarks>
    public async Task<PanelUsageResult> GetUsageAsync(PanelAccountContext context, CancellationToken ct)
    {
        var username = Reference(context.Service);
        if (username is null)
        {
            return PanelUsageResult.NotFound();
        }

        var connection = Connect(context.Server);
        if (connection is null)
        {
            return PanelUsageResult.Refused(PanelRefusalReason.Other);
        }

        var answer = await _api.ReadUsageAsync(connection, username, ct);
        if (answer.AccessDenied)
        {
            return PanelUsageResult.Refused(PanelRefusalReason.AccessDenied);
        }

        if (answer.AccountMissing)
        {
            return PanelUsageResult.NotFound();
        }

        if (answer.Value is { } usage)
        {
            return PanelUsageResult.Read(new PanelUsage(
                usage.DiskUsedBytes,
                usage.DiskLimitBytes,
                usage.BandwidthUsedBytes,
                usage.BandwidthLimitBytes,
                _time.GetUtcNow())
            {
                MailboxesUsed = usage.MailboxesUsed,
                MailboxesLimit = usage.MailboxesLimit,
                DatabasesUsed = usage.DatabasesUsed,
                DatabasesLimit = usage.DatabasesLimit,
                DomainsUsed = usage.DomainsUsed,
                DomainsLimit = usage.DomainsLimit,
            });
        }

        var lookup = await _api.FindAccountAsync(connection, username, ct);
        return lookup.Outcome switch
        {
            CwpLookupOutcome.NotFound => PanelUsageResult.NotFound(),
            CwpLookupOutcome.AccessDenied => PanelUsageResult.Refused(PanelRefusalReason.AccessDenied),
            _ => throw new InvalidOperationException(UnknownState),
        };
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The panel never returns a password, so the details carry none. The client signs in on the sign-in page with the user
    /// name and the password the host set.
    /// </remarks>
    public async Task<ValueResult<PanelLoginDetails, PanelRefusalReason>> GetLoginDetailsAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        var username = Reference(context.Service);
        if (username is null)
        {
            return ValueResult<PanelLoginDetails, PanelRefusalReason>.NotFound();
        }

        var connection = Connect(context.Server);
        if (connection is null)
        {
            return ValueResult<PanelLoginDetails, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
        }

        var lookup = await _api.FindAccountAsync(connection, username, ct);
        switch (lookup.Outcome)
        {
            case CwpLookupOutcome.Found:
                return ValueResult<PanelLoginDetails, PanelRefusalReason>.Done(new PanelLoginDetails(
                    username,
                    null,
                    lookup.Account!.ReportedDomain,
                    context.Server.IpAddress,
                    connection.UserPanelUrl));
            case CwpLookupOutcome.NotFound:
                return ValueResult<PanelLoginDetails, PanelRefusalReason>.NotFound();
            case CwpLookupOutcome.AccessDenied:
                return ValueResult<PanelLoginDetails, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
            default:
                throw new InvalidOperationException(UnknownState);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The limits are the ones the panel reports for a package: disk, traffic, mailboxes, databases and addon domains. The panel
    /// reports no inode limit for a package, so that stays unknown.
    /// </remarks>
    public async Task<ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>> ListPackagesAsync(
        PanelListPackagesContext context,
        CancellationToken ct)
    {
        var connection = Connect(context.Server);
        if (connection is null)
        {
            return ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
        }

        var answer = await _api.ListPackagesAsync(connection, ct);
        if (answer.Value is not { } packages)
        {
            // A refused key was already logged by the client. Any other refusal is logged here: the panel refuses a key it does
            // not accept in this way too, so the listing reports the same cause, like the connection test.
            if (!answer.AccessDenied)
            {
                _logger.LogWarning("CWP refused the package list for server {ServerId}.", context.Server.ServerId);
            }

            return ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
        }

        IReadOnlyList<PanelPackageDetails> details = packages
            .Select(package => new PanelPackageDetails(
                package.Name,
                package.DiskLimitBytes,
                package.BandwidthLimitBytes,
                null,
                package.MailboxesLimit,
                package.DatabasesLimit,
                package.DomainsLimit))
            .ToList();
        return ValueResult<IReadOnlyList<PanelPackageDetails>, PanelRefusalReason>.Done(details);
    }

    /// <inheritdoc/>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(PanelTestConnectionContext context, CancellationToken ct)
    {
        var server = context.Server;
        if (CwpApiKey.Of(server) is null)
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
        }

        try
        {
            var connection = Connect(server);
            if (connection is null)
            {
                return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
            }

            var reply = await _api.TestConnectionAsync(connection, ct);

            // An address that answers something that is not the panel's API is not the panel; the client already logged the answer.
            if (reply == CwpReplyKind.Unreadable)
            {
                return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
            }

            // The panel has no version call, so a connected test reports no version. The count is the length of the account
            // list, left out when the key may not read it or the panel answers it with something that is not a list: the key
            // was already accepted by the test call, so the list cannot turn the test into a failure.
            if (reply == CwpReplyKind.Accepted)
            {
                return PanelConnectionTestResult.Connected(null, await CountAccountsAsync(connection, ct));
            }

            // The panel refuses a wrong key, a disabled key and an address that is not allowed for the key in the same way,
            // so all of them are reported as a failed authentication; the panel's sentence is not read to tell them apart.
            // A refused key was already logged with the server id by the client, so it is not logged twice.
            if (reply != CwpReplyKind.AccessDenied)
            {
                _logger.LogWarning("CWP refused the connection test for server {ServerId}.", server.ServerId);
            }

            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.AuthenticationFailed);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            // The exception type only: its text could name the address, and the panel's own text never reaches the caller.
            _logger.LogWarning("CWP connection test failed for server {ServerId} ({ErrorType}).", server.ServerId, ex.GetType().Name);
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.Unreachable);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The panel answers the whole list at once, so the cursor is the position of the page in that list. Each page asks the
    /// panel again, and an account made between two pages can shift the next one.
    /// </remarks>
    public async Task<PanelAccountListResult> ListAccountsAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        // An empty page would claim the server has no resellers, and the user accounts the panel lists are not resellers.
        if (context.Level == PanelAccountLevel.Reseller)
        {
            _logger.LogWarning("CWP does not list reseller accounts for server {ServerId}.", context.Server.ServerId);
            return PanelAccountListResult.Refused(PanelRefusalReason.Other);
        }

        var connection = Connect(context.Server);
        if (connection is null)
        {
            return PanelAccountListResult.Refused(PanelRefusalReason.Other);
        }

        var answer = await _api.ListAccountsAsync(connection, ct);
        if (answer.AccessDenied)
        {
            return PanelAccountListResult.Refused(PanelRefusalReason.AccessDenied);
        }

        if (answer.Value is not { } accounts)
        {
            _logger.LogWarning("CWP refused the account list for server {ServerId}.", context.Server.ServerId);
            return PanelAccountListResult.Refused(PanelRefusalReason.Other);
        }

        var start = int.TryParse(context.Cursor, NumberStyles.None, CultureInfo.InvariantCulture, out var position) ? position : 0;
        var page = accounts
            .Skip(start)
            .Take(ListPageSize)
            .Select(account => ToPanelAccount(account, account.User, connection))
            .ToList();
        var next = start + page.Count;
        return PanelAccountListResult.Page(page, next < accounts.Count ? next.ToString(CultureInfo.InvariantCulture) : null);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The account comes from the account list filtered to its user name, because only the list carries the server address
    /// the account is bound to. A list the panel refuses is a refusal, with the reason <see cref="PanelRefusalReason.AccessDenied"/> for a refused key, an account the list does not hold is not found.
    /// </remarks>
    public async Task<ValueResult<PanelAccount, PanelRefusalReason>> GetAccountAsync(
        PanelAccountContext context,
        CancellationToken ct)
    {
        var username = Reference(context.Service);
        if (username is null)
        {
            return ValueResult<PanelAccount, PanelRefusalReason>.NotFound();
        }

        var connection = Connect(context.Server);
        if (connection is null)
        {
            return ValueResult<PanelAccount, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
        }

        var lookup = await _api.FindAccountAsync(connection, username, ct);
        switch (lookup.Outcome)
        {
            case CwpLookupOutcome.Found:
                return ValueResult<PanelAccount, PanelRefusalReason>.Done(ToPanelAccount(lookup.Account!, username, connection));
            case CwpLookupOutcome.NotFound:
                return ValueResult<PanelAccount, PanelRefusalReason>.NotFound();
            case CwpLookupOutcome.AccessDenied:
                return ValueResult<PanelAccount, PanelRefusalReason>.Refused(PanelRefusalReason.AccessDenied);
            default:
                _logger.LogWarning("CWP refused the account read for service {ServiceId}.", context.Service.ServiceId);
                return ValueResult<PanelAccount, PanelRefusalReason>.Refused(PanelRefusalReason.Other);
        }
    }

    /// <summary>Counts the accounts for the connection test.</summary>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The number of accounts, or <see langword="null"/> when the panel refused the list or did not answer with one.</returns>
    private async Task<int?> CountAccountsAsync(CwpConnection connection, CancellationToken ct)
    {
        try
        {
            var accounts = await _api.ListAccountsAsync(connection, ct);
            return accounts.Value?.Count;
        }
        catch (InvalidOperationException)
        {
            // An answer that is not a list says nothing against the key, which the package call already proved. The client has
            // already logged what the panel sent, so this does not log it a second time.
            return null;
        }
    }

    /// <summary>Builds the connection to a server from what the host saved for it and the plugin settings.</summary>
    /// <param name="server">The server.</param>
    /// <returns>
    /// The API address, the key and the sign-in page address, or <see langword="null"/> when the saved host name or port of
    /// the server cannot make an address: the caller answers a refusal, as nothing can be sent.
    /// </returns>
    /// <exception cref="InvalidOperationException">The server has no API key saved.</exception>
    private CwpConnection? Connect(PanelServerConnection server)
    {
        var apiKey = CwpApiKey.Of(server);
        if (apiKey is null)
        {
            throw new InvalidOperationException(NoApiKey);
        }

        var userPanelPort = CwpAddress.UserPanelPort(GetConfig(CwpConfigKeys.UserPanelPort));
        try
        {
            return new CwpConnection(
                PanelServerAddress.BaseUrl(server, CwpAddress.DefaultApiPort),
                apiKey,
                PanelServerAddress.BaseUrl(server with { Port = userPanelPort, UseSsl = true }, userPanelPort),
                server);
        }
        catch (ArgumentException)
        {
            // The SDK refuses a host name that is not one and a port outside 1 to 65535. Its message is not logged.
            _logger.LogWarning("CWP server {ServerId} has a saved host name or port that cannot make an address.", server.ServerId);
            return null;
        }
    }

    /// <summary>Maps an account the panel reported to the account the host reads.</summary>
    /// <param name="account">The account as the panel's list reported it.</param>
    /// <param name="reference">The reference to report: the panel's user name for a listing, the one the host asked for for a read, so the reference stays stable whatever case the panel spells the name in.</param>
    /// <param name="connection">The connection that read it, for the sign-in page address.</param>
    /// <returns>The account.</returns>
    private static PanelAccount ToPanelAccount(CwpAccountDetail account, string reference, CwpConnection connection)
    {
        return new PanelAccount(
            reference,
            account.ReportedDomain,
            account.Suspended ? PanelAccountStatus.Suspended : PanelAccountStatus.Active,
            account.Package,
            connection.UserPanelUrl)
        {
            IpAddress = account.IpAddress,
        };
    }

    /// <summary>Reads the user name the host keeps as the reference of a service.</summary>
    /// <param name="service">The service.</param>
    /// <returns>The user name, or <see langword="null"/> when the host has no account for the service.</returns>
    private static string? Reference(PanelService service)
    {
        return string.IsNullOrWhiteSpace(service.ProvisioningRef) ? null : service.ProvisioningRef;
    }

    /// <summary>Settles an action the panel did not accept: a refused key stands, any other refusal is read against what the panel holds.</summary>
    /// <param name="operation">The operation, for the log line.</param>
    /// <param name="service">The service, for the log line.</param>
    /// <param name="reply">The panel's reply to the action, not an acceptance.</param>
    /// <param name="connection">Where and how to reach the panel.</param>
    /// <param name="username">The user name of the account.</param>
    /// <param name="whenAbsent">The answer when the panel holds no such account.</param>
    /// <param name="whenPresent">The answer when the account exists and is already as asked, or <see langword="null"/> when it is not.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>
    /// The answer: a refusal with the reason <see cref="PanelRefusalReason.AccessDenied"/> when the panel refused the key, a
    /// refusal when the account exists and is not as asked.
    /// </returns>
    /// <exception cref="InvalidOperationException">The panel's answers did not settle whether the account exists.</exception>
    private async Task<PanelActionResult> AfterRefusalAsync(
        CwpOperation operation,
        PanelService service,
        CwpReplyKind reply,
        CwpConnection connection,
        string username,
        PanelActionResult whenAbsent,
        Func<CwpAccountDetail, PanelActionResult?> whenPresent,
        CancellationToken ct)
    {
        // A refused key leaves every read of the account refused too, so there is nothing to settle against.
        if (reply == CwpReplyKind.AccessDenied)
        {
            return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
        }

        // The panel said the user does not exist, which is the answer the lookup below would only repeat.
        if (reply == CwpReplyKind.AccountMissing)
        {
            return whenAbsent;
        }

        var lookup = await _api.FindAccountAsync(connection, username, ct);
        switch (lookup.Outcome)
        {
            case CwpLookupOutcome.NotFound:
                return whenAbsent;
            case CwpLookupOutcome.Found:
                var settled = whenPresent(lookup.Account!);
                if (settled is not null)
                {
                    _logger.LogInformation("CWP {Operation} for service {ServiceId} was already applied.", operation, service.ServiceId);
                    return settled;
                }

                _logger.LogWarning("CWP {Operation} was refused for service {ServiceId}.", operation, service.ServiceId);
                return PanelActionResult.Refused(PanelRefusalReason.Other);
            case CwpLookupOutcome.AccessDenied:
                return PanelActionResult.Refused(PanelRefusalReason.AccessDenied);
            default:
                throw new InvalidOperationException(UnknownState);
        }
    }
}
