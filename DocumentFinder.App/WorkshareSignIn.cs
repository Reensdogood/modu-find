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
    private static readonly byte[] Entropy=Encoding.UTF8.GetBytes("ModuFind.Workshare.v1");
    public WorkshareSignIn(MicrosoftConnection configuration)
    {
        origin=configuration.Validate().WorkshareUrl;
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
        using var api=new WorkshareBridgeClient(origin);using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(8));
        try{await api.CheckAsync(session,timeout.Token);return session.Email+" · Workshare";}
        catch(OperationCanceledException){throw new IOException("Workshare 계정 확인 시간이 초과되었습니다. 네트워크를 확인하세요.");}
    }
    public async Task<string> SignInAsync(CancellationToken token)
    {
        using var api=new WorkshareBridgeClient(origin);
        var session=await api.SignInAsync(url=>{Process.Start(new ProcessStartInfo(url.AbsoluteUri){UseShellExecute=true});return Task.CompletedTask;},reauthorize:Load() is not null,token:token);
        Save(session);return session.Email;
    }
    public async Task<string> TokenAsync(CancellationToken token)
    {
        var session=Load()??throw new IOException("Workshare 로그인을 먼저 누르세요.");
        using var api=new WorkshareBridgeClient(origin);return (await api.AccessAsync(session,token)).AccessToken;
    }
    public async Task SignOutAsync()
    {
        var session=Load();
        try{if(session is not null){using var api=new WorkshareBridgeClient(origin);using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(8));await api.SignOutAsync(session,timeout.Token);}}
        finally{if(File.Exists(cachePath))File.Delete(cachePath);}
    }
}
