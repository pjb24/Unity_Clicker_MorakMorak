# 작업 정보

## 작업명

Roadmap 01 · Phase 2 · Step 3 단일 기능 그래프와 전체 구조 검증

## 작업 일자

20261127

## 작업 담당자

Codex — 데이터/코드/NUnit 작성·정적 검증·CLI fixture 실행·기록. 실제 Unity 컴파일·Test Runner는 계획 Step 9에서 사용자가 수행한다.

## 상태

완료 — 그래프 원본·구조 검증·관계 경로 표현·NUnit 작성·실제 데이터/문서와 CLI 오류 검출의 정적 확인 범위. 실제 C# 실행/NUnit·Unity 컴파일은 미확인이다. Step 4~10은 대기이며 Phase 2 전체는 진행 중이다.

# 작업 목적

Architecture의 부모·추가·조건 기반 관계를 실제 단일 데이터로 공급하고, 모든 노드의 구조가 검증된 그래프만 후속 평가기로 전달할 수 있도록 한다. 요청 체크값과 실제 지원을 판정하는 Step 4의 구현을 앞당기지 않는다.

# 작업 대상

FeatureAvailability의 기능 그래프 책임, Contracts/Core·EditMode NUnit, 비 Scene JSON 구성, Tools/Validation과 관련 설계/현재 상태 문서.

# 작업 전 상태

Step 1·2 완료, Step 3~10 대기였다. C# 32개·asmdef 7개와 기존 389개/Step 2 신규 92개 예정 NUnit이 있었다. 의존성은 Architecture의 트리/표에만 있었고 실제 제품 그래프/구조 검사기는 없었다. 이전 모든 문서/산출물과 미추적 `기록.txt`를 보존했다.

# 조사 내용

- 기존 기능 ID 30개는 IDENTIFIER_POLICY.json의 featureRegistry 한 곳에서 관리한다. 부모 22개·추가 4개·조건 기반 4개를 현재 Architecture와 대조했다. Theme는 기능 노드에 추가하지 않았다.
- Step 2의 불변 값·FeatureDiagnostic·FeatureValidationResult·ID 문법 검증을 재사용했다. 일반 그래프 fixture와 실제 전체 레지스트리 입력을 구분한다.
- Step 1의 기능 256개·간선 2048개·경로 토큰 100000개 한계를 적용했다. 수치 연산 예산을 재사용하거나 근거 없는 모바일 성능 보증으로 해석하지 않았다.
- 실행 수동 경계는 유지한다. Scene 내용/메타데이터/빌드 목록을 조사하지 않았고 Unity·컴파일러·빌드·Test Runner를 실행하지 않았다. Roslyn 구문 정규화와 타입 분석은 파싱/진단만 수행했고 DLL을 생성하지 않았다.

# 작업 내용

## 세분화한 Step

| Step | 수행 내용 | 결과 |
|---|---|---|
| 3-1 | 문서/레지스트리 대조·실제 단일 원본 작성 | Configuration/FeatureDependencies.json, graphSchema 1·graphRevision 1·간선 30개 |
| 3-2 | 타입/참조/중복/자기/순환·전체 노드 검증 | 불변 FeatureDependencyGraph와 원본 위치/대상/원인/닫힌 경로 진단 |
| 3-3 | 결정적 순서·복수 경로·안전 예산 | 요구 기능 우선/Ordinal 최소 준비 노드 순서, FindPaths, 전개 전 DAG 경로 비용 검사 |
| 3-4 | 정상/경계/오류/불변 NUnit 작성 | 12개 Test+51개 TestCase=63개 예정 사례 |
| 3-5 | 실제 데이터/문서·CLI fixture 검증 통합 | 신규 도구 2종·26개 정상/오류 CLI 사례·통합 진입점과 필수 JSON 연결 |
| 3-6 | 회귀 지문·정적 검사·완료/후속 상태 대조 | 이전 31/32개 C# 동일·한계 상수 참조 1개 변경 설명, Task/상태 갱신 |

## 산출물과 책임

