using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;

namespace Unified.Launcher.Shared;

internal sealed partial class FarmLibrary
{
    internal sealed record PanelRequest(string Address="", string Pin="", string Name="", string Farm="", string Layout="", int Cabins=1);
    private sealed record PanelBinding(string Address, string Pin, string Name);
    private sealed record PanelUser(string Name, string Role);
    private sealed record ClientPack(string Url,string Pin,string RequiredHash,string? ContentId);
    private sealed record PanelFarm(string Id, string Version, string Label, int Port, bool Running, bool Launcher, string? Harvest, ClientPack? Pack=null);
    private sealed record PanelState(PanelUser User, PanelFarm[] Farms, string[] Layouts);
    private sealed record PanelPass(int Port, string User);
    private sealed record PanelSession(string Scope, PanelBinding Binding, HttpClient Http);
    // All panel commands and PrepareAsync run within the launcher gate. No cookie or password is persisted.
    private static PanelSession? loggedIn;
    private string BindingPath => Path.Combine(root,"panel-"+PlayerSettings().Player+".json");
    private PanelBinding? ReadPanel(bool forConnection=false)
    {
        // Damage to a saved binding must not block offline play or silently reset a trusted pin.
        try
        {
            if (!File.Exists(BindingPath)) return null;
            var entry=Read<PanelBinding>(BindingPath);
            if (entry.Pin is not { Length:64 } || !entry.Pin.All(Uri.IsHexDigit) ||
                string.IsNullOrWhiteSpace(entry.Name) || string.IsNullOrWhiteSpace(entry.Address) ||
                PanelAddress(entry.Address).Authority!=entry.Address)
                throw new InvalidDataException();
            return entry;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or UriFormatException)
        {
            if (forConnection) throw new InvalidDataException("面板绑定文件异常，请先核实本机保存的证书。");
            return null;
        }
    }
    private PanelSession CurrentPanel() => loggedIn is { } session && session.Scope==BindingPath
        ? session : throw new InvalidDataException("请先登录托管面板。");

    internal static Uri PanelAddress(string address)
    {
        string host=address.Trim();
        if (host.StartsWith("https://",StringComparison.OrdinalIgnoreCase)) host=host[8..];
        host=host.TrimEnd('/');
        if (!RoomAddress.IsValid(host) || host.IndexOfAny(new[]{'@','/','\\','?','#','%'})>=0)
            throw new InvalidDataException("请填写服务器地址和面板端口。");
        return new Uri("https://"+host+(host.Contains(':')?"":":8462")+"/api/");
    }

