# 작업 정보

## 작업명

Roadmap 01 · Phase 2 · Step 8 정적 검사·NUnit 목록·결함 검출 대응 통합

## 작업 일자

20261127

## 작업 담당자

Codex — 도구/계약 대응·정적/호스트 fixture 검증·기록. 사용자 — Step 9 실제 Unity 컴파일·NUnit·제작자 창·결함 실패/복원 확인.

## 상태

완료 — Step 8의 재실행 가능한 정적 검사·정상/오류 검출 근거·테스트/결함 대응과 실행 준비 범위. 실제 Unity/NUnit·결함의 예상 실패/복원 후 성공·UI는 미확인이며 Step 9 대기이다. Phase 2 전체 완료가 아니다.

# 작업 목적

실제 작성된 프로필/그래프/제품 지원/구성 파일과 자동화 가능한 검사, 기존 회귀·각 Step 계약·지정 결함의 검출 테스트를 연결한다. 실제 제품 입력과 검증 fixture, 정적 집계와 실제 NUnit 실행을 구분한다.

# 작업 대상

Tools/Validation의 구성 검사·계약 manifest/집계·명시적 결함 적용/복원 도구·통합 실행기/자체 테스트, 이 Task/증거와 계획/로드맵/Memory/Tasks 안내. 제품 C#·Scene·구성 정책/schema 변경은 없다.

# 작업 전 상태

Step 1~7 코드/테스트 작성·정적 준비 완료. C# 71개·asmdef 7개·예정 NUnit 776개. 통합 검사 11종과 그래프 fixture 26개/기존 검사기 fixture 40개가 있었으나 실제 제작자 구성 파일 발견/검사·기계 판독 가능한 테스트/결함 대응·Phase 2 명시적 결함 적용/복원 도구는 없었다. 제품 지원은 빈 목록이며 실제 제품 구성 JSON도 없다.

# 조사 내용

- AI 진입점·Project/Rules/Task 템플릿, 계획 Step 8/9와 기존 System/실제 validator/codec·검사기·테스트를 대조했다. 사용자 파일과 기존 변경을 유지했다.
- 기존 그래프 검사는 실제 식별자 프로필/Architecture의 전체 부모/추가/기반 의존성을 대조한다. 기존 C# 검사에는 실제 asmdef 격리·금지 구문/직접 시각/근사 수치/테마 검사와 설치된 Roslyn의 타입 진단이 있다. 이를 재사용했다.
- NUnit의 TestCaseSource는 정책 JSON 3개와 64개 진리표이다. 임의 실행으로 수를 알아내지 않고 provider의 소스와 실제 fixture를 검토해 정적 집계에 연결했다.
- 통합 실행기의 빈/null/Errors 필드 누락 보고서가 성공으로 빠질 수 있는 경계를 보완하고 해당 실패 fixture를 추가했다.

# 작업 내용

| 세부 Step | 수행 | 완료 범위 |
|---|---|---|
| 8-1 | 실제 구성 파일·제품 빈 지원 검사 | Configuration 폴더에서 그래프를 제외한 JSON 발견·schema/필드/ID/기반/참조·UTF-8/중복 키 검사 |
| 8-2 | 기존 정적 검사와 실행 실패 처리 통합 | 통합 14종, 누락 스크립트/빈/null/잘못된 보고서·오류 없는 비정상 종료 거부 |
| 8-3 | 모든 테스트 suite/사례·계약 대응 | 12개 suite·171개 메서드·389+387=776개 예정 사례를 실제 AST/fixture에서 집계 |
| 8-4 | 결함 3종·검출 테스트·안전 복원 준비 | 유일 앵커·대상/기대 실패, 명시적 사용자 Apply/Restore와 백업/편집 보존 |
| 8-5 | 검사기 자체 검증·정적 결함 구문 검증 | 임시 데이터/소스 복사본의 CLI 실패/복원, 실제 소스를 쓰지 않는 메모리 구문/타입 진단 |
| 8-6 | 최종 증거/수동 절차/진행 상태 | 현재 코드 지문/목록·통합 결과·Step 9 증거 항목과 실행 방법 기록 |

## 실제 입력·검사 범위