| 산출물 | 책임 |
|---|---|
| [FeatureDependencies.json](../../../../../Assets/MorakMorak/Configuration/FeatureDependencies.json) | 실제 간선 원본. 노드 목록이나 ID/문서명 레지스트리를 중복 저장하지 않음 |
| [FeatureDependencyGraph](../../../../../Assets/MorakMorak/Runtime/Core/FeatureDependencyGraph.cs) | 파싱 완료 데이터/카탈로그 검증, 비공개 생성자의 정상 그래프, 전체 구조 검사·결정적 평가 순서·모든 관계 경로 |
| [FeatureDependency](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureDependency.cs), [FeatureRequirementKind](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureRequirementKind.cs), [FeaturePathSet](../../../../../Assets/MorakMorak/Runtime/Contracts/FeaturePathSet.cs) | 불변 간선·Parent/Additional/Foundation 분류·대상→원인의 읽기 전용 복수 경로 |
| [FeatureGraphLimits](../../../../../Assets/MorakMorak/Runtime/Core/FeatureGraphLimits.cs) | 기능 수 256·간선 2048·경로 토큰 100000의 공통 상수. 기존 FeatureInputReader도 동일 기능 한계를 참조 |
| [FeatureDependencyGraphTests](../../../../../Assets/MorakMorak/Tests/EditMode/FeatureDependencyGraphTests.cs) | 실제 데이터/레지스트리와 고정 소규모 그래프의 정상·경계·오류·경로·보존 NUnit 작성 |
| [Test-FeatureGraph](../../../../../Tools/Validation/Test-FeatureGraph.ps1) | 실제 JSON·전체 등록 노드·Architecture 간선 전수 대응, 구조/예산/결정적 순서의 호스트 정적 검사 |
| [Test-FeatureGraphTools](../../../../../Tools/Validation/Test-FeatureGraphTools.ps1) | 격리한 CLI fixture에서 코드/필드/닫힌 경로·정상/비정상 종료 코드와 입력 보존 검사 |

새 C# 6개(제품 5개·테스트 1개)와 비 Scene JSON/폴더/스크립트 metadata를 추가했다. 기존 asmdef/ID 프로필·게임 정의/저장 schema는 변경하지 않았다. graphSchema는 별도의 그래프 형식 버전이며 기존 definitionSchema/saveSchema 1에 필드를 넣지 않았다.

## 검증과 경로 계약

- 제품 진입점은 `FeatureDependencyGraph.FromDefinition(parsedValue, catalog)`이며 카탈로그의 모든 ID를 노드로 사용한다. 일반 `Validate(nodes, edges, revision)`는 빈/소규모/경계 fixture도 수용하는 구조 검증 API이다. 후속 평가기는 구성과 그래프의 노드 집합·revision 일치를 추가로 확인한다.
- 자기 참조·없는 노드·중복 노드/간선·종류가 달라도 같은 노드 쌍 중복·잘못된 ID/종류·연결되지 않은 순환을 검사한다. 선택값 필터를 받지 않으므로 Off 상태가 검사를 생략시키지 않는다. 실패는 후보 없이 코드/원본 배열 위치·대상/요구 ID와 가능한 닫힌 진단 경로를 반환한다.
- 순환 진단은 정렬된 노드/요구 순으로 탐색한다. 입력 순서가 바뀌어도 닫힌 경로는 유지되고 원본 간선 위치는 바뀐 입력의 실제 위치를 가리킨다.
- 정상 순서는 요구 기능이 먼저이며 동시에 준비된 노드 중 Ordinal 최소 ID를 선택한다. 관계 경로는 대상→원인 방향이며 자기 경로는 ID 하나, 무관한 두 유효 노드는 빈 목록, 없는 노드 조회는 오류이다. 다이아몬드에서 공통 조상의 두 경로를 합쳐 잃지 않는다.
- 전개 전 동적 계산은 자기 경로를 포함해 각 노드의 모든 조상 경로에 필요한 ID 토큰을 센다. 각 요구의 경로 수와 토큰 비용을 함께 누적해 한계 전에 실패시키므로 지수적 경로 목록을 먼저 만들지 않는다. 순환의 닫힌 진단 경로는 마지막 ID 반복 때문에 최대 노드 수+1이다.
- Step 3의 StructuralPathTokens는 관계 경로의 구조 비용이다. Step 4의 실제 Off/미구현 원인별/항목별 출력 생성에도 전체 평가의 공유 예산이 필요하다. 요청/지원 상태 계산·실행 허용·구성 게시·파일 로더/엄격 JSON 토큰 파싱은 이번 범위가 아니다.

