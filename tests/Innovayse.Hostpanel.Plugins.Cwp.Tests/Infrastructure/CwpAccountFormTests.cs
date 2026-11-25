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

    /// <summary>A call that takes no action, such as the connection test, writes the key only.</summary>
    [Fact]
    public async Task ToFormContent_NoAction_WritesTheKeyOnly()
    {
        var body = await new CwpAccountForm { Key = "k" }.ToFormContent().ReadAsStringAsync();

        body.Should().Be("key=k");
    }

    /// <summary>The switches are written the way the panel reads them, only when they are on, and the timer as digits.</summary>
    [Fact]
    public async Task ToFormContent_SwitchesAndTimer_AreWrittenOnlyWhenSet()
    {
        var on = new CwpAccountForm { Key = "k", Action = CwpAction.Add, AutoSsl = true, Backup = true, TimerHours = 1 };
        var off = new CwpAccountForm { Key = "k", Action = CwpAction.Add };

        (await on.ToFormContent().ReadAsStringAsync()).Should().Be("key=k&action=add&autossl=1&backup=on&timer=1");
        (await off.ToFormContent().ReadAsStringAsync()).Should().Be("key=k&action=add");
    }

    /// <summary>The routes are the ones the panel serves.</summary>
    [Fact]
    public void Endpoints_AreThePanelsRoutes()
    {
        CwpEndpoints.Account.Should().Be("/v1/account");
        CwpEndpoints.ChangePassword.Should().Be("/v1/changepass");
        CwpEndpoints.AccountDetail.Should().Be("/v1/accountdetail");
        CwpEndpoints.UserSession.Should().Be("/v1/user_session");
        CwpEndpoints.Packages.Should().Be("/v1/packages");
        CwpEndpoints.TestConnection.Should().Be("/v1/testconex");
    }
}
