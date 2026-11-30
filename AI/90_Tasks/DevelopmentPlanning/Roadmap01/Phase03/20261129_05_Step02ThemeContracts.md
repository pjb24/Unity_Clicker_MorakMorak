# 작업 정보

## 작업명

Roadmap 01 · Phase 3 · Step 2 순수 테마/파생 구성 값과 검증기

## 작업 일자

20261129

## 작업 담당자

Codex — Contracts/Core 구현·NUnit 작성·정적 검사·기록. 사용자 — Step 9의 Unity 컴파일/Test Runner/화면 실행.

## 상태

Step 2 완료 — 2-1~2-3 코드/테스트 작성과 정적 준비 완료. 실제 Unity/NUnit 실행 확인은 Step 9 대기이며 Phase 3 전체는 진행 중이다.

# 작업 목적

Step 1의 테마/선택 정책을 Unity/파일 경로에 의존하지 않는 불변 값과 검증 계약으로 구현한다. 정상 중립 상태와 잘못된 정의를 구별하고 테마 선택이 동작 구성/기능 요청/실제 지원을 바꾸지 않도록 한다.

# 작업 대상

GamePresentation/GameConfiguration의 순수 값 경계, `Assets/MorakMorak/Runtime/Contracts`·`Runtime/Core`, `Tests/EditMode`, 새 NUnit 목록을 연결하는 기존 검증 도구.

# 작업 전 상태

Step 1 완료·Step 2~10 대기. 이전 대화의 문서/감사 파일 변경이 작업 트리에 남아 있었고 그대로 보존했다. C# 72개·asmdef 7개, 기존 정적 NUnit 782개, 제품 지원은 명시적 빈 목록이었다. Step 1 기준 지문과 기존 소스를 대조해 변경 없이 재사용했다. 실제 테마 파일/에셋/공급/표현 어댑터는 없었다.

# 조사 내용

- 기존 `FeatureValidationResult<T>`/`FeatureDiagnostic`을 성공/첫 오류·필드/대상/원인 계약으로 재사용할 수 있었다. 실패는 Value=null이며 부분 후보를 반환하지 않는다.
- FeatureCatalog의 기존 IdentifierPolicy/IdentifierCatalog는 문법/등록 검증을 제공한다. 새 ID 대응표를 만들지 않고 동일 카탈로그 인스턴스의 등록을 사용했다.
- FeatureConfigurationSnapshot은 요청·지원·revision/콘텐츠의 불변 값이다. 이를 표현 결과에 참조하고 수정하는 API를 제공하지 않으면 표시 선택과 동작 정의를 분리할 수 있다. 실제 Apply/실행 권한은 기존 workspace의 책임이다.
- 기존 NUnit 정적 목록 도구는 모든 suite가 Phase02Verification에 등록되어 있다고 가정했다. Phase 3 suite를 과거 Phase 2 성공 수에 더하지 않도록 별도 manifest와 Phase 3 집계를 연결했다.

# 작업 내용

## 2-1. 불변 테마/선택/파생 값 — 완료

Contracts에 ThemeDefinitionSnapshot·ThemeRoleValue·ThemeRgba·ThemeRoleKind, ThemeSelectionSnapshot·ThemeSelectionMode, DerivedPresentationSnapshot·ThemePresentationState를 작성했다. 역할/선택 참조 컬렉션은 복사하고 읽기 전용으로 노출하며 Ordinal 정렬한다. 색은 8비트 채널만 보관하고 Unity Color 등의 타입은 넣지 않았다.

DerivedPresentationSnapshot은 기존 구성 참조·선택·Themed/NeutralOff/NeutralUnassigned·선택한 테마/원인만 묶는다. 정상 중립 결과의 Theme=null과 실패 결과의 Value=null은 구별된다. DTO의 공개 생성자는 검증/게시/실행 권한이 아니며 실제 수명/자산 준비/Apply는 후속 단계에서 확인한다.

## 2-2. 순수 검증·등록/참조 해석 — 완료

| 구현 | 책임 | 주요 실패/결과 |
|---|---|---|
| ThemeDefinitionValidator | 엄격 root/role 필드·ID/등록·schema/revision·5개 필수/2개 선택 역할·종류·문구·색·참조 키 검사 | 미정 필드/역할·누락/중복·잘못된 타입/버전/ID·비정규 색/키·서로 다른 에셋 종류의 키 충돌 거부 |
| ThemeCatalog | 전달된 전체 원본을 검증한 뒤에만 비공개 생성자로 불변 목록 생성 | 중복 themeId·잘못된 두 번째 입력·누락 환경·한계 초과에서 전체 실패 |
| ThemeSelectionValidator | Configured/Off/Explicit과 원본 부재/명시 값 검증 | Explicit만 등록 themeId 필수, 다른 모드의 themeId/추가 동작 필드·잘못된 mode/schema 거부 |
| ThemeSelectionResolver | 구성의 themeId와 검증된 카탈로그·선택을 묶는 순수 계획 | Off는 카탈로그 조회 없음, Configured의 정상 빈 공급은 NeutralUnassigned, 명시 누락/미등록·다른 소유자/실패 공급은 거부 |
| ThemeValueReader/ThemeValidationLimits | 원본 그래프의 문자/노드/깊이·Unicode와 원본 위치 추적 | 순환/과대 그래프의 무한 순회 방지, 오류에서 원본 변경/부분 후보 없음 |

