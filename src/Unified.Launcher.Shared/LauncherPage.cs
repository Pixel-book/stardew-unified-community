using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Unified.Mods;

namespace Unified.Launcher.Shared;

/// <summary>Local-only UI contract used without loading MonoGame or SMAPI.</summary>
public static class LauncherPage
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { MaxDepth = 24 };
    internal static string Digest(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
    private static byte[] Asset(string name)
    {
        using var input = typeof(LauncherPage).Assembly.GetManifestResourceStream("Launcher." + name)
            ?? throw new FileNotFoundException("Missing launcher resource " + name);
        using var data = new MemoryStream();
        input.CopyTo(data);
        return data.ToArray();
    }

    public static string Render(string platform, string modsDirectory, string savesDirectory)
    {
        var root = new FarmLibrary(platform, modsDirectory, savesDirectory);
        var model = JsonSerializer.Serialize(root.Snapshot(), Json);
        using var version = JsonDocument.Parse(Asset("version.json"));
        var clientVersion = version.RootElement.GetProperty("version").GetString();
        var css = (Encoding.UTF8.GetString(Asset("app.css")) + "\n" + Encoding.UTF8.GetString(Asset("valley.css")))
            .Replace("@fontdata", Convert.ToBase64String(Asset("FusionPixel.woff2")));
        var page = new StringBuilder(css.Length + model.Length + 350000);
        page.Append("<!doctype html><html lang=\"zh-Hans\"><head><meta charset=\"utf-8\">")
            .Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1,viewport-fit=cover")
            .Append(platform is "ios" or "android" ? ",minimum-scale=1,maximum-scale=1,user-scalable=no" : "")
            .Append("\">")
            .Append("<meta http-equiv=\"Content-Security-Policy\" content=\"default-src 'none'; img-src data:; font-src data:; style-src 'unsafe-inline'; script-src 'unsafe-inline'; base-uri 'none'; form-action 'none'\">")
            .Append("<title>Stardew Unified</title><style>").Append(css)
            .Append("</style></head><body><div id=\"app\"></div><script>window.farmData=")
            .Append(model).Append(";window.suClientVersion=").Append(JsonSerializer.Serialize(clientVersion)).Append(";window.fontLicense=")
            .Append(JsonSerializer.Serialize(Encoding.UTF8.GetString(Asset("FusionPixel.LICENSE.txt")))).Append(";</script>");
        // Inert local data. Keep the offline CSP and never expose a file or network URL.
        page.Append("<script type=\"application/octet-stream\" id=\"orchard-track\">")
            .Append(Convert.ToBase64String(Asset("Orchard-Morning.mp3"))).Append("</script>");
        foreach (var file in new[]{"orchard.js","vue.runtime.global.prod.js","labels.js","landscape.js","pixel-art.js","app.render.js","app.js"})
            page.Append("<script>").Append(Encoding.UTF8.GetString(Asset(file)).Replace("</script", "<\\/script", StringComparison.OrdinalIgnoreCase)).Append("</script>");
        return page.Append("</body></html>").ToString();
    }

    // The local page never chooses paths or executable snippets. The host owns every local path.
    public static async Task<string> HandleAsync(string platform, string modsDirectory, string savesDirectory, string message)
    {
        int id = 0;
        string result;
        try
        {
            if (message.Length > 204800) throw new InvalidDataException("选择的项目过多。");
            var request = JsonSerializer.Deserialize<Call>(message, Json) ?? throw new InvalidDataException("请求无效。");
            id = request.Id;
            if (message.Length>16384 && request.Action is not ("zip" or "locale")) throw new InvalidDataException("选择的项目过多。");
            bool discovery = request.Action is "discover" or "search" or "files" or "nexus-account" or "client-update" or "catalog";
            if (!discovery) await Gate.WaitAsync().ConfigureAwait(false);
            try
            {
                object reply = await Task.Run(async () =>
                {
                    var library = new FarmLibrary(platform, modsDirectory, savesDirectory);
                    // Older pages sent a global "menu" selection. It can only edit a new-farm draft now.
                    var selection=request.Selection is { Kind:"menu", Target:"" } legacy
                        ? legacy with {Kind="create"} : request.Selection;
                    return request.Action switch
                    {
                        "discover" => (object)new { rooms = await DiscoverAsync().ConfigureAwait(false) },
                        "reload" => library.Snapshot(),
                        "panel" => await library.PanelAsync(request.Query??"status",request.Panel??new(),request.Auth),
                        "client-update" => ClientUpdates.Active?.Command(request.Query??"status",request.Update)
                            ?? throw new InvalidDataException("未配置更新源。"),
                        "launcher-music" => library.SetLauncherMusic(request.Query),
                        "language" or "theme" or "player" or "new-player" or "rename-player" or "forget"
                            => library.UpdatePlayer(request.Action,request.Query,request.Selection?.Target),
                        "journals" => library.Journals(),
                        "locale" => library.PreviewLocale(request.ModId??"",request.Version??"",request.Query??"",request.Ticket),
                        "game-options" => library.GameOptions(request.Options),
                        "lighting" => library.ChangeLighting(request.Lighting ?? throw new InvalidDataException("光影设置无效。")),
                        "catalog" => await library.CatalogAsync(request.Query=="refresh"),
                        "catalog-install" => await library.InstallCatalogAsync(selection ?? throw new InvalidDataException("请先选择农场。"),
                            request.ModId??"",request.Version??"",request.Number),
                        "search" => await NexusCatalog.SearchAsync(request.Query),
                        "files" => await NexusCatalog.ListFilesAsync(request.Number),
                        "nexus-account" => await NexusCatalog.ValidateAccountAsync(request.Auth),
                        "nexus" => throw new InvalidDataException("此 Nexus 文件没有经过兼容性校验，不能直接下载。请从原站取得 ZIP 后导入，或使用已验证的签名整合包。"),
                        "room-pack" => await library.DownloadRoomAsync(),
                        "zip" => await library.ImportChunkAsync(request.Upload??throw new InvalidDataException("缺少文件。")),
                        "cancel-zip" => library.CancelImport(request.Ticket),
                        "prepare" => await library.PrepareAsync(selection ?? throw new InvalidDataException("没有选择启动方式。"), true),
                        "remember" => await library.PrepareAsync(selection ?? throw new InvalidDataException("没有选择配置。"), false),
                        _ => throw new InvalidDataException("当前版本不支持这项操作。")
                    };
                }).ConfigureAwait(false);
                result = JsonSerializer.Serialize(new { ok = true, data = reply }, Json);
            }
            finally { if (!discovery) Gate.Release(); }
        }
        catch (Exception ex)
        {
            string messageText = ex switch
            {
                SocketException => "无法发现本地房间，请检查局域网权限或手动输入地址。",
                HttpRequestException => "无法下载模组，请检查资源地址、网络和服务器。",
                OperationCanceledException => "连接超时，请稍后重试。",
                CryptographicException => "签名或公钥不匹配。没有启用新资源。",
                UnauthorizedAccessException => "无法访问应用目录，请检查可用空间和文件权限。",
                _ => new string(ex.Message.Where(c => !char.IsControl(c)).Take(240).ToArray())
            };
            result = JsonSerializer.Serialize(new { ok = false, error = messageText }, Json);
        }
        return "window.suReply(" + id.ToString(System.Globalization.CultureInfo.InvariantCulture) + "," + result + ");";
    }

    // System mods are prepared by the native host. The user library always stays separate.
    public static string ResolveMods(string platform, string modsDirectory, string savesDirectory, string builtIns)
        => new FarmLibrary(platform, modsDirectory, savesDirectory).Activate(builtIns);

    public static string ResolveDesktop(string platform, string modsDirectory, string savesDirectory)
        => new FarmLibrary(platform, modsDirectory, savesDirectory).Activate(null);

    private sealed record Call(int Id, string Action, Selection? Selection,string? Query=null,int Number=0,int File=0,
        FarmLibrary.Chunk? Upload=null,string? Ticket=null,string? Auth=null,bool TrustCode=false,Dictionary<int,int>? Options=null,string? ModId=null,string? Version=null,LightingOptions? Lighting=null,UpdateOptions? Update=null,FarmLibrary.PanelRequest? Panel=null)
    {
        public override string ToString() => $"Launcher call {Id}";
    }

    // One standard Stardew discovery broadcast. No host or port enumeration.
    internal static async Task<string[]> DiscoverAsync(IPEndPoint? testEndpoint = null)
    {
        if (testEndpoint != null && !IPAddress.IsLoopback(testEndpoint.Address))
            throw new ArgumentException("Discovery overrides are loopback-only.");
        var destination = testEndpoint ?? new IPEndPoint(IPAddress.Broadcast, 24642);
        using var socket = new UdpClient(AddressFamily.InterNetwork) { EnableBroadcast = true };
        socket.Client.Bind(new IPEndPoint(testEndpoint == null ? IPAddress.Any : testEndpoint.Address, 0));
        byte[] discover = { 0x88, 0, 0, 0, 0 };
        await socket.SendAsync(discover, discover.Length, destination);
        var found = new HashSet<string>();
        using var deadline = new CancellationTokenSource(TimeSpan.FromMilliseconds(1700));
        try
        {
            while (!deadline.IsCancellationRequested && found.Count < 32)
            {
                var message = await socket.ReceiveAsync(deadline.Token);
                if (message.RemoteEndPoint.Port == destination.Port && IsStardew(message.Buffer))
                    found.Add(message.RemoteEndPoint.Address.ToString());
            }
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested) { }
        return found.OrderBy(s => s, StringComparer.Ordinal).ToArray();
    }

    internal static bool IsStardew(byte[] packet)
    {
        if (packet.Length is < 8 or > 1200 || packet[0] != 0x89) return false;
        int bits = packet[3] | (packet[4] << 8);
        if ((bits & 7) != 0 || bits/8 != packet.Length - 5) return false;
        try
        {
            using var r = new BinaryReader(new MemoryStream(packet, 5, packet.Length - 5, false), Encoding.UTF8);
            var version = r.ReadString();
            var name = r.ReadString();
            return version.Length is > 0 and < 80 && (name == "StardewValley" || name == "Stardew Unified Vanilla Gateway");
        }
        catch (Exception e) when (e is IOException or FormatException or ArgumentException) { return false; }
    }
}

internal sealed record Selection(string Kind, string Target, string[] Enabled, string Url = "", string Pin = "", string RequiredHash = "")
{
    public string? PanelFarm { get; init; }
    public Dictionary<string,string>? Locales { get; init; }
    public string? MapPack { get; init; }
    public string? FarmType { get; init; }
    public string? Instance { get; init; }
    // Informational only. Never trust the incoming UI to decide which server packages are required.
    public string[]? Resolved { get; init; }
    public string[]? Required { get; init; }
    public string[]? Hotkeys { get; init; }
    public string[]? ResolvedKeys { get; init; }
}