## 테스트·fixture 대응

| 검증 계약 | 고정 사례와 기대 결과 |
|---|---|
| 실제 원본 | 30개 등록 노드·30개 관계(22/4/4), 오프라인→생산→자원 및 오프라인→저장·조건 기반 관계 확인 |
| 정상 구조 | 빈/단일/독립·긴 체인·복수 부모·다이아몬드의 요구 우선 순서와 정확한 전체 경로 |
| 오류 | 자기/다중/미연결 순환·없는 참조·중복/종류별 중복·잘못된 enum/문자열·필수/미정 필드·null·버전/ID/타입 오류는 후보 null과 정확한 진단 |
| 체크값 독립 | 기본 Off 구성에서도 자원↔탭 순환을 검사하고 거부. On/Off 선택은 그래프 검사의 입력 필터가 아님 |
| 결정성/보존 | 입력 역순·Turkish 문화권에서도 같은 순서/경로, 원본 위치 반영·입력 변경/반환 컬렉션 쓰기 시도와 격리 |
| 기능/간선 한계 | 독립 256개/간선 2048개 수용, 각각 257/2049에서 명시 실패 |
| 경로 한계 | 체인 83개의 총 비용 98770; 노드 84가 노드 48을 요구하면 1225 추가, 독립 노드 5개 추가로 정확히 100000 수용. 한 개 더면 100001로 전체 실패; 지수적 공유 경로도 미리 거부 |
| CLI 검출 | 정상 fixture 종료 0, 오류 fixture 종료 1과 코드/필드/경로 일치. 구조적으로 유효하지만 문서 관계 누락/분류 불일치도 기본 검사에서 거부 |

NUnit은 소스 속성의 정적 집계 기준 신규 63개·이전 481개와 합쳐 544개 예정이다. 실제 발견/실행/성공 수가 아니다. CLI fixture 26개는 PowerShell 호스트 검사기 자체의 실행 결과이며 C# 제품/NUnit 실행으로 더하지 않는다.

# 영향 범위

Contracts/Core·EditMode·Configuration 비 Scene 데이터/metadata, FeatureAvailability/GameConfiguration/Architecture·Memory/계획/로드맵, Tools/Validation과 작업 기록. 기존 Phase 1 파일 59개와 Step 2의 C# 31개는 지문 그대로이다. FeatureInputReader의 MaximumFeatures만 동일 값 256의 FeatureGraphLimits 상수 참조로 바꿨다. 이전 증거·사용자 파일·Scene·패키지·ProjectSettings는 보존했다.

# 검증 내용

