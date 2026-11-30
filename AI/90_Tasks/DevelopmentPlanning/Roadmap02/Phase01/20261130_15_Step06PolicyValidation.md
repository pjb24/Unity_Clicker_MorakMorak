# 작업 정보

## 작업명

Roadmap 02 · Phase 1 · Step 6 정책 데이터·불변 값/검증·계산과 Unit Test 준비

## 작업 일자

20261130

## 작업 담당자

Codex — 정의/코드·Unit Test 작성·호스트/정적 검증. 사용자 — Unity 컴파일/실제 EditMode 실행 결과 제공.

## 상태

6-1~6-5의 **코드/테스트 작성·정적 준비 완료**, Step 6 준비 범위 완료이다. 실제 Unity 컴파일/Unit Test 실행은 미확인으로 Step 8에 남긴다. Step 7~9와 Phase 1 완료는 대기이다. 제품 입력/지갑·구매/생산 명령·세션 게시·UI·제품 지원 활성화는 구현하지 않았다.

# 작업 목적

[실행 계획](20261130_07_Roadmap02Phase01Plan.md)의 Step 2~5 결정을 실제 정책 입력과 검증 가능한 값/순수 계산·의미 있는 Unit Test로 연결하고 후속 실제 실행과 제품 조립의 경계를 분리한다.

# 작업 대상

PrototypePolicy.json, Contracts의 정책 값/한계/생산 투영, Core 검증/공통 값 그래프 예산/순수 계산, Infrastructure JSON/읽기 어댑터, EditMode 3개 suite, 호스트 정책/도구 검사·테스트 집계/통합 진입점과 정의/현재 진행 문서.

# 작업 전 상태

- Step 1~5 정책 정의 완료. 실제 기계 판독 정책 입력·정책 validator/파서 연결·관련 Unit Test는 없었다.
- 기존 정확 수치/시간·ID·엄격 JSON/구성 파일 저장소를 재사용할 수 있었다. 공통 값 그래프 예산은 테마 코드 내부에 있어 중복 구현 없이 추출할 필요가 있었다.
- 기존 소스 136개·asmdef 7개와 과거 사용자 정상 1,089개 성공을 기준으로 한다. 미커밋 문서/Task/감사와 사용자의 파일은 보존했다. 기존 정상/결함 실행을 이번 새 코드 성공으로 확대하지 않는다.

# 조사 내용

- 기존 definitionSchema 1 contents에는 수치 필드를 추가할 수 없다. 별도 prototypePolicySchema 1·prototype-definition 입력을 만들고 기존 game/theme/product 발급과 연결하지 않았다.
- StrictJson·IConfigurationStore/ConfigurationFileStore의 엄격 구문/UTF-8·루트/파일 한계·오류를 재사용한다. 새 JSON 파서나 무제한 파일 로더를 만들지 않는다. 읽기 어댑터는 Commit/Apply를 호출하지 않는다.
- 기존 ThemeValueReader의 깊이/노드/문자·Unicode 예산 검사를 DefinitionValueBudget으로 추출하고 기존 Theme 진단 코드/경로를 보존하도록 위임했다. 나머지 선행 런타임/테스트 코드는 보존한다. 이 공통 변경은 전체 회귀 실행 대상이다.
- 가격식/단일 진행 그룹의 산술이 정책 검증에 필요하여 PrototypePolicyMath로 작성했다. NumericPolicy.Power/TimePolicy.AdvanceCycle을 재사용하고 Phase 2도 같은 함수를 쓰도록 인계한다. 실제 전이/원장/입력 상태기계를 미리 만들지 않았다.

# 작업 내용

| 세부 Step | 산출물 | 상태 |
|---|---|---|
| 6-1 | 실제 정책 입력/범위·schema/호환·소유/공급 정의 | 준비 완료 |
| 6-2 | 불변 Snapshot·공통 한계·validator·JSON/파일 읽기 경계와 순수 가격/생산 투영 | 준비 완료 |
| 6-3 | 실제 데이터/오류/불변·수치/시간/예산과 읽기 어댑터 Unit Test 동시 작성 | 작성/정적 준비 완료·사용자 실행 대기 |
| 6-4 | 기존 호스트 파서/정확 산술 재사용·정상/오류 CLI/종료 코드/원본 보존 검사 | 호스트 검증 완료 |
| 6-5 | 기본값과 다른 가격/배율·분수 생산/주기·입력/레이아웃 검증과 편집 UI 인계 | 준비 완료 |