- [Test-FeatureConfiguration.ps1](../../../../../Tools/Validation/Test-FeatureConfiguration.ps1)은 `Assets/MorakMorak/Configuration` 하위 JSON을 발견한다. 고정 `FeatureDependencies.json`만 제외하며 그래프는 기존 전용 검사에서 실제 문서/프로필과 대조한다. 검사 대상 구성 JSON은 현재 **0개, NoProductDefinitions**이다. 예시/fixture를 제품 파일로 복사하지 않았다.
- 명시적 DefinitionPath는 프로젝트 안의 JSON만 허용한다. UTF-8 엄격 디코딩, 제한된 재귀 JSON 구문/중복 키 사전 검사, schema 1의 필드/정수 revision·ID/테마·기반 Off·중복/없는 참조/종류를 검사한다. Core/codec 전체 Unicode·토큰·별도 항목 요구·가용성 평가/실제 파일 IO를 이 호스트 검사로 대체하지 않는다.
- 실제 제품 지원 소스는 현재 supportRevision 1/제품 문맥/빈 등록의 제한된 정적 패턴을 확인한다. 등록 카탈로그를 구현 지원으로 취급하지 않는다. 등록 코드나 revision이 달라지면 검토 필요로 실패하므로 이후 실제 조립 변경 때 검사기도 확장해야 한다. 임의 C#의 의미/핸들러 실제 연결을 자동 증명하는 도구는 아니다.
- 기존 소스 예외는 0개이며 새 예외를 추가하지 않았다. 실제 제품 구성·콘텐츠 공급과 지원 핸들러 연결의 부재는 후속 구현 책임으로 유지한다.

## 계약별 NUnit 대응

[Phase02Verification.json](../../../../../Tools/Validation/Phase02Verification.json)은 모든 suite의 계약과 결함 대응을 보유한다. [전체 메서드/사례 목록](20261127_10_Step08TestInventory.json)은 실제 C# 구문 트리의 속성과 검토된 provider로 생성했다. 모르는 TestCaseSource·사라진 suite/결함 앵커/메서드·활성 결함 백업은 실패한다. 아래 수는 **예정 사례 수**이며 실제 발견/실행 결과가 아니다.

| Step/영역 | 테스트 파일 | 예정 사례 | 정상·경계·오류/보존 계약 |
|---|---|---:|---|
| Phase 1 회귀 | NumericPolicyTests / TimePolicyTests / IdentifierPolicyTests / FailurePreservationTests | 88+89+204+8=389 | 정확 수치·시간/수명·ID/참조/게임 소유·실패 원본 유지 |
| Step 2 | FeatureConfigurationTests | 92 | 30개 등록/2개 기반·누락/명시/지원·타입/schema/중복·참조/불변 복사 |
| Step 3 | FeatureDependencyGraphTests | 63 | 정상/독립/다이아몬드·자기/순환/중복/없는 참조·순서/예산 경계 |
| Step 4 | FeatureAvailabilityEvaluatorTests | 96 | 독립 64개 진리표·추가 의존·모든 실제 원인/경로·미구현·부모 복원/원본/예산 |
| Step 5 | FeatureItemAvailabilityTests | 43 | 역할별 요구·독립 항목·기능/조회/실행 구분·항목/기능 공유 예산·잘못된 요구 |
| Step 6 JSON | ConfigurationJsonCodecTests | 22 | 엄격 구문/중복/토큰/Unicode/깊이·문화권·상위 Off/하위 On/명시/누락 왕복 |
| Step 6 적용/실행 | FeatureConfigurationWorkspaceTests | 32 | 적용/편집 분리·수명/호환/증가 revision·원본 유지·실행 콜백 0/1회·항목/낡은 표식·재진입 |
| Step 6 파일 | ConfigurationStorageTests | 14 | 실제 임시 파일 생성/재열기·version/경로/UTF-8/쓰기 실패·기존 파일 보존 |
| Step 7 | FeatureConfigurationEditorModelTests | 25 | 판정 필드/모든 경로 표시·하위 선택 보존·Apply 전/실패 후 유지·왕복·Undo/dirty·플레이 거부/재로드 |
| 전체 | 12개 파일·171개 메서드 | 776 | Phase 1 389 + Phase 2 387 |

Step 1은 정책 조사/결정이며 해당 계약의 테스트는 Step 2~7에 포함한다. 각 테스트의 사람이 읽을 수 있는 동작/기대값 이름은 위 목록에서 확인한다. SUT를 다시 호출해 기대값을 산출하는 실행 검증은 추가하지 않았다. 모델이 판정 결과 객체를 그대로 전달하는 검사는 매핑 계약이고 가용성 진리값은 기존 독립 진리표/정확 원인 배열이 검사한다. 수량·기록 대역의 검사는 실제 게임 핸들러 구현 증거가 아니다.

## 결함 대응과 복원 경계

