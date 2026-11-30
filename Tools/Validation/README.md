# 정적 검증 도구

이 폴더의 도구는 Windows PowerShell 5.1과 내장 .NET으로 실행한다. Unity Editor·컴파일러·빌드·Test Runner를 실행하지 않는다. Scene 내용·Scene 메타데이터·Scene 템플릿·빌드 Scene 목록은 읽거나 수정하지 않는다.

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

종료 코드 0은 실행한 검사 범위의 성공, 1은 발견 사항 또는 도구 실패이다. `KnownFindingsOnly`도 종료 코드 1이며 전체 통과가 아니다. 알려진 문제를 이유로 검사를 생략하지 않는다. 기존 결과와 현재 발견을 구분하고, 등록된 발견이 사라지면 검토 후 등록을 갱신한다.

## 검사 구성

| 검사 | 범위 |
|---|---|
| Test-StaticProject.ps1 | 필수 문서·Feature 필수 섹션·전체 inline 상대 링크·필수 JSON·실제 제품 asmdef/asmref·C# 소스 규칙 |
| Test-ProjectBaseline.ps1 | manifest/lock·비 Scene meta/GUID·직렬화 에셋 참조·입력 액션 |
| Test-RuleDocuments.ps1 | 실제 Rules·Memory의 필수 섹션·링크·미완성 안내문 |
| Test-Architecture.ps1 | 설계 System/어셈블리 그래프·순환·참조 방향·Feature 소유 |
| Test-NumericPolicy.ps1 | 정확 수치·저장 숫자·표시의 고정 입력 호스트 참조 모델 |
| Test-TimePolicy.ps1 | 시간 경계·수명·원장 보존의 고정 입력 호스트 참조 모델 |
| Test-IdentifierPolicy.ps1 | 4자리 ID·분류·참조·게임별 저장 키·호환 계획의 호스트 참조 모델 |
| Test-FeatureGraph.ps1 | 실제 FeatureDependencies.json·전체 등록 노드·문서 부모/추가/기반 대응·중복/참조/순환·결정적 순서/경로 비용 검사 |
| Test-FeatureGraphTools.ps1 | 임시 정상/오류 그래프의 CLI 진단/종료 코드·문서 불일치 검출·예산 경계·입력 보존 검사; 제품 C#/NUnit 실행 아님 |
| Test-FeatureConfiguration.ps1 | 실제 Configuration 폴더의 구성 JSON 발견·엄격 구문/중복 키·필드/ID/참조/기반·현재 제품 빈 지원의 정적 확인 |
| Test-PrototypePolicy.ps1 | 별도 Policies/PrototypePolicy.json의 schema/정확 수치·ID/참조·입력/레이아웃 교차 조건 검사. 게임 구성/지원 활성화 아님 |
| Test-PrototypePolicyTools.ps1 | 임시 정상/오류 정책의 CLI 종료 코드·필드 진단·원본 보존. 실제 C#/NUnit 실행 아님 |
| Test-PresentationPackage.ps1 | Authoring 입력 분류·현재/보관 배포 사본·원본/산출물 SHA256·추가/누락/미반영·host JSON 검사 |
| Test-Phase02Contracts.ps1 | Roslyn AST의 NUnit 메서드/사례와 계약/결함 대응·Phase 1 회귀 목록·활성 결함 상태 확인 |
| Test-FeaturePreparationTools.ps1 | 임시 구성의 정상/오류 CLI와 임시 소스의 결함 적용/정확 복원·재적용/중간 편집 거부 검사 |
| Test-CSharpAnalysis.ps1 | 설치된 분석 라이브러리와 참조 DLL 메타데이터로 실제 C# 구문·타입/참조 진단; DLL 생성·컴파일러 실행·NUnit 실행 없음 |
| Test-ValidationTools.ps1 | 임시 정상/오류 프로젝트 fixture를 이용한 검사기 자체 테스트 |

