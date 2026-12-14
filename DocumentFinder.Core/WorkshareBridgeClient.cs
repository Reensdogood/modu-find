using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DocumentFinder.Core;

public sealed record WorkshareSession(string Origin,string Token,DateTimeOffset ExpiresAt,string UserId,string Email,string DisplayName);
public sealed record WorkshareAccess(string AccessToken,DateTimeOffset ExpiresAt);
public sealed class WorkshareReconnectException(string message):IOException(message);
public sealed class WorkshareBridgeClient:IDisposable
{
    public const string DefaultOrigin="https://work.funnet.kr";
    private readonly HttpClient http;
    public string Origin {get;}
    private static readonly JsonSerializerOptions Json=new(JsonSerializerDefaults.Web);
    public WorkshareBridgeClient(string origin=DefaultOrigin,HttpMessageHandler? handler=null)
    {
        Origin=ValidateOrigin(origin);http=new(handler??new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(35)};
    }
    public static string ValidateOrigin(string origin)
    {
        if(!Uri.TryCreate(origin,UriKind.Absolute,out var uri)||uri.Scheme!="https"||uri.UserInfo.Length>0||uri.Query.Length>0||uri.Fragment.Length>0||uri.AbsolutePath!="/"||!uri.IsDefaultPort)throw new ArgumentException("Workshare 주소는 https://work.funnet.kr처럼 HTTPS 기본 주소로 입력하세요.");
        return uri.GetLeftPart(UriPartial.Authority);
    }
    public static string Challenge(string verifier)=>Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(verifier))).TrimEnd('=').Replace('+','-').Replace('/','_');
    private static string Random(int bytes)=>Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes)).TrimEnd('=').Replace('+','-').Replace('/','_');
    public async Task<WorkshareSession> SignInAsync(Func<Uri,Task> openBrowser,bool reauthorize=false,CancellationToken token=default)
    {
        token.ThrowIfCancellationRequested();
        using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);timeout.CancelAfter(TimeSpan.FromMinutes(5));
        var verifier=Random(48);var state=Random(32);var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
        try
        {
            var port=((IPEndPoint)listener.LocalEndpoint).Port;var callback=$"http://127.0.0.1:{port}/modufind/callback/";
            var url=new Uri(Origin+"/api/modufind/authorize?redirect_uri="+Uri.EscapeDataString(callback)+"&state="+state+"&code_challenge="+Challenge(verifier)+(reauthorize?"&reauthorize=1":""));
            await openBrowser(url);var code=await WaitForCallbackAsync(listener,state,timeout.Token);
            if(code.Length==0)throw new IOException("Workshare의 Microsoft 문서 연결을 완료하지 못했습니다. 회사 계정과 파일 읽기 권한 동의를 확인하세요. 조직에서 차단했다면 관리자 동의가 필요합니다.");
            using var body=await CallAsync(new{action="exchange",code,verifier},null,timeout.Token);var root=body.RootElement;var profile=root.GetProperty("profile");
            var session=new WorkshareSession(Origin,root.GetProperty("token").GetString()??"",root.GetProperty("expiresAt").GetDateTimeOffset(),profile.GetProperty("userId").GetString()??"",profile.GetProperty("email").GetString()??"",profile.GetProperty("displayName").GetString()??"");
            if(!System.Text.RegularExpressions.Regex.IsMatch(session.Token,"^[A-Za-z0-9_-]{64}$")||session.ExpiresAt<=DateTimeOffset.UtcNow||session.UserId.Length==0)throw new IOException("Workshare 연결 응답을 확인하지 못했습니다.");
            return session;
        }
        catch(OperationCanceledException) when(timeout.IsCancellationRequested&&!token.IsCancellationRequested){throw new IOException("Workshare 연결 대기 시간이 끝났습니다. 로그인을 다시 누른 뒤 브라우저의 ‘연결 완료하기’를 눌러 주세요. 탭을 닫았다면 앱의 ‘중지’로 취소할 수 있습니다.");}
        finally{listener.Stop();}
    }
    internal static async Task<string> WaitForCallbackAsync(TcpListener listener,string state,CancellationToken token)
    {
        while(true)
        {
            using var peer=await listener.AcceptTcpClientAsync(token);await using var stream=peer.GetStream();using var deadline=CancellationTokenSource.CreateLinkedTokenSource(token);deadline.CancelAfter(TimeSpan.FromSeconds(5));
            try
            {
                using var reader=new StreamReader(stream,Encoding.ASCII,false,1024,leaveOpen:true);var request=await reader.ReadLineAsync(deadline.Token);var bytes=request?.Length??0;string? header;
                while(!string.IsNullOrEmpty(header=await reader.ReadLineAsync(deadline.Token))){bytes+=header.Length;if(bytes>8192)throw new IOException("invalid_callback");}
                var parts=request?.Split(' ');var code="";var matches=false;var failed=false;var cancelled=false;
                if(parts is {Length:3}&&parts[0]=="GET"&&parts[1].StartsWith("/modufind/callback/?",StringComparison.Ordinal)&&parts[1].Length<2048)
                {
                    var uri=new Uri("http://127.0.0.1"+parts[1]);var query=uri.Query.TrimStart('?').Split('&').Select(p=>p.Split('=',2)).Where(p=>p.Length==2).GroupBy(p=>p[0]).ToDictionary(g=>g.Key,g=>Uri.UnescapeDataString(g.First()[1]));
                    matches=query.TryGetValue("state",out var candidate)&&candidate.Length==state.Length&&CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(candidate),Encoding.ASCII.GetBytes(state));
                    if(matches&&query.TryGetValue("code",out var supplied)&&System.Text.RegularExpressions.Regex.IsMatch(supplied,"^[A-Za-z0-9_-]{43}$"))code=supplied;
                    failed=matches&&query.TryGetValue("error",out var error)&&error=="connection_failed";
                    cancelled=matches&&query.TryGetValue("error",out var cancellation)&&cancellation=="cancelled";
                }
                var ok=matches&&(code.Length>0||failed||cancelled);var content=Encoding.UTF8.GetBytes(ok?cancelled?"<!doctype html><meta charset=utf-8><title>모두찾아줘 연결 취소</title><p>연결을 취소했습니다. 이 탭을 닫고 모두찾아줘로 돌아가세요.</p>":"<!doctype html><meta charset=utf-8><title>모두찾아줘 연결</title><p>Workshare 확인을 마쳤습니다. 모두찾아줘로 돌아가 연결 완료 여부를 확인하세요.</p>":"Invalid connection request.");
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {(ok?"200 OK":"400 Bad Request")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {content.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n"),deadline.Token);await stream.WriteAsync(content,deadline.Token);
                if(cancelled)throw new OperationCanceledException("Workshare 연결을 취소했습니다.",token);
                if(ok)return code;
            }
            catch(Exception e) when(e is IOException or OperationCanceledException&&!token.IsCancellationRequested&&deadline.IsCancellationRequested){/* Ignore unrelated or incomplete local requests. */}
        }
    }
    public async Task<WorkshareAccess> AccessAsync(WorkshareSession session,CancellationToken token)
    {
        ValidateSession(session);using var response=await CallAsync(new{action="token"},session.Token,token);var root=response.RootElement;
        var access=new WorkshareAccess(root.GetProperty("accessToken").GetString()??"",root.GetProperty("expiresAt").GetDateTimeOffset());
        if(access.AccessToken.Length==0||access.ExpiresAt<=DateTimeOffset.UtcNow)throw new WorkshareReconnectException("Microsoft 문서 읽기 인증이 만료되었습니다. Workshare 로그인을 다시 누르세요.");return access;
    }
    public async Task CheckAsync(WorkshareSession session,CancellationToken token)
    {
        ValidateSession(session);using var response=await CallAsync(new{action="profile"},session.Token,token);
        if(response.RootElement.GetProperty("profile").GetProperty("userId").GetString()!=session.UserId)throw new IOException("Workshare 연결 계정이 변경되었습니다. 다시 로그인하세요.");
    }
    public async Task SignOutAsync(WorkshareSession session,CancellationToken token)
    {
        ValidateSession(session,checkExpiry:false);using var response=await CallAsync(new{action="logout"},session.Token,token);
    }
    private void ValidateSession(WorkshareSession session,bool checkExpiry=true)
    {
        if(session.Origin!=Origin||!System.Text.RegularExpressions.Regex.IsMatch(session.Token,"^[A-Za-z0-9_-]{64}$")||(checkExpiry&&session.ExpiresAt<=DateTimeOffset.UtcNow))throw new IOException("Workshare 연결이 만료되었습니다. Workshare 로그인을 다시 누르세요.");
    }
    private async Task<JsonDocument> CallAsync(object body,string? credential,CancellationToken token)
    {
        using var request=new HttpRequestMessage(HttpMethod.Post,Origin+"/api/modufind/connection");request.Content=new StringContent(JsonSerializer.Serialize(body,Json),Encoding.UTF8,"application/json");
        if(credential is not null)request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",credential);
        using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
        if(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)throw new WorkshareReconnectException("Workshare 연결이 만료되었거나 문서 권한이 없습니다. Workshare 로그인을 다시 누르세요.");
        if(!response.IsSuccessStatusCode)throw new IOException(response.StatusCode==HttpStatusCode.NotFound?"Workshare 서버에 모두찾아줘 연결 기능을 먼저 업데이트해야 합니다.":"Workshare 연결에 실패했습니다. 서버 상태와 네트워크를 확인하세요.");
        await using var stream=await response.Content.ReadAsStreamAsync(token);using var output=new MemoryStream();var buffer=new byte[8192];int count;
        while((count=await stream.ReadAsync(buffer,token))>0){if(output.Length+count>128*1024)throw new IOException("Workshare 연결 응답이 너무 큽니다.");output.Write(buffer,0,count);}return JsonDocument.Parse(output.ToArray());
    }
    public void Dispose()=>http.Dispose();
}
