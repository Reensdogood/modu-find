# 모두찾아줘 검증

## 1.5.1 · Workshare 로그인 대기 및 반복 확인창 수정

- Microsoft 연동 검사 74개 통과: 유효한 저장 연결 재사용, 네트워크 장애 시 브라우저 미실행, 만료된 연결의 계정 표시, 브라우저 취소 콜백을 추가로 검사했습니다.
- Workshare 테스트 58개 및 TypeScript 형식 검사 통과: Microsoft 로그인과 검증한 PC 콜백의 정확한 주소만 허용하며, 외부 주소·HTML·nonce 삽입을 거부합니다.
- 실제 계정의 Microsoft 동의 완료와 회사 문서 검색은 사용자 로그인으로 별도 확인해야 합니다.

## 1.5.0 · Workshare 회사 로그인 연결

검증일: 2026-12-11. 합성 사용자·합성 토큰·임시 PC 데이터로 Microsoft·Workshare 검사 70개 통과.

- 실제 loopback HTTP에 잘못된 state와 올바른 state를 보내고 일회용 코드·verifier 교환을 확인했습니다. Microsoft 동의 실패는 즉시 안내하며 취소 시 브라우저·서버 인증을 추가 실행하지 않습니다.
- 기기 토큰은 URL에 넣지 않고 지정한 Workshare HTTPS 서버에만 보냅니다. 저장값은 Windows DPAPI로 암호화합니다. 기존 직접 Microsoft 설정은 유지하고 신규 설치만 Workshare를 기본으로 선택합니다.
- Workshare 서버의 정책 검사 5개와 기존 기능을 포함한 57개 검사, TypeScript 및 production build를 통과했습니다. 별도 임시 PostgreSQL DB에서 실제 코드 교환 SQL의 일회성·PKCE·세션 취소·비활성·삭제 직원 차단 7개를 확인했습니다.
- 회사 비밀키·Microsoft 갱신 토큰을 PC로 배포하지 않습니다. 사용자의 위임 토큰만 사용하며 회사 전체 애플리케이션 인증으로 대체하지 않습니다.
- 실제 Microsoft 동의와 회사 문서 검색은 사용자 연결 확인 후 별도로 검증해야 합니다.
- Workshare 서버 d5d4235와 DB 052를 운영 반영했습니다. 백업·이전 이미지 태그를 보존하고 웹 서비스만 교체했습니다. 실제 연결 API의 무인증 요청은 401로 거절되며 DB·웹 생존 확인은 정상입니다. KMS·Classroom·작업기 컨테이너는 교체되지 않았습니다.

## 1.4.0 · Microsoft 로그인과 Teams·SharePoint 문서 검색

검증일: 2026-12-11. 임시 데이터와 합성 Graph 응답을 사용하며 실제 회사 문서·토큰을 테스트에 넣지 않음.

- Microsoft 검사 42개 통과: 검색 요청·문구·유형·사이트 필터, 서버 정렬, 페이지·중복·부분 실패, 429 재시도, 취소, 로그인 만료·권한 오류와 비밀정보 비노출.
- 원문 다운로드의 Microsoft 저장소 리디렉션 제한, Graph 토큰을 다운로드 호스트로 전달하지 않음, 기존 파일 덮어쓰기·삭제 방지, 80MB 사전 제한을 확인.
- MSAL 빈 계정·무로그인 검색 차단, 클라이언트/테넌트별 캐시 분리, Windows DPAPI 암복호화, 손상 캐시 거절·로그아웃 정리, 기본 로컬 검색의 Microsoft 미호출을 확인.
- native UI에서 상단 진입 → Teams·SharePoint 검색 → 연결 설정 → 취소 → 미연결 검색 안내 → 자연어 검색의 Microsoft 자료 범위와 버튼 표시를 확인.
- Microsoft Entra에서 기존 Workshare 등록에 웹 리디렉션 2개와 퍼블릭 클라이언트 0개가 있음을 읽기 전용으로 확인. 앱 등록이나 권한은 변경하지 않음.
- 실제 회사 계정의 새 데스크톱 앱 로그인·권한 동의·검색은 앱 등록 후 별도 확인이 필요함. 합성 응답 검사를 실제 회사 검색 성공으로 보고하지 않음.

