using Hostpanel.Sdk.Plugins.Provisioning;
using Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

/// <summary>Starts one of the account operations the plugin settles after a refusal, on the sample account.</summary>
public static class CwpOperationRunner
{
    /// <summary>Runs one operation of the plugin on the sample account.</summary>
    /// <param name="harness">The harness holding the plugin.</param>
    /// <param name="operation">The operation to run.</param>
    /// <returns>The result of the operation.</returns>
    public static Task<PanelActionResult> Run(CwpHarness harness, CwpOperation operation)
    {
        var server = CwpSamples.Server();
        var service = CwpSamples.Service();
        var plugin = harness.Plugin;

        return operation switch
        {
            CwpOperation.Suspend => plugin.SuspendAccountAsync(new PanelSuspendContext(server, service, "overdue"), CancellationToken.None),
            CwpOperation.Unsuspend => plugin.UnsuspendAccountAsync(new PanelAccountContext(server, service), CancellationToken.None),
            CwpOperation.Terminate => plugin.TerminateAccountAsync(new PanelTerminateContext(server, service, "cancelled"), CancellationToken.None),
            CwpOperation.ChangePackage => plugin.ChangePackageAsync(new PanelChangePackageContext(server, service, new PanelPackage("premium")), CancellationToken.None),
            CwpOperation.ChangePassword => plugin.ChangePasswordAsync(new PanelChangePasswordContext(server, service, "New-pass-0002"), CancellationToken.None),
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "The operation has no run."),
        };
    }
}
