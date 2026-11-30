# 작업 정보

## 작업명

Roadmap 01 · Phase 3 · Step 1 선행 조사와 테마/파생 구성 정책 확정

## 작업 일자

20261129

## 작업 담당자

Codex — 비 Scene 조사·정의/정책·정적 검증. 사용자 — 후속 Unity 컴파일/Test Runner·화면 검증.

## 상태

Step 1 완료. 1-1~1-4를 아래와 같이 수행했다. 정책/조사 완료이며 Step 2~10 구현/실행과 Phase 3 완료를 뜻하지 않는다.

# 작업 목적

후속 구현이 테마 원본/Off/에셋 실패/버전/지원 분류를 임의 선택하지 않도록 계약과 독립 기대값을 확정한다.

# 작업 대상

[Phase 3 실행 계획](20261129_03_Roadmap01Phase03Plan.md)의 Step 1, 관련 System/Architecture/식별자 정책과 Phase 2 소스·입력·인수인계.

# 작업 전 상태

Git 작업 트리는 변경 없음이었다. Phase 1/2 완료·Phase 3 Step 1~10 대기. `theme-0001`/`theme-0002`는 design-examples-only이고 실제 테마/바인딩은 없었다. 기존 제품 C# 72개·실제 asmdef 7개, 제품 지원은 빈 목록이다. Phase 2 사용자 782개 시도/성공은 선행 증거이며 이번 실행 결과가 아니다.

# 조사 내용

| 확인한 근거 | 사실과 후속 의미 |
|---|---|
| `Assets/MorakMorak/Runtime/Presentation/NumberFormatter.cs` | Presentation의 유일한 C#이다. 테마 어댑터·테마 원본 로더는 없다. 기존 수치 표시를 재사용한다. |
| `Runtime/Core/FeatureCatalog.cs`, `IdentifierCatalog.cs`, `IdentifierPolicy.cs` | 프로필의 categories/featureRegistry/themeIds를 읽는다. 30개 기능과 두 예시 themeId는 구현 지원/실제 테마 공급을 뜻하지 않는다. |
| `Runtime/Core/ImplementedFeatureRegistry.cs` | revision 1·isTest=false·빈 Registration 배열이다. 화면 성공을 위해 제품 지원을 추가하지 않는다. |
| `Runtime/Application/FeatureConfigurationWorkspace.cs`, `ConfigurationBundleIdentity.cs` | 준비/적용 소유자·세대·수명/호환 검사와 실행 콜백 경계가 있다. 동작 identity는 themeId를 제외하지만 라이브 Apply 자체는 거부한다. 실제 전체 GameSession이 아니다. |
| `Runtime/Infrastructure/ConfigurationJsonCodec.cs` | 엄격 JSON 파싱과 구성 전용 Encode, 최대 문자 1,048,576·깊이 64이다. 토큰 파서만 공통 추출하고 테마의 더 작은 예산을 별도로 적용한다. 테스트 FixtureJson은 사용하지 않는다. |
| `Editor/FeatureConfigurationWindow.cs` | AI/00_Project/IDENTIFIER_POLICY.json과 실제 그래프를 파일로 읽는다. 이 Editor 편의 경로를 런타임 배포 경로로 채택하지 않는다. |
| `Assets/MorakMorak/Configuration/FeatureDependencies.json` | 현재 이 폴더의 구성 JSON은 그래프 하나이다. 기존 발견기는 그 외 JSON을 모두 구성으로 검사하므로 새 테마를 이 폴더에 혼합하지 않는다. |
| `Tools/Validation/KnownFindings.json` | Renderer2D 미해석 GUID 6건은 기존 발견이다. 최소 UI Toolkit 문구/색 경로는 이를 요구하지 않으며 해결로 표시하지 않는다. |

표의 Runtime/Editor 상대 경로는 모두 `Assets/MorakMorak/` 아래이다. Scene 내용·metadata·빌드 목록·외부 에셋 소유권은 조사하지 않았다. 제품/도구/프로필/맵 198개 파일의 기준 SHA256을 확보하고 변경 후 다시 대조했다. 이전 Phase 2 최종 감사의 C# 72개 지문도 전부 일치했다.

# 작업 내용

## 1-1. 선행 상태와 기준 지문 확인 — 완료