```powershell
dotnet run --project DocumentFinder.Microsoft.Tests -c Release
```

## 1.3.0 · 구조 파싱과 자연어 근거 검색

검증일: 2026-11-18. 별도 임시 데이터·합성 문서로 검사하며 실제 사용자 색인을 테스트 입력으로 쓰지 않음.

- 기존 검색·업데이트 45개, 변환 40개, 작업 프로세스 4개, 통합 색인 7개를 포함한 로컬 전체 빌드 통과.
- 연구·파싱 검사: 쪽·문단 근거 저장, 자연어 문서 검색, 북마크·태그 SQL 필터, 기존 DB 보존, 재파싱 조건, 반복 줄 비교, MIME 한글, 실제 kordoc DOCX 표 파싱, 원본 바이트 불변, SSE 응답, 한도 오류·키 비노출, 공식 호스트·XML 외부 엔티티 제한 등을 검증.
- 공개 서비스 추가 검사: 법령 제15조 위치와 교차 참조 구분, 학교 학생수, KOSIS 통계, 지원사업과 대전 지역 공고, OpenDART 무키 상태의 설정 안내, 설치된 Ollama 모델의 원문 선택형 요약 확인.
- 원격 법령 공용 HTTP 429를 실제 확인하고 국가법령정보센터 `lsiSeq`·`efYd` 본문 대체 조회를 검증. 이후 공용 MCP 정상 응답도 확인.
- 학교 공시는 요청 공시연도·학교코드를 표시하며 개별 공시 직접 링크가 없는 경우 학교별 공시 검색 화면으로 연결한다는 한계를 노출.
- OpenDART 개인 키와 기업마당 개인 키를 사용하는 실제 API 응답 검사는 키가 없어 실행하지 않음. 무키 오류·공개 목록·공고 피드는 확인.
- GUI에서 질문 입력 → 내 PC 원문 근거 → 연결 설정의 설치된 Ollama 감지 → 로컬 AI 요약 완료를 확인. 기본 답변은 AI 없이 동작.
- 별도 업무 폴더에서 파일 생성과 수정이 수동 색인 없이 실제 DB 본문에 반영됨을 확인. 원본 삭제 기능 없음.
- 기존 `document-structure-parser` 스킬을 kordoc 백엔드로 확장하고 HWP·HWPX·DOCX 3개 파일을 실제 파싱. 스킬 frontmatter 검사 통과.
- 새 Windows 릴리스 CI에서도 기존 기능·연구 파싱 검사와 설치·재설치·제거 수명주기 검사를 실행한다.

```powershell
dotnet run --project DocumentFinder.Research.Tests -c Release -- artifacts/app/parsing/kordoc
dotnet run --project DocumentFinder.Research.Tests -c Release -- artifacts/app/parsing/kordoc --live --local-ai
```

## 1.2.1 · 버튼과 체크박스 표시

검증일: 2026-11-16. 사용자 스크린샷의 세 영역을 대상으로 native Windows 화면에서 확인.

- 상단 ‘문서 변환’·‘업데이트 확인’의 전체 글자와 테두리가 헤더 안에 표시됨.
- ‘본문 전체 보기’가 독립 행에 표시되며, 검색 창을 최소 높이로 줄여도 계속 보임. 상세 내용은 별도로 스크롤할 수 있음.
- 변환 상태 안내와 실행 버튼 행을 분리함. 변환 창을 최소 폭·최소 높이로 줄여도 ‘변환 시작’과 다른 실행 버튼의 전체 글자가 표시됨.
- 검색·변환 로직과 데이터 형식은 변경하지 않음. 태그 릴리스 CI에서 기존 기능과 설치 수명주기 검사를 실행함.

## 1.2.0 · 문서 변환

검증일: 2026-11-16. Windows x64, Filee 2.4.1의 고정된 공식 CLI 배포본 사용.

