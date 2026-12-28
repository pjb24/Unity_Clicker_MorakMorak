# 정적 검증 도구

Roadmap02 Phase3 등록은 기존 `Roadmap02Verification.json`의 `suites`에 실제 작성된 테스트 파일을 추가한다. `roadmap: 2`, `phase: 3`, 양의 정수 `step`(상위 Step 번호), `file`, `contract`를 지정한다. `1-3` 같은 실행 단위는 Phase3 Task에서 연결하며 `step`에 문자열로 넣지 않는다. 실제 suite가 없으면 빈 Phase3 집계 0을 유지하고 예정 항목을 미리 등록하지 않는다.

`Test-Phase02Contracts.ps1`은 `Roadmap2Phase3PlannedCases`를 별도로 출력하고 전체 합계에 포함한다. 기존 `Phase3PlannedCases`는 Roadmap01 값이며 의미를 바꾸지 않는다. Phase1/2/3의 등록을 구분하는 `Test-Roadmap02InventoryTools.ps1`은 정상·오류 입력, CLI 종료 코드와 입력 보존을 격리 사본/metadata로 검사한다. 이 결과는 NUnit 실행 결과가 아니다.

이 폴더의 도구는 Windows PowerShell 5.1과 내장 .NET으로 실행한다. Unity Editor·컴파일러·빌드·Test Runner를 실행하지 않는다. Scene 내용·Scene 메타데이터·Scene 템플릿·빌드 Scene 목록은 읽거나 수정하지 않는다.

## Roadmap 03 suite 등록

[Roadmap03Verification.json](Roadmap03Verification.json)은 `schemaVersion` 1을 사용한다. 실제 작성한 EditMode NUnit 테스트 파일마다 `suites` 항목을 한 개 추가한다.

| 필드 | 등록 입력 |
|---|---|
| `file` | 실제 테스트 파일의 경로를 제외한 `.cs` 파일명. 기존 Roadmap manifest에 같은 이름이 등록되어 있는지 확인한다. |
| `roadmap` | 정수 `3` |
| `phase` | 정수 `1`, `2`, `3` 중 하나 |
| `step` | 양의 정수 상위 Step 번호. 실행 단위 `2-1`은 `step`에 `2`로 등록하고 계획과 Evidence에 `2-1`로 연결한다. |
| `contract` | suite가 검증하는 계약을 설명하는 비어 있지 않은 문자열 |

