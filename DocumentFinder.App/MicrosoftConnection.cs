using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Identity.Client;
using DocumentFinder.Core;

namespace DocumentFinder.App;

internal sealed record MicrosoftConnection(string ClientId="",string TenantId="organizations",string SiteUrl="",bool UseWorkshare=false,string WorkshareUrl=WorkshareBridgeClient.DefaultOrigin)
{
    internal static string SettingsPath=>Path.Combine(Program.DataDirectory,"microsoft-connection.json");
    public static MicrosoftConnection Load()
    {
        try{return JsonSerializer.Deserialize<MicrosoftConnection>(File.ReadAllText(SettingsPath))??new(UseWorkshare:true);}
        catch(Exception ex) when(ex is IOException or JsonException){return new(UseWorkshare:true);}
    }
    public MicrosoftConnection Validate()
    {
        if(UseWorkshare)return this with{WorkshareUrl=WorkshareBridgeClient.ValidateOrigin(WorkshareUrl.Trim()),SiteUrl=SharePointSearchClient.ValidateSiteUrl(SiteUrl.Trim())};
        if(!Guid.TryParse(ClientId,out var client)||client==Guid.Empty)throw new ArgumentException("Microsoft Entra 앱의 애플리케이션(클라이언트) ID를 입력하세요.");
        var tenant=TenantId.Trim();if(!Guid.TryParse(tenant,out _)&&tenant!="organizations"&&!System.Text.RegularExpressions.Regex.IsMatch(tenant,@"^[A-Za-z0-9][A-Za-z0-9.-]+\.[A-Za-z]{2,}$"))throw new ArgumentException("테넌트 ID 또는 조직 도메인을 확인하세요. 여러 회사 계정은 organizations를 사용합니다.");
        return this with{ClientId=client.ToString(),TenantId=tenant,SiteUrl=SharePointSearchClient.ValidateSiteUrl(SiteUrl.Trim())};
    }
    public void Save()
    {
        var valid=Validate();Directory.CreateDirectory(Program.DataDirectory);
        var temporary=SettingsPath+".tmp";File.WriteAllText(temporary,JsonSerializer.Serialize(valid));File.Move(temporary,SettingsPath,true);
    }
    public string CachePath=>Path.Combine(Program.DataDirectory,"microsoft-tokens-"+Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(ClientId.ToLowerInvariant()+"|"+TenantId.ToLowerInvariant())))[..20]+".bin");
}

internal interface IMicrosoftSession
{
    Task<string?> AccountAsync();
    Task<string> SignInAsync(CancellationToken token);
    Task<string> TokenAsync(CancellationToken token);
    Task SignOutAsync();
}
internal static class MicrosoftSessions
{
    public static IMicrosoftSession Create(MicrosoftConnection configuration)=>configuration.UseWorkshare?new WorkshareSignIn(configuration):new MicrosoftSignIn(configuration);
}
internal sealed class MicrosoftSignIn:IMicrosoftSession
{
    private static readonly string[] Scopes=["https://graph.microsoft.com/Files.Read.All"];
    private static readonly byte[] Entropy=Encoding.UTF8.GetBytes("ModuFind.Microsoft.v1");
    private readonly IPublicClientApplication application;
    private readonly string cachePath;
    // MSAL callbacks run while a single cache transaction holds the lock file.
    private FileStream? cacheLock;
    public MicrosoftSignIn(MicrosoftConnection connection)
    {
        connection=connection.Validate();cachePath=connection.CachePath;
        application=PublicClientApplicationBuilder.Create(connection.ClientId).WithAuthority("https://login.microsoftonline.com/"+connection.TenantId).WithRedirectUri("http://localhost").WithClientName("ModuFind").Build();
        application.UserTokenCache.SetBeforeAccess(args=>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);
            var timer=System.Diagnostics.Stopwatch.StartNew();
            while(true)
            {
                try{cacheLock=new FileStream(cachePath+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);break;}
                catch(IOException) when(timer.Elapsed<TimeSpan.FromSeconds(3)){Thread.Sleep(30);}
            }
            try{args.TokenCache.DeserializeMsalV3(File.Exists(cachePath)?Unprotect(File.ReadAllBytes(cachePath)):null,shouldClearExistingCache:true);}
            catch{cacheLock.Dispose();cacheLock=null;throw new IOException("Microsoft 로그인 저장 정보를 읽지 못했습니다. 로그아웃 후 다시 연결하세요.");}
        });
        application.UserTokenCache.SetAfterAccess(args=>
        {
            try
            {
                if(args.HasStateChanged)
                {
                    var temp=cachePath+".tmp";File.WriteAllBytes(temp,Protect(args.TokenCache.SerializeMsalV3()));File.Move(temp,cachePath,true);
                }
            }
            finally{cacheLock?.Dispose();cacheLock=null;}
        });
    }
    internal static byte[] Protect(byte[] bytes)=>ProtectedData.Protect(bytes,Entropy,DataProtectionScope.CurrentUser);
    internal static byte[] Unprotect(byte[] bytes)=>ProtectedData.Unprotect(bytes,Entropy,DataProtectionScope.CurrentUser);
    public async Task<string?> AccountAsync()
    {
        try{return (await application.GetAccountsAsync()).FirstOrDefault()?.Username;}
        catch(MsalException ex){throw new IOException(Friendly(ex));}
    }
    public async Task<string> SignInAsync(CancellationToken token)
    {
        try
        {
            var result=await application.AcquireTokenInteractive(Scopes).WithUseEmbeddedWebView(false).WithPrompt(Prompt.SelectAccount).ExecuteAsync(token);
            // A connection always searches as the explicitly selected account.
            foreach(var other in await application.GetAccountsAsync())if(other.HomeAccountId.Identifier!=result.Account.HomeAccountId.Identifier)await application.RemoveAsync(other);
            return result.Account.Username;
        }
        catch(MsalException ex){throw new IOException(Friendly(ex));}
    }
    public async Task<string> TokenAsync(CancellationToken token)
    {
        var account=(await application.GetAccountsAsync()).FirstOrDefault()??throw new IOException("Teams·SharePoint를 검색하려면 먼저 Microsoft 로그인을 누르세요.");
        try{return (await application.AcquireTokenSilent(Scopes,account).ExecuteAsync(token)).AccessToken;}
        catch(MsalUiRequiredException){throw new IOException("Microsoft 계정 확인 또는 권한 동의가 필요합니다. Microsoft 로그인을 다시 누르세요.");}
        catch(MsalException ex){throw new IOException(Friendly(ex));}
    }
    public async Task SignOutAsync()
    {
        try{foreach(var account in await application.GetAccountsAsync())await application.RemoveAsync(account);}
        catch(IOException){/* An unreadable cache can still be removed by its Windows owner. */}
        finally{if(File.Exists(cachePath))File.Delete(cachePath);}
    }
    internal static string Friendly(MsalException e)=>e.ErrorCode switch
    {
        "authentication_canceled" or "access_denied"=>"Microsoft 로그인을 취소했거나 권한 동의를 완료하지 않았습니다.",
        "invalid_client" or "unauthorized_client"=>"Microsoft Entra 앱 등록에서 데스크톱/모바일 플랫폼과 http://localhost 리디렉션 주소를 확인하세요. 비밀키는 필요하지 않습니다.",
        _=>"Microsoft 로그인에 실패했습니다 ("+e.ErrorCode+"). 앱 등록·조직의 로그인 정책·파일 읽기 권한 동의를 확인하세요. 연결 설정에 안내가 있습니다."
    };
}
