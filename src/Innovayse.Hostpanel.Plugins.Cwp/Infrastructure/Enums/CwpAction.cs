namespace Innovayse.Hostpanel.Plugins.Cwp.Infrastructure.Enums;

/// <summary>The <c>action</c> a call to the panel's API asks for. The wire spelling is written once, in <c>CwpAccountForm</c>.</summary>
public enum CwpAction
{
    /// <summary>Create an account.</summary>
    Add = 1,

    /// <summary>Suspend an account.</summary>
    Suspend = 2,

    /// <summary>Re-activate a suspended account.</summary>
    Unsuspend = 3,

    /// <summary>Delete an account.</summary>
    Delete = 4,

    /// <summary>Change a property of an account: its password or its package.</summary>
    Update = 5,

    /// <summary>Read, without changing anything.</summary>
    List = 6,
}