| 결함 ID | 변형 지점 | 지정 테스트 | 기대 실패 |
|---|---|---|---|
| ClearChildRequest | 표시 모델에서 Resource Off 시 하위 요청을 지우도록 변형 | FeatureConfigurationEditorModelTests.ParentOffOnRoundTrip_DoesNotRewriteChildSelections | 부모 Off 직후 하위 Requested=true 단언 실패 |
| IgnoreAdditionalDependency | 판정기의 Additional 원인 전파 생략 | FeatureAvailabilityEvaluatorTests.Evaluation_ActualOfflineDependencies_ReportsResourceAndLocalSaveWithoutRenamingOnIntermediate | LocalSave 원인/전체 경로가 없는 정확 배열 단언 실패 |
| AllowUnimplementedOn | 요청 On인 미구현의 원인 생략 | FeatureAvailabilityEvaluatorTests.Evaluation_AllOnWithCurrentEmptyProductSupport_IsValidButEveryFeatureUnavailable | 제품 빈 지원에서 IsAvailable=false 단언 실패 |

[Invoke-FeatureMutation.ps1](../../../../../Tools/Validation/Invoke-FeatureMutation.ps1)은 기존 Policy Tests Editor 메뉴와 별도의 명시적 사용자 도구이다. 기본 Inspect는 읽기만 하며 Apply/Restore가 Unity/테스트를 실행하지 않는다. AI는 제품 파일에 Apply하지 않았다.

Apply는 유일한 앵커를 검사하고 `Library/MorakMorakFeatureMutation.json`에 원본/변형 바이트를 CreateNew로 먼저 저장한 뒤 소스 하나만 변경한다. 기존 백업/Phase 1 결함과 겹치면 거부한다. Restore는 백업의 허용 대상/변형 재구성·현재 바이트를 검사하고 정확한 원본 바이트로 복원한 후 백업을 삭제한다. 중간 사용자 편집/손상 백업은 덮어쓰지 않는다. 이때 백업을 유지하고 수동 merge로 편집을 보존한 뒤 알려진 원본/변형과 일치하는 상태에서 복원을 마쳐야 한다. 백업을 임의 삭제해 완료로 대신하지 않는다.

세 변형의 C# 구문/타입을 실제 파일 쓰기 없이 메모리에서 분석했다. 컴파일 오류가 없는 준비 상태만 확인한 것이며, 실제 NUnit 예상 실패를 확인한 증거는 아니다. 제품 C# 71개의 이전 지문을 전부 유지했다.

# 영향 범위

Tools/Validation의 추가/확장과 문서/증거에 한정한다. 제품 C# 71개/asmdef·ID/그래프·기존 NUnit·사용자 파일·Scene 내용/metadata/빌드 Scene 목록·패키지/ProjectSettings는 수정하지 않았다. 별도 제품 구성이나 구현 지원·테스트 통과 결과를 만들지 않았다.

