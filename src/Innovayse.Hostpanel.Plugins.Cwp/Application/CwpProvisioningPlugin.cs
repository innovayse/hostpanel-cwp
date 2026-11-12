using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Provisioning;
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
/// account operations of <see cref="IProvisioningPanelPlugin"/> against <see cref="ICwpApi"/> and is the one place that
/// composes the Infrastructure client, since the host builds the plugin from its configuration and its transport.
/// </summary>
/// <remarks>
/// A refusal is not always a failure. A retry after a lost answer meets the account the first attempt already made, and a
/// suspend, unsuspend or terminate can find the account already in the wanted state. After a refusal the plugin asks the
/// panel about the account and answers from what it finds. The panel's own sentence is never returned or logged, and a
/// secret never reaches a result or a log line.
/// </remarks>
public sealed class CwpProvisioningPlugin : ProvisioningProviderBase, IProvisioningPanelPlugin
{
    /// <summary>The plugin id as declared in plugin.json.</summary>
    public const string PluginId = "cwp";

    /// <summary>The fixed phrase for a state the panel's answers did not settle; no panel text is repeated.</summary>
    private const string UnknownState = "The state of the account on the panel could not be established.";

    /// <summary>The fixed phrase for a server saved without an API key.</summary>
    private const string NoApiKey = "The server has no API key saved.";

    /// <summary>The panel's API as the operations use it.</summary>
    private readonly ICwpApi _api;

    /// <summary>Structured logger.</summary>
    private readonly ILogger<CwpProvisioningPlugin> _logger;