- 기존 검색·추출·업데이트 검사 45개, 작업 프로세스 4개, 통합 색인 7개 통과.
- 실제 변환 통합 검사 40개 통과: 한글 TXT→DOCX→HWPX→HWP→TXT, HWPX→PDF, PDF→DOCX, CSV↔XLSX, PDF→PPTX→PDF, HWPX→PNG 결과를 파일 구조·내용으로 확인.
- 같은 이름의 입력 파일 분리, 원본 SHA-256·수정일 보존, 손상 PDF의 실패 처리, 취소 시 임시 결과 정리와 완료 결과 보존, Filee 데이터 경로 분리 확인.
- 별도 임시 경로에서 Pandoc을 실제 설치하고 DOCX→RTF를 변환하는 확장 검사 43개 통과. LibreOffice·calibre 다운로드 설치는 이번 로컬 검증 범위에 포함하지 않음.
- 별도 검색 데이터 경로로 실행한 GUI에서 파일 추가, 공통 출력 형식 조회, 저장 폴더 선택, TXT→PDF 실행과 ‘완료 1개·실패 0개’ 표시 확인. 작은 창에서 하단 상태·버튼 표시 확인.
- 빌드 시 Filee ZIP의 고정 SHA-256을 검사하며 원본 라이선스·제3자 고지·출처 정보를 배포물에 포함.
- 태그 릴리스 CI는 새 Windows 환경에서 위 검사와 설치·재설치·제거 검사 7개를 실행한 뒤 설치 파일을 공개함.

```powershell
dotnet run --project DocumentFinder.Conversion.Tests -c Release -- artifacts/app/conversion/filee-2.4.1
# 선택 엔진 다운로드까지 확인할 때:
dotnet run --project DocumentFinder.Conversion.Tests -c Release -- artifacts/app/conversion/filee-2.4.1 --install-pandoc
```

## 1.1.0 · 검색과 설치

검증일: 2026-11-13. Windows x64, .NET 8 자체 포함 배포.

- 검색·문서 추출·저장·갱신 검사와 GitHub 업데이트 정책/다운로드 검사 45개 통과.
- 단일 실행 파일의 숨김 작업 프로세스 검사 4개 통과: 텍스트 PDF, 이미지 전용 PDF의 OCR 필요 표시, 없는 파일 오류, 오류 뒤 다음 파일 처리.
- 합성 문서 7개로 통합 색인 검사 7개 통과: 여러 형식 추출, 손상 문서 분리, 용량 제한, 일반 파일명 엑셀 본문 검색, 변경 없는 파일 건너뛰기, 변경 내용 갱신, 취소 시 색인 보존.
- 임시 경로에서 설치·재설치·제거 검사 7개 통과: 올바른 앱 이름/버전 등록, 제거 프로그램 등록, 업데이트 재설치, 관리 파일/등록 정보 제거, 관계없는 사용자 파일 보존, 기존 검색 데이터베이스의 SHA-256 불변 확인.
- 실제 설치 후 기존 문서 목록과 본문이 유지됨을 확인. GUI에서 ‘관악 FP’ 검색 결과와 일치 내용 미리보기 확인.
- 아이콘 ICO에 16·24·32·48·64·128·256px 포함. 실행 파일, 설치 프로그램, 창 제목, 바탕화면/시작 메뉴에 같은 아이콘 적용.
- 기존 데이터 위치를 유지하고, 배포 파일/공개 소스에는 개인 문서·색인·인증 정보를 넣지 않음.

명령:

```powershell
dotnet run --project DocumentFinder.Tests -c Release
python verify_runtime.py artifacts/app/ModuFind.exe
python verify_index.py artifacts/app/ModuFind.exe
python verify_installer.py artifacts/release/ModuFind-Setup-1.1.0-win-x64.exe
```

설치 검사는 같은 AppId로 이미 설치된 프로그램이 있으면 중단한다. 실제 사용자 설치를 테스트 경로로 덮어쓰지 않기 위한 조치다. Windows CI의 새 계정이나 설치 전 환경에서 실행한다.

테스트 문서는 코드에서 생성하며 개인 파일에 의존하지 않는다. GitHub 업데이트 검사는 가짜 HTTP 응답으로 새 버전/다운그레이드/초안/시험 버전/HTTP 오류/잘못된 URL/크기 제한/취소/SHA-256 오류를 확인한다. 공개 배포 후에는 실제 릴리스 API와 설치 파일의 다운로드·SHA-256도 별도로 확인한다.
