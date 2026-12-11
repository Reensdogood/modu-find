using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace DocumentFinder.Core;

public sealed record SharePointSearchOptions(string Query,string Kind="전체",bool NamesOnly=false,bool NewestFirst=false,string SiteUrl="",int Limit=100);
public sealed record SharePointDocument(string Id,string DriveId,string Name,string WebUrl,string Location,string Summary,long Size,DateTimeOffset? Modified);
public sealed record SharePointSearchResult(IReadOnlyList<SharePointDocument> Documents,int Total,bool MoreAvailable,IReadOnlyList<string> Notices);

/// <summary>Delegated Microsoft Search. No tenant enumeration or application secrets.</summary>
public sealed class SharePointSearchClient:IDisposable
{
    public const long MaximumDownloadBytes=80L*1024*1024;
    private readonly HttpClient http;
    private readonly Func<CancellationToken,Task<string>> accessToken;
    public SharePointSearchClient(Func<CancellationToken,Task<string>> accessToken,HttpMessageHandler? handler=null)
    {
        this.accessToken=accessToken;
        http=new(handler??new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(75)};
    }
    public static bool IsDocumentUrl(string url)=>Uri.TryCreate(url,UriKind.Absolute,out var u)&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo.Length==0&&u.Host.EndsWith(".sharepoint.com",StringComparison.OrdinalIgnoreCase);
    public static string ValidateSiteUrl(string url)
    {
        if(string.IsNullOrWhiteSpace(url))return "";
        if(!IsDocumentUrl(url))throw new ArgumentException("사이트 주소는 https://회사.sharepoint.com/sites/사이트 형식으로 입력하세요.");
        var u=new Uri(url);if(u.Query.Length>0||u.Fragment.Length>0)throw new ArgumentException("사이트 주소에서 ? 뒤의 공유·검색 매개변수와 # 부분을 제거하세요.");
        return u.GetLeftPart(UriPartial.Path).TrimEnd('/');
    }
    public static bool WithinSite(string documentUrl,string siteUrl)
    {
        if(siteUrl.Length==0)return true;
        var document=new Uri(documentUrl);var site=new Uri(siteUrl);var root=Uri.UnescapeDataString(site.AbsolutePath).TrimEnd('/');var path=Uri.UnescapeDataString(document.AbsolutePath);
        return document.Host.Equals(site.Host,StringComparison.OrdinalIgnoreCase)&&(path.Equals(root,StringComparison.OrdinalIgnoreCase)||path.StartsWith(root+"/",StringComparison.OrdinalIgnoreCase));
    }
    public static string BuildQuery(SharePointSearchOptions options)
    {
        if(string.IsNullOrWhiteSpace(options.Query))throw new ArgumentException("검색어를 입력하세요.");
        if(options.Query.Length>1000)throw new ArgumentException("검색어는 1,000자 이내로 입력하세요.");
        var terms=TextRules.Terms(options.Query).Select(t=>Regex.Replace(t,"[\\\"\\\\\\p{Cc}]"," ").Trim()).Where(t=>t.Length>0).ToArray();
        if(terms.Length==0)throw new ArgumentException("검색할 단어를 입력하세요.");
        var query=string.Join(" AND ",terms.Select(t=>(options.NamesOnly?"filename:":"")+"\""+t+"\""));
        var extensions=options.Kind switch{"엑셀"=>new[]{"xls","xlsx","xlsm","xlsb","csv","ods"},"PDF"=>["pdf"],"한글"=>["hwp","hwpx","hml"],"Word"=>["doc","docx","rtf"],"PowerPoint"=>["ppt","pptx"],"텍스트"=>["txt","md","html","eml"],_=>Array.Empty<string>()};
        if(extensions.Length>0)query+=" AND ("+string.Join(" OR ",extensions.Select(e=>"filetype:"+e))+")";
        var site=ValidateSiteUrl(options.SiteUrl);if(site.Length>0)query+=" AND path:\""+site.Replace("\"","")+"\"";
        return query+" AND isDocument=true";
    }
    public async Task<SharePointSearchResult> SearchAsync(SharePointSearchOptions options,CancellationToken token=default)
    {
        var query=BuildQuery(options);var site=ValidateSiteUrl(options.SiteUrl);var limit=Math.Clamp(options.Limit,1,500);var docs=new List<SharePointDocument>();var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);var notices=new List<string>();
        var total=0;var more=false;var offset=0;
        while(offset<limit)
        {
            var count=Math.Min(50,limit-offset);var request=new Dictionary<string,object>{{"entityTypes",new[]{"driveItem"}},{"query",new{queryString=query}},{"from",offset},{"size",count},{"fields",new[]{"id","name","webUrl","size","lastModifiedDateTime","parentReference"}}};
            if(options.NewestFirst)request["sortProperties"]=new[]{new{name="lastModifiedDateTime",isDescending=true}};
            try
            {
                using var response=await SendGraphAsync(HttpMethod.Post,"search/query",JsonSerializer.Serialize(new{requests=new[]{request}}),token);
                using var body=JsonDocument.Parse(await ReadBoundedAsync(response.Content,8*1024*1024,token));
                var received=0;more=false;
                foreach(var value in body.RootElement.GetProperty("value").EnumerateArray())
                foreach(var container in value.GetProperty("hitsContainers").EnumerateArray())
                {
                    total=Math.Max(total,container.TryGetProperty("total",out var t)?t.GetInt32():0);
                    more|=container.TryGetProperty("moreResultsAvailable",out var m)&&m.GetBoolean();
                    if(!container.TryGetProperty("hits",out var hits))continue;
                    foreach(var hit in hits.EnumerateArray())
                    {
                        received++;if(!hit.TryGetProperty("resource",out var r)||r.TryGetProperty("folder",out _))continue;
                        var url=String(r,"webUrl");if(!IsDocumentUrl(url)||!WithinSite(url,site)||!seen.Add(url))continue;
                        var parent=r.TryGetProperty("parentReference",out var p)?p:default;
                        var modified=DateTimeOffset.TryParse(String(r,"lastModifiedDateTime"),out var date)?date:(DateTimeOffset?)null;
                        var location=Uri.UnescapeDataString(new Uri(url).GetLeftPart(UriPartial.Path));
                        location=location[..Math.Max(location.LastIndexOf('/'),0)];
                        docs.Add(new(String(r,"id"),String(parent,"driveId"),String(r,"name"),url,location,ResearchText.Plain(String(hit,"summary")).Replace("\uE000","").Replace("\uE001",""),r.TryGetProperty("size",out var size)&&size.TryGetInt64(out var n)?n:0,modified));
                    }
                }
                offset+=received;if(!more||received==0)break;
            }
            catch(OperationCanceledException){throw;}
            catch(Exception ex) when(docs.Count>0&&ex is IOException or HttpRequestException or JsonException)
            {notices.Add("일부 결과만 가져왔습니다. "+ex.Message);more=true;break;}
        }
        return new(docs,total,more,notices);
    }
    public static Evidence ToEvidence(SharePointDocument item)=>ResearchText.Create(item.Name,"Microsoft 365 · Teams/SharePoint",item.WebUrl,"Microsoft 검색 색인 발췌 · "+item.Location,item.Summary.Length>0?item.Summary:"검색 결과에 본문 발췌가 없습니다. 원문을 열거나 선택한 문서의 본문을 읽어 확인하세요.");
    public async Task DownloadAsync(SharePointDocument item,string destination,CancellationToken token=default)
    {
        if(!IsDocumentUrl(item.WebUrl)||item.Id.Length==0||item.DriveId.Length==0)throw new IOException("본문을 읽을 문서 식별자가 없습니다. 원문 열기를 이용하세요.");
        if(item.Size>MaximumDownloadBytes)throw new IOException("80MB를 넘는 문서는 원문 열기를 이용하세요.");
        using var response=await SendGraphAsync(HttpMethod.Get,$"drives/{Uri.EscapeDataString(item.DriveId)}/items/{Uri.EscapeDataString(item.Id)}/content",null,token,allowRedirect:true);
        HttpResponseMessage current=response;
        try
        {
            // Graph issues a short-lived preauthenticated URL. Never forward the bearer token to it.
            for(var redirects=0;(int)current.StatusCode is >=300 and <400;redirects++)
            {
                var uri=current.Headers.Location;
                if(redirects>=4||uri is null||!uri.IsAbsoluteUri||uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo.Length>0||!(uri.Host.EndsWith(".sharepoint.com",StringComparison.OrdinalIgnoreCase)||uri.Host.EndsWith(".1drv.com",StringComparison.OrdinalIgnoreCase)||uri.Host.EndsWith(".blob.core.windows.net",StringComparison.OrdinalIgnoreCase)))throw new IOException("Microsoft 문서 다운로드 주소를 확인하지 못했습니다.");
                using var request=new HttpRequestMessage(HttpMethod.Get,uri);var next=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
                if(current!=response)current.Dispose();current=next;
            }
            if(!current.IsSuccessStatusCode)throw new IOException("문서를 다운로드하지 못했습니다. 원문 접근 권한을 확인하세요.");
            if(current.Content.Headers.ContentLength>MaximumDownloadBytes)throw new IOException("문서 크기가 80MB 제한을 초과합니다.");
            var created=false;
            try
            {
                await using var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write,FileShare.None,81920,true);
                created=true;
                await using var input=await current.Content.ReadAsStreamAsync(token);var buffer=new byte[81920];long bytes=0;int read;
                while((read=await input.ReadAsync(buffer,token))>0){bytes+=read;if(bytes>MaximumDownloadBytes)throw new IOException("문서 크기가 80MB 제한을 초과합니다.");await output.WriteAsync(buffer.AsMemory(0,read),token);}
            }
            catch{if(created&&File.Exists(destination))File.Delete(destination);throw;}
        }
        finally{if(current!=response)current.Dispose();}
    }
    private async Task<HttpResponseMessage> SendGraphAsync(HttpMethod method,string path,string? body,CancellationToken token,bool allowRedirect=false)
    {
        var credential=await accessToken(token);
        for(var attempt=0;;attempt++)
        {
            using var request=new HttpRequestMessage(method,"https://graph.microsoft.com/v1.0/"+path);
            request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",credential);
            if(body is not null)request.Content=new StringContent(body,Encoding.UTF8,"application/json");
            var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
            if(response.IsSuccessStatusCode||(allowRedirect&&(int)response.StatusCode is >=300 and <400))return response;
            if(response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable&&attempt<2)
            {
                var wait=response.Headers.RetryAfter?.Delta??(response.Headers.RetryAfter?.Date-DateTimeOffset.UtcNow)??TimeSpan.FromSeconds(attempt+1);
                response.Dispose();if(wait>TimeSpan.FromSeconds(15))throw new IOException("Microsoft 요청이 많습니다. 잠시 후 다시 검색하세요.");
                await Task.Delay(wait<TimeSpan.Zero?TimeSpan.Zero:wait,token);continue;
            }
            var code=response.StatusCode;response.Dispose();
            throw new IOException(code switch{HttpStatusCode.Unauthorized=>"Microsoft 로그인이 만료되었습니다. 다시 로그인하세요.",HttpStatusCode.Forbidden=>"문서 읽기 권한이 없습니다. 계정의 문서 접근 권한과 Files.Read.All 위임 권한 동의를 확인하세요.",HttpStatusCode.TooManyRequests=>"Microsoft 요청 한도에 도달했습니다. 잠시 후 다시 검색하세요.",_=>$"Microsoft 문서 조회 실패 ({(int)code}). 잠시 후 다시 시도하세요."});
        }
    }
    private static async Task<byte[]> ReadBoundedAsync(HttpContent content,int maximum,CancellationToken token)
    {
        using var output=new MemoryStream();await using var input=await content.ReadAsStreamAsync(token);var buffer=new byte[81920];int read;
        while((read=await input.ReadAsync(buffer,token))>0){if(output.Length+read>maximum)throw new IOException("Microsoft 검색 응답이 너무 큽니다.");output.Write(buffer,0,read);}return output.ToArray();
    }
    private static string String(JsonElement e,string name)=>e.ValueKind==JsonValueKind.Object&&e.TryGetProperty(name,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    public void Dispose()=>http.Dispose();
}
