# 작업 정보

## 작업명

Roadmap 01 · Phase 3 · Step 8 정적 검사·회귀/결함 대응 통합

## 작업 일자

20261130

## 작업 담당자

Codex — 검사/회귀·결함 도구·테스트 작성·임시 사본/정적 검증. 사용자 — 후속 Step 9 Unity/NUnit·GUI·실제 결함 단언 실패/복원 확인.

## 상태

Step 8 완료 — 8-1~8-4 통합·재실행 가능한 검사/결함 대응 준비 완료. 실제 NUnit·결함 검출/복원 후 회귀·Unity GUI 확인은 Step 9 대기이다. Phase 3 전체는 진행 중이다.

# 작업 목적

정상/오류 입력·계층/타입·기존 782개와 새 회귀 목록·핵심 오구현의 기대 단언을 한 검증 경로로 연결하고 실제 사용자 실행을 준비한다.

# 작업 대상

Tools/Validation의 PresentationPackage/PresentationTools·통합 runner/자체 fixture·정적 규칙/타입/사례 목록·결함 registry/backend, 기존 FeatureMutationWindow/PolicyMutationMenu, 새 Phase03RegressionTests와 현재 상태 문서.

# 작업 전 상태

Step 1~7 완료, C# 134개·asmdef 7개·정적 NUnit 예정 1,083개/300개 메서드이다. 통합 15종은 신규 발견 0·기존 GUID 6건을 보고했고 실제 테마/구성·공통 뷰·제작자 GUI를 작성했다. 입력 host 오류 fixture와 실제 공급 검사는 있었지만 Phase 3 결함 registry/GUI·자체 검사를 통합 runner에 연결하지 않았다. 기존 수정/미추적 파일을 보존한다.

# 조사 내용

기존 PresentationPackage가 실제 Authoring/Generated를 분류하고 원본/hash/전체성·필드/참조를 검사했다. 기존 static/architecture/type 분석은 계층/참조·Editor/테스트 격리·구문/타입을 제공한다. 기존 FeatureMutation backend는 CreateNew 백업·유일 앵커·정확 복원·중간 편집 보존을 제공하므로 이를 확장했다. ThemeSelectionResolver의 기존 Off 테스트는 입력 원본의 요청을 검사하지만 반환 구성 자체의 변경을 직접 확인하지 않아 반환 요청/격리 실행 회귀를 추가했다. 낡은 A 요청이 현재 준비 B로 치환되는 오구현도 별도 단언으로 연결했다.

# 작업 내용

## 8-1. 실제 입력/배포·참조 오류의 통합 — 완료

기존 실제 입력 분류·source/payload hash·현재/보관 패키지·참조 전체성 검사에 파일 누락의 명시 진단, 문서 오류의 payload/source 경로/가능한 필드 진단을 추가했다. sprite/audio provenance 원본 확장자가 각각 png/wav인지 확인해 참조 키만 같고 종류가 다른 파일을 승인하지 않는다. 확장자/파일 hash·GUID 존재만으로 native 타입/디코딩/렌더링을 승인하지 않는다. 실제 카탈로그 타입·파괴 null은 기존 작성 EditMode 테스트와 Step 9 증거 대상이다.

Test-PresentationTools를 통합 runner의 16번째 구성 검사로 연결했다. 실제 입력/패키지의 검증된 `.utmp` 사본에서 정상, 필수 역할 누락·잘못된 종류·미지원 schema·미등록 테마·금지 동작 필드·에셋 출처 누락, 중복 역할/entry/테마 identity, 원본 미반영·payload 변조·누락, 미분류 source/unlisted payload와 에셋 출처 종류 오류를 고정 기대 결과로 대조한다. 의미 오류는 source/payload hash를 함께 갱신한 사본으로 검사해 hash 오류로 대신하지 않는다. 진단 payload 경로와 검사 전후 fixture 지문도 확인한다. 정상 원본/배포 사본은 수정하지 않는다.

## 8-2. 계층·순수 경계·실패 보고 회귀 — 완료

기존 문서/링크·실제 asmdef/순환/계층·Editor/테스트 격리·금지 `?.`·시계/플랫폼·C# metadata 타입 검사를 유지했다. 순수 영역의 float/double/decimal 및 CLR 타입 이름 사용, 현재 테마 이름 Warm/Cool의 직접 의존을 제한된 lexical 규칙과 오류 fixture로 추가했다. 새 예외는 만들지 않았다. 별칭/동적 코드를 모두 증명하는 parser라고 보고하지 않으며 타입 분석과 함께 사용한다.

통합/자체 fixture의 검사 목록은 16종으로 일치시켰다. 도구 누락·빈/null·잘못된 JSON/Errors 배열 부재·비정상 종료는 계속 신규 실패이다. 기존 Renderer2D GUID 6건은 별도로 남기고 통합 종료 코드 1을 유지한다. 문서 검사 성공이나 native 자산 미사용으로 해결했다고 기록하지 않는다.

