# 작업 정보

## 작업명

Roadmap 01 · Phase 2 · Step 2 기능 정의·지원·구성 값 계약과 입력 검증

## 작업 일자

20261127

## 작업 담당자

Codex — 구현·NUnit 작성·정적 분석·완료 범위 대조. 사용자 — 실제 Unity 컴파일·EditMode 실행 결과 확인.

## 상태

완료 — Step 2의 값 계약·명시적 지원 출처·입력 검증·정상/오류 NUnit 작성과 정적 분석 범위. 실제 Unity 컴파일·NUnit 실행은 미확인이고 계획 Step 9에서 결과를 확인한다. Step 3~10·Phase 2 전체 완료를 뜻하지 않는다.

# 작업 목적

기능 등록·제작자 요청값·구현 지원·항목 요구를 분리하고, 오류가 있는 후보가 부분 스냅샷으로 노출되지 않도록 한다. Step 1에서 확정한 기본값·schema 1·보존 계약을 코드에 표현한다.

# 작업 대상

GameConfiguration의 기능 구성 값/검증 부분과 FeatureAvailability의 입력/진단 계약. `Assets/MorakMorak/Runtime/Contracts`, `Runtime/Core`, `Tests/EditMode`에 C# 14개와 각 비 Scene meta를 추가했다. 기존 asmdef 7개를 그대로 사용한다.

# 작업 전 상태

Step 1은 완료, Step 2~10은 대기였다. 기존 정책 C# 18개·제품 파일 59개와 이전 문서 수정/Step 1 증거, 미추적 `기록.txt`를 보존했다. 실제 기능 레지스트리 원본은 IDENTIFIER_POLICY.json의 30개 대응이지만 기능 구성 스냅샷·구조 검증 코드는 없었다. 신규 구현이다.

# 조사 내용

- 실행 계획 Step 2, Step 1 정책, GameConfiguration·FeatureAvailability·FeatureConfiguration·ID 정책·코딩/구현/검증 규칙을 확인했다.
- 기존 IdentifierCatalog는 ID/테마/콘텐츠 분류를 복사하고 IdentifierPolicy는 최소 정의·문법·종류를 검증한다. 두 기존 타입과 기존 NUnit 389개의 소스/fixture를 수정하지 않고 재사용했다.
- 기존 FixtureJson은 테스트 데이터 전용이다. 제품 JSON 파서로 복사하거나 파일 입출력/엄격 JSON 파싱 완료로 표시하지 않았다.
- 기존 조립 지점/실제 게임 핸들러·조건 판정·전체 기능 판정/적용 경계가 없으므로 제품 지원 목록을 비워 두어야 한다.

# 작업 내용

## 세분화한 Step과 결과

| Step | 작업 | 결과 |
|---|---|---|
| 2-1 | 원본 레지스트리와 ID 정책 재사용 | FeatureCatalog가 파싱 완료 프로필에서 ID/문서명·기반 역할과 IdentifierCatalog를 함께 생성; 별도 ID 대응표 없음 |
| 2-2 | 불변 값/결과·진단/revision 계약 | Contracts 9개 타입 파일: 정의·선택·지원·항목·구성/평가 revision·스냅샷·진단·성공/실패 결과 |
| 2-3 | 구성/지원/항목의 구조 검증 | Core 4개 파일: 파싱 완료 값 읽기·카탈로그·구성 검증·명시적 제품 지원 출처 |
| 2-4 | 정상/오류/보존 NUnit 작성 | FeatureConfigurationTests 1개, 원본 프로필을 읽는 92개 예정 사례 |
| 2-5 | 정적 검증·회귀 영향·완료/수동 경계 기록 | 기존 59개 파일 지문 보존, C# 32개/asmdef 7개 정적 타입 분석, 통합 검사·작업 상태 갱신 |

Step 2의 네 구현 항목과 정적/기록 작업을 위 다섯 단위로 나누어 완료했다.

## 코드와 계약 대응

