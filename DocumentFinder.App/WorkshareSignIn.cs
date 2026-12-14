using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DocumentFinder.Core;

namespace DocumentFinder.App;

internal sealed class WorkshareSignIn:IMicrosoftSession
{
    private readonly string origin;
    private readonly string cachePath;
    private readonly Func<WorkshareBridgeClient> createClient;
    private readonly Func<Uri,Task> openBrowser;
    private static readonly byte[] Entropy=Encoding.UTF8.GetBytes("ModuFind.Workshare.v1");
    public WorkshareSignIn(MicrosoftConnection configuration):this(configuration,url=>{Process.Start(new ProcessStartInfo(url.AbsoluteUri){UseShellExecute=true});return Task.CompletedTask;},null){}
    internal WorkshareSignIn(MicrosoftConnection configuration,Func<Uri,Task> openBrowser,Func<WorkshareBridgeClient>? createClient)
    {
        origin=configuration.Validate().WorkshareUrl;
        this.openBrowser=openBrowser;this.createClient=createClient??(()=>new WorkshareBridgeClient(origin));
        cachePath=Path.Combine(Program.DataDirectory,"workshare-session-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(origin)))[..20]+".bin");
    }
    internal WorkshareSession? Load()
    {
        try{return JsonSerializer.Deserialize<WorkshareSession>(ProtectedData.Unprotect(File.ReadAllBytes(cachePath),Entropy,DataProtectionScope.CurrentUser));}
        catch(Exception e) when(e is IOException or CryptographicException or JsonException){return null;}
    }
    internal void Save(WorkshareSession session)
    {
        if(session.Origin!=origin)throw new IOException("Workshare 연결 주소가 일치하지 않습니다.");
        Directory.CreateDirectory(Program.DataDirectory);var temporary=cachePath+".tmp";
        File.WriteAllBytes(temporary,ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(session),Entropy,DataProtectionScope.CurrentUser));File.Move(temporary,cachePath,true);
    }
    public async Task<string?> AccountAsync()
    {
        var session=Load();if(session is null||session.ExpiresAt<=DateTimeOffset.UtcNow)return null;
        using var api=createClient();using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(8));
        try{await api.CheckAsync(session,timeout.Token);return session.Email+" · Workshare";}
        catch(WorkshareReconnectException){return null;}
        catch(OperationCanceledException){throw new IOException("Workshare 계정 확인 시간이 초과되었습니다. 네트워크를 확인하세요.");}
    }
    public async Task<string> SignInAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();using var api=createClient();var cached=Load();var reauthorize=false;
        if(cached is not null&&cached.ExpiresAt>DateTimeOffset.UtcNow)
        {
            try{await api.AccessAsync(cached,token);return cached.Email;}
            catch(WorkshareReconnectException){reauthorize=true;}
        }
        var session=await api.SignInAsync(openBrowser,reauthorize:reauthorize,token:token);
        Save(session);return session.Email;
    }
    public async Task<string> TokenAsync(CancellationToken token)
    {
        var session=Load()??throw new IOException("Workshare 로그인을 먼저 누르세요.");
        using var api=createClient();return (await api.AccessAsync(session,token)).AccessToken;
    }
    public async Task SignOutAsync()
    {
        var session=Load();
        try{if(session is not null){using var api=createClient();using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(8));await api.SignOutAsync(session,timeout.Token);}}
        finally{if(File.Exists(cachePath))File.Delete(cachePath);}
    }
}