## 8-3. 전체 회귀 목록/추가 독립 단언 — 완료

Phase03RegressionTests에 실제 공급의 Off 반환 구성 요청·격리 지원의 콜백 1회/수량 대역 7→8·제품 지원 불변, A 토큰이 낡고 B만 준비된 상태에서 Apply(A)의 거부/현재 보존·B 후보 미소비/후속 정상 적용을 작성했다. 뷰/에셋 포트는 순수 대역이며 전체 게임/화면 실행 성공으로 확대하지 않는다.

Phase02/03 manifest를 함께 읽어 suite/Step/계약·Test/TestCase·검토한 provider의 예정 사례를 계산한다. 모든 8개 Phase 2/3 결함의 고유 ID·효과가 있는 유일 앵커·지정 테스트/기대 실패를 대조한다. 새 Phase 3 5개를 기존 3개와 분리해 등록했다. 앵커가 없거나 여러 곳인 metadata mutation 분석도 실패한다. 실제 NUnit 발견/실행과 mutation 검출은 수행하지 않았다.

## 8-4. GUI 결함·백업/복원·중간 편집 보존 — 완료

`MorakMorak > Presentation > Mutation Tools`는 기존 Feature Tests 창을 재사용한다. Phase 2 3개+Phase 3 5개의 이름/지정 테스트/기대값을 표시하고 Apply/Inspect/Restore를 같은 backend에 위임한다. Policy Tests와 feature/presentation 사이의 양방향 동시 적용을 거부한다. 실제 제품 소스 변경은 사용자 GUI의 명시 동작이며 AI는 하지 않았다.

| Phase 3 결함 ID | 지정 NUnit 메서드 (namespace `MorakMorak.Tests.EditMode`) | 독립 기대 실패 |
|---|---|---|
| ThemeOffChangesRequests | Phase03RegressionTests.Off_PreservesReturnedRequestsAndIsolatedCallback | 반환 구성의 feature-0006 Requested=true 단언 실패. Off가 동작 요청을 바꾸면 안 된다 |
| AllowThemeBehaviorField | ThemeDefinitionValidatorTests.Validate_BehaviorFieldAtRootOrRole_RejectsAndPreservesInput | price 사례의 UnknownThemeField 거부 기대가 실패한다. 다른 5개 입력은 계속 거부할 수 있다 |
| AllowMissingThemeRole | ThemeDefinitionValidatorTests.Validate_MissingRequiredRole_ReportsThemeAndRole | title 누락 사례가 성공해 MissingThemeRole 기대가 실패한다. 같은 메서드의 다른 사례는 통과할 수 있다 |
| AllowMissingThemeAsset | UnityThemeAssetResolverTests.Prepare_NoOptionalReferences_DoesNotRequireUnityCatalog | 선언 Sprite의 카탈로그 부재가 성공해 MissingUnityThemeCatalog 거부 기대가 실패한다 |
| AcceptStalePresentationRequest | Phase03RegressionTests.StaleRequest_CannotPublishNewerPreparedView | 낡은 A로 준비 B를 게시해 IsValid=false/이전 Current 유지 기대가 실패한다 |

새 결함 5개 모두 임시 사본에서 적용/재적용 거부·정확 바이트 복원, 중간 편집 시 덮어쓰기 거부/백업 보존·수동 병합 후 복구를 검사했다. 앵커 부재/중복·Policy 중복·최종 None·제품 소스 지문 보존도 확인했다. 각 mutant는 원본 메모리 사본에서 metadata 구문/타입 오류/경고 0을 확인했다. 이는 컴파일 오류로 테스트가 멈추는 실험을 예방하는 준비이며 실제 기대 단언 실패의 증거가 아니다. 검사기가 제품 소스에 mutation을 적용하거나 C#/NUnit을 실행하지 않는다.

# 영향 범위

기존 Editor GUI 2개 수정·새 회귀 C# 1개/비 Scene meta, 새 PresentationTools host 검사 1개, 관련 검증 도구/정책/manifest·문서/감사이다. 기존 런타임 C#·실제 정상 입력/생성 사본/pointer·제품 지원·asmdef 참조를 보존했다. Scene 내용/메타데이터·빌드 목록을 조사/수정하지 않았다.

# 검증 내용

[통합 정적 결과 요약](20261130_03_Step08StaticValidationSummary.json)와 [소스/회귀 감사](20261130_03_Step08Audit.json), [감사 스크립트](20261130_03_Step08Audit.ps1)를 남긴다. 감사는 Step 7 소스 지문·의도한 Editor 2개/신규 1개만 변경됐는지, 실제 입력/배포 지문·현재 C# 타입/사례 목록·5개 결함의 tool 결과·16종 집계를 대조한다. 과거 Step의 기준/증거는 다시 쓰지 않는다.