| 파일/타입 | 구현 책임 |
|---|---|
| [FeatureCatalog](../../../../../Assets/MorakMorak/Runtime/Core/FeatureCatalog.cs) | 기존 프로필 schema/ID/문서 대응·중복·기반 존재 검사, Ordinal 읽기 전용 레지스트리와 ID 정책 공급 |
| [FeatureConfigurationValidator](../../../../../Assets/MorakMorak/Runtime/Core/FeatureConfigurationValidator.cs) | 기존 v1 필드·bool·버전·ID·지원·콘텐츠/항목 참조 검사, 누락 기본값/출처 보존과 후보 생성 |
| [FeatureInputReader](../../../../../Assets/MorakMorak/Runtime/Core/FeatureInputReader.cs) | 정확한 필드 대소문자·필수/미정 필드·배열/정수 타입과 위치를 포함한 실패 전달. JSON 문자열 파서는 아님 |
| [ImplementedFeatureRegistry](../../../../../Assets/MorakMorak/Runtime/Core/ImplementedFeatureRegistry.cs) | 제품 supportRevision 1의 명시적 빈 목록. 수치·시간 정책을 Resource/AutomaticProduction/Conditions 지원으로 등록하지 않음 |
| [FeatureConfigurationSnapshot](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureConfigurationSnapshot.cs) | 분리된 구성/체크/지원/항목/콘텐츠 참조의 읽기 전용 복사. 요청값의 원본 존재 여부를 유지 |
| [FeatureSelection](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureSelection.cs) | 요청값·명시 여부·구현 지원·자체 요건 차단을 분리. 전체 의존성/실행 허용 bool을 제공하지 않음 |
| [FeatureSupportInput](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureSupportInput.cs) | 조립자가 제공하는 명시적 featureId/implementationKey와 제품/테스트 문맥. 문자열만으로 실제 연결을 자동 증명하지 않음 |
| [FeatureItemRequirement](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureItemRequirement.cs) | 소유 기능·콘텐츠 ID 또는 고정 통계 영역·추가 요구의 별도 값. 실제 항목 사용 가능 판정은 Step 5 |
| [FeatureRevisionStamp](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureRevisionStamp.cs), [FeatureEvaluationStamp](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureEvaluationStamp.cs) | 게임·schema·구성/그래프/지원/정책 revision과 평가 Scope/번호 분리. 평가 발급/낡은 결과 거부는 후속 Step |
| [FeatureDiagnostic](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureDiagnostic.cs), [FeatureValidationResult](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureValidationResult.cs) | 첫 오류 코드·필드·대상·원인/경로·확인 가능한 revision, 오류 시 후보 없음 |

FeatureDefinition은 ID/문서명/기반 분류의 불변 값이다. 유효 입력에서는 컬렉션과 하위 참조를 복사하며 가변 원본을 노출하지 않는다. 입력 DTO는 실패를 값 결과로 전달하기 위해 null 등 잘못된 입력을 담을 수 있지만 유효 스냅샷으로 변환되기 전에 검사한다.

## 정상/오류와 보존 사례

[NUnit 소스](../../../../../Assets/MorakMorak/Tests/EditMode/FeatureConfigurationTests.cs)의 16개 일반 Test와 76개 TestCase, 총 92개 예정 사례를 정적으로 집계했다. 실제 Test Runner 발견/실행 수가 아니다.

