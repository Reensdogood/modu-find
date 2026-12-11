using DocumentFinder.Core;

namespace DocumentFinder.App;

internal sealed class SharePointSettingsForm:Form
{
    public SharePointSettingsForm()
    {
        AutoScaleDimensions=new(96,96);AutoScaleMode=AutoScaleMode.Dpi;Font=new("맑은 고딕",10);Icon=AppBrand.LoadIcon();Text="회사 문서 검색 · 연결 설정";Size=new(860,650);MinimumSize=new(740,600);StartPosition=FormStartPosition.CenterParent;
        var saved=MicrosoftConnection.Load();var mode=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill,AccessibleName="회사 문서 연결 방식"};mode.Items.AddRange(["Workshare 로그인 (회사 기본)","Microsoft 직접 연결 (고급)"]);mode.SelectedIndex=saved.UseWorkshare?0:1;
        TextBox Input(string value,string name)=>new(){Text=value,Dock=DockStyle.Fill,AccessibleName=name};
        var server=Input(saved.WorkshareUrl,"Workshare 서버 주소");var client=Input(saved.ClientId,"클라이언트 ID");var tenant=Input(saved.TenantId,"테넌트 ID");var site=Input(saved.SiteUrl,"SharePoint 사이트 주소");
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=9,Padding=new Padding(24)};layout.ColumnStyles.Add(new(SizeType.Absolute,210));layout.ColumnStyles.Add(new(SizeType.Percent,100));
        layout.RowStyles.Add(new(SizeType.AutoSize));for(var i=0;i<5;i++)layout.RowStyles.Add(new(SizeType.AutoSize));layout.RowStyles.Add(new(SizeType.Percent,100));layout.RowStyles.Add(new(SizeType.AutoSize));layout.RowStyles.Add(new(SizeType.AutoSize));
        var intro=new Label{Text="Workshare에서 로그인하면 회사 연결 설정을 자동으로 사용합니다.\n직원은 Microsoft 앱 ID나 비밀키를 입력하지 않아도 됩니다.",AutoSize=true,Dock=DockStyle.Fill,Margin=new Padding(0,0,0,16)};layout.Controls.Add(intro,0,0);layout.SetColumnSpan(intro,2);
        Label Row(string text,Control control,int row){var label=new Label{Text=text,AutoSize=true,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(0,8,0,12)};layout.Controls.Add(label,0,row);control.Margin=new Padding(0,6,0,10);layout.Controls.Add(control,1,row);return label;}
        Row("연결 방식",mode,1);var serverLabel=Row("Workshare 주소",server,2);var clientLabel=Row("클라이언트 ID",client,3);var tenantLabel=Row("테넌트 ID / 조직 도메인",tenant,4);Row("사이트 주소 (선택)",site,5);
        var help=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=SystemColors.Window};layout.Controls.Add(help,0,6);layout.SetColumnSpan(help,2);
        void ModeChanged()
        {
            var workshare=mode.SelectedIndex==0;server.Visible=serverLabel.Visible=workshare;client.Visible=clientLabel.Visible=tenant.Visible=tenantLabel.Visible=!workshare;
            help.Text=workshare?"사용 방법\r\n\r\n1. 회사 Workshare 주소를 확인하고 저장합니다.\r\n2. 검색 화면에서 ‘Workshare 로그인’을 누릅니다.\r\n3. 브라우저에서 Workshare 로그인과 ‘이 PC의 모두찾아줘 연결’을 완료합니다.\r\n4. 처음에는 Microsoft 계정 확인·문서 읽기 동의가 표시될 수 있습니다.\r\n\r\nWorkshare에 등록된 회사 Microsoft 설정을 사용합니다. 회사 비밀키와 Microsoft 갱신 토큰은 서버에서 암호화해 보관하고 PC에 보내지 않습니다. PC는 해당 직원의 문서 읽기 인증만 받아 사용합니다.\r\n\r\n사이트 주소는 비워 두면 계정 권한 내 SharePoint·업무용 OneDrive를 검색합니다. Workshare 세션 만료·로그아웃·문서 메뉴 권한 변경은 다음 인증 확인에 반영됩니다.\r\n\r\n서버가 아직 연결 기능을 지원하지 않으면 Workshare 관리자에게 업데이트를 요청하세요.":"Microsoft 직접 연결은 Workshare를 사용하지 않는 환경을 위한 고급 설정입니다.\r\n\r\n관리자가 Microsoft Entra에서 모바일/데스크톱 앱 등록, http://localhost 리디렉션 URI, Files.Read.All 위임 권한을 준비해야 합니다.\r\n\r\n앱의 클라이언트 ID와 테넌트 ID만 입력합니다. 비밀키는 만들거나 입력하지 않습니다.\r\n\r\n일반 직원은 ‘Workshare 로그인 (회사 기본)’을 선택하세요.";
        }
        mode.SelectedIndexChanged+=(_,_)=>ModeChanged();ModeChanged();
        var state=new Label{AutoSize=true,Dock=DockStyle.Fill,ForeColor=Color.Firebrick,Margin=new Padding(0,8,0,8)};layout.Controls.Add(state,0,7);layout.SetColumnSpan(state,2);
        var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};var save=new Button{Text="연결 설정 저장",AutoSize=true,MinimumSize=new(130,38)};var cancel=new Button{Text="취소",AutoSize=true,MinimumSize=new(90,38)};
        save.Click+=(_,_)=>{try{new MicrosoftConnection(client.Text.Trim(),tenant.Text.Trim(),site.Text.Trim(),mode.SelectedIndex==0,server.Text.Trim()).Save();DialogResult=DialogResult.OK;Close();}catch(Exception ex) when(ex is ArgumentException or IOException or UnauthorizedAccessException){state.Text=ex.Message;}};cancel.Click+=(_,_)=>Close();buttons.Controls.AddRange([save,cancel]);layout.Controls.Add(buttons,0,8);layout.SetColumnSpan(buttons,2);Controls.Add(layout);AcceptButton=save;CancelButton=cancel;
    }
}