프로젝트 루트에서 실행한다. 모든 명령은 정적 조사 또는 비 Unity 호스트 fixture이며 실제 NUnit을 실행하지 않는다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_05_Step03Audit.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_05_Step03StaticValidation.json
git diff --check
```

통합 명령은 기존 9종과 실제 그래프/그래프 도구 검사 2종, 총 11종을 검사한다. 기존 통합 검사기 fixture의 stub 목록도 두 검사 이름을 포함하도록 맞췄다. 그래프 파일은 ValidationPolicy의 필수 JSON 대상에 포함했다. JSON 구조 검사·원본/문서 대응·실제 C# 구문/타입·참조/격리·기존 정책·검사기 fixture·지문/공백/Task 섹션을 대조한다.

# 검증 결과

- [지문·사례 집계](20261127_05_Step03Audit.json): 기존 Phase 1 제품 파일 59개 보존, Step 2 C# 31개 불변·상수 참조 1개 의도 변경, C# 총 38개·asmdef 7개, 새 NUnit 63개/전체 544개 예정.
- 실제 원본의 호스트 검사: 30개 노드·30개 관계·경로 토큰 161, Architecture/레지스트리 대응, 오류 0·종료 0.
- 신규 그래프 CLI fixture: 26/26 성공, 정상/오류 종료 코드·문서 불일치 검출·예산 경계·입력 보존 확인.
- C# 정적 구문/타입 분석: 38개/7개 어셈블리 오류·경고 0. 실제 Unity 컴파일/NUnit은 미확인이다.
- 최종 통합 결과는 [정적 결과 JSON](20261127_05_Step03StaticValidation.json)에 기록했다. 기존 GUID 6건은 별도 추적하며 해결/통과로 표시하지 않는다.

## 최종 대조

- 최종 통합 11종: `KnownFindingsOnly`, 종료 코드 1, 신규 발견 0·기존 GUID 발견 6. 전체 무오류 통과를 선언하지 않는다.
- 실제 제품 그래프/Architecture 대응 검사 종료 0, 그래프 도구 fixture 26/26 성공, 기존 도구 자체 fixture 40/40 성공·입력 보존. 제품 NUnit 수에 합산하지 않는다.
- 최초 통합에서 기존 runner fixture의 검사 개수 기대값 9 때문에 4개 fixture가 실패했다. 실제 11개 검사 목록을 기대값으로 검증하도록 고쳐 40/40 복원과 통합 신규 오류 0을 확인했다. 검사 조건을 생략하거나 오류를 무시하지 않았다.
- C# 정적 구문/타입: 38개·7개 어셈블리 오류/경고 0. 기존 수치/시간/ID·문서/참조/Editor 격리 검사에 신규 오류 없음.
- 기존 Phase 1 파일 59개·Step 2 소스 31개 지문 일치와 의도한 공통 한계 참조 1개를 대조했다. Task 필수 13개 섹션·현재 상태·공백·metadata를 확인했다.
- 마지막 변경은 결과 기록/링크이므로 문서/규칙/설계와 공백을 다시 검사한다. 실제 Unity/NUnit 발견/실행/통과/실패/건너뜀 수는 아직 미확인이고 Step 9에 남긴다.

# 후속 작업

다음은 Step 4의 요청값·실제 지원·모든 부모/추가/기반 요구를 반영한 실제 상태/모든 차단 원인 계산이다. 검증된 FeatureDependencyGraph만 받고 구성과 그래프의 전체 노드 집합·graphRevision을 맞춘다. 원인 종류별 중복 제거·복수 경로·평가 공유 예산·입력 보존을 이어서 구현한다. Step 5 항목별 판정·Step 6 조립/적용/실행 허용·원본 파일 공급은 별도 책임이다.

이번 Step에서 필요한 수동 작업은 없다. 실제 Unity 컴파일·전체 EditMode·제작자 창 검증은 계획 Step 9에서 사용자가 진행하며 당시 코드 기준 예상 개수와 실행/결함 절차를 안내한다. 지금 544개 테스트 실행을 요청하지 않는다. 빌드·Scene 작업도 필요하지 않다. 단계 완료는 구현/정적 준비 범위이며 사용자 실행 성공을 선언하지 않는다.

# 관련 문서

- [실행 계획](20261127_02_Roadmap01Phase02Plan.md)
- [Architecture](../../../../00_Project/ARCHITECTURE.md)
- [FeatureAvailability](../../../../02_Systems/FeatureAvailability.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [도구 안내](../../../../../Tools/Validation/README.md)
- [System Task 템플릿](../../../../99_Templates/SYSTEM_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Step 1 정책](20261127_03_Step01ConfigurationPolicy.md)
- [Step 2 값 계약](20261127_04_Step02FeatureContracts.md)

# 작성 완료 기준

Step 3의 실제 원본·전체 구조 검사·결정적 경로/예산·코드/정적/호스트 증거와 미실행 NUnit·후속 실제 상태 판정 책임을 구분했다. 필수 수동 확인을 완료한 것으로 처리하지 않는다.