# 검증 결과

현재 C# 135개·asmdef 7개, 구문/타입 오류/경고 0이다. NUnit 정적 예정 목록은 Phase 1 389+Phase 2 393+Phase 3 303=1,085개·302개 메서드이다. 새 NUnit은 2개 사례/메서드 작성이며 실제 새 발견/실행/통과는 미확인이다. 이전 사용자 782개 성공은 Phase 2 증거로만 유지한다.

PresentationTools host 58/58 기대 결과·오류 0, 각 mutant의 메모리 타입 분석 오류/경고 0을 확인했다. 실제 제품의 읽기 전용 Inspect는 None/백업 없음이다. 통합 16종은 KnownFindingsOnly·종료 코드 1, 신규 발견 0·기존 Renderer2D GUID 6건이다. 감사 오류 0·기존 런타임 변경 0개·실제 공급 보존이다. Step 8의 재실행 가능한 정적/회귀/결함 대응 준비를 완료 처리하며 실제 검출/Unity/Phase 3 전체 완료를 선언하지 않는다.

# 후속 작업

다음은 Step 9 사용자 실행 결과 확인이다. 이번 Step에서 추가로 요구하는 수동 작업은 없으며, 후속 실행 절차는 아래와 같다. 정적으로 검사한 파일/설정은 사용자에게 다시 조사하도록 요구하지 않는다.

1. Unity에서 정상 import/컴파일 오류·경고를 확인하고 새 전체 EditMode를 실행한다. 현재 정적 예정 1,085개와 실제 발견/실행/통과/실패/건너뜀·XML/상세 결과를 구분해 전달한다. 빌드/Scene은 이 확인을 위해 새로 요구하지 않는다.
2. [Step 6](20261130_01_Step06PresentationPreview.md)·[Step 7](20261130_02_Step07Authoring.md)의 GUI 절차로 실제 A/B × 구성 1/2·Off/미지정/오류·실패 보존, 표현/해제·복사/줄바꿈·저장/재열기·Undo/dirty/재로드를 확인한다. 제품 On은 계속 미구현이며 긍정 콜백은 격리 NUnit 대역이다. 정상 원본을 오류 실험으로 훼손하지 않는다.
3. `MorakMorak > Presentation > Mutation Tools`를 열고 현재 상태 None/Policy 결함 없음인지 확인한다. 위 새 5개를 **하나씩** 적용한다. Unity의 소스 반영 후 GUI의 테스트 이름 복사로 지정 메서드를 Test Runner에서 선택한다. 해당 표의 기대 단언 실패여야 한다. 컴파일 오류·0개 발견·다른 원인의 실패는 검출 성공이 아니다.
4. 매 결함 뒤 같은 창의 `원본으로 복원`을 누르고 지정 메서드가 다시 통과하는지 확인한다. 중간에 소스를 직접 편집하지 않는다. 편집 보존 오류가 뜨면 백업/편집을 삭제하거나 강제 덮어쓰지 말고 그대로 보고한다. 기존 Phase 2/Policy 결함 실험은 이미 제공된 증거를 이유 없이 반복 요구하지 않는다.
5. 마지막 상태 None/백업 없음에서 전체 EditMode를 다시 확인하고, 5개 결함별 기대 실패/원복 후 성공·최종 전체 결과/XML과 실제 GUI/Console 결과를 전달한다. AI는 이 실행을 수행하지 않는다. 이미 정상 전체를 확인한 뒤 변경/실험이 없다면 같은 검사를 중복 요청하지 않는다.

Scene 연결은 필요하지 않다. 사용자 결과를 받기 전에는 Step 9/10과 Phase 3를 완료 처리하지 않는다. 실제 게임/진행 저장·제품 지원은 기존 Roadmap 02/03 책임이다.

# 관련 문서

- [Phase 3 실행 계획](20261129_03_Roadmap01Phase03Plan.md)
- [검증 도구 안내](../../../../../Tools/Validation/README.md)
- [GamePresentation](../../../../02_Systems/GamePresentation.md)
- [Architecture](../../../../00_Project/ARCHITECTURE.md)

# 관련 작업 기록

- [Step 7 편집/저장 준비](20261130_02_Step07Authoring.md)
- [Phase 2 완료/사용자 증거](../Phase02/20261129_02_Phase02Completion.md)

# 작성 완료 기준

실제 정상/오류 입력·코드 경계·전체 예정 NUnit/선택 결함·백업/정확 복원·실행 담당/절차를 연결하고 정적/임시 사본 성공을 실제 Unity/NUnit 검출 증거와 구분한다.
