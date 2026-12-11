using DocumentFinder.Core;

namespace DocumentFinder.App;

internal static class MicrosoftResearch
{
    public static async Task<IReadOnlyList<Evidence>> QueryAsync(string question,CancellationToken token)
    {
        var connection=MicrosoftConnection.Load();var account=MicrosoftSessions.Create(connection);
        var keywords=ResearchText.Keywords(question).Where(w=>!new[]{"팀즈","Teams","SharePoint","sharepoint","셰어포인트","쉐어포인트","찾아","찾기","문서에서","파일에서","내"}.Contains(w,StringComparer.OrdinalIgnoreCase)).ToArray();
        var query=keywords.Length>0?string.Join(" ",keywords):question;
        using var search=new SharePointSearchClient(account.TokenAsync);
        var results=await search.SearchAsync(new(query,SiteUrl:connection.SiteUrl,Limit:50),token);
        return results.Documents.Where(d=>d.Summary.Length>0).Take(8).Select(SharePointSearchClient.ToEvidence).ToArray();
    }
}