# 검증 내용

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-FeaturePreparationTools.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_10_Step08Audit.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_10_Step08StaticValidation.json
git diff --check
```

실제 프로필/그래프/구성 폴더/지원 소스·C# 구문/타입/참조/격리·문서·규칙·예외·공백을 정적으로 검사한다. 호스트 fixture는 `.utmp`의 검증된 경로에만 입력/소스 사본을 만들고 대상 경계를 확인한 뒤 정리한다. Roslyn은 GetDiagnostics만 사용하며 Emit/컴파일러/Unity/제품 C#·NUnit을 실행하지 않는다.

# 검증 결과

[감사 JSON](20261127_10_Step08Audit.json), [테스트 목록](20261127_10_Step08TestInventory.json), [통합 결과](20261127_10_Step08StaticValidation.json)에 현재 증거를 기록한다. 최종 대조 결과는 아래에 반영한다.

## 최종 대조

- 최종 통합 **14종, KnownFindingsOnly·종료 코드 1**. 신규 발견 0·기존 Renderer2D GUID 발견 6건이다. 전체 무오류 통과나 기존 GUID 해결로 표시하지 않는다.
- 실제 그래프/문서 대조 성공, 기존 그래프 도구 fixture 26/26·구성/복원 도구 fixture 39/39·기존 검사기 확장 fixture 45/45 성공. 제품 구성 JSON은 0개/NoProductDefinitions이며 제품 콘텐츠 검증 완료로 확대하지 않는다.
- C# 71개/asmdef 7개 정적 구문·타입 진단 오류/경고 0·소스 예외 0. 제품 C# 71개 SHA256 일치, 새 C#·NUnit 없음. 세 결함은 메모리에서 각각 구문/타입 오류·경고 0이며 실제 제품 Apply나 테스트 실행은 하지 않았다.
- 12개 suite·171개 메서드의 정적 사례 수는 Phase 1 389+Phase 2 387=776이다. 실제 발견/실행/통과/실패/건너뜀은 미확인이다. 제품 결함 상태 None·백업 없음과 도구/소스 지문을 확인했다.
- 최초 통합에서 기존 정책 검사 3종의 Failures 목록만 있던 보고서 규약을 발견해 Errors 배열도 제공하도록 정규화했다. 계산/판정 로직은 그대로이며 최종 재실행의 신규 발견은 0이다. 결과 기록 뒤 문서/규칙/설계/공백을 다시 검사한다.

# 후속 작업

다음은 Step 9 사용자 실행이다. 현재 Step 8의 준비 완료와 Step 9 실행 통과를 분리한다. 이번 Step을 마치기 위해 지금 수동 실행할 작업은 없으며 아래는 Step 9에서 수행할 절차이다. 빌드/Scene 작업은 요구하지 않는다.

## Step 9 사용자 실행 방법

1. Unity에서 import/컴파일이 끝난 뒤 Console의 오류를 확인한다. 전체 EditMode를 Run All하고 버전·발견/실행/통과/실패/건너뜀 수와 XML 또는 상세 보고를 남긴다. 예상 776개는 실제 결과로 대조하며 0개 발견/컴파일 실패/건너뜀을 통과로 처리하지 않는다.
2. [Step 7 창 확인 절차](20261127_09_Step07FeatureConfigurationEditor.md)의 메뉴 열기/입력 예시/부모 왕복/차단 원인·경로/Apply·저장·재열기/Undo·dirty·재로드를 수행한다. 실제 제품 지원은 여전히 비어 있으므로 미구현 표시가 남는 것이 정상이다.
3. 아래 결함을 **하나씩** 적용한다. Unity Play Mode를 정지하고 컴파일/소스 편집이 진행 중이지 않은 상태에서 프로젝트 루트 PowerShell로 실행한다. 기존 Policy Tests 메뉴 결함은 None이어야 한다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-FeatureMutation.ps1 -Mode Inspect
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-FeatureMutation.ps1 -Mode Apply -Mutation ClearChildRequest
```

4. Unity로 돌아가 변경 import/컴파일 후 위 대응표의 지정 테스트를 선택 실행한다. **기대값 단언의 실패**를 기록한다. 컴파일 오류·테스트 미발견·다른 이유의 실패는 검출 성공이 아니다. ClearChildRequest 다음에는 복원한 후 IgnoreAdditionalDependency, 다시 복원한 후 AllowUnimplementedOn을 같은 방법으로 확인한다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-FeatureMutation.ps1 -Mode Restore
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-FeatureMutation.ps1 -Mode Inspect
```

5. 각 복원 뒤 지정 테스트가 다시 성공하는지 확인한다. 마지막 상태 None과 백업 없음·최종 전체 Run All 성공을 확인하고 결과/XML을 제공한다. 중간 소스 변경으로 복원이 거부되면 새 결함을 적용하지 말고 남은 백업/오류와 편집 내용을 보존해 알려준다. AI는 제공된 결과를 검토하고 정적으로 수정 가능한 부분을 처리한다.
6. 최종 통합 정적 검사는 AI가 재수행한다. 사용자가 소스 지문/ID/참조/문서 검사를 수동 반복할 필요는 없다. 사용자 증거를 대조한 후 Step 10에서 Phase 2 완료 여부를 판정한다.

# 관련 문서

- [실행 계획](20261127_02_Roadmap01Phase02Plan.md)
- [검증 도구 안내](../../../../../Tools/Validation/README.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [구현 규칙](../../../../01_Rules/IMPLEMENTATION_RULE.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [FeatureAvailability](../../../../02_Systems/FeatureAvailability.md)
- [System Task 템플릿](../../../../99_Templates/SYSTEM_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Step 6 경계/테스트 준비](20261127_08_Step06ConfigurationBoundary.md)
- [Step 7 제작자 창/테스트 준비](20261127_09_Step07FeatureConfigurationEditor.md)
- [Phase 1 실행 완료 증거](../Phase01/20261127_01_Phase01Completion.md)

# 작성 완료 기준

재실행 가능한 실제 입력/정적 검사와 정상/오류 검출·모든 suite의 계약/사례·결함별 지정 실패/정확 복원 절차를 준비했다. 실제 실행 결과 미확인과 제품 구성/지원 부재·기존 GUID 발견을 유지하며 Step 9/Phase 2를 완료 처리하지 않는다.
