# 정적 검증 도구

이 폴더의 도구는 Windows PowerShell 5.1과 내장 .NET으로 실행한다. Unity Editor·컴파일러·빌드·Test Runner를 실행하지 않는다. Scene 내용·Scene 메타데이터·Scene 템플릿·빌드 Scene 목록은 읽거나 수정하지 않는다.

## 통합 실행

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

통합 실행은 14종 검사이다. 자식 검사는 JSON 객체와 `Errors` 배열을 반환해야 한다. 빈 출력/null/배열/필수 오류 배열 누락/비정상 종료·누락 스크립트는 신규 도구 실패이며 종료 코드 0으로 숨기지 않는다.

구성 검사는 `Assets/MorakMorak/Configuration`의 하위 `.json`을 실제로 발견하고 고정 그래프 파일만 제외한다. 현재 제품 구성은 0개여서 `NoProductDefinitions`를 보고한다. 제품 구성은 이 검사 루트에 두며, 외부의 작성 중 파일은 다음처럼 명시적으로 검사한다. `DefinitionPath`는 프로젝트 안의 JSON만 허용한다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-FeatureConfiguration.ps1 -DefinitionPath .utmp/authoring-example.json
```

호스트 검사와 Runtime codec/Core의 책임을 구분한다. 호스트는 UTF-8·JSON 구조/깊이/길이·중복 키·schema/필드·기반 Off·ID/중복/콘텐츠 참조를 검사한다. 실제 제품 지원 소스의 현재 명시적 빈 등록만 제한된 정적 패턴으로 확인하며 지원 revision/등록 코드가 바뀌면 `ProductSupportStaticReviewRequired`로 실패해 검사기 확장을 요구한다. 이 패턴 검사는 임의 C# 실행이나 지원 핸들러 연결의 자동 증명이 아니다. 전체 Unicode/정수 토큰/항목 역할/평가·IO 내구성은 기존 Core/codec NUnit와 사용자 결과로 확인한다. 정의가 없음·fixture 성공을 제품 콘텐츠 검증 완료로 보고하지 않는다.

[Phase02Verification.json](Phase02Verification.json)은 12개 테스트 파일의 계약과 3개 결함의 대상/앵커/선택 테스트/기대 실패를 연결한다. 테스트 수는 구문 트리의 Test/TestCase 속성과 검토한 네 TestCaseSource(정책 JSON 3개·64개 진리표)에서 정적으로 계산한다. 모르는 provider/사라진 suite/결함 앵커·메서드는 실패한다. 이 집계는 실제 NUnit 발견·실행·통과 수나 커버리지 비율이 아니다.

`Invoke-FeatureMutation.ps1`의 기본 동작은 Inspect이다. **Apply/Restore는 Step 9에서 사용자가 명시적으로 실행**하며 AI는 실제 제품 소스에 적용하지 않는다. 도구 자체 검사는 `.utmp` 아래 임시 사본에서만 적용/복원을 수행한다. 기존 Policy Tests 메뉴와 분리하며 동시에 사용하지 않는다. 이 도구는 Unity/컴파일/테스트를 시작하지 않는다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-FeatureMutation.ps1 -Mode Inspect
```

사용자 절차·테스트별 기대값과 증거는 [Step 8 작업 기록](../../AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_10_Step08VerificationIntegration.md)에 둔다. Apply는 백업을 먼저 CreateNew로 저장하고 앵커가 유일한 소스 하나만 변경한다. 활성 백업이 있으면 재적용을 거부한다. Restore는 현재 바이트가 백업의 변형/원본과 같을 때만 정확한 원본 바이트로 복원하고 확인 후 백업을 지운다. 중간 사용자 편집/손상 백업은 덮어쓰지 않으며 복구 자료를 남긴다. 중단 후 자동 복원/자동 적용하지 않는다. 플레이 중/Unity 컴파일 중/다른 소스 편집과 겹치지 않게 사용자가 통제해야 한다.

## 사용자 확인 경계

Step 8의 사용자 기본 컴파일·389개 성공에 이어 20261127 결함 3종의 올바른 실패·상태 None·복원 후 389개 성공을 확인하여 Phase 1을 완료했다. [최종 증거](../../AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261127_01_Phase01Completion.md)를 따른다. 실제 NUnit 결과는 사용자 보고이며 AI의 정적 검사 결과와 구분한다. 이후 변경의 빌드·Test Runner 실행도 사용자가 수행한다.

C# 분석은 설치된 Unity 6000.3.5f2의 Mono Roslyn·.NET 4.8 참조와 NUnit 메타데이터를 사용한다. Windows PowerShell에서 분석 라이브러리를 구동하기 위해 설치된 Visual Studio의 System.Numerics.Vectors DLL도 읽으며 설치 경로가 다르면 `-UnityEditorPath`·`-VectorsAssemblyPath`로 지정한다. 의존성이 없으면 실패를 보고하며 통과로 숨기지 않는다. DLL 출력·컴파일러 프로세스·Unity·테스트 코드를 실행하지 않는 정적 타입 분석이다. 실제 Unity 컴파일·IL2CPP 검증을 뜻하지 않는다.

Scene 확인이 필요한 후속 작업에서는 사용자가 해당 Scene을 열고 Missing Script/참조 누락, 카메라·표현 연결, Build Profiles의 Scene 목록을 직접 확인한다. 대상 Scene·확인 항목·Console 오류·결과를 해당 작업 Task에 기록한다. 이 절차 안내는 Scene 검증 완료 증거가 아니다.