    /// <summary>Initializes the plugin; the host builds it from its configuration and its transport.</summary>
    /// <param name="configuration">Composed configuration carrying the plugin settings.</param>
    /// <param name="logger">Structured logger, also used by the panel client.</param>
    /// <param name="transport">The host's transport, the only way the plugin reaches a panel.</param>
    public CwpProvisioningPlugin(IConfiguration configuration, ILogger<CwpProvisioningPlugin> logger, IPanelTransport transport)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _api = new CwpApiClient(transport, new PluginHttp(TimeProvider.System), logger);
    }

    /// <inheritdoc/>
    public async Task<PanelCreateResult> CreateAccountAsync(PanelCreateAccountContext context, CancellationToken ct)
    {
        var connection = Connect(context.Server);
        var account = new CwpNewAccount(
            context.DomainName,
            context.Username,
            context.Password,
            context.Package.Name,
            CwpAccountDefaults.PlaceholderEmail(context.Username, context.DomainName),
            CwpAccountDefaults.InodeLimit,
            CwpAccountDefaults.ProcessLimit,
            CwpAccountDefaults.OpenFileLimit,
            context.Server.IpAddress ?? context.Server.Hostname);

        var reply = await _api.CreateAccountAsync(connection, account, ct);
        if (reply == CwpReplyKind.Accepted)
        {
            _logger.LogInformation("CWP account created for service {ServiceId}.", context.Service.ServiceId);
            return PanelCreateResult.Created(context.Username, connection.UserPanelUrl);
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
                    string.IsNullOrEmpty(existing.Domain) ? null : existing.Domain,
                    connection.UserPanelUrl);
            case CwpLookupOutcome.NotFound:
                _logger.LogWarning("CWP create was refused for service {ServiceId}.", context.Service.ServiceId);
                return PanelCreateResult.Refused(PanelRefusalReason.Other);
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
        var reply = await _api.SuspendAccountAsync(connection, username, ct);
        if (reply == CwpReplyKind.Accepted)
        {
            _logger.LogInformation("CWP account suspended for service {ServiceId}.", context.Service.ServiceId);
            return PanelActionResult.Done();
        }

        var lookup = await _api.FindAccountAsync(connection, username, ct);
        return AfterRefusal(
            CwpOperation.Suspend,
            context.Service,
            lookup,
            PanelActionResult.NotFound(),
            account => account.Suspended ? PanelActionResult.AlreadyDone() : null);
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
        var reply = await _api.UnsuspendAccountAsync(connection, username, ct);
        if (reply == CwpReplyKind.Accepted)
        {
            _logger.LogInformation("CWP account unsuspended for service {ServiceId}.", context.Service.ServiceId);
            return PanelActionResult.Done();
        }

        var lookup = await _api.FindAccountAsync(connection, username, ct);
        return AfterRefusal(
            CwpOperation.Unsuspend,
            context.Service,
            lookup,
            PanelActionResult.NotFound(),
            account => account.Suspended ? null : PanelActionResult.AlreadyDone());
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
        var email = CwpAccountDefaults.PlaceholderEmail(username, CwpAccountDefaults.TerminatedEmailDomain);
        var reply = await _api.TerminateAccountAsync(connection, username, email, ct);
        if (reply == CwpReplyKind.Accepted)
        {
            _logger.LogInformation("CWP account terminated for service {ServiceId}.", context.Service.ServiceId);
            return PanelActionResult.Done();
        }

        var lookup = await _api.FindAccountAsync(connection, username, ct);
        return AfterRefusal(CwpOperation.Terminate, context.Service, lookup, PanelActionResult.AlreadyDone(), _ => null);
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
        var email = CwpAccountDefaults.PlaceholderEmail(username, CwpAccountDefaults.ChangeEmailDomain);
        var reply = await _api.ChangePackageAsync(connection, username, email, context.Package.Name, ct);
        if (reply == CwpReplyKind.Accepted)
        {
            _logger.LogInformation("CWP package changed for service {ServiceId}.", context.Service.ServiceId);
            return PanelActionResult.Done();
        }

        var lookup = await _api.FindAccountAsync(connection, username, ct);
        return AfterRefusal(
            CwpOperation.ChangePackage,
            context.Service,
            lookup,
            PanelActionResult.NotFound(),
            account => string.Equals(account.Package, context.Package.Name, StringComparison.OrdinalIgnoreCase)
                ? PanelActionResult.AlreadyDone()
                : null);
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
        var reply = await _api.ChangePasswordAsync(connection, username, context.NewPassword, ct);
        if (reply == CwpReplyKind.Accepted)
        {
            _logger.LogInformation("CWP password changed for service {ServiceId}.", context.Service.ServiceId);
            return PanelActionResult.Done();
        }

        var lookup = await _api.FindAccountAsync(connection, username, ct);
        return AfterRefusal(CwpOperation.ChangePassword, context.Service, lookup, PanelActionResult.NotFound(), _ => null);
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
        var url = await _api.CreateSessionUrlAsync(connection, username, ct);
        if (url is not null)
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
            default:
                throw new InvalidOperationException(UnknownState);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The panel's API reports no disk or bandwidth figures for an account.</remarks>
    public Task<PanelUsageResult> GetUsageAsync(PanelAccountContext context, CancellationToken ct)
    {
        return Task.FromResult(PanelUsageResult.NotSupported());
    }

    /// <inheritdoc/>
    public async Task<PanelConnectionTestResult> TestConnectionAsync(PanelTestConnectionContext context, CancellationToken ct)
    {
        var server = context.Server;
        if (string.IsNullOrWhiteSpace(server.AccessHash))
        {
            return PanelConnectionTestResult.Failed(PanelConnectionOutcome.NotConfigured);
        }

        try
        {
            var reply = await _api.ListPackagesAsync(Connect(server), ct);

            // The panel has no version call and does not enable an account list, so a connected test reports neither.
            if (reply == CwpReplyKind.Accepted)
            {
                return PanelConnectionTestResult.Connected(null, null);
            }

            // The panel refuses a wrong key and an address that is not allowed for the key in the same way, so both are
            // reported as a failed authentication; the panel's sentence is not read to tell them apart.
            _logger.LogWarning("CWP refused the connection test for server {ServerId}.", server.ServerId);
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
    /// <remarks>The panel does not enable an account list, so there is nothing to page through.</remarks>
    public Task<PanelAccountListResult> ListAccountsAsync(PanelListAccountsContext context, CancellationToken ct)
    {
        return Task.FromResult(PanelAccountListResult.NotSupported());
    }

    /// <summary>Builds the connection to a server from what the host saved for it and the plugin settings.</summary>
    /// <param name="server">The server.</param>
    /// <returns>The API address, the key and the sign-in page address.</returns>
    /// <exception cref="InvalidOperationException">The server has no API key saved.</exception>
    private CwpConnection Connect(PanelServerConnection server)
    {
        if (string.IsNullOrWhiteSpace(server.AccessHash))
        {
            throw new InvalidOperationException(NoApiKey);
        }

        var apiPort = server.Port ?? CwpAddress.DefaultApiPort;
        var userPanelPort = CwpAddress.UserPanelPort(GetConfig(CwpConfigKeys.UserPanelPort));
        return new CwpConnection(
            CwpAddress.BaseUrl(server.Hostname, apiPort, server.UseSsl),
            server.AccessHash,
            CwpAddress.BaseUrl(server.Hostname, userPanelPort, useSsl: true),
            server);
    }

    /// <summary>Reads the user name the host keeps as the reference of a service.</summary>
    /// <param name="service">The service.</param>
    /// <returns>The user name, or <see langword="null"/> when the host has no account for the service.</returns>
    private static string? Reference(PanelService service)
    {
        return string.IsNullOrWhiteSpace(service.ProvisioningRef) ? null : service.ProvisioningRef;
    }

    /// <summary>Settles an action the panel refused by reading what the panel holds.</summary>
    /// <param name="operation">The operation, for the log line.</param>
    /// <param name="service">The service, for the log line.</param>
    /// <param name="lookup">What the panel reported about the account after the refusal.</param>
    /// <param name="whenAbsent">The answer when the panel holds no such account.</param>
    /// <param name="whenPresent">The answer when the account exists and is already as asked, or <see langword="null"/> when it is not.</param>
    /// <returns>The answer, a refusal when the account exists and is not as asked.</returns>
    /// <exception cref="InvalidOperationException">The panel's answers did not settle whether the account exists.</exception>
    private PanelActionResult AfterRefusal(
        CwpOperation operation,
        PanelService service,
        CwpAccountLookup lookup,
        PanelActionResult whenAbsent,
        Func<CwpAccountDetail, PanelActionResult?> whenPresent)
    {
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
            default:
                throw new InvalidOperationException(UnknownState);
        }
    }
}