## 실제 정책 원본과 코드 경계

단일 편집 원본은 [PrototypePolicy.json](../../../../../Assets/MorakMorak/Policies/PrototypePolicy.json)이다. 원본 계약/한계/버전/공급 책임은 [GameConfiguration](../../../../02_Systems/GameConfiguration.md), 가격/생산/입력 의미는 각 Feature, 표현/기본 배치는 GamePresentation을 따른다. 문서 표는 기본 프로필 설명이며 데이터/테스트에 별도 제품 원본을 만들지 않는다. `.gitattributes`에 새 정책 JSON의 LF를 고정했다.

| 계층 | 실제 파일·역할 |
|---|---|
| Contracts | PrototypePolicySnapshot(읽기 전용 복사·정확 수치), PrototypePolicyLimits, PrototypeProductionProjection |
| Core | PrototypePolicyValidator(필드/ID/참조/양수/수량·입력/레이아웃 교차 조건·공유 예산), PrototypePolicyMath(명시적으로 받은 예산을 공유하는 정확 가격/주기 투영) |
| Core 공통 | DefinitionValueBudget(순환/깊이/노드·문자/Unicode 보호), 기존 ThemeValueReader는 같은 진단 코드로 위임 |
| Infrastructure | PrototypePolicyJsonCodec(StrictJson 재사용), PrototypePolicyFileReader(IConfigurationStore 읽기만 사용) |
| Tests.EditMode | PrototypePolicyTestData, PrototypePolicyValidatorTests·PrototypePolicyMathTests·PrototypePolicyCodecTests |
| Tools/Validation | PrototypePolicy.Validation.ps1·Test-PrototypePolicy.ps1·Test-PrototypePolicyTools.ps1·Roadmap02Verification.json과 기존 집계/통합 검사 확장 |

제품 지원 목록·editor-demo/생성 패키지는 그대로이다. 정책 scope는 게임 실행 허가가 아니다. 실제 게임에 결합할 때는 유효 구성 contents와 ID/참조·정책/구성 revision/동작 identity를 대조하고 같은 세션 출처로 게시해야 한다. 이 결합/제작자 편집·저장/배포 공급·진행 호환은 Phase 2/후속 작업이며, 현재 읽기/순수 검증 성공만으로 승인하지 않는다. 런타임은 값/주입 포트를 소비하고 AI 문서 경로를 읽지 않는다.

## 검증/Unit Test 대응

| 계약 | 작성한 실제 검사 | 한계/후속 |
|---|---|---|
| 실제 정책/원본 불변 | 실제 JSON→Runtime codec→validator→변경 설정 가격/생산 투영, 원본 변경 후 Snapshot 유지·읽기 전용 컬렉션 | Unit Test 작성/정적 분석, 실행은 사용자 |
| schema/ID/참조 | 누락/미정 필드·버전/토큰·잘못된 prefix/종류·중복/없는 자원·초기 자원/탭 요구·scope 승격 거부 | gameId 발급/실제 구성 결합은 Phase 2 |
| 값/작업 예산 | 0/음수 가격/생산/Period·분수 수량·64/65/0개 정의·깊이/노드/순환/Unicode·4,096자리/공유 예산 | 실제 GUI/메모리·Android 비용은 별도 |
| 가격 | 10/12/72/5/432/25, 대체 25와 3/2·분수 설정·지수 경계·5263/5264·표시 1.15 일치지만 부족한 1/500 | 지갑/구매 원자 게시·낡은 요청은 Phase 2 수용 사례 |
| 주기 | 0/경계 직전·정확·직후·독립 진행·분할/일괄·긴 경과·큰 잔액에 6/7 보존·주기 전환·예산 실패 | 최초/추가 구매의 실제 상태 생성/그룹 관리·Off/수명/원장은 Phase 2 |
| 입력/표현 정책 | 지원 모드/boolean 타입·이동/피드백 시간 범위·레이아웃 합/가중치·버튼 최소 크기 | 실제 I01~I18 포인터/피킹/구독·피드백은 Phase 2, 터치는 Phase 3 |
| IO | 실제 읽기 어댑터·상대 경로 거부/파일 없음·저장 오류 전달·Commit 0·중복 JSON/Unicode/문자·깊이·정수 토큰 | 기존 구성 저장/표현 수명 회귀도 전체 실행 |

