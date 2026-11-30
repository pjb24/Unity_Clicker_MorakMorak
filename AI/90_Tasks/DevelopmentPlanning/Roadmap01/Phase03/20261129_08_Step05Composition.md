# 작업 정보

## 작업명

Roadmap 01 · Phase 3 · Step 5 테마/구성 후보·적용·실패 보존 조립

## 작업 일자

20261129

## 작업 담당자

Codex — 순수 조립/포트·NUnit 작성·정적 검증. 사용자 — 후속 Unity 컴파일/Test Runner/실제 화면 확인.

## 상태

Step 5 완료 — 5-1~5-3 조립 코드/포트·테스트 작성과 정적 준비 완료. 실제 Unity 표현 어댑터는 Step 6, 사용자 실행 확인은 Step 9 대기이다. Phase 3 전체는 진행 중이다.

# 작업 목적

같은 초안/출처의 구성·지원/판정·테마·에셋·비활성 뷰만 하나의 현재 묶음으로 게시하고 실패·취소·낡은 세대에서 기존 적용과 요청값을 보존한다.

# 작업 대상

Application의 PresentationCompositionWorkspace/Draft/Prepared/Applied, Contracts의 표현 준비/게시 포트, 기존 구성 비교와 패키지 해석 경계, EditMode NUnit·정적 목록·현재 상태 문서.

# 작업 전 상태

Step 1~4 완료, C# 115개·asmdef 7개·정적 NUnit 예정 981개/250개 메서드이다. 실제 Warm/Cool·두 구성·4개 선택 공급은 준비되어 있었지만 구성 Apply와 표현 수명/게시를 함께 조정하는 소유자는 없었다. 기존 수정/미추적 파일을 보존한다.

# 조사 내용

기존 FeatureConfigurationWorkspace의 검증·Apply·실행 허용을 재사용한다. 새 준비마다 별도 workspace를 사용하므로 현재 적용값과 먼저 비교하지 않으면 revision 이력이 초기화될 수 있었다. 구성 비교만 internal로 공유하고 현재 묶음과 후보의 비교를 Prepare/Apply 양쪽에 둔다. 기존 PreparedPresentationPackage에서 편집된 구성의 선택 해석/에셋 준비를 재사용하도록 내부 경계를 추출한다.

# 작업 내용

## 5-1. 동일 묶음과 초안 소유 — 완료

순수 PresentationCompositionWorkspace가 비공개 패키지 loader와 staging workspace를 조정한다. Select/LoadAndSelect는 검증 성공 시에만 초안을 바꾸며 Edit는 미적용 원문을 보존한다. SelectTheme는 편집된 원문/지원 문맥을 유지한다. Prepared는 같은 Draft 참조·소유자·generation의 구성 Apply/판정·선택 결과·에셋·비활성 뷰를 소유한다. 외부에 내부 workspace나 에셋/뷰 해제 권한을 노출하지 않는다. Cancel/다음 편집/선택/준비가 버린 후보만 해제한다.

IPresentationViewFactory.Prepare는 동일 plan/assets/availability로 비활성 뷰를 만든다. IPreparedPresentationView.Publish는 동기·직렬 호출에서 기존 호스트 대상을 한 번 교체하며 성공 시 자기 lease를 반환한다. 실패/예외 시 기존 대상을 보존하고 게시 중 입력/이벤트/렌더링을 실행하지 않는 포트 계약이다. 이 계약을 지키는 실제 Unity 어댑터는 Step 6에서 작성한다. 조정자가 임의의 잘못된 포트 외부 부작용을 복원한다고 주장하지 않는다.

## 5-2. 준비→검증→게시→이전 해제 — 완료

별도 staging workspace에서 JSON/요건/지원·revision/호환·판정을 검증하고 테마/에셋/뷰 준비를 마친다. Apply는 현재 후보 참조·소유/세대·유효성·버전을 재확인한 후 새 현재 루트와 테마 이력 사본을 미리 준비한다. 뷰 게시 성공 뒤 Current를 한 번 교체하고 이전 뷰→에셋을 해제한다. 이전 뷰의 Dispose는 자기 대상만 해제하고 새 대상을 제거하지 않아야 한다.

Editing/Initializing에서만 Prepare/Apply를 허용하며 기존 초기화 수명을 staging에 이어 준다. Running/Suspended/Closing에서 거부하고 수명을 Editing으로 되돌리는 API를 제공하지 않는다. 같은 소유자에서 gameId 변경도 거부한다. 진행이 있는 현재 묶음은 NewGame/Unknown으로 하향해 호환 검토를 우회할 수 없다. 실제 실행은 현재 루트 참조·Running·유효 에셋/뷰·기능/항목 판정으로 ExecuteFeature/ExecuteItem을 통과해야 한다. 제품 지원은 계속 빈 목록이고 테스트 지원은 명시 허용 인스턴스에서만 가능하다.

## 5-3. 실패·낡은 결과·수명 보존 — 완료

