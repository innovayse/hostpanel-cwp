namespace Innovayse.Hostpanel.Plugins.Cwp.Tests.Fixtures;

/// <summary>The bodies the panel answers with, as its API sends them. Every name, key and address is invented.</summary>
public static class PanelBodies
{
    /// <summary>The panel's sentence on a refusal. It names the key on purpose: it must never reach a result or a log.</summary>
    public const string RefusalSentence = "Unauthorized action for key test-api-key-0001";

    /// <summary>The panel's answer to a request without an accepted key.</summary>
    public const string KeyRequired = """{"status":"Error","msj":"API key required"}""";

    /// <summary>A success.</summary>
    public const string Ok = """{"status":"OK","msj":"Done."}""";

    /// <summary>A refusal: status <c>Error</c> with a sentence.</summary>
    public const string Refused = """{"status":"Error","msj":"Unauthorized action for key test-api-key-0001"}""";

    /// <summary>An account list that holds no matching account.</summary>
    public const string NoAccount = """{"status":"OK","msj":[]}""";

    /// <summary>The documented answer of a panel that holds no account: an accepted reply with the sentence <c>no records exist</c>.</summary>
    public const string NoRecords = """{"status":"OK","msj":"no records exist"}""";

    /// <summary>
    /// A sentence the panel does not document, in place of the account list: an accepted reply with a sentence where the list belongs.
    /// The sentence names the key on purpose: it must be masked in the log.
    /// </summary>
    public const string NoAccountsSentence = """{"status":"OK","msj":"No accounts on this server for key test-api-key-0001"}""";

    /// <summary>The panel's answer to a call that names a user it does not hold.</summary>
    public const string UserMissing = """{"status":"Error","msj":"user does not exist"}""";

    /// <summary>An account list holding one active account, with no package.</summary>
    public const string ActiveAccount = """{"status":"OK","msj":[{"username":"acme","domain":"existing.example.com","status":"active"}]}""";

    /// <summary>An account list holding one active account on the package <c>premium</c>, with the user name spelled in capitals.</summary>
    public const string PremiumAccount = """{"status":"OK","msj":[{"username":"ACME","domain":"existing.example.com","package_name":"premium","status":"active"}]}""";

    /// <summary>An account list holding one suspended account.</summary>
    public const string SuspendedAccount = """{"status":"OK","msj":[{"username":"acme","domain":"existing.example.com","status":"suspended"}]}""";

    /// <summary>The panel's answer to the connection test call, as its documentation shows it.</summary>
    public const string ConnectionOk = """{"status":"OK","result":"Conex Api OK"}""";

    /// <summary>The panel's answer to a call from an address that is not the origin of the key, as its documentation words it.</summary>
    public const string UnauthorizedHost = """{"status":"Error","msj":"unauthorized host"}""";

    /// <summary>The panel's answer to a key that does not exist, with the sentence in <c>result</c>.</summary>
    public const string UnknownKey = """{"status":"Error","result":"key does not exist"}""";

    /// <summary>An account list with an active account, a suspended one and an entry with no user name.</summary>
    public const string AccountList =
        """
        {"status":"OK","msj":[
        {"username":"acme","domain":"acme.example.com","package_name":"default","status":"active"},
        {"username":"globex","domain":"globex.example.com","package_name":"premium","status":"Suspended"},
        {"domain":"orphan.example.com"}]}
        """;

    /// <summary>
    /// An account list shaped from the panel's API documentation and not captured from a live panel: an account with an IPv4
    /// address, one with an IPv6 address padded with spaces, one with a blank address, one with a word in place of an address
    /// and one with no address.
    /// </summary>
    public const string AccountListWithAddresses =
        """
        {"status":"OK","msj":[
        {"username":"acme","domain":"acme.example.com","package_name":"default","status":"active","ip_address":"203.0.113.10"},
        {"username":"globex","domain":"globex.example.com","package_name":"premium","status":"suspended","ip_address":" 2001:db8::5 "},
        {"username":"initech","domain":"initech.example.com","status":"active","ip_address":"  "},
        {"username":"hooli","domain":"hooli.example.com","status":"active","ip_address":"shared"},
        {"username":"umbrella","domain":"umbrella.example.com","status":"active"}]}
        """;

    /// <summary>
    /// An account detail with the quota and usage figures, in megabytes and counts, shaped from the panel's API documentation
    /// and not captured from a live panel.
    /// </summary>
    public const string UsageDetail =
        """
        {"status":"OK","result":{"account_info":{"package_name":"default","space_disk":"1000","space_usage":"250",
        "bandwidth":"0","bandwidth_used":"12","state":"active","db_max":"5","db_used":"2",
        "email_accounts":"10","email_accounts_used":"3","addons_domains":"4"},
        "domains":[{"domain":"acme.example.com"},{"domain":"extra.example.com"}]}}
        """;

    /// <summary>An account detail whose disk quota is a word, not a number.</summary>
    public const string UnlimitedUsageDetail =
        """{"status":"OK","result":{"account_info":{"space_disk":"unlimited","space_usage":3}}}""";

    /// <summary>A packages list with two entries.</summary>
    public const string Packages = """{"status":"OK","msj":[{"id":1},{"id":2}]}""";

    /// <summary>
    /// A package list shaped from the panel's API documentation and not captured from a live panel: a package with limits, a
    /// package whose limits are zero, a repeat of the first name, an entry with no name and an entry that is not an object.
    /// </summary>
    public const string PackageList =
        """
        {"status":"OK","msj":[
        {"id":"1","package_name":"default","disk_quota":"20000","bandwidth":"100000","email_accounts":"10","databases":"5",
        "sub_domains":"10","addons_domains":"3","reseller":"","accounts":""},
        {"id":"2","package_name":"unlimited","disk_quota":"0","bandwidth":"0","email_accounts":"0","databases":"0","addons_domains":"0"},
        {"id":"3","package_name":"default","disk_quota":"1"},
        {"id":"4","disk_quota":"1"},
        "text"]}
        """;

    /// <summary>A package list with no package: a successful answer whose list is empty.</summary>
    public const string EmptyPackageList = """{"status":"OK","msj":[]}""";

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