    // Reuse a pinned login only for the selected local feed. Never send the panel cookie to an external mirror.
    internal sealed class PanelPackTransport(HttpClient session, Uri feed) : HttpMessageHandler
    {
        internal static bool Accepts(Uri api,Uri feed)
        {
            var root=new Uri(api,"client-packs/");
            if(!root.IsBaseOf(feed) || feed.UserInfo!="" || feed.Query!="" || feed.Fragment!="" ||
                feed.Scheme!="https" || feed.AbsolutePath.Length<=root.AbsolutePath.Length+1 || !feed.AbsolutePath.EndsWith('/')) return false;
            string name=feed.AbsolutePath[root.AbsolutePath.Length..^1];
            return name.Length is >0 and <=48 && char.IsAsciiLetterOrDigit(name[0]) &&
                name.All(c=>char.IsAsciiLetterOrDigit(c)||c is '-' or '_');
        }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken stop)
        {
            var uri=message.RequestUri;
            if (message.Method!=HttpMethod.Get || uri==null || !Accepts(session.BaseAddress!,feed) ||
                !feed.IsBaseOf(uri) || uri.UserInfo!="" || uri.Query!="" || uri.Fragment!="" ||
                uri.Segments.Length!=feed.Segments.Length+1)
                throw new InvalidDataException("无效的面板资源路径。");
            return session.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,stop);
        }
    }

    private static HttpClient PanelClient(Uri uri,string? expected,Action<string>? inspect=null)
    {
        var handler=new SocketsHttpHandler {UseProxy=false,AllowAutoRedirect=false,UseCookies=true,
            CookieContainer=new CookieContainer(),ConnectTimeout=TimeSpan.FromSeconds(6),MaxResponseHeadersLength=16};
        handler.SslOptions.RemoteCertificateValidationCallback=(_,cert,_,_) =>
        {
            if (cert is not X509Certificate2 leaf || DateTime.UtcNow<leaf.NotBefore.ToUniversalTime()
                || DateTime.UtcNow>leaf.NotAfter.ToUniversalTime()) return false;
            var actual=Convert.ToHexString(SHA256.HashData(leaf.RawData));
            if (inspect!=null) { inspect(actual); return true; } // Public /session probe only, no credentials.
            return actual.Equals(expected,StringComparison.OrdinalIgnoreCase);
        };
        var http=new HttpClient(handler){BaseAddress=uri,Timeout=TimeSpan.FromSeconds(16),MaxResponseContentBufferSize=1024*1024};
        http.DefaultRequestHeaders.Add("X-Farm-Panel","1");
        http.DefaultRequestHeaders.Add("Origin",uri.GetLeftPart(UriPartial.Authority));
        return http;
    }

    private static async Task<T> PanelApi<T>(HttpClient http,string path,object? body=null)
    {
        using var req=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,path);
        if(body!=null) req.Content=new StringContent(JsonSerializer.Serialize(body,LauncherPage.Json),Encoding.UTF8,"application/json");
        HttpResponseMessage reply;
        try { reply=await http.SendAsync(req); }
        catch(HttpRequestException){throw new InvalidDataException("面板连接失败，请核对地址、端口和证书指纹。");}
        using(reply)
        {
            if(!reply.IsSuccessStatusCode)
                throw new InvalidDataException(reply.StatusCode switch {
                    HttpStatusCode.Unauthorized => "账号密码错误或登录已过期。",
                    HttpStatusCode.Forbidden => "当前账号或网络没有此权限。",
                    HttpStatusCode.TooManyRequests => "登录过于频繁，请稍后再试。",
                    _ => "面板未完成操作，请刷新服务器列表。"});
            return JsonSerializer.Deserialize<T>(await reply.Content.ReadAsByteArrayAsync(),LauncherPage.Json)
                ?? throw new InvalidDataException("面板响应无效。");
        }
    }

    private static async Task<PanelState> PanelStatus(PanelSession s)
    {
        var data=await PanelApi<PanelState>(s.Http,"status");
        if (data.User?.Name!=s.Binding.Name || data.Farms==null || data.Farms.Length>16 || data.Layouts==null ||
            data.Farms.Any(f=>f.Id is not {Length:24} || !f.Id.All(Uri.IsHexDigit) || f.Port is <1024 or >65535 ||
                f.Version is not {Length:24} || !f.Version.All(Uri.IsHexDigit)))
            throw new InvalidDataException("面板响应无效。");
        return data;
    }

    internal async Task<object> PanelAsync(string action,PanelRequest req,string? password)
    {
        if (action=="probe")
        {
            Uri uri=PanelAddress(req.Address);
            var saved=ReadPanel(true);
            string? fingerprint=null;
            using var http=PanelClient(uri,null,p=>fingerprint=p);
            var probe=await PanelApi<JsonElement>(http,"session");
            if(fingerprint==null || !probe.TryGetProperty("active",out var active) || active.ValueKind!=JsonValueKind.False)
                throw new InvalidDataException("面板响应无效。");
            if(saved?.Address==uri.Authority && saved.Pin!=fingerprint)
                throw new InvalidDataException("服务器证书已变化，请先向管理员核实。");
            return new {address=uri.Authority,pin=fingerprint,known=saved?.Address==uri.Authority};
        }
        if (action=="login")
        {
            var uri=PanelAddress(req.Address);
            if(req.Pin is not {Length:64} || !req.Pin.All(Uri.IsHexDigit) || req.Name.Length is <2 or >32 ||
                string.IsNullOrEmpty(password) || password.Length>256) throw new InvalidDataException("请核对账号和面板指纹。");
            var saved=ReadPanel(true);
            if(saved?.Address==uri.Authority && !saved.Pin.Equals(req.Pin,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("服务器证书已变化，请先向管理员核实。");
            var binding=new PanelBinding(uri.Authority,req.Pin.ToUpperInvariant(),req.Name);
            var login=new PanelSession(BindingPath,binding,PanelClient(uri,req.Pin));
            try
            {
                var user=await PanelApi<PanelUser>(login.Http,"login",new {name=req.Name,password});
                if(user.Name!=req.Name) throw new InvalidDataException("面板账号不匹配。");
                var state=await PanelStatus(login);
                Replace(BindingPath,binding);
                loggedIn?.Http.Dispose();
                loggedIn=login;
                return state;
            }
            catch {login.Http.Dispose();throw;}
        }
        var s=CurrentPanel();
        if(action=="logout")
        {
            try { await PanelApi<JsonElement>(s.Http,"logout",new {}); }
            finally {s.Http.Dispose();loggedIn=null;}
            return new {signedOut=true};
        }
        var status=await PanelStatus(s);
        if(action=="status") return status;
        if(action=="create")
        {
            if(status.User.Role!="owner" || req.Name.Length is <1 or >12 || req.Name.Any(ch=>!char.IsLetterOrDigit(ch)) ||
                !status.Layouts.Contains(req.Layout) || req.Cabins is <1 or >7)
                throw new InvalidDataException("请核对农场名称、地图和小屋数。");
            var made=await PanelApi<PanelFarm>(s.Http,"farms",new {label=req.Name,newName=req.Name,
                layout=req.Layout,cabins=req.Cabins,mode="pause",idle=300,extra=0,ownerSeat=false,launcher=true});
            if(!made.Launcher || made.Id is not {Length:24} || !made.Id.All(Uri.IsHexDigit))
                throw new InvalidDataException("新农场状态未确认，请刷新列表，避免重复创建。");
            req=req with {Farm=made.Id};
        }
        else if(action!="start" || status.User.Role is not ("owner" or "manager") || !status.Farms.Any(f=>f.Id==req.Farm))
            throw new InvalidDataException("不能启动该农场。");
        await PanelApi<JsonElement>(s.Http,"farms/"+req.Farm+"/start",new {});
        return await PanelStatus(s);
    }

    private async Task<(PanelSession,PanelFarm)> CheckHosted(Selection choice)
    {
        var s=CurrentPanel();
        var state=await PanelStatus(s);
        var f=state.Farms.SingleOrDefault(f=>f.Id==choice.PanelFarm);
        if(f==null || !f.Running || state.User.Role is not ("owner" or "manager" or "player") ||
            !string.Equals(s.Http.BaseAddress!.Host+":"+f.Port,choice.Target,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("请刷新面板并选择可加入的农场。");
        return (s,f);
    }

    private static async Task GrantHosted(PanelSession s,PanelFarm f,Dictionary<string,Bundle> bundles)
    {
        if (!string.IsNullOrEmpty(f.Harvest))
        {
            if(f.Pack?.ContentId is not {Length:>0} contentId || !bundles.TryGetValue(contentId,out var pack) ||
                !Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(pack.Source,"content.json"))))
                    .Equals(f.Harvest,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("内容包与服务器固定版本不一致。");
        }
        object request=f.Pack is null ? new {version=f.Version,harvest=f.Harvest??""} : new {version=f.Version,harvest=f.Harvest??"",requiredHash=f.Pack.RequiredHash};
        var pass=await PanelApi<PanelPass>(s.Http,"farms/"+f.Id+"/play",request);
        if(pass.Port!=f.Port || pass.User!=s.Binding.Name) throw new InvalidDataException("面板账号不匹配。");
    }
}
