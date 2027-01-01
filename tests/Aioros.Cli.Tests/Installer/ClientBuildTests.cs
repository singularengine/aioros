using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Aioros.Cli.Tests.Packaging;

namespace Aioros.Cli.Tests.Installer;

public sealed class ClientBuildTests
{
    private const string Server = "-p:AiorosServer=https://shop.example";

    private const string Installed = "-p:AiorosInstalled=true";

    [Fact]
    [Trait("AC", "INSTALL-23")]
    public async Task AClientInstallerShipsNoServerConfigurationAndNoSymbolsAsync()
    {
        var work = Directory.CreateTempSubdirectory("aioros-client-");
        try
        {
            var project = await ProjectAsync(work.FullName);
            var installer = Path.Combine(work.FullName, "installer");

            var client = await PublishAsync(project, Path.Combine(installer, "publish"), Installed, Server);
            var inProcess = await PublishAsync(project, Path.Combine(work.FullName, "in-process"), Installed);
            var website = await PublishAsync(project, Path.Combine(work.FullName, "website"));

            Assert.True(client.Code == 0, client.Output);
            Assert.Equal(["appsettings.Client.json"], Files(Path.Combine(installer, "publish"), "appsettings*.json"));
            Assert.Empty(Files(Path.Combine(installer, "publish"), "*.pdb"));
            Assert.Contains("Shop.pdb", Files(Path.Combine(installer, "symbols"), "*.pdb"));
            Assert.True(inProcess.Code == 0, inProcess.Output);
            Assert.True(website.Code == 0, website.Output);
            string[] all = ["appsettings.Client.json", "appsettings.Development.json", "appsettings.Production.json", "appsettings.json"];
            Assert.Equal(all, Files(Path.Combine(work.FullName, "in-process"), "appsettings*.json"));
            Assert.Equal(all, Files(Path.Combine(work.FullName, "website"), "appsettings*.json"));
            Assert.Contains("Shop.pdb", Files(Path.Combine(work.FullName, "in-process"), "*.pdb"));
            Assert.Contains("Shop.pdb", Files(Path.Combine(work.FullName, "website"), "*.pdb"));
            Assert.False(Directory.Exists(Path.Combine(work.FullName, "symbols")));
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "INSTALL-24")]
    public async Task AClientPublishFailsOnServerConfigurationOrASecretInItsOutputAsync()
    {
        var work = Directory.CreateTempSubdirectory("aioros-client-check-");
        try
        {
            var project = await ProjectAsync(work.FullName);
            string[] refused =
            [
                """{ "ConnectionStrings": { "Main": "Data Source=shop.db" } }""",
                "{ \"Payments\": {\n  \"Region\": \"eu\",\n  \"StripeApiKey\": \"x\" } }",
                """{ "Auth": { "clientsecret": "x" } }""",
                """{ "Db": { "AdminPassword": "x" } }""",
                """{ "Feed": { "access_token": "x" } }""",
                """{ "Api": { "api-key": "x" } }""",
                """{ "Db": { "Main": "Server=db;User Id=sa;Password=hunter2" } }""",
                """{ "Signing": { "Pem": "-----BEGIN RSA PRIVATE KEY-----MIIB" } }""",
                """{ "Repo": { "Url": "ghp_0123456789abcdefghijABCDEFGHIJ012345" } }""",
                """{ "Shop": { "Stripe": "sk_live_0123456789abcdefABCDEF" } }""",
                """{ "Cloud": { "Id": "AKIAIOSFODNN7EXAMPLE" } }""",
                """{ "Chat": { "Hook": "xoxb-0123456789-abcdefghij" } }""",
                """{ "Maps": { "Id": "AIzaSyA0123456789abcdefghijklmnopqrstuv" } }""",
                """{ "Stripe": { "Key": "9f8e7d6c5b4a39281706f5e4d3c2b1a0" } }""",
                """{ "Stripe:Key": "Zx8Qp2Lm9Vt4Rb7Nc1Hy6Kd3Wf5Gs0Ja" }""",
                """{ "Pass\u0077ord": "x" }""",
                """{ "Db": { "Conn": "Server=db;Pass\u0077ord=x" } }""",
                """{ "Jwt": { "SigningKey": "c2lnbmluZy1rZXktMDEyMzQ1Njc4OQ==" } }""",
                """{ "Smtp": { "Credentials": "user:x" } }""",
                """{ "Db": { "Pwd": "x" } }""",
                """{ "Auth": { "PrivateKey": "x" } }""",
                """{ "Auth": { "ClientSecret": "x" } }""",
                """{ "Shop": { "Pay": "sk_test_0123456789abcdefABCDEF" } }""",
                """{ "Shop": { "Pay": "rk_test_0123456789abcdefABCDEF" } }""",
                """{ "Shop": { "Hook": "whsec_0123456789abcdefABCDEF012345" } }""",
                """{ "Shop": { "Pem": "-----BEGIN\u0020PRIVATE KEY-----" } }""",
                """{ "Shop": { "Session": "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0.dozjgNryP4J3jVmNHl0w5N_XgL0n3I9PlFUP0THsR8U" } }""",
                """{ "Shop": [ { "Login": { "Password": "x" } } ] }""",
                """{ "Payments": { "Key": "letmeinletmein123" } }""",
                """{ "Smtp": { "Pass": "x" } }""",
                """{ "Db": { "DbPw": "x" } }""",
                """{ "Auth": { "HmacKey": "aG1hYy1rZXktMDEyMzQ1Njc4OQ==" } }""",
                """{ "Auth": { "ClientKey": "Y2xpZW50LWtleS0wMTIzNDU2Nzg5" } }""",
                """{ "Jwt_Key": "c2lnbmluZy1rZXk" }""",
            ];
            var outcomes = new List<(int Code, string Output)>();
            foreach (var (settings, index) in refused.Select((settings, index) => (settings, index)))
            {
                outcomes.Add(await CheckAsync(project, Path.Combine(work.FullName, "refused" + index), ("appsettings.Client.json", settings)));
            }

            var pem = await CheckAsync(project, Path.Combine(work.FullName, "pem"), (Path.Combine("keys", "signing.pem"), "-----BEGIN EC PRIVATE KEY-----\nMHcCAQEE\n-----END EC PRIVATE KEY-----\n"));
            var yaml = await CheckAsync(project, Path.Combine(work.FullName, "yaml"), (Path.Combine("config", "app.yaml"), "feed:\n  url: https://example.com\n  token: ghp_0123456789abcdefghijABCDEFGHIJ012345\n"));
            const string Pem = "-----BEGIN RSA PRIVATE KEY-----\nMIIEpAIBAAKCAQEA\n-----END RSA PRIVATE KEY-----\n";
            var kinds = await CheckAsync(project, Path.Combine(work.FullName, "kinds"),
                (Path.Combine("wwwroot", "app.js"), "const region = \"eu\";\nconst key = \"AKIAZ7Q3PROBEPROBE01\";\n"),
                (Path.Combine("docs", "notes.md"), "# Notes\n\nToken: ghp_0123456789abcdefghijABCDEFGHIJ012345\n"),
                (Path.Combine("data", "export.csv"), "id,token\n1,ghp_0123456789abcdefghijABCDEFGHIJ012345\n"),
                (Path.Combine("keys", "key.pem.bak"), Pem),
                (Path.Combine("config", "credentials"), Pem),
                (Path.Combine("config", "b64.txt"), "blob:\n" + Convert.ToBase64String(Encoding.UTF8.GetBytes(Pem)) + "\n"),
                (Path.Combine("config", "long.txt"), new string('x', 70_000) + Convert.ToBase64String(Encoding.UTF8.GetBytes(Pem)) + "\n"));
            var lines = await CheckAsync(project, Path.Combine(work.FullName, "lines"),
                (Path.Combine("env", "a.env"), "PASSWORD=hunter2hunter2\n"),
                (Path.Combine("env", "b.env"), "export DB_PASSWORD=\"Db-Pw-2026!\"\n"),
                (Path.Combine("env", "c.env"), "SMTP_PASS=smtp-pass-42\n"),
                (Path.Combine("env", "d.env"), "DATABASE_URL=postgres://app:SuperSecretPw1@db.internal/app\n"),
                (Path.Combine("config", "db.yaml"), "database:\n  password: S3cretPassw0rd\n"),
                (Path.Combine("config", "app.properties"), "db.password=S3cret!\n"),
                (Path.Combine("config", "app.ini"), "[db]\npass = hunter22\n"),
                (Path.Combine("env", "e.env"), "SENDGRID_KEY=SG.Zq8Lm2Np4Rt6Vw9Xy1Ab.Cd3Ef5Gh7Jk9Mn2Pq4Rs6Tu8Vw0Yz1Bc3De5Fg7Hj\n"),
                (Path.Combine("env", "f.env"), "MAPBOX_KEY=k8Jd93mQpLx02vNcRt7YbW4z\n"),
                (Path.Combine("config", "api.yaml"), "api:\n  key: 8f14e45fceea167a5a36dedd4bea2543\n"),
                (Path.Combine("env", "g.env"), "ADMIN_PW=Winter\n"),
                (Path.Combine("env", "h.env"), "DB_PASSWORD='correct horse battery staple'\n"));
            var steered = await CheckBytesAsync(project, Path.Combine(work.FullName, "steered"),
                (Path.Combine("config", "nul.txt"), [0, .. Encoding.ASCII.GetBytes(Pem)]),
                (Path.Combine("data", "notes"), [.. Encoding.ASCII.GetBytes(new string('n', 4000)), 0, .. Encoding.ASCII.GetBytes(new string('n', 4000) + "\n" + Pem)]));
            var wide = await CheckBytesAsync(project, Path.Combine(work.FullName, "wide"),
                (Path.Combine("config", "u16.json"), [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("{ \"Signing\": { \"Pem\": \"" + Pem.Replace("\n", "\\n", StringComparison.Ordinal) + "\" } }")]),
                (Path.Combine("config", "u16.txt"), Encoding.Unicode.GetBytes("note\r\n" + Pem)));
            var stale = await CheckAsync(project, Path.Combine(work.FullName, "stale"), ("appsettings.json", "{}"), ("appsettings.Client.json", "{}"));
            var secrets = await CheckAsync(project, Path.Combine(work.FullName, "secrets"), ("secrets.json", "{}"));
            var symbols = await CheckAsync(project, Path.Combine(work.FullName, "symbols"), (Path.Combine("runtimes", "Shop.pdb"), "pdb"));
            var clean = await CheckAsync(project, Path.Combine(work.FullName, "clean"), ("appsettings.Client.json", """{ "Shop": { "Banner": "Welcome", "Theme": "dark" }, "Hotkeys": { "Search": "Ctrl+K" }, "Turkey": { "Keyboard": "tr" } }"""), ("Shop.deps.json", """{ "ConnectionStrings": 1, "Password=": "Password=x" }"""), ("Shop.dll", "dll"), ("Shop.xml", "<doc>Server=db;Password=example AKIAIOSFODNN7EXAMPLE</doc>"));
            var binary = await CheckBytesAsync(project, Path.Combine(work.FullName, "binary"),
                ("Shop.Native.dll", [(byte)'M', (byte)'Z', 0, 0, .. Encoding.ASCII.GetBytes("AKIAZ7Q3PROBEPROBE01 " + Pem)]),
                ("image.png", [0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, .. Encoding.ASCII.GetBytes(Pem)]),
                ("blob.bin", [1, 2, 0, 3, .. Encoding.ASCII.GetBytes(Pem)]));
            var empty = await CheckAsync(project, Path.Combine(work.FullName, "empty"));

            Assert.All(outcomes, outcome => Assert.True(outcome.Code != 0, outcome.Output));
            Assert.All(outcomes, outcome => Assert.Contains("error AIOROS047", outcome.Output, StringComparison.Ordinal));
            Assert.Contains("appsettings.Client.json(1,", outcomes[0].Output, StringComparison.Ordinal);
            Assert.Contains("'ConnectionStrings'", outcomes[0].Output, StringComparison.Ordinal);
            Assert.Contains("appsettings.Client.json(3,", outcomes[1].Output, StringComparison.Ordinal);
            Assert.Contains("'Payments:StripeApiKey'", outcomes[1].Output, StringComparison.Ordinal);
            Assert.Contains("'Stripe:Key'", outcomes[13].Output, StringComparison.Ordinal);
            Assert.Contains("'Stripe:Key'", outcomes[14].Output, StringComparison.Ordinal);
            Assert.Contains("'Password'", outcomes[15].Output, StringComparison.Ordinal);
            Assert.Contains("a connection string's password at 'Db:Conn'", outcomes[16].Output, StringComparison.Ordinal);
            Assert.Contains("'Jwt:SigningKey'", outcomes[17].Output, StringComparison.Ordinal);
            Assert.Contains("'Smtp:Credentials'", outcomes[18].Output, StringComparison.Ordinal);
            Assert.Contains("a Stripe key at 'Shop:Pay'", outcomes[22].Output, StringComparison.Ordinal);
            Assert.Contains("a private key at 'Shop:Pem'", outcomes[25].Output, StringComparison.Ordinal);
            Assert.Contains("'Shop:Login:Password'", outcomes[27].Output, StringComparison.Ordinal);
            Assert.Contains("'Payments:Key'", outcomes[28].Output, StringComparison.Ordinal);
            Assert.Contains("'Smtp:Pass'", outcomes[29].Output, StringComparison.Ordinal);
            Assert.Contains("'Db:DbPw'", outcomes[30].Output, StringComparison.Ordinal);
            Assert.Contains("'Auth:HmacKey'", outcomes[31].Output, StringComparison.Ordinal);
            Assert.Contains("'Auth:ClientKey'", outcomes[32].Output, StringComparison.Ordinal);
            Assert.Contains("'Jwt_Key'", outcomes[33].Output, StringComparison.Ordinal);
            Assert.DoesNotContain("sk_test_0123456789abcdefABCDEF", outcomes[22].Output, StringComparison.Ordinal);
            Assert.True(pem.Code != 0 && pem.Output.Contains("signing.pem(1,1): error AIOROS047: 'keys/signing.pem' holds a value that looks like a private key", StringComparison.Ordinal), pem.Output);
            Assert.True(yaml.Code != 0 && yaml.Output.Contains("app.yaml(3,10): error AIOROS047: 'config/app.yaml' holds a value that looks like a GitHub token", StringComparison.Ordinal), yaml.Output);
            Assert.DoesNotContain("ghp_0123456789abcdefghijABCDEFGHIJ012345", yaml.Output, StringComparison.Ordinal);
            Assert.Contains("server function", outcomes[1].Output, StringComparison.Ordinal);
            Assert.DoesNotContain("hunter2", outcomes[6].Output, StringComparison.Ordinal);
            Assert.DoesNotContain("sk_live_0123456789abcdefABCDEF", outcomes[9].Output, StringComparison.Ordinal);
            Assert.True(stale.Code != 0 && stale.Output.Contains("appsettings.json : error AIOROS047", StringComparison.Ordinal), stale.Output);
            Assert.True(secrets.Code != 0 && secrets.Output.Contains("secrets.json : error AIOROS047", StringComparison.Ordinal), secrets.Output);
            Assert.True(symbols.Code != 0 && symbols.Output.Contains("Shop.pdb : error AIOROS047", StringComparison.Ordinal), symbols.Output);
            Assert.True(kinds.Code != 0, kinds.Output);
            Assert.Contains("app.js(2,14): error AIOROS047: 'wwwroot/app.js' holds a value that looks like an AWS access key", kinds.Output, StringComparison.Ordinal);
            Assert.Contains("notes.md(3,8): error AIOROS047: 'docs/notes.md' holds a value that looks like a GitHub token", kinds.Output, StringComparison.Ordinal);
            Assert.Contains("export.csv(2,3): error AIOROS047: 'data/export.csv' holds a value that looks like a GitHub token", kinds.Output, StringComparison.Ordinal);
            Assert.Contains("key.pem.bak(1,1): error AIOROS047: 'keys/key.pem.bak' holds a value that looks like a private key", kinds.Output, StringComparison.Ordinal);
            Assert.Contains("credentials(1,1): error AIOROS047: 'config/credentials' holds a value that looks like a private key", kinds.Output, StringComparison.Ordinal);
            Assert.Contains("b64.txt(2,1): error AIOROS047: 'config/b64.txt' holds a value that looks like a private key, encoded in base64", kinds.Output, StringComparison.Ordinal);
            Assert.Contains("long.txt(1,69999): error AIOROS047: 'config/long.txt' holds a value that looks like a private key, encoded in base64", kinds.Output, StringComparison.Ordinal);
            Assert.True(lines.Code != 0, lines.Output);
            Assert.Contains("a.env(1,1): error AIOROS047: 'env/a.env' holds a value that looks like an assigned secret at 'PASSWORD'", lines.Output, StringComparison.Ordinal);
            Assert.Contains("b.env(1,1): error AIOROS047: 'env/b.env' holds a value that looks like an assigned secret at 'DB_PASSWORD'", lines.Output, StringComparison.Ordinal);
            Assert.Contains("c.env(1,1): error AIOROS047: 'env/c.env' holds a value that looks like an assigned secret at 'SMTP_PASS'", lines.Output, StringComparison.Ordinal);
            Assert.Contains("d.env(1,14): error AIOROS047: 'env/d.env' holds a value that looks like a password in a URL", lines.Output, StringComparison.Ordinal);
            Assert.Contains("db.yaml(2,1): error AIOROS047: 'config/db.yaml' holds a value that looks like an assigned secret at 'password'", lines.Output, StringComparison.Ordinal);
            Assert.Contains("app.properties(1,1): error AIOROS047: 'config/app.properties' holds a value that looks like an assigned secret at 'db.password'", lines.Output, StringComparison.Ordinal);
            Assert.Contains("app.ini(2,1): error AIOROS047: 'config/app.ini' holds a value that looks like an assigned secret at 'pass'", lines.Output, StringComparison.Ordinal);
            Assert.Contains("e.env(1,1): error AIOROS047: 'env/e.env' holds a value that looks like an assigned secret at 'SENDGRID_KEY'", lines.Output, StringComparison.Ordinal);
            Assert.Contains("f.env(1,1): error AIOROS047: 'env/f.env' holds a value that looks like an assigned secret at 'MAPBOX_KEY'", lines.Output, StringComparison.Ordinal);
            Assert.Contains("api.yaml(2,1): error AIOROS047: 'config/api.yaml' holds a value that looks like an assigned secret at 'key'", lines.Output, StringComparison.Ordinal);
            Assert.Contains("g.env(1,1): error AIOROS047: 'env/g.env' holds a value that looks like an assigned secret at 'ADMIN_PW'", lines.Output, StringComparison.Ordinal);
            Assert.Contains("h.env(1,1): error AIOROS047: 'env/h.env' holds a value that looks like an assigned secret at 'DB_PASSWORD'", lines.Output, StringComparison.Ordinal);
            Assert.All(["hunter2hunter2", "Db-Pw-2026!", "SuperSecretPw1", "S3cretPassw0rd", "k8Jd93mQpLx02vNcRt7YbW4z", "correct horse battery staple"], value => Assert.DoesNotContain(value, lines.Output, StringComparison.Ordinal));
            Assert.True(steered.Code != 0, steered.Output);
            Assert.Contains("nul.txt(1,2): error AIOROS047: 'config/nul.txt' holds a value that looks like a private key", steered.Output, StringComparison.Ordinal);
            Assert.Contains("notes(2,1): error AIOROS047: 'data/notes' holds a value that looks like a private key", steered.Output, StringComparison.Ordinal);
            Assert.True(wide.Code != 0, wide.Output);
            Assert.Contains("error AIOROS047: 'config/u16.json' holds a value that looks like a private key at 'Signing:Pem'", wide.Output, StringComparison.Ordinal);
            Assert.Contains("u16.txt(2,1): error AIOROS047: 'config/u16.txt' holds a value that looks like a private key", wide.Output, StringComparison.Ordinal);
            Assert.True(binary.Code == 0, binary.Output);
            Assert.True(clean.Code == 0, clean.Output);
            Assert.True(empty.Code == 0, empty.Output);
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "INSTALL-25")]
    public async Task AClientInstallerIsNotPublishedAsASingleFileAsync()
    {
        var work = Directory.CreateTempSubdirectory("aioros-client-single-");
        try
        {
            var project = await ProjectAsync(work.FullName);

            var single = await DotnetAsync(["msbuild", project, "-t:AiorosClientPublish", "-restore:false", "-nologo", Installed, Server, "-p:PublishSingleFile=true"]);
            var separate = await DotnetAsync(["msbuild", project, "-t:AiorosClientPublish", "-restore:false", "-nologo", Installed, Server]);

            Assert.True(single.Code != 0, single.Output);
            Assert.Contains("error AIOROS051: A client installer is not published as a single file: its leak check reads every published assembly", single.Output, StringComparison.Ordinal);
            Assert.Contains("without PublishSingleFile", single.Output, StringComparison.Ordinal);
            Assert.True(separate.Code == 0, separate.Output);
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "INSTALL-26")]
    public async Task TheSecretCheckPassesWhatOnlyLooksLikeASecretAsync()
    {
        var work = Directory.CreateTempSubdirectory("aioros-client-precision-");
        try
        {
            var project = await ProjectAsync(work.FullName);
            var random = new Random(218);
            string Run(string alphabet, int length) => string.Concat(Enumerable.Range(0, length).Select(_ => alphabet[random.Next(alphabet.Length)]));
            const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
            var image = new byte[4096];
            random.NextBytes(image);

            var outcome = await CheckAsync(project, Path.Combine(work.FullName, "publish"),
                ("appsettings.Client.json", """
                    {
                      "Shortcuts": { "Save": { "Key": "Ctrl+S" } },
                      "Grid": { "Sort": { "Key": "Name" } },
                      "Hotkeys": { "Find": { "Key": "F3" } },
                      "Cache": { "primary_key": "id", "Key": "products-v2" },
                      "Login": { "RememberPassword": true },
                      "Smtp": { "Password": "" },
                      "Compass": "north",
                      "Oidc": { "TokenEndpoint": "https://id.example/connect/token" },
                      "Assistant": { "MaxTokens": 4096 },
                      "Proxy": { "UseDefaultCredentials": true },
                      "PasswordPolicy": { "MinimumLength": 12 },
                      "Keyboard": "us",
                      "Monkey": "patch",
                      "KeyVault": { "Uri": "https://vault.example" },
                      "PublicKey": "-----BEGIN PUBLIC KEY-----MIIBIjAN"
                    }
                    """),
                (Path.Combine("docs", "jwt-sample.txt"), "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIiwibmFtZSI6IkpvaG4gRG9lIiwiaWF0IjoxNTE2MjM5MDIyfQ.SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c\n"),
                (Path.Combine("docs", "readme.txt"), "Set Password= in the server configuration.\n"),
                (Path.Combine("i18n", "en.json"), """{ "Hint": "password = at least 12 characters" }"""),
                (Path.Combine("config", "app.env"), "MAX_TOKENS=4096\nPASSWORD_POLICY=strict\nDB_PASSWORD=${DB_PASSWORD}\nSMTP_PASS=\nAPI_TOKEN=$API_TOKEN\nCLIENT_SECRET=********\n"),
                (Path.Combine("i18n", "es.yaml"), "login:\n  password: Contraseña\n  confirm_password: \"Confirm your password\"\n"),
                (Path.Combine("config", "keys.env"), "CACHE_KEY=user-profile-v2\nSORT_KEY=createdAt\nPRIMARY_KEY=id\nPUBLIC_KEY=MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEA\nADMIN_PW=\n"),
                (Path.Combine("config", "shortcuts.yaml"), "save:\n  key: Ctrl+S\nfind:\n  key: F3\nlist:\n  key: products-v2\n"),
                (Path.Combine("config", "app.yaml"), "auth:\n  password: required\n"),
                (Path.Combine("docs", "setup.md"), "# Setup\n\nPassword: see the server's configuration\n\nLinks: https://user@example.com/ and https://example.com:8080/\n"),
                (Path.Combine("data", "random.txt"), Run(Letters, 5000) + "AIza" + Run(Letters, 35) + Run(Letters, 5000) + "\n" + Run(Letters + "+/", 3000) + "AIza" + Run(Letters, 35) + "/" + Run(Letters + "+/", 3000) + "\n"),
                (Path.Combine("wwwroot", "logo.html"), "<img src=\"data:image/png;base64," + Convert.ToBase64String(image) + "\">\n"),
                (Path.Combine("wwwroot", "bundle.js"), "function " + Run("abcdefghijklmnopqrstuvwxyz", 80) + "(){return \"" + Run("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz", 400) + "\";}\n"));

            Assert.True(outcome.Code == 0, outcome.Output);
            Assert.DoesNotContain("AIOROS047", outcome.Output, StringComparison.Ordinal);
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "INSTALL-27")]
    public async Task AClientPublishAllowsOneSecretLookingFindingAtATimeAsync()
    {
        var work = Directory.CreateTempSubdirectory("aioros-client-allow-");
        try
        {
            const string GitHub = "ghp_0123456789abcdefghijABCDEFGHIJ012345";
            const string Stripe = "sk_live_0123456789abcdefABCDEF";
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(GitHub)));
            var allowed = await ProjectAsync(Path.Combine(work.FullName, "allowed"), $"""
                <AiorosSecretScanAllow Include="appsettings.Client.json" Key="analytics:key" />
                <AiorosSecretScanAllow Include="appsettings.Client.json" Key="Stripe:Key" />
                <AiorosSecretScanAllow Include="DOCS/sample.txt" Pattern="demo-.*" />
                <AiorosSecretScanAllow Include="docs/sample.txt" Sha256="{hash.ToLowerInvariant()}" />
                <AiorosSecretScanAllow Include="docs/sample.txt" Pattern="AKIA.*" />
                <AiorosSecretScanAllow Include="keys/demo.pem" Pattern=".+" />
                """);
            var partial = await ProjectAsync(Path.Combine(work.FullName, "partial"), """<AiorosSecretScanAllow Include="docs/sample.txt" Pattern="demo" />""");
            string[] refusals = ["", """Pattern="(" """, """Pattern="(d)\1.*" """, """Pattern="(?=d).*" """, """Pattern="d*" """, """Sha256="abc" """];
            var refused = new List<string>();
            foreach (var (metadata, index) in refusals.Select((metadata, index) => (metadata, index)))
            {
                refused.Add(await ProjectAsync(Path.Combine(work.FullName, "refused" + index), $"""<AiorosSecretScanAllow Include="docs/sample.txt" {metadata}/>"""));
            }