IO/선택 실패는 기존 초안/후보/현재를 유지한다. 잘못된 편집은 원문을 초안에 남기고 현재를 유지한다. 구성/그래프/지원/정책 revision과 정체성은 기존 Compare 규칙을 공유하며 첫 편집도 공급 원본 대비 같은 revision의 동작 변경을 거부한다. ThemeId별 적용 revision·역할/선언 에셋 hash 이력은 다른 테마/Off를 거쳐도 유지한다. 같은 revision 변경/하향은 실패한다.

취소·대체·게시 실패 후보는 한 번 해제하며 성공 후보의 소유권은 Current로 이동한다. 현재 에셋/뷰를 새 준비 결과로 돌려주는 잘못된 포트는 현재 자원을 해제하지 않고 거부한다. 동기 요청 전체에 재진입 가드를 두고 낡은 A가 새 B 적용을 덮어쓰지 못하게 한다. generation은 int.MaxValue에서 명시 거부한다. 정상 해제는 예외 없이 수행하는 계약이며 예상 밖 해제 예외는 CleanupError에 남긴다. 게시 후 해제 실패를 Apply 실패/롤백으로 바꾸지 않고 자원 해제는 finally로 끝까지 시도한다. 멀티스레드/비동기 공급·게임 수량/기록 트랜잭션은 구현 범위가 아니다.

# 영향 범위

새 런타임 C# 6개와 NUnit 1개·비 Scene meta, 기존 런타임 2개 내부 경계 수정, suite manifest·감사/결과·문서이다. 원본/생성 공급·pointer·제품 지원·Scene·asmdef 참조는 변경하지 않는다. 전체 GameSession/상태/진행 저장 구현은 후속 책임이다.

# 검증 내용

새 NUnit 47개 사례/23개 메서드를 작성했다. 같은 묶음/비활성 준비·Warm/Cool/Off·초안 독립·낡은 A/새 B·외부 소유·동작/지원 revision·테마 이력·진행 우회·로드 실패·취소·자원/뷰 준비/게시 실패와 예외·자원 유효성·재사용 거부·초기화/실행 수명·재진입·제품 콜백 0/격리 테스트 1회·해제 횟수·종료/상한을 검사하도록 작성했다. 실제 실행은 하지 않았다.

[감사 스크립트](20261129_08_Step05CompositionAudit.ps1)는 Step 4 기준 기존 소스/원본 지문과 의도한 변경만 있는지, 새 소스 meta·정적 C# 진단·suite 목록·통합 15종 결과를 대조한다. Roslyn metadata 기반 구문/타입 분석만 사용하며 Emit/DLL 생성/컴파일러 실행을 하지 않는다.

# 검증 결과

[정적 결과 요약](20261129_08_Step05StaticValidationSummary.json): 15종 KnownFindingsOnly·종료 코드 1, 신규 발견 0·기존 Renderer2D GUID 6건이다. [소스/조립 감사](20261129_08_Step05CompositionAudit.json): 오류 0·기존 소스 변경 2개/신규 7개, 데모 공급 지문 보존을 확인했다. C# 122개·asmdef 7개, 구문/타입 오류/경고 0이다.

정적 NUnit 예정 목록은 Phase 1 389+Phase 2 393+Phase 3 246=1,028개·273개 메서드이다. 새 테스트의 실제 발견/실행/통과는 미확인이다. 이전 사용자 782개 성공은 Phase 2 증거로만 유지한다. Step 5의 순수 조립/실패 보존 준비를 완료 처리하며 실제 렌더링 성공·Phase 3 전체 완료로 확대하지 않는다.

# 후속 작업

다음은 Step 6 공통 Presentation 어댑터/Scene 독립 실행 미리보기이다. 비활성 Prepare·동기 원자 Publish·이전 대상 전용 Dispose 계약과 현재 실행 표식을 연결하고 CleanupError를 호스트에서 확인할 수 있게 해야 한다. 게임 소유자가 바뀌면 새 조정자를 만든다.

현재 필요한 수동 작업은 없다. Step 9에서 사용자가 Editor 컴파일/빌드와 EditMode 전체 Test Runner, 실제 화면·교체/오류/자원 수명을 확인한다. AI는 Unity Editor/빌드/Test Runner와 Scene 내용·메타데이터/연결 작업을 수행하지 않았다. Scene 독립 호스트 정책이므로 이번 Step에는 Scene 작업 방법을 요청할 항목이 없다.

# 관련 문서

- [Phase 3 실행 계획](20261129_03_Roadmap01Phase03Plan.md)
- [Architecture](../../../../00_Project/ARCHITECTURE.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [GamePresentation](../../../../02_Systems/GamePresentation.md)
- [GameSession](../../../../02_Systems/GameSession.md)

# 관련 작업 기록

- [Step 4 실제 데이터/인수인계](20261129_07_Step04DemoData.md)
- [Step 3 공급/에셋 경계](20261129_06_Step03PresentationSupply.md)
- [Phase 2 최종 인수인계](../Phase02/20261129_02_Phase02Completion.md)

# 작성 완료 기준

초안·후보·현재의 소유/세대와 같은 묶음 게시 순서, 초기화/호환/실패/해제 계약을 코드와 정적 증거에 대응시키고 실제 Unity/NUnit/후속 호스트 확인을 완료 증거와 구분한다.