[Phase 2 인수인계](../Phase02/20261129_02_Phase02Completion.md)와 현재 코드/입력의 위 경계를 대조했다. 필요한 자산은 프로젝트 작성 theme JSON·선택 JSON·배포 snapshot이며, 최소 두 테마에는 외부 이미지/사운드/폰트·Renderer2D·Scene이 필요하지 않다. 선택 sprite/audio를 선언할 경우에만 Unity 참조 카탈로그가 필요하다. 예정 경로는 GameConfiguration의 공급 계약에 정의했다.

## 1-2. 여덟 정책 결정과 검증 연결 — 완료

다음 표는 결정의 위치와 검증 대응이다. 계약의 단일 원본은 연결된 정의 문서이며 이 표를 별도 런타임 정책으로 읽지 않는다.

| 결정 | 확정 결과와 이유 | 계약 원본 | 후속 검사 |
|---|---|---|---|
| D1 표현/동작 | 문구·색 필수 5역할, 선택 Sprite/AudioClip 2역할. 가격/확률/flag/저장 키 금지. 현재 가능한 최소 실제 표현으로 한정 | [GamePresentation](../../../../02_Systems/GamePresentation.md) | 필수 누락/중복/금지 필드/정확 타입/색 문법·문구 경계 |
| D2 원본/권위 | 테마 JSON 하나, Unity 참조 전용 SO, 기존 프로필/그래프의 hash 검증 생성 사본. AI/Editor 경로를 런타임에서 읽지 않음 | [GameConfiguration](../../../../02_Systems/GameConfiguration.md) | 엄격 왕복/버전/예산·원본/생성물 hash·분류·의존 에셋/추가·누락 |
| D3 ID/분류 | 기존 예시 두 themeId와 game-0001/0002를 editor-demo 전용으로 사용. 새 영구 발급·제품 승인 없음 | [식별자 정책](../../../../00_Project/IDENTIFIER_POLICY.md) | 제품 묶음의 예시 거부·미등록/종류/중복 ID·지원 목록 격리 |
| D4 Off/미지정/오류 | Off=NeutralOff, Configured의 미공급=NeutralUnassigned, 명시 선택 누락/손상/필수 역할/선언 에셋 오류는 거부. 오류를 기본 테마 성공으로 숨기지 않음 | GamePresentation | 각 상태/사유·기능 요청 불변·기존 화면 보존 |
| D5 적용/교체 | 구성/테마 모두 초기화 전 명시 Apply. 동기 staging workspace/비활성 뷰를 준비한 같은 세대 묶음만 게시. 실행 후 비교는 진행 없는 새 미리보기 | GameConfiguration·GamePresentation | Running/Suspended 거부·원자 게시·이전 해제 1회·취소/낡은 세대 거부 |
| D6 revision | themeRevision 분리, 같은 번호 다른 값/하락/고갈 거부. 표시만 변경 시 contentRevision/저장 소유/지원 revision 불변 | GamePresentation·GameConfiguration | A/B/Off 정확 동작 기준·hash/revision 충돌·schema 1 회귀 |
| D7 입력/피드백 | 공통 요청 버튼, 호스트 지정 feature 대상. 제품은 실제 빈 지원과 차단 표시, 대역만 긍정 콜백 0/1회. 선택 피드백은 허용된 요청 때만 | GamePresentation | 중복 입력/구독/재생 방지·해제·없는 플레이 동작을 성공으로 표시하지 않음 |
| D8 실행 호스트 | 공통 Presentation UI Toolkit 뷰 + Scene 독립 EditorWindow. 기존 workspace 판정/Apply/Execute 사용. 순수 Contracts 포트로 조정 | [Architecture](../../../../00_Project/ARCHITECTURE.md) | 참조 방향·동일 공급/검증/적용 경로·제품/대역 격리 |

## 1-3. schema/이전과 독립 기대값 — 완료

definitionSchema/saveSchema 1은 변경하지 않았다. themeSchema/selectionSchema/packageSchema를 독립된 초기 v1로 정의하고 현재 버전만 읽고 쓴다. 미래/알 수 없는 버전은 보존·재저장/적용 거부, 기존 저장의 추정 이전은 제공하지 않는다. Off는 별도 선택 상태로 저장하며 구성 themeId의 null/빈 값이나 새 featureId를 사용하지 않는다. 다중 원본 저장의 원자성을 주장하지 않고, 검증된 고정 패키지만 내보내기 게시한다.