            var broad = await CheckAsync(await ProjectAsync(Path.Combine(work.FullName, "broad"), """<AiorosSecretScanAllow Include="docs/two.txt" Pattern="demo-.*" />"""), Path.Combine(work.FullName, "broad-publish"), (Path.Combine("docs", "two.txt"), "a Server=demo;User Id=sa;Password=demo-only\nb Server=demo;User Id=sa;Password=demo-two\n"));
            var twice = await CheckAsync(
                await ProjectAsync(Path.Combine(work.FullName, "twice"), $"""<AiorosSecretScanAllow Include="appsettings.Client.json" Sha256="{hash}" />"""),
                Path.Combine(work.FullName, "twice-publish"),
                ("appsettings.Client.json", $$"""{ "Twice": { "A": "{{GitHub}}", "B": "{{GitHub}}" } }"""));
            var stale = await ProjectAsync(Path.Combine(work.FullName, "stale"), """<AiorosSecretScanAllow Include="docs/gone.txt" Key="Old:Token" />""");
            (string, string)[] files =
            [
                ("appsettings.Client.json", $$"""{ "Analytics": { "Key": "Zx8Qp2Lm9Vt4Rb7Nc1Hy6Kd3Wf5Gs0Ja" }, "Stripe": { "Key": "{{Stripe}}" } }"""),
                (Path.Combine("docs", "sample.txt"), $"conn Server=demo;User Id=sa;Password=demo-only\ntoken {GitHub}\nkey AKIAZ7Q3PROBEPROBE01\n"),
                (Path.Combine("keys", "demo.pem"), "-----BEGIN EC PRIVATE KEY-----\nMHcCAQEE\n-----END EC PRIVATE KEY-----\n"),
            ];

