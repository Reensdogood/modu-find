using System.Diagnostics;

namespace DocumentFinder.App;

internal sealed class SharePointSettingsForm:Form
{
    public SharePointSettingsForm()
    {
        AutoScaleDimensions=new(96,96);AutoScaleMode=AutoScaleMode.Dpi;Font=new("맑은 고딕",10);Icon=AppBrand.LoadIcon();Text="Teams·SharePoint 연결 설정";Size=new(870,690);MinimumSize=new(740,620);StartPosition=FormStartPosition.CenterParent;
        var saved=MicrosoftConnection.Load();var client=new TextBox{Text=saved.ClientId,Dock=DockStyle.Fill,AccessibleName="애플리케이션 클라이언트 ID"};var tenant=new TextBox{Text=saved.TenantId,Dock=DockStyle.Fill,AccessibleName="테넌트 ID"};var site=new TextBox{Text=saved.SiteUrl,Dock=DockStyle.Fill,AccessibleName="검색할 SharePoint 사이트 주소"};
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=7,Padding=new Padding(24)};layout.ColumnStyles.Add(new(SizeType.Absolute,225));layout.ColumnStyles.Add(new(SizeType.Percent,100));
        layout.RowStyles.Add(new(SizeType.AutoSize));for(var i=0;i<3;i++)layout.RowStyles.Add(new(SizeType.Absolute,46));layout.RowStyles.Add(new(SizeType.Percent,100));layout.RowStyles.Add(new(SizeType.AutoSize));layout.RowStyles.Add(new(SizeType.AutoSize));
        var intro=new Label{AutoSize=true,Dock=DockStyle.Fill,Text="회사·학교 Microsoft 365 계정으로 문서를 검색합니다.\n회사 관리자가 준비한 데스크톱 앱 등록의 ID를 입력하세요. 비밀키는 입력하지 않습니다.",Margin=new Padding(0,0,0,16)};layout.Controls.Add(intro,0,0);layout.SetColumnSpan(intro,2);
        void Row(string label,Control control,int row){layout.Controls.Add(new Label{Text=label,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft},0,row);control.Margin=new Padding(0,8,0,5);layout.Controls.Add(control,1,row);}
        Row("클라이언트 ID",client,1);Row("테넌트 ID / 조직 도메인",tenant,2);Row("사이트 주소 (선택)",site,3);
        var help=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=SystemColors.Window,BorderStyle=BorderStyle.FixedSingle,Text="처음 한 번만 Microsoft Entra에서 준비합니다.\r\n\r\n1. 앱 등록 → 새 등록 → 이름: 모두찾아줘\r\n2. 인증 → 플랫폼 추가 → 모바일 및 데스크톱 애플리케이션\r\n   리디렉션 URI: http://localhost\r\n3. API 사용 권한 → Microsoft Graph → 위임된 권한\r\n   Files.Read.All (사용자가 접근할 수 있는 파일 읽기)\r\n4. 조직 정책에 따라 관리자 동의를 완료합니다.\r\n5. 개요의 클라이언트 ID와 테넌트 ID를 위에 입력합니다.\r\n\r\n사이트 주소를 비워 두면 계정 권한 내 SharePoint·업무용 OneDrive를 검색합니다. Teams 채널 파일도 해당 SharePoint 사이트에서 조회됩니다. 비공개·공유 채널과 채팅 첨부 파일은 접근 권한 및 Microsoft 검색 색인에 따라 표시됩니다.\r\n\r\nWorkshare의 서버용 비밀키는 복사하지 않습니다. 기존 앱 등록을 쓰려면 관리자가 데스크톱 플랫폼과 위임 권한을 별도로 추가해야 합니다.\r\n\r\n로그인 정보는 현재 Windows 사용자 계정으로 암호화해 저장합니다. 검색 결과는 PC 색인에 합치지 않으며, 로그아웃하면 앱의 로그인 저장 정보를 지웁니다. Microsoft 브라우저 로그인은 별도로 유지됩니다."};layout.Controls.Add(help,0,4);layout.SetColumnSpan(help,2);
        var status=new Label{AutoSize=true,Dock=DockStyle.Fill,ForeColor=Color.Firebrick,Margin=new Padding(0,8,0,8)};layout.Controls.Add(status,0,5);layout.SetColumnSpan(status,2);
        var actions=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};var portal=new Button{Text="Entra 앱 등록 열기",AutoSize=true,MinimumSize=new(150,38)};var save=new Button{Text="연결 설정 저장",AutoSize=true,MinimumSize=new(130,38)};var cancel=new Button{Text="취소",AutoSize=true,MinimumSize=new(90,38)};
        portal.Click+=(_,_)=>Process.Start(new ProcessStartInfo("https://entra.microsoft.com/#view/Microsoft_AAD_RegisteredApps/ApplicationsListBlade"){UseShellExecute=true});
        save.Click+=(_,_)=>{try{new MicrosoftConnection(client.Text.Trim(),tenant.Text.Trim(),site.Text.Trim()).Save();DialogResult=DialogResult.OK;Close();}catch(Exception ex) when(ex is ArgumentException or IOException or UnauthorizedAccessException){status.Text=ex.Message;}};
        cancel.Click+=(_,_)=>Close();actions.Controls.AddRange([save,cancel,portal]);layout.Controls.Add(actions,0,6);layout.SetColumnSpan(actions,2);Controls.Add(layout);AcceptButton=save;CancelButton=cancel;
    }
}