### 후속 Unit Test/화면 독립 기대값

| 입력 | 기대값 | 준비/실행 단계 |
|---|---|---|
| 각 구성에 Warm/Cool/Off | 제목/색은 GamePresentation의 고정 표대로 변경. 같은 구성의 feature 요청·원인·저장 소유/정확 수치는 동일 | Step 2~7 작성, Step 9 사용자 실행 |
| 구성 1·제품 빈 지원 | Resource/TapResource 요청 true/true, 실제 가용 false/false, 버튼 경유 콜백 0회 | 기존 판정+새 조립 |
| 구성 2·제품 빈 지원 | 요청 false/true 유지, 가용 false/false. TapResource에 Resource Off 경로와 미구현 원인이 보존됨 | 기존 판정+새 조립 |
| 구성 1·격리 테스트 지원 | Resource/TapResource 두 등록만 갖춘 isTest=true 문맥에서 TapResource 가용 true, 단일 요청 콜백 정확 1회 | 테스트 지원임을 표시, 제품 목록에 추가 금지 |
| 구성 2·동일 테스트 지원 | TapResource 요청 true 유지, Resource Off로 가용 false, 콜백 0회 | A/B/Off 전체 동일 기준 |
| Configured 원본 없음 | NeutralUnassigned·누락 themeId/이유 표시, 정상 중립, 기능 값 변경 없음 | Step 2~6 |
| Off + 손상된 미사용 테마 파일 | 테마를 선택/읽지 않고 NeutralOff. 단 배포 패키지 전체 검증은 포함된 손상 원본을 별도로 실패시킴 | 순수 선택과 전체 입력 검사 책임 구별 |
| Explicit 누락·미등록·미지원·잘못된 역할 | 실패·이전 유효 묶음/입력/요청 보존, 첫 실패에는 오류만 표시 | Step 2~7 |
| 선택 에셋 부재 vs 선언 후 누락 | 부재는 아이콘 없음/무음, 선언 누락/타입/파괴 null은 전체 실패 | Step 3~6, Unity 실제 객체는 사용자 실행 |
| A 준비 후 B 선택/적용 후 A 게시 | A 거부·B 유지, B 리소스 해제 0회, 폐기 A 1회 | 동기 소유자/세대 검사 |
| 라이브 테마/feature Apply | LiveConfigurationChangeNotSupported에 대응하는 구조화 오류, 이전 Apply·구독 유지 | Step 5~7 |
| themeRevision 같고 다른 값/낮은 값/최댓값 초과 | 각각 충돌/낡음/고갈로 실패. contentRevision·저장 소유 키 변경 없음 | Step 2~5 |
| 각 한계 일치와 +1 | 문자/바이트/깊이/역할·entry 한계 일치 허용, 초과 전체 거부. 수치 타입 bool/소수/지수 버전 거부 | Step 2~3/8 |

게임 수량/기록은 아직 없으므로 고정 대역의 입력 7에 허용 콜백이 +1만 수행하면 구성 1의 결과는 A/B/Off 모두 8, 차단된 구성 2는 모두 7로 검증한다. 제품 게임 구현 증거가 아니다. A와 B의 결과가 같다는 비교만으로 통과시키지 않는다. 저장 소유 비교는 예시 `(gameId, slot-0001)` 값만 계산하고 진행 파일을 쓰지 않는다.

## 1-4. 정의 반영과 충돌 대조 — 완료

GamePresentation·GameConfiguration·GameSession·Architecture·식별자 정책에 각각 소유 계약/연결을 반영했다. 기존 어셈블리/System 참조를 바꾸지 않으므로 ARCHITECTURE_MAP.json은 유지하고 문서에서 그 근거를 설명했다. 식별자 프로필도 기존 예시·30개 feature·schema를 그대로 유지한다. 제품/도구 코드는 이 Step에서 수정하지 않았다.

# 영향 범위

위 정의 문서, Project Memory, Phase 3 계획의 현재 상태, Roadmap 01/목록과 Tasks 안내, 이번 수행/검증 기록이다. 후속 실제 제품 코드·테스트·에셋 작성은 Step 2 이후이다.

# 검증 내용