엄격 JSON 문법·중복 JSON 키·원본의 실제 직렬화 문자/UTF-8 바이트 제한은 Step 3 codec 책임이다. 이 Step에서는 파싱 완료 값의 키+문자열 합계/노드/깊이를 별도로 제한한다. Unknown field의 큰 그래프도 schema 검사 전에 한계를 검사한다. 실제 파일 한계 통과로 보고하지 않는다.

null 선택 입력은 호출자가 파일 부재를 확인한 경우만 의미한다. 리터럴 JSON null/파일 읽기 실패를 이 값으로 전달하면 안 되며 Step 3에서 루트 객체/읽기 결과를 구별해야 한다. 원본을 읽지 못한 null 카탈로그도 정상 빈 카탈로그와 다르다. 같은 FeatureCatalog에서 만든 카탈로그만 결합한다.

이번 Step은 구조/버전 검증이다. themeRevision의 이전 적용 대비 비교/증가·hash와 동기 세대 게시, 에셋 객체의 타입/파괴 null/바인딩은 후속 공급/조립 단계의 책임으로 유지했다. 제품 지원·ID 프로필·definitionSchema/saveSchema·의존 그래프·기존 workspace 코드는 변경하지 않았다.

## 2-3. NUnit과 검증 도구 연결 — 완료

ThemeDefinitionValidatorTests·ThemeSelectionResolverTests와 순수 입력 준비용 ThemeTestData를 작성했다. 소스에서 정적으로 계산한 새 사례는 130개이며 개수를 목표로 삼지 않았다.

| 계약 | 작성한 사례/독립 기대값 |
|---|---|
| 최소 정상·선택 역할 없음 | 필수 5역할, 정렬 순서 고정, foreground 채널 정확히 20/44/70/255, 선택 참조 빈 목록 |
| 선택 참조·종류 | 7역할 정상·Sprite/Audio 문자열 키 보존, 같은 키의 상이한 종류 거부, 타입/키/경로 형식 오류 |
| ID/schema/revision | 기존 등록/정규식, 잘못된 종류/대소문자/전각/공백·미등록, 미래 버전·0/음수/bool/문자열/정확 비정수 토큰 거부, 최대 정수 허용 |
| 잘못된 정의 | root/role 필수 누락·중복 역할/테마·금지 동작 필드·역할/종류/값 타입·선택적 필드의 불법 주입 거부 |
| 문자열/색/예산 | 1/256/257자·LF/CRLF·Unicode 쌍/오류·색 대소문자/alpha·1/64/65자 키·8번째 역할·문자 합계/컨테이너 깊이 경계·순환/큰 배열 |
| 불변·문화권·순서 | 원본 dict/array를 수정해도 이전 값/참조 유지, 읽기 전용 컬렉션 변경 거부, en-US/tr-TR/ko-KR 및 역순 입력의 고정 결과/진단 |
| Off/미지정/명시 오류 | Off/부재 provenance·정상 빈 공급·명시 테마 누락·미등록·부족/다른 소유자 카탈로그·잘못된 필수 구성 themeId를 구별 |
| 동작 독립 | Configured/Explicit/Off × Resource On/Off의 6사례에서 고정 요청/미구현·Resource Off→TapResource 차단 경로·contentRevision 1·저장 키 유지 |

문자 합계/깊이의 최대 경계는 유효 schema에서 도달할 수 없는 큰 unknown 입력도 사용한다. 한계 일치에서 schema 오류, +1에서 예산 오류가 나도록 구별하며 잘못된 schema를 성공으로 승인하지 않는다. 실제 파일/JSON 한계 테스트는 Step 3에서 작성한다.

Phase03Verification.json에 두 suite의 Step/계약을 등록하고 기존 Test-Phase02Contracts 진입점에서 Phase 1/2/3을 분리해 집계했다. `-Phase3ManifestPath`는 프로젝트 내부 JSON의 격리 검사에만 사용한다. 과거 Phase02Verification/변이 앵커·지원 등록은 바꾸지 않았다. 도구의 정상 전체 목록과 잘못된 schema·중복 suite·suite 누락·다른 Phase·파일 부재 5종 실패를 임시 입력으로 확인했다. 임시 경로를 검사한 뒤 정리했고 제품 소스에 결함을 적용하지 않았다.