| 계약 | 주요 사례·독립 기대 결과 |
|---|---|
| 기존 대응/기반 | 실제 30개 프로필, Resource ID/문서명·필수 기반 2개; 잘못된 ID/중복 ID·문서명·기반 누락·프로필 schema 거부 |
| 최소/전체 | 빈 featureFlags에서는 기반 On·선택 Off와 Default 출처. 30개 모두 On인 구성도 정상이고 미구현 차단·명시값 유지 |
| 기본값/신규 추가 | 미설정과 명시적 Off 출처 차이, 임시 프로필의 신규 선택 기능은 기본 Off이고 기존 명시적 On 유지. 원본 레지스트리 파일은 수정하지 않음 |
| 형식/참조 | 필수 필드 누락·null/타입·잘못된 버전·공백/대문자/잘못된 ID·미등록/중복 선택·미정 필드·대소문자 무시 입력 맵 거부 |
| Off 구조 검사 | 기능 Off에서도 잘못된 콘텐츠 참조/종류/중복 ID/참조는 오류. 대상 automation ID와 원인 resource ID·필드 위치 검사 |
| 지원 | 제품 빈 목록·격리된 명시적 대역·미등록/중복/누락 목록·빈 구현 표식·null 항목·잘못된 revision 검사 |
| 항목 | 콘텐츠 대상과 탭 통계 영역의 별도 요구, 없는 소유/요구/콘텐츠·잘못된 영역/키·중복 항목/요구·null 목록/항목 검사 |
| 불변/실패 | 입력 프로필/정의/참조/지원/항목 컬렉션 변경과 반환 컬렉션 쓰기 시도에도 캡처 값 유지. 실패 시 원본 보존·후보 null |
| revision/진단 | 1·int.MaxValue 수용, 범위/타입 오류 거부. 오류의 확인된 게임/revision·대상/원인·복사된 경로와 서로 다른 순수 평가 문맥 표현 |
| 입력 예산 | 257개 선택 입력의 전체 실패. 전체 그래프·경로 예산/진리표·실행 호출 검증은 해당 후속 Step |

새 코드가 판정기를 다시 호출해 기대값을 생성하지 않는다. 자체 요건 통과는 전체 사용 가능 또는 실제 대역 실행 성공으로 보고하지 않는다.

## 범위와 호환

definitionSchema/saveSchema·식별자 프로필·기존 IdentifierPolicy/IdentifierCatalog·asmdef·수치/시간/ID 테스트는 유지했다. 상위 검증은 기존 최소 정책 API에 엄격한 필드/기반/지원/항목 검사를 추가하는 별도 경계이다.

Core는 Unity·파일·에셋 경로에 의존하지 않는다. 실제 프로필/구성 파일을 전달하는 로더와 배포 방식은 후속 Step에서 구현한다. 제품 JSON 파싱·중복 객체 키·파일 저장·그래프/항목 제공 가능성·호환 적용·세션 게시·Editor UI를 이번에 완료한 것으로 계산하지 않는다.

# 영향 범위

GameConfiguration·FeatureAvailability의 일부 구현, Contracts/Core와 EditMode 테스트/비 Scene 메타데이터, 상태/작업 문서. 기존 제품 파일·Scene·ProjectSettings·패키지·사용자 미추적 파일·이전 증거는 보존했다.

# 검증 내용

