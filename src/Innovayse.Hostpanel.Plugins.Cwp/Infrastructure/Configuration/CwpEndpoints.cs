namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Configuration;

/// <summary>The paths of the panel's REST API, appended to the server's API address.</summary>
internal static class CwpEndpoints
{
    /// <summary>Create, update, suspend, unsuspend, delete and list accounts. An update also moves an account to another package by its name.</summary>
    public const string Account = "/v1/account";

    /// <summary>Set the password of an account.</summary>
    public const string ChangePassword = "/v1/changepass";

    /// <summary>Read one account.</summary>
    public const string AccountDetail = "/v1/accountdetail";

    /// <summary>Issue a sign-in session for an account.</summary>
    public const string UserSession = "/v1/user_session";

    /// <summary>List the hosting packages.</summary>
    public const string Packages = "/v1/packages";

    /// <summary>Check that the API key is accepted from the caller's address. It needs no permission on the key and takes no action.</summary>
    public const string TestConnection = "/v1/testconex";
}