통합 실행의 `Phase02Contracts`는 manifest와 Roslyn AST를 대조한다. `Roadmap3ManifestSuiteCount`는 전체 등록 파일 수다. `Roadmap3Phase1PlannedCases`, `Roadmap3Phase2PlannedCases`, `Roadmap3Phase3PlannedCases`는 각 Phase의 예정 사례 수이며 모두 `TotalPlannedCases`에 포함한다. Phase 3에 등록된 suite가 없으면 `Roadmap3Phase3PlannedCases`는 0이다. 사례 공급자는 검토된 AST 패턴으로 집계한다. 호스트 보고서에서 `ActualDiscovered`와 `ActualExecuted`는 `null`이고 `NUnitExecuted`는 `false`다. 등록과 정적 검증 결과는 각 Phase의 검증 또는 완료 기록에 남긴다. [Phase 1](../../AI/90_Tasks/DevelopmentPlanning/Roadmap03/Phase01/Evidence.json) · [Phase 2](../../AI/90_Tasks/DevelopmentPlanning/Roadmap03/Phase02/Completion.md#최종-검증)

Roadmap 03 Phase 3 구현에서 새 Edit Mode suite를 작성하면 같은 매니페스트에 `roadmap: 3`, `phase: 3`과 실제 상위 Step 번호를 등록한다. 예를 들어 Step 4에서 작성한 suite는 `step: 4`를 사용한다. 추가한 파일과 `Methods`의 메서드별 `PlannedCases`를 대조해 Phase 3 예정 수와 전체 예정 수의 증가를 확인한다. 한 파일의 메서드는 모두 그 suite의 Phase와 Step으로 집계되므로, Phase 3에 집계할 새 계약은 별도 suite 파일로 등록한다. 격리 도구의 임시 입력은 실제 등록 목록이나 사용자 Edit Mode 실행 결과에 합산하지 않는다. [등록 검사](Test-Phase02Contracts.ps1) · [격리 도구 회귀](Test-Roadmap02InventoryTools.ps1)

## 통합 실행

현재 프로젝트 검증의 진입점은 아래 `Invoke-Validation.ps1`이다. `AI/90_Tasks`의 날짜별 `*Audit.ps1`은 당시 Step 상태/입력 지문을 대조한 이력용 스크립트이며, 이후 Step이 완료된 최신 상태에서 일괄 재실행하는 CI 목록이 아니다. 과거 결과 JSON/사용자 원문은 원형을 보존하고 현재 검사와 구분한다.

Roadmap 02의 Task/감사 파일과 인수인계에서 해시를 기록한 정의 문서는 `.gitattributes`로 원본 바이트 또는 파일별 줄바꿈을 고정한다. 이 파일을 일괄 LF/CRLF 변환하거나 과거 감사 JSON을 재생성하면 기록된 SHA256을 무효화할 수 있다. 형상 관리 정리와 체크아웃 변환 검증은 [정리 기록](../../AI/90_Tasks/Documentation/VersionControl/20261130_25_StagedCleanup.md)을 따른다.

프로젝트 루트에서 실행한다. Bypass는 자식 PowerShell 프로세스에만 적용하며 시스템 실행 정책을 변경하지 않는다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1
```

결과를 파일로 남기려면 워크스페이스 안의 출력 경로를 지정한다. 기본 실행은 결과 JSON만 표준 출력으로 보낸다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath .utmp/validation-result.json
```

종료 코드 0은 실행한 검사 범위의 성공, 1은 발견 사항 또는 도구 실패이다. `KnownFindingsOnly`의 종료 코드도 1이다. 알려진 발견은 `ProjectBaseline`의 등록된 메시지와 대조하며 모든 검사는 계속 실행한다. 등록된 발견이 사라지면 검토 후 등록을 갱신한다.

## 검사 구성

통합 실행은 27종 검사다. 각 자식은 `Errors` 배열을 담은 단일 JSON 객체를 출력한다. 실행 결과에는 자식 종료 코드와 보고서가 포함된다.

| 검사 | 범위 |
|---|---|
| Test-StaticProject.ps1 | 필수 문서·Feature 필수 섹션·전체 inline 상대 링크·필수 JSON·실제 제품 asmdef/asmref·C# 소스 규칙 |
| Test-ProjectBaseline.ps1 | manifest/lock·비 Scene meta/GUID·직렬화 에셋 참조·입력 액션 |
| Test-RuleDocuments.ps1 | 실제 Rules·Memory의 필수 섹션·링크·미완성 안내문 |
| Test-Architecture.ps1 | 설계 System/어셈블리 그래프·순환·참조 방향·Feature 소유 |
| Test-NumericPolicy.ps1 | 정확 수치·저장 숫자·표시의 고정 입력 호스트 참조 모델 |
| Test-TimePolicy.ps1 | 시간 경계·수명·원장 보존의 고정 입력 호스트 참조 모델 |
| Test-IdentifierPolicy.ps1 | 4자리 ID·분류·참조·게임별 저장 키·호환 계획의 호스트 참조 모델 |
| Test-SavePolicy.ps1 | 저장 정책 프로필의 구조와 참조. 명시한 진행 파일·증거·보관 프로필은 소유·정확 수치·시간·원장까지 검사 |
| Test-OfflinePolicy.ps1 | 오프라인 프로필 구조·공유 정책·기능 그래프·정확 배율·상한 검사. 선택 자료가 있으면 작성 요청·격리 가용성 판정 |
| Test-SaveOfflinePolicyTools.ps1 | 양 검사기의 독립 프로세스 정상·거부·종료 코드·진단·입력 바이트 보존과 공통 입력·저장·오프라인 격리 사례 |
| Test-FeatureGraph.ps1 | 실제 FeatureDependencies.json·전체 등록 노드·문서 부모/추가/기반 대응·중복/참조/순환·결정적 순서/경로 비용 검사 |
| Test-FeatureGraphTools.ps1 | 임시 정상/오류 그래프의 CLI 진단/종료 코드·문서 불일치 검출·예산 경계·입력 보존 검사; 제품 C#/NUnit 실행 아님 |
| Test-FeatureConfiguration.ps1 | 실제 Configuration 폴더의 구성 JSON 발견·엄격 구문/중복 키·필드/ID/참조/기반·제품 및 미리보기 지원 등록의 정적 확인 |
| Test-PrototypePolicy.ps1 | 별도 Policies/PrototypePolicy.json의 schema/정확 수치·ID/참조·입력/레이아웃 교차 조건 검사. 게임 구성/지원 활성화 아님 |
| Test-PrototypePolicyTools.ps1 | 임시 정상/오류 정책의 CLI 종료 코드·필드 진단·원본 보존. 실제 C#/NUnit 실행 아님 |
| Test-PrototypeGame.ps1 | 프로토타입 게임 정의, 제품 등록, 구성 및 수치 정책 결합 대조 |
| Test-PresentationPackage.ps1 | Authoring 입력 분류·현재/보관 배포 사본·원본/산출물 SHA256·추가/누락/미반영·host JSON 검사 |
| Test-PresentationTools.ps1 | 프레젠테이션 패키지와 결함 CLI의 정상·거부 격리 사례 |
| Test-PlayerThemeMedia.ps1 | 테마 미디어 원본·사본·import 메타데이터의 정적 대조 |
| Test-ThemeSchemaV2Design.ps1 | 테마 v2 설계 프로필과 호스트 경계 사례 및 설치 참조 메타데이터 대조 |
| Test-Phase02Contracts.ps1 | Roslyn AST의 NUnit 메서드/예정 사례와 Roadmap 01~03 등록·계약·결함 대응 대조 |
| Test-Roadmap02InventoryTools.ps1 | 격리 manifest와 AST 메타데이터 대역을 사용한 Roadmap 02·03 집계·분류·진단·입력 보존 검증 |
| Test-AndroidPreparation.ps1 | AndroidPreparation.json의 Unity 6000.3.5f2 로컬 프로필, 비 Scene PlayerSettings, 패키지와 도구·AVD 설정 대조 |
| Test-AndroidPreparationTools.ps1 | Android 설정·도구 누락·SDK/ABI/backend·AVD 변환의 격리 사례와 종료 코드·입력 보존 |
| Test-FeaturePreparationTools.ps1 | 임시 구성의 정상/오류 CLI와 임시 소스의 결함 적용/정확 복원·재적용/중간 편집 거부 검사 |
| Test-CSharpAnalysis.ps1 | 설치된 분석 라이브러리와 참조 DLL 메타데이터로 실제 C# 구문·타입/참조 진단; DLL 생성·컴파일러 실행·NUnit 실행 없음 |
| Test-ValidationTools.ps1 | 임시 정상/오류 프로젝트 fixture를 이용한 검사기 자체 테스트 |

개별 실행은 위 파일을 `-File Tools/Validation/<파일명>`으로 지정한다. 자체 테스트만 실행할 수 있다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-ValidationTools.ps1
```

저장·오프라인 호스트 검사만 실행할 수도 있다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-SavePolicy.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-OfflinePolicy.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-SaveOfflinePolicyTools.ps1
```

통합 실행에서 정책 검사 두 개는 작성한 프로필을 읽으며, 격리 사례 도구는 진행 파일과 교차 증거를 제공한다. 저장 검사의 `-ProgressPath`는 `-ExpectedGameId`와 `-ExpectedSlotId`를 함께 사용한다. 교차 검사는 `-EvidencePath`를 사용한다. 여러 `-OfflinePolicyPaths`는 PowerShell 스크립트 호출에 배열로 전달한다. 결과는 읽기 전용 호스트 판정이다. 제품의 저장 적용, 보상 지급, Unity NUnit 검증과 기기 검증은 별도 범위다.

## 판정과 범위

[검사 정책](ValidationPolicy.json)은 검사할 파일·필수 섹션·소스 규칙을 관리한다. Feature 템플릿의 마지막 작성 안내 섹션은 제품 동작 섹션이 아니므로 제외한다. 실제 Rules·System 섹션 검사는 기존 전용 도구가 수행한다. [기존 발견 목록](KnownFindings.json)은 정확한 상대 경로·GUID·후속 책임을 기록하며 오류를 무시하는 허용 목록이 아니다.

제품 C#·실제 asmdef·콘텐츠 정의가 아직 없으면 미존재/미구현을 명시한다. 설계 그래프와 정책 fixture 통과를 제품 구현·콘텐츠 검증 완료로 확대하지 않는다. 외부/패키지 소스는 변경하거나 정적 소스 규칙을 강제하지 않는다. 제품 소스 범위는 `Assets/MorakMorak`이며 실제 asmdef는 설계 참조와 일치해야 한다. 새 패키지 어셈블리 참조는 설계 결정을 먼저 갱신한다.

소스 검사는 주석/문자열을 가리는 제한된 어휘 검사이다. `?.`, 직접 시각 접근, 순수 영역의 플랫폼 참조·근사 수치 변환·테마 문자열을 검출한다. 타입 추론·별칭·문자열 보간의 실행 식·모든 손실 변환을 증명하지 않으므로 코드 리뷰와 사용자 컴파일 결과가 필요하다. 허용 예외는 정책의 sourceExceptions에 정확한 파일·규칙·줄·토큰·사유를 등록한다. 일치하지 않는 예외는 실패하며 현재 예외는 없다.

GUID 해석은 해당 식별자의 존재만 확인한다. fileID·타입·렌더링 호환·실제 실행 성공을 뜻하지 않는다. 상대 링크는 inline 목적지만 검사하며 앵커·reference-style 링크·외부 URL은 해석하지 않는다. JSON 검사는 구문과 대상별 제한된 구조 검사이며 정책별 계약은 각 전용 검사 결과를 함께 확인한다.

기능 그래프의 구현 원본은 [FeatureDependencies.json](../../Assets/MorakMorak/Configuration/FeatureDependencies.json) 하나이고 노드는 기존 식별자 프로필의 featureRegistry에서 가져온다. graphSchema/graphRevision은 게임 정의/저장 schema와 별개이다. 기본 그래프 검사는 실제 원본과 Architecture의 부모·추가·기반 관계를 대조한다. `-GraphPath`/`-ProfilePath`와 `-StructureOnly`는 격리 fixture에만 사용하며 결과의 DocumentationCompared와 Scope를 확인한다. fixture 성공을 실제 데이터 대조 성공으로 대신하지 않는다. 이 호스트 도구는 PowerShell의 JSON 변환을 사용하며 엄격한 제품 JSON 토큰 파서나 C# 판정기 실행이 아니다.

## Phase 2 구성·테스트·결함 검증

사용자의 수동 결함 작업은 **Unity GUI 우선**이다. `MorakMorak > Feature Tests > Mutation Tools`에서 상태 확인·3종 중 하나 적용·원본 복원을 클릭한다. 테스트 이름/기대 실패와 작업 결과를 복사할 수 있다. 이 창은 기존 PowerShell 백엔드를 숨겨진 프로세스로 사용하며 Unity/Test Runner를 자동 실행하지 않는다. 아래 CLI는 백엔드/자동화 참고이며 사람이 직접 입력할 필요는 없다. 현재 GUI 변경의 사용자 확인 상태는 [Step 9 후속 기록](../../AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_12_Step09EditorUsability.md)을 따른다.

통합 실행은 빈 출력·null·배열 보고서·오류 배열 누락을 도구 실패로 판정한다. 스크립트 누락이나 유효한 오류 보고 없이 발생한 비정상 종료도 통합 실패에 반영한다.

구성 검사는 `Assets/MorakMorak/Configuration`의 하위 `.json`을 실제로 발견하고 고정 그래프 파일만 제외한다. 현재 제품 구성은 1개이며 strict schema/reference 검증과 별도 PrototypeGame 결합 검사를 수행한다. 제품 구성은 이 검사 루트에 두며, 외부의 작성 중 파일은 다음처럼 명시적으로 검사한다. `DefinitionPath`는 프로젝트 안의 JSON만 허용한다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-FeatureConfiguration.ps1 -DefinitionPath .utmp/authoring-example.json
```

호스트 검사와 Runtime codec/Core의 책임을 구분한다. 호스트는 UTF-8·JSON 구조/깊이/길이·중복 키·schema/필드·기반 Off·ID/중복/콘텐츠 참조를 검사한다. 실제 제품 지원 소스의 현재 명시적 빈 등록만 제한된 정적 패턴으로 확인하며 지원 revision/등록 코드가 바뀌면 `ProductSupportStaticReviewRequired`로 실패해 검사기 확장을 요구한다. 이 패턴 검사는 임의 C# 실행이나 지원 핸들러 연결의 자동 증명이 아니다. 전체 Unicode/정수 토큰/항목 역할/평가·IO 내구성은 기존 Core/codec NUnit와 사용자 결과로 확인한다. 정의가 없음·fixture 성공을 제품 콘텐츠 검증 완료로 보고하지 않는다.

[Phase02Verification.json](Phase02Verification.json)은 12개 테스트 파일의 계약과 3개 결함의 대상/앵커/선택 테스트/기대 실패를 연결한다. 테스트 수는 구문 트리의 Test/TestCase 속성과 검토한 네 TestCaseSource(정책 JSON 3개·64개 진리표)에서 정적으로 계산한다. 모르는 provider/사라진 suite/결함 앵커·메서드는 실패한다. 이 집계는 실제 NUnit 발견·실행·통과 수나 커버리지 비율이 아니다.

[Phase03Verification.json](Phase03Verification.json)은 Phase 3의 추가 suite/Step/계약을 관리한다. 기존 `Test-Phase02Contracts.ps1` 진입점을 유지하면서 두 manifest를 함께 읽어 Phase1/2/3PlannedCases와 전체 합계를 분리한다. 새 suite를 Phase 2의 과거 사용자 성공 수에 합치지 않는다. 현재 Phase 3는 실제 공급·공통 뷰/조립·제작자 GUI·정적/회귀/결함 대응 작성 준비까지이며 실제 Unity/NUnit·화면 실행은 Step 9 대기이다.

`Invoke-FeatureMutation.ps1`의 기본 동작은 Inspect이다. **Apply/Restore는 Step 9에서 사용자가 명시적으로 실행**하며 AI는 실제 제품 소스에 적용하지 않는다. 도구 자체 검사는 `.utmp` 아래 임시 사본에서만 적용/복원을 수행한다. 기존 Policy Tests 메뉴와 분리하며 동시에 사용하지 않는다. 이 도구는 Unity/컴파일/테스트를 시작하지 않는다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-FeatureMutation.ps1 -Mode Inspect
```

사용자 절차·테스트별 기대값과 증거는 [Step 8 작업 기록](../../AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_10_Step08VerificationIntegration.md)에 둔다. Apply는 백업을 먼저 CreateNew로 저장하고 앵커가 유일한 소스 하나만 변경한다. 활성 백업이 있으면 재적용을 거부한다. Restore는 현재 바이트가 백업의 변형/원본과 같을 때만 정확한 원본 바이트로 복원하고 확인 후 백업을 지운다. 중간 사용자 편집/손상 백업은 덮어쓰지 않으며 복구 자료를 남긴다. 중단 후 자동 복원/자동 적용하지 않는다. 플레이 중/Unity 컴파일 중/다른 소스 편집과 겹치지 않게 사용자가 통제해야 한다.

## 사용자 확인 경계

### Phase 3 Step 8 통합/결함 대응

통합 검사는 현재 **20종**이며 `PresentationTools`를 포함한다. `Test-PresentationTools.ps1`은 실제 입력/패키지를 검증된 `.utmp` 사본으로 복사해 정상·의도된 오류, 분류/전체성·원본/payload hash·schema/역할/ID·에셋 출처/종류와 진단 경로를 검사한다. sprite/audio 선언의 provenance가 각각 png/wav인지도 확인한다. 파일 확장자/hash·GUID 존재는 실제 Unity 객체 타입/디코딩/렌더링 성공의 증거가 아니다. 이 검사는 native 에셋/Scene을 생성하거나 실행하지 않는다.

Phase03Verification에는 11개 suite의 Step/계약과 새 결함 5개를 등록했다. Phase02Contracts는 기존 Phase 1/2 782개와 새 Phase 3를 분리해 현재 예정 **1,089개·306개 메서드**를 AST/검토 provider로 계산한다. Phase 3 307개에는 Step 8의 Off 반환 요청/격리 콜백·낡은 A 요청/새 B 후보 회귀 2개와 Step 9 제작자 지연 작업 회귀 4개가 포함된다. 수정 전 1,085개 성공은 사용자 보고로 확인했고, 수정 후 새 4개/최종 전체 실행은 미확인이다.

`MorakMorak > Presentation > Mutation Tools`는 기존 Feature Tests 결함 창을 재사용한다. Phase 2 3개+Phase 3 5개를 같은 백업/정확 복원 backend로 관리하고 Policy Tests와 양방향 중복 적용을 거부한다. 결함 이름·선택 테스트/기대 실패는 manifest가 원본이다. AI는 제품에 Apply하지 않으며 사용자도 최종 정상 상태가 `None`인지 확인한다.

임시 사본 host 검사 58건에는 각 새 결함의 Apply/중복 거부/정확 바이트 복원·중간 편집과 백업 보존·수동 병합 후 복구, 앵커 부재/중복·Policy 중복 거부·최종 None·제품 소스 지문 보존이 포함된다. 별도의 메모리 mutant metadata 분석은 각 결함의 구문/타입 오류/경고가 없음을 확인할 뿐 기대 NUnit 단언 실패를 실행하지 않는다. 통합 runner의 빈/null/누락/잘못된 JSON/비정상 종료는 기존 실패 기준을 유지한다.

순수 영역의 근사 숫자 타입(float/double/decimal 및 CLR 이름)과 현재 테마 이름 직접 의존도 정적 규칙/양성 오류 fixture에 추가했다. 기존 계층/asmdef·`?.`·시계/플랫폼·메타데이터 검사를 유지하고 새 예외는 만들지 않았다. [Step 8 기록/사용자 실행 절차](../../AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_03_Step08Validation.md)를 따른다. 실제 NUnit/GUI/픽셀/음성 확인은 Step 9이다.

### Phase 3 원본/배포 공급

`Assets/MorakMorak/Authoring/`의 DemoConfigurations·Themes·Selections·ThemeAssets를 역할별로 분류한다. 새 JSON을 기존 Configuration 폴더에 섞거나 검사 예외로 제외하지 않는다. 현재 실제 데모 구성 2개·Warm/Cool 테마 2개·Configured/Warm/Cool/Off 선택과 고정 프로필/그래프의 10개 entry를 내보냈다. 명시 선택의 테마 누락·선언 에셋의 카탈로그/의존 출처 누락·다른 에셋 소유자도 host 검사에서 실패한다.

고의 오류 JSON 6개는 `Fixtures/PresentationDemo/`에 격리되어 있으며 정상 Authoring/생성 패키지에 넣지 않는다. 테스트/감사는 임시 사본의 원본과 payload hash를 함께 맞춘 뒤 의미/참조 오류를 검출한다. 실제 정상 전체 원본과 8개 구성/선택 행렬은 DemoPresentationDataTests에서 같은 Runtime codec/loader로 읽도록 작성했다. 실제 NUnit 실행은 사용자 Step 9이다.

`Export-PresentationPackage.ps1`는 기존 프로필/그래프와 작성 데이터를 읽어 SHA256이 포함된 불변 `Generated/Presentation/package-<hash>/` 사본을 만들고, 모든 검사 성공 뒤 `current-package.txt`를 교체한다. 같은 입력의 재생성은 같은 패키지/바이트를 유지한다. 출력에 새 수동 registry를 만들지 않는다. `.asset`/png/wav의 provenance 사본은 `.bytes`로 복사하고 실제 Unity 객체는 별도 참조 카탈로그로 주입한다. 원본/생성 JSON을 이중 편집하지 않는다.

재현 명령은 `powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Export-PresentationPackage.ps1`이다. 이는 AI/GUI 백엔드용이며 사용자의 기본 수동 절차로 요구하지 않는다. 배포용 API는 파일/주입 TextAsset을 읽고 원본 AI 경로를 열지 않는다. 제작자 저장/내보내기 GUI는 Step 7에서 연결한다.

현재 패키지는 editor-demo 전용이다. 제품 게임/테마 발급이 없는 상태에서 product scope를 승인하지 않는다. 체크섬은 원본/생성물 일치 검사이며 서명이나 Unity 객체의 실제 바인딩/렌더링 증거가 아니다. host JSON 모델의 Unicode/정수·에셋 의미 한계는 Runtime codec/Core NUnit 및 Step 9 사용자 결과로 구분한다. 실제 파일 byte/문자/깊이·Unity 수명 검증의 코드와 테스트를 작성했지만 AI는 이를 실행하지 않는다.

Step 8의 사용자 기본 컴파일·389개 성공에 이어 20261127 결함 3종의 올바른 실패·상태 None·복원 후 389개 성공을 확인하여 Phase 1을 완료했다. [최종 증거](../../AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261127_01_Phase01Completion.md)를 따른다. 실제 NUnit 결과는 사용자 보고이며 AI의 정적 검사 결과와 구분한다. 이후 변경의 빌드·Test Runner 실행도 사용자가 수행한다.

C# 분석은 설치된 Unity 6000.3.5f2의 Mono Roslyn·.NET 4.8 참조와 NUnit 메타데이터를 사용한다. Windows PowerShell에서 분석 라이브러리를 구동하기 위해 설치된 Visual Studio의 System.Numerics.Vectors DLL도 읽으며 설치 경로가 다르면 `-UnityEditorPath`·`-VectorsAssemblyPath`로 지정한다. 의존성이 없으면 실패를 보고하며 통과로 숨기지 않는다. DLL 출력·컴파일러 프로세스·Unity·테스트 코드를 실행하지 않는 정적 타입 분석이다. 실제 Unity 컴파일·IL2CPP 검증을 뜻하지 않는다.

Scene 확인이 필요한 후속 작업에서는 사용자가 해당 Scene을 열고 Missing Script/참조 누락, 카메라·표현 연결, Build Profiles의 Scene 목록을 직접 확인한다. 대상 Scene·확인 항목·Console 오류·결과를 해당 작업 Task에 기록한다. 이 절차 안내는 Scene 검증 완료 증거가 아니다.

## Roadmap 02 Phase 2 상태/사실 모델 검증

Step 2의 GameplayStateTests/ProgressRecordModelTests/GameplayQueryTests는 Roadmap02Verification.json의 roadmap=2/phase=2/step=2로 등록한다. Test-Phase02Contracts는 Roadmap2Phase1PlannedCases와 Roadmap2Phase2PlannedCases를 분리하고 기존 1,198개 사용자 성공을 신규 실행으로 재분류하지 않는다. 이번 추가는 상태/사실 후보/기본 조회이며 제품 지원/명령/세션 게시가 아니다. 실제 NUnit은 미실행이고 Step 9 사용자 증거로 대조한다.

Test-Roadmap02InventoryTools.ps1을 19번째 통합 검사에 추가했다. 격리된 manifest/metadata stub으로 Phase 1 단독/Phase 1+2 집계와 잘못된 phase/누락/타입/roadmap/step·중복 suite의 종료 코드/입력 보존을 검증한다. fixture는 실제 C#/NUnit을 실행하지 않으며 전체 상태/계산의 동작 검증을 대신하지 않는다.

## Roadmap 02 Phase 2 정책 공급/수치 편집

현재 제품 구성은 Configuration/PrototypeGame.json 한 개이며 Policies/ProductGameRegistry.json의 game-0003과 같은 정책의 콘텐츠를 결합한다. 실제 지원은 여전히 빈 목록이다. Test-PrototypeGame.ps1을 20번째 통합 검사로 추가해 실제 registry/구성/정책과 정상·오류 CLI9건의 종료 코드/원본 보존을 검사한다. 정책 단독 도구와 C# validator/NUnit의 증거를 구분한다.

Step 3의 세 suite는 roadmap=2/phase=2/step=3으로 등록했다. 현재 Phase 2 정적 예정115개(73+42)·전체1,313개이며 실제 컴파일/Unit Test 실행은 미확인이다. 기존1,198개 성공을 수정된 codec/reader의 현재 실행 성공으로 취급하지 않는다. Unity GUI 절차/원본 보존·설정 변경과 실제 공급 대조는 Step 3 Task와 Step 9/17에서 확인한다.

프로필 v3의 새 제품 registry 발견 메타데이터 때문에 editor-demo snapshot을 명시 exporter로 갱신했다. 현재 pointer는 package-dbc6d8170cff8511이며 이전 package는 보관한다. 새 package는 원본 바이트/줄 끝을 .gitattributes로 보존한다. 제품 구성/정책을 editor-demo manifest로 승격하지 않았고 제품 TextAsset 공급은 Bootstrap의 명시 주입을 사용한다.

## Roadmap 02 프로토타입 정책

실제 정책 원본은 Assets/MorakMorak/Policies/PrototypePolicy.json이며 기존 Configuration 정의나 editor-demo package에 합치지 않는다. Test-PrototypePolicy는 기존 엄격 JSON/정확 수치 호스트 라이브러리를 재사용하고 Test-PrototypePolicyTools는 격리 사본의 정상/오류·종료 코드·필드 진단/원본 보존을 검증한다. 호스트 검증은 실제 Runtime parser/validator의 NUnit 실행을 대신하지 않는다.

Roadmap02Verification.json의 새 suite는 Test-Phase02Contracts의 Roadmap2Phase1PlannedCases로 집계하고 Phase 2는 Roadmap2Phase2PlannedCases로 별도 집계한다. 기존 Roadmap 01 Phase 1/2/3의 389/393/307개와 과거 사용자 1,089개 성공에 새 코드 성공을 합산하지 않는다. 실제 Unity 컴파일·EditMode 실행은 사용자 수행이다.

## Roadmap 02 Phase 2 탭/구매 전이

Step 4의 TapResourceTransitionTests/AutomationPurchaseTransitionTests를 roadmap=2/phase=2/step=4에 등록했다. 신규36개로 Phase 2 정적 예정151개·전체1,349개이며 실제 NUnit은 미실행이다. C#194개·asmdef7개의 구문/metadata 타입 검사를 수행한다. 통합 검사20개의 수는 유지한다. 순수 후보/기록 검증과 실제 세션 게시·실행 허가/피드백은 구분한다. 정책/구성/제품 registry와 데모 package 원본은 Step 4에서 변경하지 않는다.
## Roadmap 02 Phase 2 생산/시간 전이

Step 5의 AutomaticProductionTransitionTests/SessionTimeModelTests를 roadmap=2/phase=2/step=5로 등록했다. 신규42개로 현재 Phase 2 정적 예정193개·전체1,391개이며 실제 NUnit은 미실행이다. 현재 C#204개·asmdef7개이며 통합 검사20개를 유지한다. 영수증/부분 소비·그룹별 정확 생산·차단/정지/중단과 전체 후보 실패 보존을 다룬다. 상태/기록/시간의 실제 게시·시계·원시 UTC/오프라인 승인은 이 순수 계산의 증거와 구분한다.
## Roadmap 02 Phase 2 원자 GameSession

Step 6의 GameSessionTests/GameSessionTimeTests/ConfigurationAdmissionTests를 roadmap=2/phase=2/step=6에 등록했다. 신규36개로 현재 Phase 2 정적 예정229개·전체1,427개이며 실제 NUnit은 미실행이다. 현재 C#214개·asmdef7개·통합 검사20개를 유지한다. 기존 workspace의 공통 사전 검사/최종 dispatch, root/관측 경계·정산 실패 재시도·게시 전 공유 예산 실패·알림/재진입·중복/소유/수명을 다룬다. 기존 workspace/정의 재검사/시간 값 검사 소스의 변경 후 전체 실제 회귀는 Step 9에서 대조한다.
## Roadmap 02 Phase 2 시계/수명 어댑터

Step 7의 StopwatchClockSourceTests/GameSessionLifecycleTests/SessionLifecycleBindingTests를 roadmap=2/phase=2/step=7로 등록했다. 신규30개로 현재 Phase 2 정적 예정259개·전체1,457개이며 실제 NUnit은 미실행이다. 현재 C#227개·asmdef8개·통합 검사20개다. 동적으로 asmdef를 발견하는 기존 분석/참조 검사가 Bootstrap의 기존 계획 간선을 대조한다.

ValidationPolicy.sourceExceptions의 세 항목은 Infrastructure/StopwatchClockSource.cs에서 격리된 GetTimestamp/Frequency/UtcNow 읽기의 정확 line/token만 허용한다. ClockException/StaleException host fixture와 다른 계층의 DirectClock 실패 검사를 유지한다. SourceException은 실제 공급자 실행 성공 증거가 아니다. 테스트는 고정 reader/표본만 사용하며 실제 시계·Unity 수명/Scene 확인은 사용자 Step 9/17이다.
## Roadmap 02 Phase 2 제품 조립/지원

Step 8의 PrototypeProductCompositionTests/PrototypeProductControllerTests는 roadmap=2/phase=2/step=8이다. 신규26개로 현재 Phase 2 예정285개·전체1,483개이며 실제 NUnit은 미실행이다. C#236개·asmdef8개·통합 검사20개를 유지한다. Bootstrap의 기존 계획 참조와 Test→Bootstrap 실제/설계 간선을 대조한다.

Test-FeatureConfiguration은 제한된 C# literal 형식의 product revision2/5개 등록과 preview revision1/빈 목록을 명시 검토한 패턴으로 검사한다. 버전·ID·중복·구현 키/형식 변경은 ProductSupportStaticReviewRequired다. Test-FeaturePreparationTools의 고의 revision 변경 실패를 유지한다. 이 정적 패턴은 실제 핸들러 실행의 증거가 아니다.

Test-PrototypeGame은 Assets/MorakMorak/Policies/IdentifierProfile.json과 canonical AI profile의 LF 정규화 일치를 검사한다. CLI fixture는 기존9개에 stale 사본1개를 추가한10개다. 원본/사본 수정은 Editor의 Refresh Runtime Identifier Profile로 수행하며 현재 사본 일치 검증은 AI가 정적으로 처리한다. editor-demo package는 재생성하지 않는다.

기존 미지원 평가 테스트는 명시 빈 preview fixture로 바꾸고 AllowUnimplementedOn mutation의 대상 메서드도 그 이름으로 유지했다. 과거1,198개 사용자 성공을 변경된 loader/workspace/지원·테스트 fixture의 현재 성공으로 재사용하지 않는다. 실제 제품 조립 NUnit/컴파일은 Step 9 사용자 근거로 대조한다.
## Roadmap 02 Phase 2 통합 회귀/첫 사용자 실행 대기

Step 9의 PrototypeGrowthIntegrationTests/PrototypeDomainFailureIntegrationTests를 roadmap=2/phase=2/step=9에 등록했다. 신규11개로 현재 Phase 2 예정296개·전체1,494개이며 실제 NUnit은 미실행이다. C#239개·asmdef8개·통합 검사20개다. 5/6/38.5/164.5초/잔액8, 단독10초의10/50/200 지급은 독립 고정 기대값이며 metadata 목록이 이를 실행 성공으로 만들지 않는다.

Step 9 감사는 9-1/9-2 준비 완료와 9-3 사용자 대기를 별도 상태로 기록한다. 실제 Unity 버전·컴파일/Console·전체 발견/실행/성공/실패/건너뜀·XML 또는 사용자 원문, 정책 편집 GUI/Scene 연결 근거가 없으면 Step 9 전체를 완료하지 않는다. 사용자는 CLI를 실행할 필요가 없다. 실제 결과 수신 후 AI가 XML/현재 소스 지문·정적 결과를 대조하고 오류를 수정한다.
## Roadmap 02 Phase 2 Step 10 T1 Player UI

PlayerPointerModel/PlayerLayout/PlayerGameplayController의 3개 suite를 roadmap2/phase2/step10으로 등록했다. 신규45개, Phase2 예정341개, 전체 예정1,539개이며 실제 NUnit 실행 개수가 아니다. 현재 C#247개/asmdef8개이고 새 참조 간선은 없다. Step 9 사용자1,494개 성공은 이전 소스 증거다. Unity/Emit/컴파일러/빌드/Test Runner/Scene 작업은 AI가 수행하지 않는다. 실제 UIDocument/PlayerGameplayHost 연결·화면/포인터/구매/스크롤/수명 확인은 Step 10 기록의 사용자 절차와 실행 결과로 대조한다.

## 20261202 authored Player UI

PlayerGameplay.uxml/uss are the authored product UI. Runtime adapters only query/bind existing elements; missing roles fail without a generated fallback. Current planned inventory is 1,544 (Step10 50, Phase2 346), C#247/asmdef8. Actual Unity import/UI/NUnit remains pending. The current scoped audit is AI/90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Evidence.json; the 20261201 Step10 source fingerprints/counts are historical.

20261202 captured Player input fix: 5 actual Editor-panel pointer/capture regression cases authored in PlayerGameplayControllerTests. Current planned total1,549 / Phase2 351 / Step10 55; not executed by AI. The captured target must receive Move/Up/Cancel directly on Unity6000.3. Runtime UI remains authored UXML/USS, with no tree generation.

20261202 scroll capture followup: reported failing next-tap case now covers viewport/contentContainer separately; action-matched capture-out and stable target-only callbacks. Current planned inventory1,553 / Phase2 355 / Step10 59; actual user rerun pending. Existing1,549 aggregate is prior-source evidence.

20261202 purchase-budget fix: validator-instance/request-budget/exact-immutable-pair memoization removes repeated successful validation work without increasing/resetting the1024 limit. GameplayValidationMemoTests and actual-panel staggered purchases add5 authored cases. Current source248/asmdef8, planned total1,558 / Phase2 360 / Step10 64. NUnit and Play rerun pending.

20261202 unified automation cycle: first ownership starts one cycle per kind, additional purchases retain its progress and increase quantity for the next shared completion. Multiple cycles for one kind are rejected. Expanded purchase/state cases and product-session boundary cases add6 planned tests: total1,564 / Phase2 366 / Step10 64, C#248/asmdef8. Earlier source counts are historical. Actual Unity compilation, NUnit and Play verification remain pending.

20261202 Step11 T2 external CC0 media: `Test-PlayerThemeMedia.ps1` adds archive/member byte equality, two PNG/Ogg header/import metadata and theme/catalog source mapping checks. The aggregate now runs21 checks. PlayerThemeMediaTests adds12 planned cases: total1576 / Phase2 378 / Step11 12, C#251/asmdef8. Actual import/compile/EditMode/image/audio is user verification. Source ZIPs, licenses and unchanged-file hashes are preserved under Tools/AssetSources/Kenney and Assets/MorakMorak/Art/ThemeMedia.

20261202 Step12 design: `Test-ThemeSchemaV2Design.ps1` adds the22nd aggregate check. It compares48 synthetic descriptor/operation examples,30 boundary probes and8 compatibility combinations with independent golden expectations; Mono.Cecil reads17 installed Unity metadata types without executing Unity APIs. Four raw codec and two raw-byte save/export fixtures are deferred to Step13 production tests. These86 host design cases are not NUnit or proof of production v2 support. No product sources/assets changed; C#252/asmdef8 and planned NUnit1576 remain unchanged. Profile: AI/00_Project/THEME_SCHEMA_V2.json; contract: AI/00_Project/ThemeSchemaV2.md.

## 20261202 Step13 versioned theme supply

v1/v2 production readers, catalog2 and package2 verification, detached Theme Documents authoring, raw UTF-8 preservation and explicit new-target exports are implemented. Samples use Assets/MorakMorak/Art/ThemeMediaV2. Existing PowerShell presentation discovery/export remains a v1-only compatibility tool; use the new Editor window/C# exporter for package2, outside Generated/Authoring legacy discovery roots. ThemeSchemaV2Design remains an independent design model, not a runtime execution check. New NUnit suites are inventoried under roadmap2/phase2/step13; actual Unity compilation/tests/GUI/v2 media verification are user work. Test assemblies explicitly reference the Editor validators/exporter. No runtime visual-tree creation or Scene edits were introduced.

## Roadmap 02 Phase 2 mutation backend

`Roadmap02Phase02Mutations.json`에는 현재 게임 실험 7개와 공통 장식 Current 손실 1개, 총 8개가 등록돼 있다.실제적용/실패검출은준비완료후Step17사용자절차다.새항목은`id/path/sourceSha256/from/to/test/expected`를필수로사용하고선택`caseSelector`를허용한다.CLI와metadata분석은`FeatureMutation.Manifest.ps1`의같은strictJSON/허용runtime경로/원본hash/유일anchor규칙을소비한다.GUI의상태/목록재읽기·편집충돌차단/timeout PID보존과실제조작의검증범위는[GUI연결기록](../../AI/90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을따른다.원본byte/BOM/EOL을복원하고중간편집·손상백업이면덮어쓰지않는다.`Inspect`는None/활성source상태와복원차단을읽기전용으로표시한다.

기존GUI는CLI Inspect의SchemaVersion1/Mutations와상태를사용하며별도manifest/고정개수/ID목록을읽지않는다.GUI는 legacy 8개와 새 8개를 자동 표시하며지금새ID를적용할필요는없다.격리host검증은기존`Test-FeaturePreparationTools.ps1`에연결한`FeatureMutation.BackendFixtures.ps1`이수행한다.검증fixture는임시목록에만synthetic ID를등록하고실제C#은주석만메모리에서바인딩한다.AI는실제품source에Apply하지않고사용자는준비후Step17의GUI절차를따른다.[구현/검증](../../AI/90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을참조한다.

등록항목사본검사는`FeatureMutation.RegisteredFixtures.ps1`이담당한다.기본은사본적용/복원,`-MetadataOnly`는메모리type검사다.`-MutationFilter "id1,id2"`로변경된항목만선택하고기존근거는재사용한다.Phase02Contracts도같은공유목록의sourcepin/anchor/테스트등록을검증한다.[구매3개준비](../../AI/90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)의예측실패와실제NUnit미실행을구분한다.

[생산 경계·게시 원자성 2개 준비](../../AI/90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md): 신규 항목만 MutationFilter로 사본 8개·메모리 분석 2개를 검증했다. 기존 3개는 지문 일치로 근거를 재사용하며 실제 NUnit 검출은 Step17이다.

[게임 실험 7개 준비 index](../../AI/90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md): 기능 차단/중복 명령 신규 2개는 사본 8개·메모리 분석 2개 성공. 기존 5개는 지문 일치로 근거를 재사용한다. 다음16-9, 실제 NUnit 검출은Step17이다.

[장식 Current 손실 실험 준비](../../AI/90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md): 신규1개 사본4개·메모리 분석1개 성공, 기존 게임7개는 지문 일치로 근거 재사용. 확정8개 모두 준비 완료이며 실제 NUnit 검출은Step17이다. 최종 인계는16-10이다.

## Roadmap 02 Phase 3 final sensitivity preparation

[Phase3 pinned 목록](Roadmap02Phase03Mutations.json)을 기존 `MorakMorak > Feature Tests > Mutation Tools` 창에 연결한다. Presentation 메뉴가 여는 창도 같다. 검증된 동적 목록에 legacy8+Phase2 8+Phase3 2가 표시되며 새 ID는 `P3SafeAreaYOrigin`, `P3ObservationCadenceBypass`다. 새 GUI/별도 변이 프레임워크는 없다.

Phase3 목록은 schemaVersion1/roadmap2/phase3·P3 ID·sourceSha256·유일 from 앵커를 요구한다. 대상은 Runtime의 Bootstrap/PlayerGameplayHost.cs와 Presentation/PlayerObservationSession.cs 두 파일뿐이며 Phase2/P2 허용 경로와 분리한다. `Phase3ManifestPath`는 격리 fixture용 상대 경로 override이며 경로 탈출/재분석 지점 차단을 유지한다.

안전영역 선택 테스트는 `PlayerSafeAreaTests.HostFrame_FlipsPhysicalYThenProjectsOnceAndAppliesParentCoordinates`다. 비대칭 safeRect(40,120,1280,2100),screen1440x2400에서 정상 입력점은(40,180)/(1320,2280),localRect는(5,35,320,525)다. Y 뒤집기를 생략한 mutant는 첫 점(40,120)이 기대(40,180)과 달라 단언 실패가 예상된다.

관측 선택 테스트는 `PlayerObservationSessionTests.FixedClock_EmitsAtMostOncePerSecondAndNeverCatchesUp`다. 시각0/0/0.999의 세 호출에서 정상 Attempts1,간격검사 우회 mutant는 Attempts3으로 단언 실패가 예상된다. 게임시계/게임상태는 관측 때문에 변경되면 안 된다.

실제 실행은 사용자 Step10-3이다. 기본OFF·정상코드의 컴파일/두 선택 테스트 성공을 먼저 확인하고, 한 결함씩 적용→컴파일 성공→지정 단언 실패→원본 복원→같은 테스트 성공을 확인한다. 테스트 이름/기대 실패는 GUI에서 복사한다. 컴파일/setup 오류·0개/skip은 검출이 아니다. 각 실패 원문과 복원 후 성공을 보고하면 되며 AI는 실제품에 Apply하거나 Unity/TestRunner를 실행하지 않는다.

정적 확인은 기존 `FeatureMutation.BackendFixtures.ps1`·`FeatureMutation.RegisteredFixtures.ps1 -MutationFilter P3SafeAreaYOrigin,P3ObservationCadenceBypass`를 재사용한다. MetadataOnly는 in-memory 타입분석이며 정상 기준선 경고와 정확히 비교해 새 경고를 거부한다. 기존 경고를 숨기거나0개로 보고하지 않는다. 사본 적용/복원·metadata 통과는 실제 NUnit 검출이 아니다. 최종 전체 회귀·원본/검증APK 대응은 Step10-4이며 이 준비에 Scene·빌드·AVD/Logcat 작업은 필요하지 않다.
