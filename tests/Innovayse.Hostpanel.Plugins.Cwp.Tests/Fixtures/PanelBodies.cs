namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

/// <summary>The bodies the panel answers with, as its API sends them. Every name, key and address is invented.</summary>
public static class PanelBodies
{
    /// <summary>The panel's sentence on a refusal. It names the key on purpose: it must never reach a result or a log.</summary>
    public const string RefusalSentence = "Unauthorized action for key test-api-key-0001";

    /// <summary>A success.</summary>
    public const string Ok = """{"status":"OK","msj":"Done."}""";

    /// <summary>A refusal: status <c>Error</c> with a sentence.</summary>
    public const string Refused = """{"status":"Error","msj":"Unauthorized action for key test-api-key-0001"}""";

    /// <summary>An account detail that holds no matching account.</summary>
    public const string NoAccount = """{"status":"OK","msj":[]}""";

    /// <summary>An account detail for an active account.</summary>
    public const string ActiveAccount = """{"status":"OK","msj":{"user":"acme","domain":"existing.example.com","suspended":"0"}}""";

    /// <summary>An account detail for an active account on the package <c>premium</c>, with the user name spelled in capitals.</summary>
    public const string PremiumAccount = """{"status":"OK","msj":{"user":"ACME","domain":"existing.example.com","suspended":"0","package":"premium"}}""";

    /// <summary>An account detail for a suspended account.</summary>
    public const string SuspendedAccount = """{"status":"OK","msj":{"user":"acme","domain":"existing.example.com","suspended":"1"}}""";

    /// <summary>An account list with an active account, a suspended one and an entry with no user name.</summary>
    public const string AccountList =
        """
        {"status":"OK","msj":[
        {"username":"acme","domain":"acme.example.com","package_name":"default","status":"active"},
        {"username":"globex","domain":"globex.example.com","package_name":"premium","status":"Suspended"},
        {"domain":"orphan.example.com"}]}
        """;

    /// <summary>An account detail with the quota and usage figures, in megabytes, as the panel documents them.</summary>
    public const string UsageDetail =
        """
        {"status":"OK","result":{"account_info":{"package_name":"default","space_disk":"1000","space_usage":"250",
        "bandwidth":"0","bandwidth_used":"12","state":"active"}}}
        """;

    /// <summary>An account detail whose disk quota is a word, not a number.</summary>
    public const string UnlimitedUsageDetail =
        """{"status":"OK","result":{"account_info":{"space_disk":"unlimited","space_usage":3}}}""";

    /// <summary>A packages list with two entries.</summary>
    public const string Packages = """{"status":"OK","msj":[{"id":1},{"id":2}]}""";

    /// <summary>A session reply for the account <c>acme</c>, in the shape the panel sends: an object under <c>msj</c>.</summary>
    public const string Session =
        """
        {"status":"OK","msj":{"accounts":1,"details":[{"user":"acme",
        "token":"aaaa1111.bbbb2222.cccc3333.1788432569",
        "url":"https://panel.example.test:2083/acme/?user_session=aaaa1111.bbbb2222.cccc3333.1788432569"}]}}
        """;

    /// <summary>The address inside <see cref="Session"/>.</summary>
    public const string SessionUrl = "https://panel.example.test:2083/acme/?user_session=aaaa1111.bbbb2222.cccc3333.1788432569";

    /// <summary>An error page: HTTP 200, an HTML body and no JSON anywhere.</summary>
    public const string ErrorPage =
        """
        <!DOCTYPE html>
        <html><head><title>500 Internal Server Error</title></head>
        <body><h1>Internal Server Error</h1>
        <p>The API key provided is not authorized for this module.</p>
        </body></html>
        """;
}