프로젝트 루트에서 아래 명령을 실행한다. 첫 명령은 지문과 정적 테스트 속성 수를 검사하며 실제 NUnit 실행이 아니다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_04_Step02Audit.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_04_Step02StaticValidation.json
git diff --check
```

C# 구문/타입·실제 참조·Editor/테스트 격리·금지 소스 규칙·문서/설계/링크와 기존 정책/검사기 fixture를 검사한다. C# 분석은 DLL 생성·컴파일러 프로세스·Unity·NUnit 실행 없이 설치된 6000.3.5f2 참조 메타데이터로 수행한다.

# 검증 결과

- [입력/지문 조사](20261127_04_Step02Audit.json): 기존 제품 59개/기존 C# 18개 보존, C# 14개 추가로 총 32개·실제 asmdef 7개, 새 92개/전체 481개 예정. 실행 수·성공 수·실패/건너뜀 수는 미확인이다.
- C# 정적 구문/타입 분석: 오류/경고 0. 실제 Unity 컴파일 성공으로 확대하지 않는다.
- 최종 통합 결과는 [정적 결과 JSON](20261127_04_Step02StaticValidation.json)에 기록했다. 기존 Renderer2D GUID 6건을 유지하며 새 문제와 구분한다.

## 최종 실행 결과

- 통합 정적 검사 9종: `KnownFindingsOnly`, 종료 코드 1. 신규 발견 0·기존 GUID 발견 6이며 기존 문제를 해결/무시한 통과로 표시하지 않는다.
- C# 구문/타입 분석: 32개 소스·7개 어셈블리, 오류/경고 0. 기존 검사기 자체 fixture 40/40 성공·입력 보존 40. 이 수는 제품 NUnit 통과 수가 아니다.
- 문서/규칙/설계·정확 수치/시간/ID 정책 검사에 신규 오류 없음. 원본 제품 59개·ID 정책/기존 NUnit 입력 보존을 SHA256으로 확인했다.
- `git diff --check` 및 새 파일의 공백/비 Scene meta, Task 필수 13개 섹션과 계획의 Step 1·2 완료/Step 3~10 대기 상태를 확인했다.
- 마지막 변경은 이 실행 결과 기록이므로 문서/규칙/설계 검사를 다시 확인한다. 제품/검사기 실행 증거는 통합 결과를 유지한다.
- 실제 Unity 컴파일·NUnit 발견/실행/통과/실패/건너뜀 수는 아직 미확인이다. Step 2는 코드/테스트 작성·정적 준비 완료이고 Step 9 실행 증거를 대신하지 않는다.

# 후속 작업

다음은 Step 3의 실제 단일 기능 그래프·구조 검증이다. Step 4는 전체 사용 가능 상태와 차단 경로, Step 5는 항목별 차단, Step 6은 초기화 적용·실행 허용·보존/저장 연결을 수행한다. DTO나 지원 표식의 존재를 검증/실행 허용의 증명으로 사용하지 않는다. FeatureConfiguration/Conditions의 실제 지원 등록도 전체 구현 조건을 충족할 때까지 비워 둔다.

실제 Unity 컴파일·NUnit은 사용자 확인 대상이고 Step 9에 실행 증거를 통합한다. Step 2의 완료 기준은 정상/오류 테스트 작성까지이므로 실행 미확인을 남긴 채 완료 처리했다. 지금 확인하려면 다음 절차를 사용한다.

1. Unity 6000.3.5f2에서 import/스크립트 컴파일이 끝난 뒤 Console의 오류를 확인한다. 빌드는 이번 순수 값 계약 확인에 필요하지 않다.
2. `Window > General > Test Runner`의 EditMode에서 전체 테스트를 실행한다. 현재 소스 기준 예상은 기존 389개+새 92개=481개이며 새 클래스는 `MorakMorak.Tests.EditMode.FeatureConfigurationTests`이다.
3. 실제 발견/실행/통과/실패/건너뜀 수, Unity 버전, 오류가 있다면 전체 메시지·스택, 결과 XML 또는 상세 로그를 제공한다. 0개 발견/컴파일 실패를 테스트 성공으로 처리하지 않는다. 이후 코드가 추가되면 전체 예상 수는 달라질 수 있다.

Scene 열기/수정/연결이나 테스트 결함 메뉴 실행은 이번 Step에 필요하지 않다. AI는 Unity Editor·빌드·Test Runner·Scene 작업을 수행하지 않았다.

# 관련 문서

- [실행 계획](20261127_02_Roadmap01Phase02Plan.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [FeatureAvailability](../../../../02_Systems/FeatureAvailability.md)
- [FeatureConfiguration](../../../../03_Features/FeatureConfiguration.md)
- [식별자 정책](../../../../00_Project/IDENTIFIER_POLICY.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [System Task 템플릿](../../../../99_Templates/SYSTEM_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Step 1 정책 결정](20261127_03_Step01ConfigurationPolicy.md)
- [Phase 1 완료](../Phase01/20261127_01_Phase01Completion.md)

# 작성 완료 기준

코드/테스트 작성·정적 분석·실제 미실행과 후속 구현 책임을 구분해 Step 2의 완료 조건에 대응했다. Step 3~10과 전체 Phase 완료는 별도 증거로 판정한다.