비 Scene SHA256 지문/실제 파일 수·Phase 2 사용자 검증 지문 보존·여덟 결정과 정의 소유권·예상 경로·세대/실패/버전/ID/호환 정책 일관성을 검토한다. 문서/규칙/설계 및 전체 정적 도구와 `git diff --check`를 수행한다. 새 정책의 실제 C# 검증은 아직 없으므로 이번 문서/계약 대조와 구분한다.

재현 명령은 [Step 1 감사 스크립트](20261129_04_Step01ThemePolicyAudit.ps1)와 `Tools/Validation/Invoke-Validation.ps1`이다. 전자는 현재 지문·결정/상태·예정 행렬·보존을 검사하고 JSON을 출력한다. 후자는 실제 기존 검사 14종을 수행한다. NUnit/Unity/컴파일러/빌드/Scene을 호출하지 않는다.

# 검증 결과

[Step 1 감사](20261129_04_Step01ThemePolicyAudit.json)는 종료 코드 0·오류 0이며 1-1~1-4/여덟 결정/13개 섹션·Step 2~10 대기·198개 기준 파일 보존을 확인했다. 기존 C# 72개 지문·asmdef 7개와 식별자 프로필/설계 맵은 그대로이다.

[정적 결과 요약](20261129_04_Step01StaticValidationSummary.json)는 **14종 KnownFindingsOnly·종료 코드 1, 신규 발견 0·기존 Renderer2D GUID 6건**이다. 이 상태는 전체 무오류 통과가 아니다. 문서/규칙/설계·프로필/그래프/구성·C# 정적 타입/구문·테스트 목록/호스트 fixture 검사를 수행했다. 첫 실행에서 아직 생성되지 않은 결과 JSON 링크가 1건 보고되어 결과 파일 생성 후 재검사했고 해소했다. 최종 결과 반영 후 문서 3종과 공백 검사를 다시 확인했다.

새 제품 코드/NUnit/테마 에셋은 작성하지 않았고, Unity/컴파일러/빌드/Test Runner/Scene을 실행하거나 조사하지 않았다. 정적 NUnit 목록 782개는 기존 목록이며 사용자 실행 수를 새로 측정한 값이 아니다. Step 1의 완료 조건을 충족했으므로 완료 처리하고 Phase 3 전체는 진행 중으로 유지한다.

# 후속 작업

다음은 Step 2 순수 테마/파생 구성 값 계약·검증기와 해당 NUnit 작성이다. Step 3 공급/codec, Step 4 실제 두 원본, Step 5~7 조립/UI, Step 8 통합, Step 9 사용자 실행, Step 10 최종 대조 순서를 유지한다.

현재 필요한 수동 작업은 없다. 문서/설계 Step이므로 기존 성공 컴파일/782개 테스트를 반복 요청하지 않는다. 실제 코드가 준비되면 Step 9에서 사용자가 Unity 컴파일·전체 EditMode 및 GUI의 Warm/Cool/Off × 구성 1/2·실패 보존·저장/재열기/Undo를 확인한다. 이번 최소 호스트에 Scene은 필요하지 않다. 후속에 필요해지면 대상/연결 절차/기대 결과를 먼저 문서화하고 사용자에게 안내한다.

# 관련 문서

- [AI 진입점](../../../../README.md)
- [AI Rule](../../../../01_Rules/AI_RULE.md)
- [조사 규칙](../../../../01_Rules/INVESTIGATION_RULE.md)
- [구현 규칙](../../../../01_Rules/IMPLEMENTATION_RULE.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [기능 구성](../../../../03_Features/FeatureConfiguration.md)
- [기능 판정](../../../../02_Systems/FeatureAvailability.md)
- [GameSession](../../../../02_Systems/GameSession.md)
- [검증 도구](../../../../../Tools/Validation/README.md)
- [일반 Task 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Phase 3 실행 계획](20261129_03_Roadmap01Phase03Plan.md)
- [Phase 2 인수인계](../Phase02/20261129_02_Phase02Completion.md)
- [Phase 2 최종 지문/정적 감사](../Phase02/20261129_02_Phase02FinalAudit.json)

# 작성 완료 기준

1-1~1-4와 여덟 결정 항목이 정의 원본/독립 기대값/후속 검증에 대응하고 Step 2에서 임의 정책을 선택하지 않아도 구현 가능한 상태이다. 정책 확정과 실제 테마/코드/화면 실행 완료를 구별하며 Step 2~10은 대기, Phase 3 전체는 진행 중으로 유지한다.