            var narrowed = await CheckAsync(allowed, Path.Combine(work.FullName, "allowed-publish"), files);
            var everything = await CheckAsync(allowed, Path.Combine(work.FullName, "everything"), (Path.Combine("other", "sample.txt"), $"token {GitHub}\n"));
            var notWhole = await CheckAsync(partial, Path.Combine(work.FullName, "partial-publish"), files);
            var outcomes = new List<(int Code, string Output)>();
            foreach (var (project, index) in refused.Select((project, index) => (project, index)))
            {
                outcomes.Add(await CheckAsync(project, Path.Combine(work.FullName, "refused-publish" + index), files));
            }

            var warned = await CheckAsync(stale, Path.Combine(work.FullName, "stale-publish"), ("appsettings.Client.json", "{}"));

            Assert.True(narrowed.Code != 0, narrowed.Output);
            var stripe = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Stripe))).ToLowerInvariant();
            Assert.Contains($"appsettings.Client.json(1,82): error AIOROS047: 'appsettings.Client.json' holds a value that looks like a Stripe key at 'Stripe:Key'", narrowed.Output, StringComparison.Ordinal);
            Assert.Contains($"Sha256=\"{stripe}\"", narrowed.Output, StringComparison.Ordinal);
            Assert.Contains("sample.txt(3,5): error AIOROS047: 'docs/sample.txt' holds a value that looks like an AWS access key", narrowed.Output, StringComparison.Ordinal);
            Assert.Contains("demo.pem(1,1): error AIOROS047: 'keys/demo.pem' holds a value that looks like a private key", narrowed.Output, StringComparison.Ordinal);
            Assert.Contains("no AiorosSecretScanAllow entry allows a private key", narrowed.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("GitHub token", narrowed.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("connection string's password", narrowed.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("names 'Stripe:Key'", narrowed.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("Analytics:Key", narrowed.Output, StringComparison.Ordinal);
            Assert.DoesNotContain(Stripe, narrowed.Output, StringComparison.Ordinal);
            Assert.Contains("error AIOROS047: 'other/sample.txt' holds a value that looks like a GitHub token", everything.Output, StringComparison.Ordinal);
            Assert.True(twice.Code == 0, twice.Output);
            Assert.True(broad.Code != 0, broad.Output);
            Assert.Contains("error AIOROS047: The AiorosSecretScanAllow entry for 'docs/two.txt' with Pattern=\"demo-.*\" matches more than one finding", broad.Output, StringComparison.Ordinal);
            Assert.True(notWhole.Code != 0, notWhole.Output);
            Assert.Contains("sample.txt(1,28): error AIOROS047: 'docs/sample.txt' holds a value that looks like a connection string's password", notWhole.Output, StringComparison.Ordinal);
            Assert.All(outcomes, outcome => Assert.True(outcome.Code != 0, outcome.Output));
            Assert.All(outcomes, outcome => Assert.Contains("error AIOROS047: The AiorosSecretScanAllow entry for 'docs/sample.txt' must name a Key (a configuration path or a line's name), a Pattern (a regular expression without backreferences or lookarounds that matches the whole value, never an empty one) or a Sha256 (the value's SHA-256 in hexadecimal)", outcome.Output, StringComparison.Ordinal));
            Assert.True(warned.Code == 0, warned.Output);
            Assert.Contains("warning AIOROS047: The AiorosSecretScanAllow entry for 'docs/gone.txt' with Key=\"Old:Token\" allows nothing", warned.Output, StringComparison.Ordinal);
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "INSTALL-28")]
    public async Task TheSecretCheckReadsEachFileInBoundedChunksInLinearTimeAsync()
    {
        var work = Directory.CreateTempSubdirectory("aioros-client-chunks-");
        try
        {
            var project = await ProjectAsync(work.FullName);
            var large = new StringBuilder(3_100_000);
            for (var line = 0; line < 40_000; line++)
            {
                large.Append('x', 74).Append('\n');
            }

            large.Append('y', 14_645).Append(" ghp_0123456789abcdefghijABCDEFGHIJ012345").Append('\n').Append('z', 64).Append('\n');
            static string Line(string piece) => new StringBuilder(2_097_152 + piece.Length).Insert(0, piece, 2_097_152 / piece.Length).Append('\n').ToString();
            (string, string)[] adversarial =
            [
                (Path.Combine("data", "large.txt"), large.ToString()),
                (Path.Combine("slow", "password.txt"), Line(";password=x")),
                (Path.Combine("slow", "begin.txt"), "-----BEGIN " + Line("A")),
                (Path.Combine("slow", "github.txt"), Line("ghp_")),
                (Path.Combine("slow", "jwt.txt"), Line("eyJ")),
                (Path.Combine("slow", "aws.txt"), Line("AKIA")),
                (Path.Combine("slow", "url.txt"), Line("://user:")),
                (Path.Combine("slow", "assigned.txt"), Line("token=")),
                (Path.Combine("slow", "base64.txt"), Line("QUFB")),
                (Path.Combine("data", "boundary.txt"), new string('a', 61_420) + ";Server=db;User Id=sa;Password=hunter22x" + new string('b', 100_000) + "\n"),
            ];

            var outcome = await CheckAsync(project, Path.Combine(work.FullName, "publish"), adversarial);
            var steps = new List<(string Name, long Once, long Twice)>();
            foreach (var (name, text) in adversarial.Skip(1).SkipLast(1))
            {
                steps.Add((name, await SecretScanSteps.HandedAsync(text), await SecretScanSteps.HandedAsync(Doubled(text))));
            }


            Assert.True(outcome.Code != 0, outcome.Output);
            Assert.Contains("large.txt(40001,14647): error AIOROS047: 'data/large.txt' holds a value that looks like a GitHub token", outcome.Output, StringComparison.Ordinal);
            Assert.Contains("boundary.txt(1,61442): error AIOROS047: 'data/boundary.txt' holds a value that looks like a connection string's password", outcome.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("'slow/password.txt'", outcome.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("could not be checked", outcome.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("MSB4018", outcome.Output, StringComparison.Ordinal);
            Assert.Empty(SecretScanSteps.Backtracking());
            Assert.All(steps, step => Assert.True(step.Once <= SecretScanSteps.PerCharacter * 2_097_152 && step.Twice <= (2 * step.Once) + SecretScanSteps.PerChunk, $"{step.Name}: {step.Once} characters handed for 2 MB, {step.Twice} for 4 MB."));
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    [Fact]
    [Trait("AC", "CLIENT-34")]
    public async Task EveryAppIsStrictByDefaultAsync()
    {
        (string, string)[] seen =
        [
            await SwitchAsync(string.Empty, string.Empty, ("Pages/Page.Loader.cs", "namespace Shop.Pages;\npublic static class PageLoader;\n")),
            await SwitchAsync("<AiorosServer>https://shop.example</AiorosServer>", string.Empty),
            await SwitchAsync(string.Empty, string.Empty, ("server/Orders.cs", "namespace Shop.Server;\npublic static class Orders;\n")),
            await SwitchAsync(string.Empty, "<ProjectReference Include=\"../Backend/Backend.csproj\" Aioros=\"Contract\" />"),
        ];

        Assert.Equal([("true", "true"), ("true", "true"), ("true", "true"), ("true", "true")], seen);
    }

    [Fact]
    [Trait("AC", "CLIENT-35")]
    public async Task AnExplicitFalseKeepsTheBoundaryDiagnosticsWarningsAsync()
    {
        Assert.Equal(("false", "false"), await SwitchAsync("<AiorosServer>https://shop.example</AiorosServer><AiorosClient>false</AiorosClient>", string.Empty, ("Server/Orders.cs", "namespace Shop.Server;\npublic static class Orders;\n")));
    }

    [Fact]
    [Trait("AC", "CLIENT-43")]
    public async Task TheBuildDescribesTheClientMarkToTheAnalyzerAsync()
    {
        var work = Directory.CreateTempSubdirectory("aioros-client-mark-");
        try
        {
            var project = await ProjectAsync(work.FullName, "<PackageReference Include=\"Microsoft.Data.Sqlite\" Version=\"11.0.1\" Aioros=\"Client\" />");
            var (code, output) = await DotnetAsync(["msbuild", project, "-restore", "-t:GenerateMSBuildEditorConfigFile", "-nologo"]);
            var boundary = Path.Combine(Path.GetDirectoryName(project)!, "obj", "Debug", "net11.0", "aioros", "boundary.txt");
            var lines = File.Exists(boundary) ? await File.ReadAllLinesAsync(boundary, TestContext.Current.CancellationToken) : [];
            var plain = await ProjectAsync(Directory.CreateDirectory(Path.Combine(work.FullName, "plain")).FullName, "<PackageReference Include=\"Humanizer.Core\" Version=\"2.14.1\" />");
            var (plainCode, plainOutput) = await DotnetAsync(["msbuild", plain, "-restore", "-t:GenerateMSBuildEditorConfigFile", "-nologo"]);
            var plainBoundary = Path.Combine(Path.GetDirectoryName(plain)!, "obj", "Debug", "net11.0", "aioros", "boundary.txt");
            var plainLines = File.Exists(plainBoundary) ? await File.ReadAllLinesAsync(plainBoundary, TestContext.Current.CancellationToken) : [];

            Assert.True(code == 0, output);
            Assert.True(plainCode == 0, plainOutput);
            Assert.Contains("reference|Humanizer|Humanizer.Core|", plainLines);
            Assert.Contains("client|Microsoft.Data.Sqlite", lines);
            Assert.Contains(lines, line => line.StartsWith("edge||Microsoft.Data.Sqlite/", StringComparison.Ordinal));
            Assert.Contains(lines, line => line.StartsWith("edge|Microsoft.Data.Sqlite/", StringComparison.Ordinal) && line.Contains("|Microsoft.Data.Sqlite.Core/", StringComparison.Ordinal));
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    /// <summary>
    /// The client switch the analyzers see, as the build writes it into their configuration, in a normal build and in
    /// an installer's build (<c>AiorosInstalled</c>) of an app with the given properties, items and files, beside a
    /// <c>Backend</c> class library it may reference.
    /// </summary>
    private static async Task<(string Build, string Installer)> SwitchAsync(string properties, string items, params (string Path, string Text)[] files)
    {
        var work = Directory.CreateTempSubdirectory("aioros-client-switch-");
        try
        {
            var project = await ProjectAsync(work.FullName, items, properties);
            var backend = Directory.CreateDirectory(Path.Combine(work.FullName, "Backend")).FullName;
            await File.WriteAllTextAsync(Path.Combine(backend, "Backend.csproj"), """<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>""", TestContext.Current.CancellationToken);
            foreach (var (path, text) in files)
            {
                var file = Path.Combine(Path.GetDirectoryName(project)!, path);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                await File.WriteAllTextAsync(file, text, TestContext.Current.CancellationToken);
            }

            return (await SeenAsync(project), await SeenAsync(project, Installed));
        }
        finally
        {
            work.Delete(recursive: true);
        }
    }

    private static async Task<string> SeenAsync(string project, params string[] properties)
    {
        var (code, output) = await DotnetAsync(["msbuild", project, "-restore", "-t:GenerateMSBuildEditorConfigFile", "-nologo", .. properties]);
        Assert.True(code == 0, output);
        var configuration = await File.ReadAllLinesAsync(Path.Combine(Path.GetDirectoryName(project)!, "obj", "Debug", "net11.0", "Shop.GeneratedMSBuildEditorConfig.editorconfig"), TestContext.Current.CancellationToken);
        return configuration.Single(line => line.StartsWith("build_property.AiorosClient = ", StringComparison.Ordinal))["build_property.AiorosClient = ".Length..];
    }

    private static string[] Files(string folder, string pattern) =>
        Directory.Exists(folder) ? [.. Directory.EnumerateFiles(folder, pattern, SearchOption.AllDirectories).Select(Path.GetFileName).Order(StringComparer.Ordinal)!] : [];

    private static async Task<string> ProjectAsync(string work, string items = "", string properties = "")
    {
        var folder = Directory.CreateDirectory(Path.Combine(work, "Shop")).FullName;
        var targets = Path.Combine(Root(AppContext.BaseDirectory), "src", "Aioros", "build", "Aioros.targets");
        var project = Path.Combine(folder, "Shop.csproj");
        await File.WriteAllTextAsync(project, $"""
            <Project Sdk="Microsoft.NET.Sdk.Web">
              <PropertyGroup>
                <TargetFramework>net11.0</TargetFramework>
                <AssemblyName>Shop</AssemblyName>
                <ImplicitUsings>enable</ImplicitUsings>
                {properties}
              </PropertyGroup>
              <ItemGroup>{items}</ItemGroup>
              <Import Project="{targets}" />
            </Project>
            """, TestContext.Current.CancellationToken);
        await File.WriteAllTextAsync(Path.Combine(folder, "Program.cs"), "System.Console.WriteLine(\"shop\");\n", TestContext.Current.CancellationToken);
        foreach (var (name, settings) in ((string, string)[])[
            ("appsettings.json", """{ "ConnectionStrings": { "Main": "Server=db;Password=server-only" } }"""),
            ("appsettings.Development.json", """{ "Payments": { "ApiKey": "development-only" } }"""),
            ("appsettings.Production.json", """{ "Payments": { "ApiKey": "production-only" } }"""),
            ("appsettings.Client.json", """{ "Shop": { "Banner": "Welcome" } }""")])
        {
            await File.WriteAllTextAsync(Path.Combine(folder, name), settings, TestContext.Current.CancellationToken);
        }

        return project;
    }

    private static Task<(int Code, string Output)> PublishAsync(string project, string output, params string[] properties) =>
        DotnetAsync(["publish", project, "-c", "Release", "-o", output, "-nologo", Tasks, .. properties]);

    private static string Doubled(string line) => line[..^1] + line;

    private static string Tasks =>
        "-p:AiorosBuildTasks=" + Path.Combine(Root(AppContext.BaseDirectory), "src", "Aioros.BuildTasks", "bin", typeof(ClientBuildTests).Assembly.GetCustomAttribute<AssemblyConfigurationAttribute>()!.Configuration, "netstandard2.0", "Aioros.BuildTasks.dll");

    private static Task<(int Code, string Output)> CheckAsync(string project, string publish, params (string Name, string Text)[] files) =>
        CheckBytesAsync(project, publish, [.. files.Select(file => (file.Name, Encoding.UTF8.GetBytes(file.Text)))]);

    private static async Task<(int Code, string Output)> CheckBytesAsync(string project, string publish, params (string Name, byte[] Bytes)[] files)
    {
        Directory.CreateDirectory(publish);
        foreach (var (name, bytes) in files)
        {
            var path = Path.Combine(publish, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllBytesAsync(path, bytes, TestContext.Current.CancellationToken);
        }

        return await DotnetAsync(["msbuild", project, "-t:AiorosClientCheck", "-restore:false", "-nologo", Installed, Server, Tasks, "-p:PublishDir=" + publish + Path.DirectorySeparatorChar]);
    }

    private static async Task<(int Code, string Output)> DotnetAsync(string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        BuildEnvironment.Isolate(start);

        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        return (process.ExitCode, await output + await error);
    }

    private static string Root(string directory) =>
        File.Exists(Path.Combine(directory, "Aioros.slnx")) ? directory : Root(Path.GetDirectoryName(directory) ?? throw new InvalidOperationException("The repository root was not found."));
}
