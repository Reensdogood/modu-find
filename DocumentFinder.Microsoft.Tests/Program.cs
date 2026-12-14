using System.Net;
using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using DocumentFinder.Core;
using DocumentFinder.App;

internal static class Checks
{
    static int checks;
    static void Check(bool pass,string description){if(!pass)throw new Exception("FAIL: "+description);Console.WriteLine("PASS: "+description);checks++;}
    static HttpResponseMessage Json(object o)=>new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(o))};
    static object Hit(string id="file1",string url="https://tenant.sharepoint.com/sites/project/Shared%20Documents/General/설계.docx",string summary="<c0>관악</c0> FP 설계 근거")=>new{hitId=id,summary,resource=new{id,name="설계.docx",webUrl=url,size=42,lastModifiedDateTime="2026-12-10T03:00:00Z",parentReference=new{driveId="drive1"}}};
    static HttpResponseMessage Page(object[] hits,bool more=false,int total=1)=>Json(new{value=new[]{new{hitsContainers=new[]{new{hits,moreResultsAvailable=more,total}}}}});
    [STAThread]
    static int Main()
    {
        try{Run().GetAwaiter().GetResult();Console.WriteLine($"All {checks} Microsoft integration checks passed.");return 0;}
        catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
    }
    static async Task Run()
    {
        var work=Path.Combine(Path.GetTempPath(),"ModuFind-Microsoft-tests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(work);Environment.SetEnvironmentVariable("DOCUMENT_FINDER_DATA",work);
        var options=new SharePointSearchOptions("관악 \"SW FP\"", "엑셀",true,true,"https://tenant.sharepoint.com/sites/project",100);
        var query=SharePointSearchClient.BuildQuery(options);
        Check(query.Contains("filename:\"관악\" AND filename:\"sw fp\"")&&query.Contains("filetype:xlsx")&&query.Contains("path:\"https://tenant.sharepoint.com/sites/project\""),"keyword phrases, filename filter, file type and site scope compose without losing words");
        Check(SharePointSearchClient.BuildQuery(new("filename:* OR secret")).Contains("\"filename:*\" AND \"or\" AND \"secret\""),"user text cannot insert unquoted KQL operators");
        foreach(var bad in new[]{"https://tenant.sharepoint.com.evil.test/a","http://tenant.sharepoint.com/a","https://user@tenant.sharepoint.com/a","https://tenant.sharepoint.com:8443/a","file:///C:/private.txt","https://tenant.sharepoint.com/sites/a?token=secret"})
        {var rejected=false;try{SharePointSearchClient.ValidateSiteUrl(bad);}catch(ArgumentException){rejected=true;}Check(rejected,"invalid site scope rejected: "+new Uri(bad).Scheme+" / "+new Uri(bad).Host);}
        var calls=0;
        using(var client=new SharePointSearchClient(_=>Task.FromResult("not-to-log"),new Fake(async(r,t)=>
        {
            Check(r.RequestUri!.AbsoluteUri=="https://graph.microsoft.com/v1.0/search/query"&&r.Headers.Authorization?.Parameter=="not-to-log","search sends delegated token only to fixed Microsoft Graph endpoint");
            using var body=JsonDocument.Parse(await r.Content!.ReadAsStringAsync(t));var request=body.RootElement.GetProperty("requests")[0];
            Check(request.GetProperty("entityTypes")[0].GetString()=="driveItem"&&request.GetProperty("sortProperties")[0].GetProperty("isDescending").GetBoolean(),"files-only search and newest-first are requested on Microsoft server");
            var offset=request.GetProperty("from").GetInt32();calls++;
            return offset==0?Page([Hit(),Hit("malicious","https://evil.test/trap")],true,3):Page([Hit(),Hit("file2","https://tenant-my.sharepoint.com/personal/user/ChatFiles/회의.pdf")],false,3);
        })))
        {
            var result=await client.SearchAsync(options with{SiteUrl=""});Check(calls==2&&result.Documents.Count==2&&result.Total==3&&!result.MoreAvailable,"paging retains unique SharePoint and OneDrive results and excludes unsafe URLs");
            Check(result.Documents[0].Summary=="관악 FP 설계 근거"&&result.Documents[0].Location.Contains("Shared Documents/General")&&result.Documents[0].Modified?.Year==2026,"Microsoft highlights decode to plain text and original location and modified date are retained");
            var fact=SharePointSearchClient.ToEvidence(result.Documents[0]);Check(fact.Url==result.Documents[0].WebUrl&&fact.Locator.Contains("색인 발췌")&&!fact.Local,"Microsoft index snippets are labelled distinctly from downloaded original text");
        }
        Check(SharePointSearchClient.WithinSite("https://tenant.sharepoint.com/sites/project/General/a.docx",options.SiteUrl),"selected site includes documents within its path");
        Check(!SharePointSearchClient.WithinSite("https://tenant.sharepoint.com/sites/project2/a.docx",options.SiteUrl),"site scope never includes a sibling with a matching text prefix");
        Check(!SharePointSearchClient.WithinSite("https://other.sharepoint.com/sites/project/a.docx",options.SiteUrl),"site scope never includes a different tenant with the same path");
        using(var client=new SharePointSearchClient(_=>Task.FromResult("secret"),new Fake((r,t)=>Task.FromResult(Page([Hit(),Hit("sibling","https://tenant.sharepoint.com/sites/project2/a.docx")])))))
        Check((await client.SearchAsync(new("관악",SiteUrl:options.SiteUrl))).Documents.Count==1,"site scope is enforced locally even if Microsoft returns a result outside the requested path");
        calls=0;
        using(var client=new SharePointSearchClient(_=>Task.FromResult("secret"),new Fake((r,t)=>Task.FromResult(++calls==1?Page([Hit()],true,2):new HttpResponseMessage(HttpStatusCode.Forbidden)))))
        {var result=await client.SearchAsync(new("관악"));Check(result.Documents.Count==1&&result.MoreAvailable&&result.Notices.Single().Contains("일부"),"later-page failure reports partial results instead of claiming completeness");}
        calls=0;
        using(var client=new SharePointSearchClient(_=>Task.FromResult("secret"),new Fake((r,t)=>
        {calls++;var result=calls==1?new HttpResponseMessage(HttpStatusCode.TooManyRequests):Page([Hit()]);if(calls==1)result.Headers.RetryAfter=new(TimeSpan.Zero);return Task.FromResult(result);})))
        Check((await client.SearchAsync(new("관악"))).Documents.Count==1&&calls==2,"throttling obeys retry-after and retries a bounded number of times");
        using(var client=new SharePointSearchClient(_=>Task.FromResult("secret"),new Fake((r,t)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized){Content=new StringContent("secret malicious body")}))))
        {var safe=false;try{await client.SearchAsync(new("관악"));}catch(IOException e){safe=e.Message.Contains("로그인")&&!e.Message.Contains("secret");}Check(safe,"expired-login error gives recovery instruction without echoing credentials or server body");}
        using(var client=new SharePointSearchClient(_=>Task.FromResult("secret"),new Fake(async(r,t)=>{await Task.Delay(Timeout.Infinite,t);return Page([]);})))
        {using var cancel=new CancellationTokenSource(50);var stopped=false;try{await client.SearchAsync(new("관악"),cancel.Token);}catch(OperationCanceledException){stopped=true;}Check(stopped,"search cancellation reaches in-flight HTTP request");}
        var item=new SharePointDocument("file1","drive1","설계.docx","https://tenant.sharepoint.com/sites/project/설계.docx","project","설계 내용",42,null);calls=0;
        using(var client=new SharePointSearchClient(_=>Task.FromResult("secret"),new Fake((r,t)=>
        {
            calls++;if(calls%2==1){Check(r.Headers.Authorization?.Parameter=="secret","original download authenticates the Graph request");var redirect=new HttpResponseMessage(HttpStatusCode.Found);redirect.Headers.Location=new Uri("https://tenant.sharepoint.com/download?temporary=secret");return Task.FromResult(redirect);}
            Check(r.Headers.Authorization is null,"preauthenticated Microsoft download never receives the Graph bearer token");return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("original bytes")});
        })))
        {
            var target=Path.Combine(work,"original.docx");await client.DownloadAsync(item,target);Check(File.ReadAllText(target)=="original bytes","selected original document downloads without altering source metadata");
            var refused=false;try{await client.DownloadAsync(item,target);}catch(IOException){refused=true;}Check(refused&&File.ReadAllText(target)=="original bytes","existing local files are never overwritten or deleted on a failed download");
        }
        using(var client=new SharePointSearchClient(_=>Task.FromResult("secret"),new Fake((r,t)=>{var response=new HttpResponseMessage(HttpStatusCode.Found);response.Headers.Location=new Uri("https://evil.test/download");return Task.FromResult(response);})))
        {var refused=false;try{await client.DownloadAsync(item,Path.Combine(work,"unsafe"));}catch(IOException){refused=true;}Check(refused&&!File.Exists(Path.Combine(work,"unsafe")),"download redirect outside Microsoft storage is rejected before fetching");}
        using(var client=new SharePointSearchClient(_=>throw new Exception("should not authenticate")))
        {var refused=false;try{await client.DownloadAsync(item with{Size=SharePointSearchClient.MaximumDownloadBytes+1},Path.Combine(work,"large"));}catch(IOException){refused=true;}Check(refused,"oversized documents are refused before network or token requests");}
        var configuration=new MicrosoftConnection("4b9c159d-8449-4d50-8780-a6c451f68083","organizations","https://tenant.sharepoint.com/sites/project");configuration.Save();
        Check(MicrosoftConnection.Load()==configuration,"desktop client and site scope persist separately from public-research keys");
        Check(configuration.CachePath!=(configuration with{TenantId="a09ce5bc-65e5-426a-a7a2-40936295f076"}).CachePath,"token caches are isolated by client and tenant");
        var secret=Encoding.UTF8.GetBytes("sample-access-and-refresh-token");var encrypted=MicrosoftSignIn.Protect(secret);Check(!Encoding.UTF8.GetString(encrypted).Contains("sample-access")&&MicrosoftSignIn.Unprotect(encrypted).SequenceEqual(secret),"Windows DPAPI protects token cache and decrypts only for current user");
        var auth=new MicrosoftSignIn(configuration);Check(await auth.AccountAsync() is null,"new connection starts signed out");
        var noLogin=false;try{await auth.TokenAsync(CancellationToken.None);}catch(IOException e){noLogin=e.Message.Contains("로그인");}Check(noLogin,"search never opens an implicit sign-in window or falls back to application credentials");
        File.WriteAllBytes(configuration.CachePath,[1,2,3]);var corrupt=false;try{await auth.AccountAsync();}catch(IOException){corrupt=true;}Check(corrupt,"corrupt or foreign-user token cache fails closed");
        try{await auth.SignOutAsync();}catch(IOException){}Check(!File.Exists(configuration.CachePath),"logout can clear an unreadable encrypted token cache");
        var store=new SearchStore(Path.Combine(work,"documents.db"));var sent=0;
        using(var service=new ResearchService(store,new(),(q,t)=>{sent++;return Task.FromResult<IReadOnlyList<Evidence>>([SharePointSearchClient.ToEvidence(item)]);}))
        {
            var local=await service.AskAsync("팀즈 파일 찾아줘",ResearchDomain.Local);Check(sent==0,"local search never sends private queries to Microsoft");
            var remote=await service.AskAsync("관악 설계 찾아줘",ResearchDomain.SharePoint);Check(sent==1&&remote.Evidence.Count==1&&remote.Answer.Contains(item.WebUrl)&&remote.Notices.Any(n=>n.Contains("색인 발췌")),"explicit Microsoft natural-language search produces original-source citations with snippet caveat");
        }
        using(var service=new ResearchService(store,new())){var result=await service.AskAsync("관악",ResearchDomain.SharePoint);Check(result.Evidence.Count==0&&result.Notices.Count>0,"missing Microsoft connection yields an explicit notice rather than invented evidence");}
        Check(ResearchText.Detect("Teams 관악 설계")!=ResearchDomain.SharePoint,"automatic public research classification never opts into company-document transmission");
        await WorkshareChecks(work);
    }
    static async Task WorkshareChecks(string work)
    {
        Check(WorkshareBridgeClient.Challenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk")=="E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM","Workshare pairing uses the standard S256 PKCE challenge");
        foreach(var bad in new[]{"http://work.example.test","https://user@work.example.test","https://work.example.test/path","https://work.example.test/?secret=1","https://work.example.test:8443"})
        {var rejected=false;try{WorkshareBridgeClient.ValidateOrigin(bad);}catch(ArgumentException){rejected=true;}Check(rejected,"Workshare connection rejects untrusted URL shape");}
        var expectedToken=new string('x',64);Task? browser=null;var exchanges=0;
        using(var bridge=new WorkshareBridgeClient("https://work.example.test",new Fake(async(r,t)=>
        {
            Check(r.RequestUri!.AbsoluteUri=="https://work.example.test/api/modufind/connection","pairing and authenticated operations use the configured Workshare origin only");
            using var request=JsonDocument.Parse(await r.Content!.ReadAsStringAsync(t));var action=request.RootElement.GetProperty("action").GetString();
            if(action=="exchange")
            {
                exchanges++;Check(r.Headers.Authorization is null&&request.RootElement.GetProperty("code").GetString()==new string('a',43)&&request.RootElement.GetProperty("verifier").GetString()!.Length>=43,"desktop exchanges a callback code with its secret verifier; no company secret is sent");
                return Json(new{token=expectedToken,expiresAt=DateTimeOffset.UtcNow.AddHours(2),profile=new{userId="user1",email="employee@example.test",displayName="Employee"}});
            }
            Check(r.Headers.Authorization?.Parameter==expectedToken,"desktop device token is sent in the authorization header, never URL parameters");
            return action=="token"?Json(new{accessToken="delegated-user-token",expiresAt=DateTimeOffset.UtcNow.AddMinutes(30)}):action=="logout"?Json(new{revoked=true}):Json(new{profile=new{userId="user1"}});
        })))
        {
            var session=await bridge.SignInAsync(uri=>
            {
                var query=uri.Query.TrimStart('?').Split('&').Select(p=>p.Split('=',2)).ToDictionary(p=>p[0],p=>Uri.UnescapeDataString(p[1]));
                Check(uri.Host=="work.example.test"&&query["code_challenge"].Length==43,"browser authorization carries a challenge and random state, never a server credential");
                browser=Task.Run(async()=>
                {
                    using var http=new HttpClient();var invalid=await http.GetAsync(query["redirect_uri"]+"?state="+new string('z',43)+"&code="+new string('a',43));
                    Check(invalid.StatusCode==HttpStatusCode.BadRequest,"loopback rejects mismatched state without completing the sign-in");
                    var valid=await http.GetAsync(query["redirect_uri"]+"?state="+query["state"]+"&code="+new string('a',43));Check(valid.IsSuccessStatusCode,"real loopback HTTP callback accepts the matching state and one-time code");
                });return Task.CompletedTask;
            });
            await browser!;Check(exchanges==1&&session.Email=="employee@example.test","successful Workshare pairing retains the authenticated employee profile");
            await bridge.CheckAsync(session,CancellationToken.None);Check((await bridge.AccessAsync(session,CancellationToken.None)).AccessToken=="delegated-user-token","document access uses the delegated user token returned by Workshare");
            await bridge.SignOutAsync(session,CancellationToken.None);
            var refused=false;try{await bridge.AccessAsync(session with{Origin="https://other.example.test"},CancellationToken.None);}catch(IOException){refused=true;}Check(refused,"a saved device token is never forwarded to a different Workshare server");
            var wrapper=new WorkshareSignIn(new(UseWorkshare:true,WorkshareUrl:bridge.Origin));wrapper.Save(session);Check(wrapper.Load()==session,"Workshare profile and device session round trip through Windows DPAPI");
            var cache=Directory.GetFiles(work,"workshare-session-*.bin").Single();Check(!Encoding.UTF8.GetString(File.ReadAllBytes(cache)).Contains(expectedToken),"saved Workshare credentials are encrypted rather than included as readable configuration");
            var reuse=new WorkshareSignIn(new(UseWorkshare:true,WorkshareUrl:bridge.Origin),_=>throw new Exception("valid connection must not open browser"),()=>new WorkshareBridgeClient(bridge.Origin,new Fake((r,t)=>Task.FromResult(Json(new{accessToken="still-valid",expiresAt=DateTimeOffset.UtcNow.AddMinutes(10)})))));
            Check(await reuse.SignInAsync(CancellationToken.None)==session.Email,"valid saved Workshare document access is reused without reopening confirmation or Microsoft consent");
            var unavailable=new WorkshareSignIn(new(UseWorkshare:true,WorkshareUrl:bridge.Origin),_=>throw new Exception("network error must not open browser"),()=>new WorkshareBridgeClient(bridge.Origin,new Fake((r,t)=>throw new HttpRequestException("offline"))));
            var networkFailed=false;try{await unavailable.SignInAsync(CancellationToken.None);}catch(HttpRequestException){networkFailed=true;}Check(networkFailed,"a temporary network failure does not discard credentials or launch another login window");
            var revoked=new WorkshareSignIn(new(UseWorkshare:true,WorkshareUrl:bridge.Origin),_=>throw new Exception("account check must not open browser"),()=>new WorkshareBridgeClient(bridge.Origin,new Fake((r,t)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)))));
            Check(await revoked.AccountAsync() is null,"revoked saved sessions show signed out instead of breaking account refresh");
        }
        using(var bridge=new WorkshareBridgeClient("https://work.example.test",new Fake((r,t)=>Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)))))
        {
            var friendly=false;try{await bridge.CheckAsync(new(bridge.Origin,expectedToken,DateTimeOffset.UtcNow.AddHours(1),"user1","employee@example.test","Employee"),CancellationToken.None);}catch(IOException e){friendly=e.Message.Contains("업데이트");}Check(friendly,"older Workshare servers show an actionable upgrade instruction");
            using var cancelled=new CancellationTokenSource();cancelled.Cancel();var stopped=false;try{await bridge.SignInAsync(_=>throw new Exception("must not open browser"),token:cancelled.Token);}catch(OperationCanceledException){stopped=true;}Check(stopped,"cancelled sign-in does not launch a browser");
        }
        using(var bridge=new WorkshareBridgeClient("https://work.example.test",new Fake((r,t)=>throw new Exception("must not exchange a failed grant"))))
        {
            Task? returned=null;var notified=false;
            try{await bridge.SignInAsync(uri=>{var q=uri.Query.TrimStart('?').Split('&').Select(p=>p.Split('=',2)).ToDictionary(p=>p[0],p=>Uri.UnescapeDataString(p[1]));returned=Task.Run(async()=>{using var http=new HttpClient();await http.GetAsync(q["redirect_uri"]+"?state="+q["state"]+"&error=connection_failed");});return Task.CompletedTask;});}
            catch(IOException e){notified=e.Message.Contains("관리자 동의");}await returned!;Check(notified,"denied Microsoft consent returns an immediate actionable error instead of waiting for timeout");
            using var cancelled=new CancellationTokenSource();var stopped=false;try{await bridge.SignInAsync(_=>{cancelled.CancelAfter(60);return Task.CompletedTask;},token:cancelled.Token);}catch(OperationCanceledException){stopped=true;}Check(stopped,"in-flight Workshare sign-in cancellation closes its loopback listener");
            var browserCancelled=false;try{await bridge.SignInAsync(uri=>{var q=uri.Query.TrimStart('?').Split('&').Select(p=>p.Split('=',2)).ToDictionary(p=>p[0],p=>Uri.UnescapeDataString(p[1]));returned=Task.Run(async()=>{using var http=new HttpClient();await http.GetAsync(q["redirect_uri"]+"?state="+q["state"]+"&error=cancelled");});return Task.CompletedTask;});}catch(OperationCanceledException){browserCancelled=true;}
            await returned!;Check(browserCancelled,"browser cancel with matching state immediately stops login without exchanging codes or reporting a timeout");
        }
        File.Delete(MicrosoftConnection.SettingsPath);Check(MicrosoftConnection.Load().UseWorkshare,"new installations use Workshare login without requiring a client ID");
        File.WriteAllText(MicrosoftConnection.SettingsPath,"{\"ClientId\":\"4b9c159d-8449-4d50-8780-a6c451f68083\",\"TenantId\":\"organizations\",\"SiteUrl\":\"\"}");Check(!MicrosoftConnection.Load().UseWorkshare,"existing direct Microsoft configurations preserve their connection mode");
    }
}
internal sealed class Fake(Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> send):HttpMessageHandler
{protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)=>send(request,token);}
