# Teams·SharePoint 문서 검색

상단 **Teams·SharePoint**를 누르면 회사·학교 Microsoft 365 문서를 검색할 수 있습니다. 기본 PC 검색은 기존 로컬 색인을 사용하며, Microsoft 검색은 이 화면에서 명시적으로 실행합니다.

## Workshare 로그인 — 1.5.0 기본 연결

1. **Teams·SharePoint → Workshare 로그인**을 누릅니다. 기본 서버는 `https://work.funnet.kr`입니다.
2. 브라우저에서 Workshare에 로그인하고 표시된 계정을 확인한 뒤 **이 PC의 모두찾아줘 연결**을 누릅니다.
3. 처음 연결할 때는 Microsoft 계정 확인과 `Files.Read.All` 위임 권한 동의가 표시될 수 있습니다. 회사 정책에서 차단하면 관리자가 동의를 완료해야 합니다.
4. 연결 후 앱으로 돌아가 검색합니다. 직원은 앱 ID·테넌트 ID·회사 비밀키를 입력하지 않습니다.

Workshare 서버는 기존 Microsoft 웹 앱 등록과 서버 설정을 사용합니다. 별도 데스크톱 Entra 앱 등록이 필요하지 않습니다. 서버 비밀키와 Microsoft 갱신 토큰은 서버에서 암호화해 보관합니다. PC에는 해당 직원의 위임 액세스 토큰과 Workshare 기기 연결만 전달합니다. 회사 전체 애플리케이션 토큰은 사용하지 않습니다.

기기 연결은 부모 Workshare 세션 만료 시간(현재 12시간)을 넘지 않습니다. 앱은 문서 인증을 요청할 때마다 Workshare에서 세션·직원 상태·문서 메뉴 권한을 확인합니다. Workshare 웹에서 로그아웃하면 그 세션에 연결된 기기의 다음 인증 확인이 거절됩니다. 앱 로그아웃은 해당 기기 연결을 취소하고 로컬 암호화 파일을 지웁니다. 이미 발급된 Microsoft 액세스 토큰의 수명은 Microsoft 정책을 따릅니다.