개별 실행은 위 파일을 `-File Tools/Validation/<파일명>`으로 지정한다. 자체 테스트만 실행할 수 있다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-ValidationTools.ps1
```

## 판정과 범위

[검사 정책](ValidationPolicy.json)은 검사할 파일·필수 섹션·소스 규칙을 관리한다. Feature 템플릿의 마지막 작성 안내 섹션은 제품 동작 섹션이 아니므로 제외한다. 실제 Rules·System 섹션 검사는 기존 전용 도구가 수행한다. [기존 발견 목록](KnownFindings.json)은 정확한 상대 경로·GUID·후속 책임을 기록하며 오류를 무시하는 허용 목록이 아니다.

제품 C#·실제 asmdef·콘텐츠 정의가 아직 없으면 미존재/미구현을 명시한다. 설계 그래프와 정책 fixture 통과를 제품 구현·콘텐츠 검증 완료로 확대하지 않는다. 외부/패키지 소스는 변경하거나 정적 소스 규칙을 강제하지 않는다. 제품 소스 범위는 `Assets/MorakMorak`이며 실제 asmdef는 설계 참조와 일치해야 한다. 새 패키지 어셈블리 참조는 설계 결정을 먼저 갱신한다.

소스 검사는 주석/문자열을 가리는 제한된 어휘 검사이다. `?.`, 직접 시각 접근, 순수 영역의 플랫폼 참조·근사 수치 변환·테마 문자열을 검출한다. 타입 추론·별칭·문자열 보간의 실행 식·모든 손실 변환을 증명하지 않으므로 코드 리뷰와 사용자 컴파일 결과가 필요하다. 허용 예외는 정책의 sourceExceptions에 정확한 파일·규칙·줄·토큰·사유를 등록한다. 일치하지 않는 예외는 실패하며 현재 예외는 없다.

GUID 해석은 해당 식별자의 존재만 확인한다. fileID·타입·렌더링 호환·실제 실행 성공을 뜻하지 않는다. 상대 링크는 inline 목적지만 검사하며 앵커·reference-style 링크·외부 URL은 해석하지 않는다. JSON 검사는 구문과 대상별 제한된 구조 검사이며 정책별 계약은 각 전용 검사 결과를 함께 확인한다.

기능 그래프의 구현 원본은 [FeatureDependencies.json](../../Assets/MorakMorak/Configuration/FeatureDependencies.json) 하나이고 노드는 기존 식별자 프로필의 featureRegistry에서 가져온다. graphSchema/graphRevision은 게임 정의/저장 schema와 별개이다. 기본 그래프 검사는 실제 원본과 Architecture의 부모·추가·기반 관계를 대조한다. `-GraphPath`/`-ProfilePath`와 `-StructureOnly`는 격리 fixture에만 사용하며 결과의 DocumentationCompared와 Scope를 확인한다. fixture 성공을 실제 데이터 대조 성공으로 대신하지 않는다. 이 호스트 도구는 PowerShell의 JSON 변환을 사용하며 엄격한 제품 JSON 토큰 파서나 C# 판정기 실행이 아니다.

## Phase 2 구성·테스트·결함 검증

사용자의 수동 결함 작업은 **Unity GUI 우선**이다. `MorakMorak > Feature Tests > Mutation Tools`에서 상태 확인·3종 중 하나 적용·원본 복원을 클릭한다. 테스트 이름/기대 실패와 작업 결과를 복사할 수 있다. 이 창은 기존 PowerShell 백엔드를 숨겨진 프로세스로 사용하며 Unity/Test Runner를 자동 실행하지 않는다. 아래 CLI는 백엔드/자동화 참고이며 사람이 직접 입력할 필요는 없다. 현재 GUI 변경의 사용자 확인 상태는 [Step 9 후속 기록](../../AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_12_Step09EditorUsability.md)을 따른다.

통합 실행은 18종 검사이다. 자식 검사는 JSON 객체와 `Errors` 배열을 반환해야 한다. 빈 출력/null/배열/필수 오류 배열 누락/비정상 종료·누락 스크립트는 신규 도구 실패이며 종료 코드 0으로 숨기지 않는다.

구성 검사는 `Assets/MorakMorak/Configuration`의 하위 `.json`을 실제로 발견하고 고정 그래프 파일만 제외한다. 현재 제품 구성은 0개여서 `NoProductDefinitions`를 보고한다. 제품 구성은 이 검사 루트에 두며, 외부의 작성 중 파일은 다음처럼 명시적으로 검사한다. `DefinitionPath`는 프로젝트 안의 JSON만 허용한다.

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

통합 검사는 현재 **18종**이며 `PresentationTools`를 포함한다. `Test-PresentationTools.ps1`은 실제 입력/패키지를 검증된 `.utmp` 사본으로 복사해 정상·의도된 오류, 분류/전체성·원본/payload hash·schema/역할/ID·에셋 출처/종류와 진단 경로를 검사한다. sprite/audio 선언의 provenance가 각각 png/wav인지도 확인한다. 파일 확장자/hash·GUID 존재는 실제 Unity 객체 타입/디코딩/렌더링 성공의 증거가 아니다. 이 검사는 native 에셋/Scene을 생성하거나 실행하지 않는다.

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

## Roadmap 02 프로토타입 정책

실제 정책 원본은 Assets/MorakMorak/Policies/PrototypePolicy.json이며 기존 Configuration 정의나 editor-demo package에 합치지 않는다. Test-PrototypePolicy는 기존 엄격 JSON/정확 수치 호스트 라이브러리를 재사용하고 Test-PrototypePolicyTools는 격리 사본의 정상/오류·종료 코드·필드 진단/원본 보존을 검증한다. 호스트 검증은 실제 Runtime parser/validator의 NUnit 실행을 대신하지 않는다.

Roadmap02Verification.json의 새 suite는 Test-Phase02Contracts의 Roadmap2Phase1PlannedCases로 별도 집계한다. 기존 Roadmap 01 Phase 1/2/3의 389/393/307개와 과거 사용자 1,089개 성공에 새 코드 성공을 합산하지 않는다. 실제 Unity 컴파일·EditMode 실행은 사용자 수행이다.