테스트 기대값은 literal 정수/분수·손계산 경계에서 가져왔다. 대상 함수를 재호출해 기대값을 만들지 않고 실제 벽시계/랜덤·프레임/Scene을 입력으로 쓰지 않는다. 정책 검증용 계산의 성공은 실제 게임 상태 전이/중복 지급 방지 성공이 아니다.

고정 산술/오류 회귀 입력은 [PrototypePolicyDefinition.json fixture](../../../../../Tools/Validation/Fixtures/PrototypePolicyDefinition.json)이며 제품 설정 원본이 아니다. 실제 정책 파일을 읽는 테스트는 그 설정의 초기 가격/Period·생산량을 투영 결과와 대조하고, 고정 10/12/72/5 기대값은 fixture에만 적용한다. 따라서 실제 정책의 가격/배율/생산/주기 편집을 위해 테스트 C#의 기본 수치 상수를 바꿀 필요가 없다. 호스트 도구 자체 테스트도 고정 fixture와 별도 실제 입력 사례를 구분한다.

## 호스트 도구·회귀 인계

Test-PrototypePolicy는 기존 엄격 JSON/정확 수치 호스트 라이브러리를 재사용해 실제 입력을 검사한다. Test-PrototypePolicyTools는 `.utmp`의 고립된 정상/오류·대체 설정·인코딩/문자 한계 입력을 CLI로 검사하고 종료 코드·필드 진단·원본 SHA256 보존을 대조한다. 임시 경로를 프로젝트 아래에서 확인한 후 자기 fixture만 정리하며 원본에 결함을 적용하지 않는다. 호스트/Runtime parser 차이와 실제 NUnit 실행은 구분한다.

통합 검사는 18종이다. 기존 Test-Phase02Contracts는 Roadmap02Verification의 새 suite를 Roadmap2Phase1PlannedCases로 별도 계산하며 기존 Roadmap 01의 389/393/307개·사용자 정상 1,089개와 분리한다. 새 계수는 실행/통과 수가 아니다. Step 7에서 요구/결함 대응을 통합하고 아직 제품 명령이 없는 실험은 Phase 2로 인계한다.

# 영향 범위

새 C# 12개와 실제 정책 원본/메타데이터를 추가하고 기존 ThemeValueReader 1개를 공통 예산 위임으로 변경했다. asmdef는 7개 그대로이다. 기존 집계·통합/검사기 자체 fixture 목록·검증 정책/도구 안내와 정의/현재 상태를 갱신했다. 다른 선행 소스·정책 프로필/그래프·실제 작성/생성 공급·사용자 파일·Scene/Scene 메타데이터·빌드 목록은 보존한다.

# 검증 내용