다른 회사 Workshare는 **연결 설정**에서 HTTPS 서버 주소를 변경합니다. 기존 1.4.0의 직접 연결 설정은 유지되므로 Workshare를 사용하려면 연결 방식을 **Workshare 로그인 (회사 기본)**으로 바꿉니다. 서버가 연결 기능을 지원하지 않으면 서버 업데이트 안내를 표시합니다. [Workshare 서버 설정·검증](https://github.com/Reensdogood/workshare/blob/main/docs/modufind-connection.md)

## Microsoft 직접 연결 — 고급 모드

Workshare를 사용하지 않고 직접 연결할 때만 Microsoft Entra의 **모바일/데스크톱 앱 등록**이 필요합니다. 연결 설정에서 **Microsoft 직접 연결 (고급)**을 선택합니다. 개인 Microsoft 계정과 중국·미국 정부 전용 클라우드는 이 버전의 대상이 아닙니다.

1. [Microsoft Entra 앱 등록](https://entra.microsoft.com/#view/Microsoft_AAD_RegisteredApps/ApplicationsListBlade) → **새 등록** → 이름 `모두찾아줘`.
2. 회사 내부 사용은 **이 조직 디렉터리의 계정만**을 선택합니다.
3. **인증 → 플랫폼 추가 → 모바일 및 데스크톱 애플리케이션** → 리디렉션 URI `http://localhost`를 추가합니다. 클라이언트 비밀키는 만들지 않습니다.
4. **API 사용 권한 → Microsoft Graph → 위임된 권한 → Files.Read.All**을 추가합니다. 자동으로 생긴 User.Read는 이 앱에서 호출하지 않으므로 필요하지 않습니다.
5. 조직 정책에 따라 파일 읽기 권한에 대한 사용자 동의 또는 관리자 동의를 완료합니다. 회사 정책·조건부 액세스를 우회하지 않습니다.
6. **개요**에 표시된 애플리케이션(클라이언트) ID와 디렉터리(테넌트) ID를 모두찾아줘의 **연결 설정**에 넣고 저장합니다.
7. **Microsoft 로그인**을 누르고 브라우저에서 회사 계정 로그인·필요한 권한 동의를 완료합니다.

다른 회사에서도 쓰는 공용 배포자는 별도 다중 테넌트 앱 등록·동의 및 필요한 게시자 확인 절차를 운영할 수 있습니다. 저장소와 일반 설치 파일에는 특정 회사의 앱 등록 ID를 기본값으로 넣지 않습니다.

이 직접 연결 모드는 사용자 위임 권한과 MSAL 시스템 브라우저를 사용합니다. Workshare의 서버 비밀키·브라우저 쿠키를 가져오지 않습니다. Workshare 연동 모드는 위 절차에 따릅니다.

## 사용

- `관악 FP`처럼 기억나는 단어로 검색합니다. 여러 단어는 AND, 큰따옴표는 문구입니다.
- 파일 유형·파일명만·최근 수정순을 선택할 수 있습니다. 상위 100개까지 표시하며 더 많으면 검색어를 추가하세요.
- 연결 설정의 **사이트 주소**에 `https://회사.sharepoint.com/sites/프로젝트`를 넣으면 그 경로로 범위를 좁힙니다. 공유 링크의 `?` 매개변수는 제거하세요. 비워 두면 계정 권한 내 SharePoint·업무용 OneDrive를 검색합니다.
- 결과를 선택하면 파일명·수정일·위치·Microsoft 검색 색인 발췌를 봅니다. **원문 열기** 또는 더블 클릭으로 브라우저에서 원본을 엽니다.
- **선택 문서 본문 읽기**는 해당 파일 하나만 임시 다운로드해 기존 로컬 파서로 읽습니다. 80MB 이하만 처리하고 원문 파일을 수정하지 않습니다. 파싱 후 임시 파일을 삭제하며 실패·취소 때도 정리합니다. 갑작스러운 강제 종료·Windows 파일 잠금 시 남은 `%TEMP%\ModuFind-M365-*`는 별도로 정리할 수 있습니다.
- **근거 답변 보기**는 읽은 본문의 실제 쪽·구조 위치와 SharePoint 원문 링크를 표시합니다. 다운로드 전에는 색인 발췌임을 표시합니다. 실제 쪽 정보를 제공하지 않는 형식에 임의의 쪽수를 넣지 않습니다.
- **자연어 근거 검색** 또는 기존 근거 검색의 **Teams·SharePoint 문서** 범위에서 질문할 수 있습니다. 예: `관악 설계 문서 찾아줘`. 기본 검색은 단어 추출 방식이므로 표현이 다르면 검색어를 짧게 바꾸세요. **로컬 AI 요약**은 확보한 근거만 PC의 Ollama로 선택·정리합니다.

## 범위와 보관

Teams 표준 채널 파일은 팀의 SharePoint 사이트, 비공개·공유 채널은 별도 사이트에 저장됩니다. 채팅에서 공유한 파일은 업무용 OneDrive 등에 있을 수 있습니다. 이 앱은 Microsoft Graph Search의 파일 결과를 조회하므로 **해당 계정의 권한, Microsoft 색인 반영, 사이트 검색 설정**에 따라 결과가 달라집니다. 새 파일·HWP 본문·암호화 문서 등은 Microsoft에서 본문을 색인하지 않았을 수 있습니다. 찾은 파일의 본문은 선택 후 로컬 파싱을 시도할 수 있습니다. 모든 Teams 파일의 완전 수집과 채팅 메시지·대화 검색은 제공하지 않습니다. 연결한 외부 회사의 공유 채널은 현재 선택한 테넌트 검색에 포함되지 않을 수 있습니다.

검색 결과와 내려받은 본문은 이 창의 메모리에 두며 PC 검색 DB에 자동 등록하지 않습니다. Markdown 저장을 누르면 사용자가 선택한 파일에 근거가 저장됩니다. 기본 PC 검색이나 자동 공공 분류는 Microsoft 문서 조회를 자동 실행하지 않습니다. 회사 문서를 공공 MCP·외부 AI로 보내지 않습니다.

설정은 기존 데이터 폴더의 `microsoft-connection.json`, 직접 연결 토큰은 클라이언트·테넌트별 `microsoft-tokens-*.bin`, Workshare 기기 연결은 서버별 `workshare-session-*.bin`에 저장합니다. 토큰은 Windows CurrentUser DPAPI로 암호화하며 공개 저장소·설치 파일·로그에 넣지 않습니다. **로그아웃**은 해당 연결의 앱 토큰을 지웁니다. 브라우저 Microsoft 로그인과 조직에서 발급한 동의는 별도로 유지됩니다.

## 개발 근거와 검증

- [Microsoft Graph Search의 파일 검색](https://learn.microsoft.com/en-us/graph/search-concept-files)
- [검색 API와 위임 권한](https://learn.microsoft.com/en-us/graph/api/search-query?view=graph-rest-1.0)
- [MSAL.NET 시스템 브라우저와 localhost 리디렉션](https://learn.microsoft.com/en-us/entra/msal/dotnet/acquiring-tokens/using-web-browsers)
- [Teams와 SharePoint 사이트 연결](https://learn.microsoft.com/en-us/sharepoint/teams-connected-sites)
- [Workshare](https://github.com/Reensdogood/workshare)의 Graph 검색·필터·결과 구조를 참고했습니다. 앱별 독립 구현이며 서버 인증 코드·비밀키를 포함하지 않습니다.

`dotnet run --project DocumentFinder.Microsoft.Tests -c Release`는 합성 Graph 응답으로 검색·페이지·취소·권한·안전한 링크·토큰 비전달 다운로드·DPAPI·설정·로그아웃을 검증합니다. 실제 테넌트 인증·관리자 동의·파일 검색은 앱 등록과 사용자의 로그인 후 별도로 확인해야 합니다.
