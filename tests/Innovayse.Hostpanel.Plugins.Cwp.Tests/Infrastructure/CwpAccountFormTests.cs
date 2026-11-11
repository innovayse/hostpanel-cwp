using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Enums;
using Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Wire;

namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Infrastructure;

/// <summary>The wire spelling of the panel's API: action names, routes and the fields a form carries.</summary>
public sealed class CwpAccountFormTests
{
    /// <summary>Each action is spelled the way the panel reads it.</summary>
    /// <param name="action">The action.</param>
    /// <param name="expected">The value of the <c>action</c> field.</param>
    [Theory]
    [InlineData(CwpAction.Add, "add")]
    [InlineData(CwpAction.Suspend, "susp")]
    [InlineData(CwpAction.Unsuspend, "unsp")]
    [InlineData(CwpAction.Delete, "del")]
    [InlineData(CwpAction.Update, "udp")]
    [InlineData(CwpAction.List, "list")]
    public async Task ToFormContent_WritesTheActionTheWayThePanelReadsIt(CwpAction action, string expected)
    {
        var form = new CwpAccountForm { Key = "k", Action = action };

        var body = await form.ToFormContent().ReadAsStringAsync();

        body.Should().Be($"key=k&action={expected}");
    }

    /// <summary>Fields that are not set are left out, and the limits are written as plain digits.</summary>
    [Fact]
    public async Task ToFormContent_LeavesOutWhatIsNotSetAndWritesLimitsAsDigits()
    {
        var form = new CwpAccountForm { Key = "k", Action = CwpAction.Add, User = "acme", Inode = 0, LimitNproc = 40 };

        var body = await form.ToFormContent().ReadAsStringAsync();

        body.Should().Be("key=k&action=add&user=acme&inode=0&limit_nproc=40");
    }

    /// <summary>The routes are the ones the panel serves.</summary>
    [Fact]
    public void Endpoints_AreThePanelsRoutes()
    {
        CwpEndpoints.Account.Should().Be("/v1/account");
        CwpEndpoints.ChangePassword.Should().Be("/v1/changepass");
        CwpEndpoints.ChangePackage.Should().Be("/v1/changepack");
        CwpEndpoints.AccountDetail.Should().Be("/v1/accountdetail");
        CwpEndpoints.UserSession.Should().Be("/v1/user_session");
        CwpEndpoints.Packages.Should().Be("/v1/packages");
    }
}
