using System.Diagnostics;
using DocumentFinder.Core;

namespace DocumentFinder.App;

internal sealed class SharePointForm:Form
{
    private readonly SearchStore store;
    private readonly TextBox query=new(){Dock=DockStyle.Fill,PlaceholderText="예: 관악 FP / 설치 결과 / \"사업 설계\"",AccessibleName="Teams SharePoint 검색어"};
    private readonly ComboBox kind=new(){DropDownStyle=ComboBoxStyle.DropDownList,Width=115,AccessibleName="Microsoft 문서 유형"};
    private readonly CheckBox names=new(){Text="파일명만",AutoSize=true},newest=new(){Text="최근 수정순",AutoSize=true};
    private readonly Button login=Action("Microsoft 로그인"),logout=Action("로그아웃"),settings=Action("연결 설정"),search=Action("검색"),cancel=Action("중지"),open=Action("원문 열기"),read=Action("선택 문서 본문 읽기"),evidence=Action("근거 답변 보기"),natural=Action("자연어 근거 검색");
    private readonly Label account=new(){Text="Microsoft 계정 확인 중…",AutoSize=true,Dock=DockStyle.Fill},status=new(){AutoSize=true,Dock=DockStyle.Fill,Text="검색은 Microsoft 365에서 수행합니다. 내 PC 색인에는 저장하지 않습니다."};
    private readonly DataGridView grid=new(){Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,MultiSelect=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,BackgroundColor=Color.White,AccessibleName="Teams SharePoint 문서 검색 결과"};
    private readonly RichTextBox preview=new(){Dock=DockStyle.Fill,ReadOnly=true,DetectUrls=false,BackColor=Color.White,AccessibleName="Microsoft 문서 근거 미리보기"};
    private readonly Dictionary<string,IReadOnlyList<Evidence>> bodies=new(StringComparer.OrdinalIgnoreCase);
    private IMicrosoftSession? signIn;private MicrosoftConnection connection=new();private CancellationTokenSource? operation;private Task? running;private bool closing;
    private static Button Action(string text)=>new(){Text=text,AutoSize=true,MinimumSize=new(90,38),Margin=new Padding(0,0,8,6)};
    public SharePointForm(SearchStore store,string initialQuery="")
    {
        this.store=store;AutoScaleDimensions=new(96,96);AutoScaleMode=AutoScaleMode.Dpi;Font=new("맑은 고딕",10);Icon=AppBrand.LoadIcon();Text="모두찾아줘 · Teams·SharePoint 문서";Size=new(1200,840);MinimumSize=new(960,700);StartPosition=FormStartPosition.CenterParent;query.Text=initialQuery;
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=8,Padding=new Padding(20)};layout.ColumnStyles.Add(new(SizeType.Percent,100));
        foreach(var s in new[]{SizeType.AutoSize,SizeType.AutoSize,SizeType.Absolute,SizeType.AutoSize,SizeType.AutoSize,SizeType.Percent,SizeType.AutoSize,SizeType.AutoSize})layout.RowStyles.Add(new(s,s==SizeType.Percent?100:s==SizeType.Absolute?48:0));
        account.Margin=new Padding(0,0,0,8);layout.Controls.Add(account,0,0);var auth=Flow();auth.Controls.AddRange([login,logout,settings,natural]);layout.Controls.Add(auth,0,1);
        var line=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};line.ColumnStyles.Add(new(SizeType.Percent,100));line.ColumnStyles.Add(new(SizeType.Absolute,110));line.RowStyles.Add(new(SizeType.Percent,100));query.Font=new(Font.FontFamily,12);query.Margin=new Padding(0,4,10,4);search.Dock=DockStyle.Fill;line.Controls.Add(query,0,0);line.Controls.Add(search,1,0);layout.Controls.Add(line,0,2);
        kind.Items.AddRange(["전체","엑셀","PDF","한글","Word","PowerPoint","텍스트"]);kind.SelectedIndex=0;var filters=Flow();names.Margin=newest.Margin=new Padding(8,6,8,6);filters.Controls.AddRange([kind,names,newest,cancel]);layout.Controls.Add(filters,0,3);status.Margin=new Padding(0,4,0,10);status.MinimumSize=new(0,45);layout.Controls.Add(status,0,4);
        grid.Columns.Add(new DataGridViewTextBoxColumn{Name="Name",HeaderText="파일명",FillWeight=60});grid.Columns.Add(new DataGridViewTextBoxColumn{Name="Modified",HeaderText="수정일",FillWeight=25});grid.Columns.Add(new DataGridViewTextBoxColumn{Name="Kind",HeaderText="유형",FillWeight=15});grid.RowTemplate.Height=56;grid.DefaultCellStyle.WrapMode=DataGridViewTriState.True;
        var split=new SplitContainer{Dock=DockStyle.Fill,Size=new(1100,460),SplitterDistance=570,Panel1MinSize=260,Panel2MinSize=250};split.Panel1.Controls.Add(grid);split.Panel2.Controls.Add(preview);layout.Controls.Add(split,0,5);
        var actions=Flow();actions.Margin=new Padding(0,10,0,0);actions.Controls.AddRange([open,read,evidence]);layout.Controls.Add(actions,0,6);
        layout.Controls.Add(new Label{Text="Teams 채널의 SharePoint 문서와 업무용 OneDrive를 계정 권한·Microsoft 검색 색인 범위에서 조회합니다.\n본문 읽기는 선택한 80MB 이하 파일만 임시 다운로드하고, 읽은 뒤 파일을 삭제합니다.",Dock=DockStyle.Fill,AutoSize=true,Margin=new Padding(0,8,0,0)},0,7);Controls.Add(layout);
        login.Click+=async(_,_)=>await Run(async t=>{if(signIn is null){using var dialog=new SharePointSettingsForm();if(dialog.ShowDialog(this)!=DialogResult.OK)return;await RefreshAccount();}if(signIn is null)return;ClearResults();status.Text=connection.UseWorkshare?"브라우저에서 ‘연결 완료하기’를 눌러 주세요. 탭을 닫았다면 ‘중지’ 후 다시 로그인하세요. 처음에는 Microsoft 파일 읽기 동의가 표시될 수 있습니다.":"브라우저에서 회사 Microsoft 계정 로그인을 완료하세요. 중지 버튼으로 취소할 수 있습니다.";await signIn.SignInAsync(t);await RefreshAccount();status.Text="회사 문서 검색 연결 완료 · 검색어를 입력하세요.";});
        logout.Click+=async(_,_)=>await Run(async _=>{try{if(signIn is not null)await signIn.SignOutAsync();status.Text="이 앱의 로그인 정보를 지웠습니다. 브라우저 로그인 상태는 유지됩니다.";}finally{ClearResults();await RefreshAccount();}});
        settings.Click+=async(_,_)=>{using var dialog=new SharePointSettingsForm();if(dialog.ShowDialog(this)==DialogResult.OK){ClearResults();await RefreshAccount();}};
        search.Click+=async(_,_)=>await Run(Search);cancel.Click+=(_,_)=>operation?.Cancel();read.Click+=async(_,_)=>await Run(Read);open.Click+=(_,_)=>Open();evidence.Click+=(_,_)=>ShowEvidence();
        natural.Click+=(_,_)=>{using var dialog=new ResearchForm(store,query.Text,ResearchDomain.SharePoint);dialog.ShowDialog(this);};grid.SelectionChanged+=(_,_)=>Selected();grid.CellDoubleClick+=(_,e)=>{if(e.RowIndex>=0)Open();};
        query.KeyDown+=async(_,e)=>{if(e.KeyCode==Keys.Enter&&search.Enabled){e.SuppressKeyPress=true;await Run(Search);}};
        Shown+=async(_,_)=>await RefreshAccount();FormClosing+=async(_,e)=>{if(running is {IsCompleted:false}&&!closing){e.Cancel=true;closing=true;operation?.Cancel();try{await running;}catch{}Close();}};Busy(false);
    }
    private static FlowLayoutPanel Flow()=>new(){Dock=DockStyle.Fill,AutoSize=true,WrapContents=true,Margin=Padding.Empty};
    private SharePointDocument? Current=>grid.CurrentRow?.Tag as SharePointDocument;
    private void ClearResults(){grid.Rows.Clear();bodies.Clear();preview.Clear();Selected();}
    private async Task RefreshAccount()
    {
        signIn=null;connection=MicrosoftConnection.Load();login.Text=connection.UseWorkshare?"Workshare 로그인":"Microsoft 로그인";
        try{signIn=MicrosoftSessions.Create(connection);var name=await signIn.AccountAsync();account.Text=name is null?(connection.UseWorkshare?"Workshare 로그인으로 회사 문서 검색을 연결하세요. 직원이 앱 ID를 입력할 필요는 없습니다.":"Microsoft 계정에 로그인하지 않았습니다."):"로그인 계정: "+name;}
        catch(Exception ex) when(ex is ArgumentException or IOException){account.Text=ex.Message;}
        catch(HttpRequestException){account.Text="Workshare에 연결하지 못했습니다. 네트워크를 확인한 뒤 다시 로그인하세요.";}
        if(!IsDisposed)Busy(operation is not null);
    }
    private void Busy(bool value)
    {
        login.Enabled=logout.Enabled=settings.Enabled=natural.Enabled=query.Enabled=kind.Enabled=names.Enabled=newest.Enabled=!value;search.Enabled=!value;cancel.Enabled=value;grid.Enabled=!value;
        open.Enabled=evidence.Enabled=!value&&Current is not null;read.Enabled=!value&&Current is {Id.Length:>0,DriveId.Length:>0};
    }
    private async Task Run(Func<CancellationToken,Task> action)
    {
        if(operation is not null)return;operation=new();Busy(true);
        try{running=action(operation.Token);await running;}
        catch(OperationCanceledException){status.Text="작업을 중지했습니다.";}
        catch(Exception ex){status.Text=ex is ArgumentException or IOException?ex.Message:"Microsoft 문서를 조회하지 못했습니다. 연결 설정과 네트워크를 확인하세요.";}
        finally{operation.Dispose();operation=null;running=null;if(!IsDisposed)Busy(false);}
    }
    private async Task Search(CancellationToken token)
    {
        if(signIn is null)throw new IOException("연결 설정을 확인한 뒤 로그인을 누르세요.");
        ClearResults();status.Text="Teams·SharePoint·업무용 OneDrive에서 문서를 검색하고 있습니다…";using var client=new SharePointSearchClient(signIn.TokenAsync);
        var result=await client.SearchAsync(new(query.Text,kind.Text,names.Checked,newest.Checked,connection.SiteUrl,100),token);
        foreach(var d in result.Documents){var row=grid.Rows.Add(d.Name,d.Modified?.ToLocalTime().ToString("yyyy-MM-dd")??"",Path.GetExtension(d.Name));grid.Rows[row].Tag=d;}
        status.Text=$"Microsoft 검색 {result.Total:N0}개 일치 · {result.Documents.Count:N0}개 표시"+(result.MoreAvailable?" · 상위 100개까지 표시합니다. 검색어나 사이트 범위를 좁혀 주세요.":"")+"\n"+string.Join(" ",result.Notices)+(result.Documents.Count==0?"문서를 찾지 못했습니다. 검색어·사이트 범위·권한·Microsoft 색인 반영 여부를 확인하세요.":"");Selected();
    }
    private void Selected()
    {
        var item=Current;if(item is null){open.Enabled=read.Enabled=evidence.Enabled=false;return;}
        preview.Text=item.Name+"\n위치: "+item.Location+"\n원문: "+item.WebUrl+"\n수정일: "+item.Modified?.ToLocalTime().ToString("yyyy-MM-dd HH:mm")+"\n\n";
        preview.AppendText(bodies.TryGetValue(item.WebUrl,out var text)?string.Join("\n\n",text.Select(e=>e.Locator+"\n"+e.Text)):"[Microsoft 검색 색인 발췌]\n"+(item.Summary.Length>0?item.Summary:"본문 발췌가 없습니다. 원문 열기 또는 본문 읽기를 이용하세요."));Busy(operation is not null);
    }
    private void Open(){if(Current is {} d&&SharePointSearchClient.IsDocumentUrl(d.WebUrl))Process.Start(new ProcessStartInfo(d.WebUrl){UseShellExecute=true});}
    private async Task Read(CancellationToken token)
    {
        if(Current is not {} item||signIn is null)return;
        var extension=Path.GetExtension(item.Name).ToLowerInvariant();if(!new[]{".pdf",".hwp",".hwpx",".hml",".doc",".docx",".xls",".xlsx",".xlsm",".xlsb",".ppt",".pptx",".txt",".md",".csv",".html",".eml"}.Contains(extension))throw new IOException("이 파일은 원문 열기를 이용하세요.");
        var temporary=Path.Combine(Path.GetTempPath(),"ModuFind-M365-"+Guid.NewGuid().ToString("N")+extension);
        try
        {
            status.Text="선택한 문서를 내려받아 이 PC에서 본문을 읽습니다…";using var client=new SharePointSearchClient(signIn.TokenAsync);await client.DownloadAsync(item,temporary,token);
            using var worker=new WorkerClient();var parsed=await worker.Read(temporary,token);token.ThrowIfCancellationRequested();
            if(string.IsNullOrWhiteSpace(parsed.Content))throw new IOException("본문을 읽지 못했습니다. "+parsed.Status+" · "+parsed.Note);
            var sections=parsed.Sections is {Count:>0}?parsed.Sections:[new DocumentSection(null,"문서 본문",parsed.Content)];
            bodies[item.WebUrl]=sections.Select(s=>ResearchText.Create(item.Name,"Microsoft 365 원본 문서 · 로컬 파싱",item.WebUrl,s.Page is {} page?$"{page}쪽 · {s.Anchor}":s.Anchor,s.Text)).ToArray();
            Selected();status.Text="선택 문서 본문 읽기 완료 · 원문 위치를 근거 답변에서 확인할 수 있습니다.";
        }
        finally{if(File.Exists(temporary))try{File.Delete(temporary);}catch(IOException){status.Text+=" 임시 파일을 지우지 못했습니다: "+temporary;}}
    }
    private void ShowEvidence()
    {
        if(Current is not {} item)return;var facts=bodies.TryGetValue(item.WebUrl,out var body)?body.OrderByDescending(e=>ResearchText.Score(e.Text,ResearchText.Keywords(query.Text))).Take(8).ToArray():item.Summary.Length>0?[SharePointSearchClient.ToEvidence(item)]:Array.Empty<Evidence>();
        var notices=new[]{body is null?"Microsoft 검색 색인에서 제공한 일부 발췌입니다. 전체 원문 확인은 ‘선택 문서 본문 읽기’를 이용하세요.":"선택한 Microsoft 365 문서를 이 PC에서 읽은 원문입니다. PC 색인에는 저장하지 않았습니다."};
        var result=new ResearchResult(query.Text,ResearchDomain.SharePoint,facts,notices,ResearchText.Compose(query.Text,facts,notices));using var dialog=new ResearchForm(store,query.Text,ResearchDomain.SharePoint,result);dialog.ShowDialog(this);
    }
}
