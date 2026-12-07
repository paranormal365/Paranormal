#!/usr/bin/env dotnet
// IsHaunted's preparation of each published app for production, run by Site Deployer after it publishes a site
// and before it uploads it (its step 4, "Prepare"):
//
//   dotnet run site-deployer/prepare.cs -- <input.json>
//
// Site Deployer writes input.json for each site whose "prepare" setting names a step (ishaunted-api,
// ishaunted-website, ishaunted-video, ishaunted-canvas). It holds the step, the publish folder, the commit and the
// production connection string, and this website's own settings: the secrets file (SMTP, Stripe, Microsoft sign-in,
// Apple key ids), the Apple keys folder, the sidecar files folder and the four addresses. Those come from the
// website's "preparation" settings ("files" and "settings"), or else from its older "isHaunted" block, passed on as
// it is.
//
// This was Site Deployer's own IsHauntedPrepare.cs until 12/07/2026; it moved here so Site Deployer names no site.
// Each value is set exactly as before: ported from scripts\deploy-ishaunted.ps1 -StageOnly (publish and configure)
// followed by the MonsterASP re-pointing script. Lines it prints are shown in Site Deployer's results; it never
// prints a secret. Exit code 1 and a message: the deploy stops before anything is uploaded.

using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml;

try
{
    if (args.Length != 1 || !File.Exists(args[0]))
    {
        throw new PrepareException("Run by Site Deployer: dotnet run site-deployer/prepare.cs -- <input.json>");
    }
    var input = JsonEdit.Read(args[0]);
    new Prepare(input).Run();
    return 0;
}
catch (PrepareException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

/// <summary>Something that stops the deploy, said for the person deploying.</summary>
sealed class PrepareException(string message) : Exception(message);

sealed class Prepare
{
    private readonly string _step;
    private readonly string _dir;
    private readonly string _connection;
    private readonly string _commit;
    private readonly JsonObject _secrets;

    private readonly string _secretsFile;
    private readonly string _appleKeysFolder;
    private readonly string? _sidecarFilesFolder;
    private readonly string _siteUrl;
    private readonly string _apiUrl;
    private readonly string _videoUrl;
    private readonly string _canvasUrl;

    public Prepare(JsonObject input)
    {
        _step = JsonEdit.GetString(input, "step") ?? "";
        _dir = JsonEdit.GetString(input, "publishFolder") ?? throw new PrepareException("input.json names no publishFolder.");
        _connection = JsonEdit.GetString(input, "connectionString") ?? "";
        _commit = JsonEdit.GetString(input, "commit") ?? "";

        // The website's preparation settings, or else its older isHaunted block as Site Deployer kept it.
        string? Setting(string name, string? fallback = null) =>
            JsonEdit.GetString(input, "files:" + name) ?? JsonEdit.GetString(input, "settings:" + name)
            ?? JsonEdit.GetString(input, "extra:isHaunted:" + name) ?? fallback;
        _secretsFile = Setting("secretsFile") ?? "";
        _appleKeysFolder = Setting("appleKeysFolder") ?? "";
        _sidecarFilesFolder = Setting("sidecarFilesFolder");
        _siteUrl = Setting("siteUrl", "https://ishaunted.com")!;
        _apiUrl = Setting("apiUrl", "https://api.ishaunted.com")!;
        _videoUrl = Setting("videoUrl", "https://video.ishaunted.com")!;
        _canvasUrl = Setting("canvasUrl", "https://canvas.ishaunted.com")!;

        if (!File.Exists(_secretsFile))
        {
            throw new PrepareException($"IsHaunted's secrets file is not at {_secretsFile}. Copy it there, or fix secretsFile in the website's settings.");
        }
        if (!Directory.Exists(_appleKeysFolder))
        {
            throw new PrepareException($"IsHaunted's appleKeysFolder is not there: {_appleKeysFolder}");
        }
        _secrets = JsonEdit.Read(_secretsFile);
        ValidateStripe();
    }

    private string? Secret(string path) => JsonEdit.GetString(_secrets, path);

    private string[] Origins => [_siteUrl, _siteUrl.Replace("https://", "https://www."), _videoUrl, _canvasUrl];

    private static void Say(string line) => Console.WriteLine(line);

    /// <summary>The Stripe checks from deploy-ishaunted.ps1: a key in the wrong slot fails silently later.</summary>
    private void ValidateStripe()
    {
        var secret = Secret("StripeSecretKey");
        var webhook = Secret("StripeWebhookSecret");
        var publishable = Secret("StripePublishableKey");
        if (secret is not null && !secret.StartsWith("sk_"))
        {
            throw new PrepareException(secret.StartsWith("pk_")
                ? "StripeSecretKey in the secrets file holds a PUBLISHABLE key (pk_...). Put the secret key (sk_live_...) there."
                : "StripeSecretKey in the secrets file does not start with sk_.");
        }
        if (webhook is not null && !webhook.StartsWith("whsec_"))
        {
            throw new PrepareException("StripeWebhookSecret in the secrets file does not start with whsec_ (it is on the webhook endpoint's page in Stripe, not the API keys page).");
        }
        if (publishable is not null && !publishable.StartsWith("pk_"))
        {
            throw new PrepareException("StripePublishableKey in the secrets file does not start with pk_. A secret key there would reach every buyer's browser.");
        }
        if (secret is not null && publishable is not null && secret.StartsWith("sk_live_") != publishable.StartsWith("pk_live_"))
        {
            throw new PrepareException("StripeSecretKey and StripePublishableKey are from different modes (one live, one test).");
        }
        if (secret is not null && secret.StartsWith("sk_test_"))
        {
            Say("WARNING: StripeSecretKey is a TEST key: real cards will be refused.");
        }
        if (Secret("SmtpPassword") is null)
        {
            Say("WARNING: SmtpPassword is not in the secrets file: email will fail.");
        }
    }

    /// <summary>The key file a secret names (a Windows path in the secrets file), found by its name in the keys folder.</summary>
    private string? KeyFile(string secretName)
    {
        var named = Secret(secretName);
        if (named is null)
        {
            return null;
        }
        var name = named.Split('\\', '/').Last();
        var path = Path.Combine(_appleKeysFolder, name);
        if (!File.Exists(path))
        {
            throw new PrepareException($"The secrets file names the Apple key {name} ({secretName}), but it is not in {_appleKeysFolder}. Copy it there.");
        }
        return path;
    }

    private static void RequireFiles(string dir, params string[] files)
    {
        foreach (var f in files)
        {
            if (!File.Exists(Path.Combine(dir, f)))
            {
                throw new PrepareException($"The publish produced no {f}, so the server could not run it.");
            }
        }
    }

    private void Carry(JsonObject cfg, (string Setting, string Secret)[] pairs)
    {
        foreach (var (setting, secret) in pairs)
        {
            var v = Secret(secret);
            if (v is not null)
            {
                JsonEdit.Set(cfg, setting, v);
            }
            else
            {
                Say($"{setting} not set (that feature stays off)");
            }
        }
    }

    private static void RemoveIfThere(string path)
    {
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private void WriteStamp(string wwwroot)
    {
        var stamp = Guid.NewGuid().ToString("N");
        File.WriteAllText(Path.Combine(wwwroot, "build-info.json"),
            $"{{\"stamp\":\"{stamp}\",\"commit\":\"{_commit}\",\"stampedUtc\":\"{DateTime.UtcNow:o}\"}}");
    }

    public void Run()
    {
        switch (_step)
        {
            case "ishaunted-api": Api(_dir); break;
            case "ishaunted-website": Website(_dir); break;
            case "ishaunted-video": Editor(_dir, video: true); break;
            case "ishaunted-canvas": Editor(_dir, video: false); break;
            default: throw new PrepareException($"The website's settings name a preparation step \"{_step}\" site-deployer/prepare.cs does not know.");
        }
    }

    private void Api(string dir)
    {
        RequireFiles(dir, "Ben.Data.WebApi.dll", "web.config");
        var cfgPath = Path.Combine(dir, "appsettings.json");
        var cfg = JsonEdit.Read(cfgPath);
        JsonEdit.Set(cfg, "ConnectionStrings:BenDbConnectionString", _connection);
        JsonEdit.SetSerilogConnectionString(cfg, _connection);
        Carry(cfg,
        [
            ("TelerikKey", "TelerikKey"),
            ("Maps:TeamId", "AppleTeamId"), ("Maps:KeyId", "AppleMapsKeyId"),
            ("AzureAd:TenantId", "AzureAd:TenantId"), ("AzureAd:ClientId", "AzureAd:ClientId"),
            ("SeedData:SuperAdmin:Email", "SeedSuperAdmin:Email"), ("SeedData:SuperAdmin:DisplayName", "SeedSuperAdmin:DisplayName"),
            ("RateLimits:AuthPerMinute", "RateLimitAuthPerMinute"),
            ("Apple:TeamId", "AppleTeamId"), ("Apple:KeyId", "AppleSignInKeyId"),
            ("Apns:KeyId", "ApnsKeyId"),
        ]);
        JsonEdit.Remove(cfg, "SeedData:SuperAdmin:Password");
        JsonEdit.Set(cfg, "FileStorage:RootPath", @"App_Data\uploads");
        JsonEdit.Set(cfg, "AppBaseUrl", _siteUrl);
        JsonEdit.Set(cfg, "SiteIdentity:BaseUrl", _siteUrl);
        JsonEdit.Set(cfg, "SiteIdentity:ApiBaseUrl", _apiUrl);
        JsonEdit.Set(cfg, "Cors:AllowedOrigins", new JsonArray(Origins.Select(o => (JsonNode?)JsonValue.Create(o)).ToArray()));
        // Blank: the API finds App_Data\Tools\ffmpeg.exe itself, and the upload skips App_Data\Tools so it survives.
        JsonEdit.Set(cfg, "MediaTools:FfmpegPath", "");

        var keys = Path.Combine(dir, "App_Data", "keys");
        Directory.CreateDirectory(keys);
        var keyCount = 0;
        foreach (var (setting, secret) in new[] { ("Maps:PrivateKeyPath", "AppleMapsKeyPath"), ("Apple:PrivateKeyPath", "AppleSignInKeyPath"), ("Apns:PrivateKeyPath", "ApnsKeyPath") })
        {
            if (KeyFile(secret) is { } key)
            {
                File.Copy(key, Path.Combine(keys, Path.GetFileName(key)), true);
                JsonEdit.Set(cfg, setting, @"App_Data\keys\" + Path.GetFileName(key));
                keyCount++;
            }
        }
        JsonEdit.Write(cfgPath, cfg);
        RemoveIfThere(Path.Combine(dir, "appsettings.Development.json"));
        RemoveIfThere(Path.Combine(dir, "appsettings.Production.json"));

        var wc = Path.Combine(dir, "web.config");
        WebConfigEdit.SetEnvironment(wc, "ASPNETCORE_ENVIRONMENT", "Production");
        WebConfigEdit.SetRequestLimit(wc, 4294967295);
        foreach (var (env, secret) in new[] { ("Smtp__Password", "SmtpPassword"), ("Stripe__SecretKey", "StripeSecretKey"), ("Stripe__WebhookSecret", "StripeWebhookSecret"), ("Stripe__PublishableKey", "StripePublishableKey") })
        {
            if (Secret(secret) is { } v)
            {
                WebConfigEdit.SetEnvironment(wc, env, v);
            }
        }
        Say($"api.ishaunted.com prepared: database, uploads in App_Data\\uploads, {Origins.Length} CORS origins, {keyCount} key file(s), secrets in web.config");
    }

    private void Website(string dir)
    {
        RequireFiles(dir, "Ben.Web.Website.dll", "web.config");
        WriteStamp(Path.Combine(dir, "wwwroot"));
        var cfgPath = Path.Combine(dir, "appsettings.json");
        var cfg = JsonEdit.Read(cfgPath);
        JsonEdit.Set(cfg, "WebApi:BaseUrl", _apiUrl);
        JsonEdit.Set(cfg, "SiteIdentity:BaseUrl", _siteUrl);
        JsonEdit.SetSerilogConnectionString(cfg, _connection);
        Carry(cfg,
        [
            ("AzureAd:TenantId", "AzureAd:TenantId"), ("AzureAd:ClientId", "AzureAd:ClientId"),
            ("DownstreamApis:BenWebApi:Scope", "AzureAd:ApiScope"),
            ("Maps:TeamId", "AppleTeamId"), ("Maps:KeyId", "AppleMapsKeyId"),
        ]);
        JsonEdit.Set(cfg, "VideoEditor:StandaloneUrl", _videoUrl + "/");
        JsonEdit.Set(cfg, "CanvasEditor:StandaloneUrl", _canvasUrl + "/");
        JsonEdit.Set(cfg, "Maps:AllowedTokenOrigins", new JsonArray(JsonValue.Create(_canvasUrl)));
        var keys = Path.Combine(dir, "App_Data", "keys");
        Directory.CreateDirectory(keys);
        if (KeyFile("AppleMapsKeyPath") is { } maps)
        {
            File.Copy(maps, Path.Combine(keys, Path.GetFileName(maps)), true);
            JsonEdit.Set(cfg, "Maps:PrivateKeyPath", @"App_Data\keys\" + Path.GetFileName(maps));
        }
        JsonEdit.Write(cfgPath, cfg);
        RemoveIfThere(Path.Combine(dir, "appsettings.Development.json"));
        RemoveIfThere(Path.Combine(dir, "appsettings.Production.json"));

        var wc = Path.Combine(dir, "web.config");
        WebConfigEdit.SetEnvironment(wc, "ASPNETCORE_ENVIRONMENT", "Production");
        WebConfigEdit.SetRequestLimit(wc, 4294967295);
        if (Secret("AzureAd:ClientSecret") is { } entra)
        {
            WebConfigEdit.SetEnvironment(wc, "AzureAd__ClientSecret", entra);
        }
        else if (Secret("AzureAd:ClientId") is not null)
        {
            Say("WARNING: AzureAd:ClientId is set but AzureAd:ClientSecret is not: Microsoft sign-in will fail.");
        }
        // The old single-site paths keep working (from the MonsterASP re-pointing script). CRLF between the rules
        // whatever this file's own line endings are, as Site Deployer always wrote them.
        WebConfigEdit.SetRewrite(wc, ($$"""
            <rewrite><rules>
              <rule name="old /webapi to api.ishaunted.com" stopProcessing="true"><match url="^webapi/(.*)" /><action type="Redirect" url="{{_apiUrl}}/{R:1}" appendQueryString="true" redirectType="Temporary" /></rule>
              <rule name="old video editor path" stopProcessing="true"><match url="^editors/video/?(.*)" /><action type="Redirect" url="{{_videoUrl}}/{R:1}" appendQueryString="true" redirectType="Permanent" /></rule>
              <rule name="old canvas editor path" stopProcessing="true"><match url="^editors/canvas/?(.*)" /><action type="Redirect" url="{{_canvasUrl}}/{R:1}" appendQueryString="true" redirectType="Permanent" /></rule>
              <rule name="old sidecar downloads" stopProcessing="true"><match url="^files/(.*)" /><action type="Redirect" url="{{_videoUrl}}/files/{R:1}" redirectType="Permanent" /></rule>
            </rules></rewrite>
            """).ReplaceLineEndings("\r\n"));
        Say($"ishaunted.com prepared: API {_apiUrl}, editors on their subdomains, old paths redirect");
    }

    private void Editor(string dir, bool video)
    {
        var www = Path.Combine(dir, "wwwroot");
        if (!Directory.Exists(www))
        {
            throw new PrepareException($"The publish produced no wwwroot in {dir}.");
        }
        var index = Path.Combine(www, "index.html");
        var html = File.ReadAllText(index);
        var rx = new Regex("<base\\s+href=\"[^\"]*\"\\s*/?>");
        var count = rx.Matches(html).Count;
        if (count != 1)
        {
            throw new PrepareException($"Expected one <base href> in index.html, found {count}.");
        }
        File.WriteAllText(index, rx.Replace(html, "<base href=\"/\" />", 1), new UTF8Encoding(false));

        var cfgPath = Path.Combine(www, "appsettings.json");
        var cfg = JsonEdit.Read(cfgPath);
        if (video)
        {
            JsonEdit.Set(cfg, "BenVideo:WebApiBaseUrl", _apiUrl);
        }
        else
        {
            JsonEdit.Set(cfg, "Canvas:WebApiBaseUrl", _apiUrl);
            JsonEdit.Set(cfg, "Canvas:SiteBaseUrl", _siteUrl);
            JsonEdit.Set(cfg, "Canvas:MapTokenUrl", _siteUrl + "/auth/mapkit-token");
        }
        JsonEdit.Write(cfgPath, cfg);
        RemoveIfThere(Path.Combine(www, "appsettings.Development.json"));
        // Publish pre-compresses every file, so the patched ones still have .br and .gz copies of the old bytes.
        foreach (var name in new[] { "index.html", "appsettings.json", "appsettings.Development.json" })
        {
            RemoveIfThere(Path.Combine(www, name + ".br"));
            RemoveIfThere(Path.Combine(www, name + ".gz"));
        }
        var webConfig = Path.Combine(www, "web.config");
        if (!File.Exists(webConfig))
        {
            throw new PrepareException("There is no web.config in the editor's publish: the server would refuse its .wasm and .dat files.");
        }
        if (!video && Regex.IsMatch(File.ReadAllText(webConfig), "Cross-Origin-(Embedder|Opener)-Policy"))
        {
            throw new PrepareException("The canvas web.config must not ask for cross-origin isolation: the Apple map tiles would fail.");
        }
        WriteStamp(www);
        if (video && !string.IsNullOrWhiteSpace(_sidecarFilesFolder))
        {
            var from = Path.Combine(_sidecarFilesFolder, "sidecar-video");
            if (Directory.Exists(from))
            {
                CopyTree(from, Path.Combine(www, "files", "sidecar-video"));
                Say("sidecar downloads added under /files");
            }
            else
            {
                Say($"WARNING: no sidecar-video folder in {_sidecarFilesFolder}: the downloads already on the server stay as they are.");
            }
        }
        Say($"{(video ? "video" : "canvas")}.ishaunted.com prepared: base href /, API {_apiUrl}");
    }

    private static void CopyTree(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, true);
        }
    }
}

/// <summary>Reads and changes JSON settings with the .NET "A:B:C" paths (as Site Deployer's JsonEdit).</summary>
static class JsonEdit
{
    private static JsonSerializerOptions Indented() => new()
    {
        WriteIndented = true,
        NewLine = "\r\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static JsonObject Read(string path) =>
        JsonNode.Parse(File.ReadAllText(path), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject
        ?? throw new PrepareException($"{Path.GetFileName(path)} is not a JSON object.");

    public static void Write(string path, JsonObject o) =>
        File.WriteAllText(path, o.ToJsonString(Indented()) + "\r\n", new UTF8Encoding(false));

    public static JsonNode? Get(JsonNode? root, string path)
    {
        var node = root;
        foreach (var part in path.Split(':'))
        {
            if (node is not JsonObject o || !o.TryGetPropertyValue(part, out node))
            {
                return null;
            }
        }
        return node;
    }

    public static string? GetString(JsonNode? root, string path)
    {
        var n = Get(root, path);
        if (n is JsonValue v)
        {
            if (v.TryGetValue<string>(out var s))
            {
                return s.Length == 0 ? null : s;
            }
            return v.ToJsonString();
        }
        return null;
    }

    public static void Set(JsonObject root, string path, JsonNode? value)
    {
        var parts = path.Split(':');
        var node = root;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (node[parts[i]] is not JsonObject child)
            {
                child = new JsonObject();
                node[parts[i]] = child;
            }
            node = child;
        }
        node[parts[^1]] = value;
    }

    public static bool Remove(JsonObject root, string path)
    {
        var parts = path.Split(':');
        var parent = parts.Length == 1 ? root : Get(root, string.Join(':', parts[..^1])) as JsonObject;
        return parent?.Remove(parts[^1]) ?? false;
    }

    /// <summary>Serilog's SQL sink keeps its own copy of the connection string.</summary>
    public static int SetSerilogConnectionString(JsonObject cfg, string cs)
    {
        var count = 0;
        if (Get(cfg, "Serilog:WriteTo") is JsonArray sinks)
        {
            foreach (var sink in sinks)
            {
                if (sink?["Args"] is JsonObject args && args.ContainsKey("connectionString"))
                {
                    args["connectionString"] = cs;
                    count++;
                }
            }
        }
        return count;
    }
}

/// <summary>Changes a published web.config (it is written fresh by every dotnet publish), as Site Deployer's WebConfigEdit.</summary>
static class WebConfigEdit
{
    private static XmlDocument Load(string path)
    {
        var xml = new XmlDocument { PreserveWhitespace = true };
        xml.Load(path);
        return xml;
    }

    /// <summary>The element is &lt;environmentVariable&gt;, never &lt;add&gt; (an &lt;add&gt; makes IIS answer every request with a 500).</summary>
    public static void SetEnvironment(string path, string name, string value)
    {
        var xml = Load(path);
        var ancm = xml.SelectSingleNode("//aspNetCore") as XmlElement ?? throw new PrepareException($"There is no <aspNetCore> in {path}.");
        var vars = ancm.SelectSingleNode("environmentVariables") as XmlElement;
        if (vars is null)
        {
            vars = xml.CreateElement("environmentVariables");
            ancm.AppendChild(vars);
        }
        foreach (var stale in vars.SelectNodes($"add[@name='{name}']")!.Cast<XmlNode>().ToList())
        {
            vars.RemoveChild(stale);
        }
        if (vars.SelectSingleNode($"environmentVariable[@name='{name}']") is not XmlElement e)
        {
            e = xml.CreateElement("environmentVariable");
            e.SetAttribute("name", name);
            vars.AppendChild(e);
        }
        e.SetAttribute("value", value);
        xml.Save(path);
    }

    /// <summary>IIS's 30 MB upload limit raised (video uploads), and the Server header left out.</summary>
    public static void SetRequestLimit(string path, long bytes)
    {
        var xml = Load(path);
        var sws = xml.SelectSingleNode("/configuration/location/system.webServer") ?? xml.SelectSingleNode("/configuration/system.webServer")
            ?? throw new PrepareException($"There is no <system.webServer> in {path}.");
        XmlNode node = sws;
        foreach (var name in new[] { "security", "requestFiltering", "requestLimits" })
        {
            var child = node.SelectSingleNode(name);
            if (child is null)
            {
                child = xml.CreateElement(name);
                node.AppendChild(child);
            }
            node = child;
        }
        ((XmlElement)node).SetAttribute("maxAllowedContentLength", bytes.ToString());
        ((XmlElement)node.ParentNode!).SetAttribute("removeServerHeader", "true");
        xml.Save(path);
    }

    /// <summary>Replaces the &lt;rewrite&gt; section with these rules.</summary>
    public static void SetRewrite(string path, string rulesXml)
    {
        var xml = Load(path);
        var ws = xml.SelectSingleNode("//system.webServer") ?? xml.SelectSingleNode("//location")
            ?? throw new PrepareException($"There is no system.webServer in {path}.");
        if (ws.SelectSingleNode("rewrite") is { } old)
        {
            ws.RemoveChild(old);
        }
        var frag = xml.CreateDocumentFragment();
        frag.InnerXml = rulesXml;
        ws.AppendChild(frag);
        xml.Save(path);
    }
}
