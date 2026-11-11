namespace Innovayse.Hostpanel.Plugins.Cwp.Domain.Enums;

/// <summary>An account operation the plugin settles by reading the account after the panel refused it; it names the operation in the log.</summary>
public enum CwpOperation
{
    /// <summary>Suspending an account.</summary>
    Suspend = 1,

    /// <summary>Re-activating a suspended account.</summary>
    Unsuspend = 2,

    /// <summary>Deleting an account.</summary>
    Terminate = 3,

    /// <summary>Moving an account to another package.</summary>
    ChangePackage = 4,

    /// <summary>Setting the password of an account.</summary>
    ChangePassword = 5,
}
