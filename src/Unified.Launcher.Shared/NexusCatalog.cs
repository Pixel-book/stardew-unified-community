using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Unified.Launcher.Shared;

// Public metadata only. The optional personal API request is confined to the private test build.
internal static class NexusCatalog
{
    internal const long ZipLimit = 128L * 1024 * 1024;
    private const string Api = "https://api.nexusmods.com";
    private const string Search = "query UnifiedMods($filter: ModsFilter) { mods(filter: $filter,sort:[{downloads:{direction:DESC}}], count: 12) { nodes {modId name version author summary game { domainName } } totalCount } }";
    private const string Files = "query UnifiedFiles($id: ID!) { modFiles(gameId:1303,modId:$id) {modId fileId name version categoryId size manager detectedFileExtension scannedV2 primary} }";
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    }) { Timeout = TimeSpan.FromSeconds(25) };

    private static HttpRequestMessage Request(HttpMethod method, Uri address)
    {
        var request = new HttpRequestMessage(method,address);
        request.Headers.UserAgent.ParseAdd($"StardewUnified/0.1.0 ({System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture}; {Environment.OSVersion.Platform})");
        request.Headers.Add("Application-Name","StardewUnified");
        request.Headers.Add("Application-Version","0.1.0");
        return request;
    }

    private static async Task<JsonDocument> JsonAsync(HttpClient client,HttpRequestMessage request,CancellationToken cancel)
    {
        using var response = await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancel).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new InvalidDataException(response.StatusCode switch
            {
                HttpStatusCode.TooManyRequests => "Nexus 请求过多，稍后再试。",
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "Nexus 未授权直接下载。请检查账户权限，或导入已获得的 ZIP。",
                _ => "Nexus 暂时无法提供这项内容，仍可使用本地模组。"
            });
        await response.Content.LoadIntoBufferAsync(2 * 1024 * 1024).ConfigureAwait(false);
        return JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(cancel),new() { MaxDepth=24 });
    }

    private static async Task<JsonElement> QueryAsync(HttpClient client,string query,object variables,CancellationToken cancel)
    {
        using var request = Request(HttpMethod.Post,new Uri(Api+"/v2/graphql"));
        request.Content = new StringContent(JsonSerializer.Serialize(new {query,variables}),Encoding.UTF8,"application/json");
        using var json = await JsonAsync(client,request,cancel);
        if (json.RootElement.TryGetProperty("errors",out _) || !json.RootElement.TryGetProperty("data",out var data) || data.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Nexus 查询未完成，换个关键词或稍后重试。");
        return data.Clone();
    }

    internal static async Task<object> SearchAsync(string? input,HttpClient? transport = null)
    {
        string term = input?.Trim() ?? "";
        foreach (var prefix in new[]{"Nexus:","Nexus：","#"})
            if (term.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)) term=term[prefix.Length..].Trim();
        if (term.Length is < 1 or > 90 || term.Any(char.IsControl)) throw new InvalidDataException("请输入模组名称或编号。");
        bool numeric = term.All(char.IsAsciiDigit);
        if (numeric && (!int.TryParse(term,out int id) || id<1)) throw new InvalidDataException("请输入有效的模组编号。");
        var filter = new Dictionary<string,object>
        {
            ["gameId"] = new[]{new { value="1303",op="EQUALS" }},
            ["adultContent"] = new[]{new { value=false,op="EQUALS" }},
            [numeric ? "modId" : "nameStemmed"] = new[]{new { value=term,op=numeric ? "EQUALS" : "MATCHES" }}
        };
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(16));
        var result = (await QueryAsync(transport??Client,Search,new {filter},timeout.Token)).GetProperty("mods");
        var matches = result.GetProperty("nodes").EnumerateArray().Where(row=>
            row.GetProperty("game").GetProperty("domainName").GetString()=="stardewvalley").Take(12)
            .Select(row=>new { number=row.GetProperty("modId").GetInt32(), name=row.GetProperty("name").GetString(),
                summary=OptionalSummary(row), version=row.GetProperty("version").GetString(), author=row.GetProperty("author").GetString() }).ToArray();
        return new { matches, total=result.GetProperty("totalCount").GetInt32() };
    }

    private static string? OptionalSummary(JsonElement row)
    {
        if (!row.TryGetProperty("summary",out var item) || item.ValueKind!=JsonValueKind.String) return null;
        var summary=item.GetString()?.Trim();
        return string.IsNullOrEmpty(summary) ? null : summary.Length<=3000 ? summary : summary[..3000];
    }

    internal sealed record ModFile(int Id,string Name,string Version,int Kb,bool Primary,bool Eligible);
    internal static async Task<ModFile[]> ListFilesAsync(int number,HttpClient? transport=null)
    {
        if (number<=0) throw new InvalidDataException("模组编号无效。");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(16));
        var data=await QueryAsync(transport??Client,Files,new {id=number},timeout.Token);
        return data.GetProperty("modFiles").EnumerateArray().Where(row=>
            row.GetProperty("modId").GetInt32()==number && row.GetProperty("categoryId").GetInt32() is 1 or 2 or 3)
            .Select(row=>new ModFile(row.GetProperty("fileId").GetInt32(),row.GetProperty("name").GetString()??"",
                row.GetProperty("version").GetString()??"",row.GetProperty("size").GetInt32(),row.GetProperty("primary").GetInt32()==1,
                row.GetProperty("manager").GetInt32()==1 &&
                row.GetProperty("scannedV2").GetString()=="VERIFIED" &&
                string.Equals(row.GetProperty("detectedFileExtension").GetString(),"zip",StringComparison.OrdinalIgnoreCase)
                && row.GetProperty("size").GetInt32()<=ZipLimit/1024))
            .OrderByDescending(f=>f.Primary).ThenByDescending(f=>f.Id).Take(40).ToArray();
    }

    private static string RequireKey(string? auth)
    {
        if (auth == null || auth.Length is < 16 or > 2048 || auth.Any(c=>c<'!' || c>'~'))
            throw new InvalidDataException("请输入你本人的 Nexus API 密钥。");
        return auth;
    }

    // Do not persist the key or return Nexus' detailed account object to the WebView.
    internal static async Task<object> ValidateAccountAsync(string? auth,HttpClient? transport=null)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(16));
        using var request = Request(HttpMethod.Get,new Uri(Api+"/v1/users/validate"));
        request.Headers.Accept.ParseAdd("application/json");
        request.Headers.Add("apikey",RequireKey(auth));
        using var json=await JsonAsync(transport??Client,request,timeout.Token);
        var account=json.RootElement;
        if (account.ValueKind!=JsonValueKind.Object || !account.TryGetProperty("is_premium",out var tier)
            || tier.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new InvalidDataException("Nexus 未返回可核对的账号权限。");
        return new { premium=tier.GetBoolean() };
    }

    internal static async Task DownloadAsync(int number,int file,string? auth,string output,HttpClient? transport=null)
    {
        if (auth == null || auth.Length is < 16 or > 2048 || auth.Any(c=>c<'!' || c>'~'))
            throw new InvalidDataException("直接下载需要本人的 Nexus API 密钥。未填写时可使用本地 ZIP。");
        var client = transport ?? Client;
        if (!(await ListFilesAsync(number,client)).Any(f=>f.Id==file && f.Eligible))
            throw new InvalidDataException("请选择当前模组中允许管理器下载且通过检查的 ZIP。");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var cancel = timeout.Token;
        // Never set the key on a shared client, pass it to the CDN or put it in a URL.
        using var request = Request(HttpMethod.Get,new Uri($"{Api}/v1/games/stardewvalley/mods/{number}/files/{file}/download_link.json"));
        request.Headers.Add("apikey",auth);
        using var links = await JsonAsync(client,request,cancel);
        foreach (var link in links.RootElement.EnumerateArray())
        {
            if (!link.TryGetProperty("URI",out var raw) || !Uri.TryCreate(raw.GetString(),UriKind.Absolute,out var url) ||
                url.Scheme!="https" || !url.IsDefaultPort || url.UserInfo.Length!=0 || !(url.IdnHost.EndsWith(".nexusmods.com",StringComparison.OrdinalIgnoreCase) ||
                url.IdnHost.EndsWith(".nexus-cdn.com",StringComparison.OrdinalIgnoreCase))) continue;
            using var download = Request(HttpMethod.Get,url);
            using var response = await client.SendAsync(download,HttpCompletionOption.ResponseHeadersRead,cancel);
            if (!response.IsSuccessStatusCode) continue;
            if (response.Content.Headers.ContentLength > ZipLimit) throw new InvalidDataException("文件超过 128 MB。");
            await using var source = await response.Content.ReadAsStreamAsync(cancel);
            await using var sink = new FileStream(output,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            var buffer = new byte[81920];
            int read;
            while ((read=await source.ReadAsync(buffer,cancel))>0)
            {
                if (sink.Length+read>ZipLimit) throw new InvalidDataException("文件超过 128 MB。");
                await sink.WriteAsync(buffer.AsMemory(0,read),cancel);
            }
            return;
        }
        throw new InvalidDataException("Nexus 未提供可用的下载线路，可改用本机 ZIP。");
    }
}