# 영향 범위

새 C# 17개와 각 비 Scene meta, 검증 manifest/목록 도구·안내, System/계획/Memory/로드맵/Tasks 상태와 이번 증거 파일이다. 기존 C# 72개는 전부 같은 지문이며 기존 사용자의 문서 변경을 보존했다.

# 검증 내용

- 기존 통합 정적 도구 14종: 문서/링크/규칙/설계·프로필/그래프/지원/구성·비 Scene 참조·순수 소스 규칙·C# Roslyn 구문/타입·NUnit AST 목록·호스트 fixture.
- [Step 2 감사 스크립트](20261129_05_Step02ThemeContractsAudit.ps1): Step 1 기준 지문 보존·실제 소스/asmdef/meta·분리된 NUnit 목록과 도구 오류 입력 실패.
- 최종 문서/상태 반영 후 StaticProject/RuleDocuments/Architecture 및 `git diff --check`를 재검사한다.

Roslyn 분석은 참조 메타데이터로 구문/타입만 검사하고 Emit·컴파일러 실행·DLL 생성·NUnit 실행을 하지 않는다. 이 결과는 Unity 컴파일/실제 테스트/화면 실행 성공이 아니다.

# 검증 결과

[통합 정적 결과 요약](20261129_05_Step02StaticValidationSummary.json)는 **14종 KnownFindingsOnly·종료 코드 1, 신규 발견 0·기존 GUID 6건**이다. 기존 발견은 해결되지 않았으며 전체 무오류 통과로 표현하지 않는다. C# 89개·asmdef 7개에 대한 정적 구문/타입 오류·경고는 0개이다.

[Step 2 감사 결과](20261129_05_Step02ThemeContractsAudit.json)는 종료 코드 0·오류 0·도구 오류 fixture 5/5 검출이다. 기존 C# 72개 지문 일치, 새 소스 17개와 meta를 확인했다. 기존 제품/프로필/그래프/설계 맵/지원 원본은 보존했다. Phase 1 정적 389 + Phase 2 정적 393 + Phase 3 새 정적 130 = 예정 912개, 224개 테스트 메서드이다. 기존 사용자 782개 성공은 Phase 2 증거이며 새 130개 또는 912개를 실행/통과했다고 기록하지 않는다.

Step 2 완료 조건은 순수 값/검증/테스트 준비이므로 완료 처리한다. 새 NUnit의 실제 발견/실행/통과·Unity 컴파일 확인은 Step 9 대기이다. 후속 공급/Unity 객체/원자 적용·UI/실제 두 원본은 아직 구현하지 않았다.

# 후속 작업

다음은 Step 3 원본 입력 codec/배포 공급·Unity 에셋 해석 경계이다. 원본 부재와 JSON null을 구별하고, 엄격 토큰 파서를 공통 추출해 실제 문자열/바이트/중복 키/Unicode/왕복을 검사한다. 그 뒤 Step 4 실제 두 테마/구성, Step 5~7 조립/표현/UI, Step 8 통합, Step 9 사용자 실행, Step 10 완료 대조를 진행한다.

현재 요청할 추가 수동 작업은 없다. 실제 NUnit 실행은 계획대로 Step 9에서 사용자가 Unity의 `Window > General > Test Runner`의 EditMode 전체를 실행하고 발견/실행/통과/실패/건너뜀 및 XML 또는 상세 결과를 제공한다. 중간 실행을 원하면 새 suite 두 개를 먼저 확인할 수 있지만 지금 필수 절차로 반복 요청하지 않는다. 빌드는 AI가 수행하지 않으며 이번 순수 계약 Step에 Scene 연결은 필요하지 않다.

# 관련 문서

- [AI 진입점](../../../../README.md)
- [GamePresentation](../../../../02_Systems/GamePresentation.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [Architecture](../../../../00_Project/ARCHITECTURE.md)
- [식별자 정책](../../../../00_Project/IDENTIFIER_POLICY.md)
- [AI Rule](../../../../01_Rules/AI_RULE.md)
- [Coding Style](../../../../01_Rules/CODING_STYLE.md)
- [구현 규칙](../../../../01_Rules/IMPLEMENTATION_RULE.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [검증 도구](../../../../../Tools/Validation/README.md)
- [System Task 템플릿](../../../../99_Templates/SYSTEM_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Phase 3 실행 계획](20261129_03_Roadmap01Phase03Plan.md)
- [Step 1 정책/조사](20261129_04_Step01ThemePolicy.md)
- [Phase 2 완료/인수인계](../Phase02/20261129_02_Phase02Completion.md)

# 작성 완료 기준

2-1~2-3의 순수 값·검증·불변/진단과 NUnit/정적 준비가 계약에 대응한다. 실제 실행 통과와 후속 codec/공급/Unity 표현 준비를 구분하고 Phase 3 전체 완료를 선언하지 않는다.