[감사 스크립트](20261130_15_Step06Audit.ps1)는 18종 통합의 종료 코드/신규·기존 발견·C# 정적 구문/타입·suite별 집계·정책 host fixture 결과를 요약한다. 상세 출력은 `.utmp/roadmap02-step06/`에 두고 [요약 JSON](20261130_15_Step06Audit.json)에 필요한 집계/진단·source/input/tool 지문을 남긴다. 기준 소스와의 차이는 허용한 공통 리팩터링/검증 도구 변경 및 새 파일로 명시한다. `git diff --check`도 확인한다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File AI/90_Tasks/DevelopmentPlanning/Roadmap02/Phase01/20261130_15_Step06Audit.ps1
```

이는 재현 가능한 AI/도구용 정적 명령이며 사용자에게 CLI 수동 실행을 요구하지 않는다. Emit·컴파일러 프로세스·Unity/Test Runner·빌드는 사용하지 않는다.

# 검증 결과

후속 결과: [JSON 깊이 경계 테스트 수정](20261130_16_JsonDepthBoundaryTestFix.md) 후 [사용자 보고](20261130_16_UserExecutionReport.txt)로 컴파일 성공·EditMode 1,198개 시도/성공·예상 밖 Error/Warning 없음을 확인했다. 아래 작성 당시 실행 대기는 이 증거로 대체하며 같은 소스의 재실행은 요청하지 않는다. Step 7 통합 대조는 남아 있다.

정확한 정적 결과/작성 사례 수는 감사 JSON을 따른다. 신규 정적 문제 0·C# 메타데이터 오류/경고 0과 기존 GUID 6건을 구분한다. KnownFindingsOnly는 종료 코드 1을 유지하고 전체 무오류 통과로 표시하지 않는다. 실제 Unity 컴파일/새 Unit Test 실행은 미확인이다.

Step 6은 코드/테스트·정적 준비 범위에서 완료 처리하고 Step 8 실행 증거 대기를 유지한다. Phase 1 완료 조건은 아직 체크하지 않는다.

# 후속 작업

다음은 Step 7 정적/회귀/요구·결함 대응 통합이다. 아래 사용자 실행 결과는 Step 8의 증거로 대조하며 미리 제공받으면 같은 소스의 결과를 재사용한다. 제품 구매/생산/입력/게시·제작자 UI/실제 공급은 Phase 2, 진행 저장/내구 영수증·오프라인은 Roadmap 03, 새 테마 역할/교체는 T1~T4 책임이다.

## 필요한 사용자 수동 실행

이번에는 C#/테스트가 추가되어 **실제 Unity 컴파일과 EditMode 결과가 필요**하다. AI는 실행하지 않았다. 아직 같은 소스로 실행하지 않았다면 다음 GUI 절차를 수행한다.

1. Unity에서 스크립트 재로드/컴파일 완료를 기다리고 Console의 컴파일 오류와 예상 밖 Error/Warning을 확인한다. Scene 편집/연결·Play·빌드는 필요 없다.
2. `Window > General > Test Runner` → **EditMode**에서 필터를 해제하고 **Run All**을 실행한다. 새 PrototypePolicyValidatorTests/PrototypePolicyMathTests/PrototypePolicyCodecTests가 포함되어야 한다. 정적 예정 수는 감사 JSON의 TotalPlannedCases이며 실제 발견/실행/통과 수와 구분해 보고한다.
3. 결과 XML을 내보내거나 발견/실행/통과/실패/건너뜀 수·Unity 버전·Console 오류/경고를 전달한다. 실패 시 전체 테스트 이름·기대/실제값·스택을 함께 전달한다. 0개 발견/컴파일 오류는 테스트 성공이 아니다.

동일한 최종 소스에서 이미 실행했다면 그 결과만 전달하면 되며 같은 검사를 이유 없이 반복하지 않는다. 결함 적용·별도 Scene/빌드·Android 실행은 지금 요구하지 않는다.

# 관련 문서

- [GameConfiguration](../../../../02_Systems/GameConfiguration.md) · [GamePresentation](../../../../02_Systems/GamePresentation.md) · [AutomationPurchase](../../../../03_Features/AutomationPurchase.md) · [AutomaticProduction](../../../../03_Features/AutomaticProduction.md) · [TapResource](../../../../03_Features/TapResource.md)
- [수치 정책](../../../../00_Project/NUMERIC_POLICY.md) · [시간 정책](../../../../00_Project/TIME_POLICY.md) · [식별자 정책](../../../../00_Project/IDENTIFIER_POLICY.md) · [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [도구 안내](../../../../../Tools/Validation/README.md) · [Task 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md) · [Roadmap 02](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_02.md)

# 관련 작업 기록

- [실행 계획](20261130_07_Roadmap02Phase01Plan.md) · [Step 2](20261130_11_Step02Content.md) · [Step 3](20261130_12_Step03PurchasePolicy.md) · [Step 4](20261130_13_Step04ProductionPolicy.md) · [Step 5](20261130_14_Step05InputPresentation.md)

# 작성 완료 기준

실제 정책 입력/불변 값·검증/계산·Unit Test·호스트 오류 검출과 정적 증거가 대응하고, 사용자 실행·제품 명령/게시/지원 활성화의 미구현/대기 범위를 명시한다. Step 6 준비와 Step 8 검증/Phase 1 완료를 구분한다.
