# 작업 정보

## 작업명

Roadmap 02 · Phase 1 · Step 7 정적 검사·회귀/결함 대응 통합

## 작업 일자

20261130

## 작업 담당자

Codex — 읽기 전용 조사·호스트/정적 검사·증거 대조. Unity 실행 증거는 사용자 보고를 사용한다.

## 상태

**7-1~7-3 완료.** 신규 정적 오류 0, 기존 GUID 6건 별도 유지. 추가 수동 작업 없음. Step 8 전체 대조와 Step 9 최종 인수인계는 아직 완료하지 않았다.

# 작업 목적

Step 2~6의 정책 요구를 현재 검사·Unit Test·후속 수용 사례에 연결하고, 기존 회귀와 신규 사례 및 실제 실행 증거를 구분한다. 필요 없는 Unity 재실행이나 아직 없는 게임 명령의 결함 실험을 요청하지 않는다.

# 작업 대상

정책 정의/검증·순수 가격/생산 계산·JSON/파일 어댑터, 기존 수치/시간/ID·기능/구성/테마 경계, 18종 정적/호스트 검사 체계와 현재 1,198개 테스트 목록.

# 작업 전 상태

- Step 1~6 완료, C# 148개·asmdef 7개, 정적 예정 기존 1,089개+신규 109개.
- [Step 6 감사](20261130_15_Step06Audit.json)는 통합 검사 18종에서 신규 0·기존 Renderer2D GUID 6건을 기록했다. 통합 종료 1은 기존 발견을 유지한 결과이다.
- [깊이 경계 테스트 수정](20261130_16_JsonDepthBoundaryTestFix.md) 후 [사용자 원문](20261130_16_UserExecutionReport.txt)으로 컴파일 성공·1,198개 시도/성공·양쪽 예상 밖 Error/Warning 없음을 확인했다.
- GameState/GameSession 명령·게시·플레이 UI는 미구현이다. 정책 검증 성공은 제품 실행 지원 활성화가 아니다.

# 조사 내용

[실행 계획](20261130_07_Roadmap02Phase01Plan.md) Step 7의 세 항목과 Step 2~5 독립 예제를 대조했다. 실제 파서는 기존 StrictJson, 수치는 NumericPolicy, 주기는 TimePolicy를 재사용한다. 새 정책 validator는 불변 snapshot만 반환하고 파일 어댑터는 Read만 호출한다. 공통 Core/Contracts에 Unity·Editor·테스트 역참조나 자동화 ID별 가격 분기를 추가하지 않았다. 실제 지원 목록과 Apply/실행 게이트는 유지한다.

Step 6 지문과 현재 소스/도구/fixture를 비교해 차이는 검토된 `PrototypePolicyCodecTests.cs` 한 파일뿐임을 확인했다. 이 파일은 수정 감사의 SHA256과 일치한다. 기존 테마/구성/ID 입력도 선행 지문과 일치한다. Step 7에서는 제품 소스·asmdef·정책 JSON·검증 도구를 변경하지 않는다.

# 작업 내용

| 세부 Step | 산출물 | 상태 |
|---|---|---|
| 7-1 | 검사 18종 대응·현재 13종 재검사·변경 없는 호스트 5종 증거 재사용 및 지문 검증 | 완료 |
| 7-2 | 요구별 정상/경계/오류·현재 테스트/Phase 2 수용 사례 대응, 최신 사례 수/사용자 결과 대조 | 완료 |
| 7-3 | 결함과 검출 단언 대응, 현재 미실행 결함 실험과 Phase 2 검증 경계·수동 필요 여부 확정 | 완료 |

## 7-1. 정적/호스트 검사 대응

현재 재검사 결과는 [감사 JSON](20261130_17_Step07Audit.json), 실행 방법은 [감사 스크립트](20261130_17_Step07Audit.ps1)이다. 각 `Test-<이름>.ps1`은 [검증 도구 폴더](../../../../../Tools/Validation/README.md)에 있다.

| 검사 | 대응 요구와 결과 |
|---|---|
| StaticProject | 문서 링크/필수 파일·정책 JSON 및 구조, 현재 종료 0 |
| RuleDocuments | 유효 규칙/섹션/참조, 현재 종료 0 |
| Architecture | 계층·참조 방향·Editor/테스트 격리·asmdef, 현재 종료 0 |
| ProjectBaseline | 비 Scene 프로젝트/에셋 참조, 현재 종료 1; 기존 GUID 6건과 동일, 신규 없음 |
| NumericPolicy / TimePolicy / IdentifierPolicy | 정확 수치/작업 예산·주기/시간 경계·ID 계약, 현재 각각 종료 0 |
| FeatureGraph / FeatureConfiguration | 의존·필수 기능/선택 Off·실행 지원/입력 구성 경계, 현재 각각 종료 0 |
| PrototypePolicy | 실제 편집 가능한 정책의 형식/필수 값·참조·양수/정수·입력·레이아웃 교차 조건, 현재 종료 0 |
| PresentationPackage | 테마 schema/역할/타입·패키지 참조와 표현/게임 동작 분리, 현재 종료 0 |
| Phase02Contracts | 최신 Roslyn AST 기반 예정 목록·기존 결함 앵커와 대응, 현재 종료 0 |
| CSharpAnalysis | C# 148개/어셈블리 7개 metadata 타입 바인딩, 현재 오류 0·경고 0; Emit/컴파일러 실행 없음 |
| FeatureGraphTools | 도구 정상/오류 고립 fixture 26건, 변경 없는 Step 6 종료 0 증거 재사용 |
| PrototypePolicyTools | 잘못된 정책/인코딩/JSON/숫자/참조·종료 코드·원본 보존 27건, 같은 증거 재사용 |
| PresentationTools | 비 Scene 패키지·타입/검사 오류 fixture 58건, 같은 증거 재사용 |
| FeaturePreparationTools | 검증된 임시 사본의 GUI 기반 도구 백엔드/복원 fixture 39건, 같은 증거 재사용 |
| ValidationTools | 통합 도구 정상·실패 보고/종료 코드·입력 보존 fixture 48건, 같은 증거 재사용 |

총 18종 중 13종은 현재 재검사, 5종은 입력/도구 지문과 기존 성공을 대조해 재사용했다. 이번에 통합 18종을 전부 다시 실행했다고 표현하지 않는다. 기존 18종 통합의 KnownFindingsOnly/종료 1을 전체 무오류 성공으로 바꾸지 않는다. GUID 후속은 [기존 등록부](../../../../../Tools/Validation/KnownFindings.json)를 따른다.

## 7-2. 요구·회귀·수용 사례 대응

아래 V/M/C는 각각 [PrototypePolicyValidatorTests](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypePolicyValidatorTests.cs), [PrototypePolicyMathTests](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypePolicyMathTests.cs), [PrototypePolicyCodecTests](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypePolicyCodecTests.cs)이다. 이름은 테스트 메서드이며 실제 사례/예정 집계는 감사 자료를 따른다.

| 요구 | 현재 동작 테스트/독립 근거 | 후속 범위 |
|---|---|---|
| 실제 정책·변경 가능한 가격/계수/생산량/주기, 기본 초기 자원 0/탭 1 | V.ActualDefinition_ProjectsExactPricesProductionAndInputWithoutGrantingSupport, InitialResourceAndTap_KeepExistingPrototypeRequirements, ValidAlternateAndFractionalValues_AffectCalculationsAndDetachFromMutableInput; M.IndependentKindsAndChangedParameters_DoNotUseFixedPricesOrOwnedCount | Phase 2 Unity 제작자 편집/저장과 같은 설정의 플레이 공급 |
| 필수/추가 필드·schema/revision/scope·ID 중복/종류·참조 | V.MissingRootField_RejectsWithoutPartialCandidate, UnknownFields_RejectInsteadOfSilentlyDiscarding, SchemaIsExplicit_UnsupportedInputIsNotMigrated, InvalidRevision_IsNotCoerced, ScopeCannotPromotePrototypeValuesToProductSupport, InvalidOrDuplicateContentIdentity_IsRejected, ResourceReference_MustExistAndHaveResourceKind | snapshot 자체를 실행 권한으로 사용하지 않음 |
| 양수 가격/생산/주기·r>1·정수 수량·수치/문자/정의 수 예산 | V.InvalidAutomationNumber_ReportsFieldAndPreservesSource, AmountMustBeExactText_NotJsonNumericOrBoolean, AutomationDefinitionCount_HasExplicitBudget(0/64/65), CyclicOrOversizedDetachedGraphs_AreBoundedBeforeSchemaInspection, InvalidUnicodeAndOversizedNames_AreDiagnosedWithoutModifyingSource | 실행 요청의 전체 공유 예산은 Phase 2 명령에서 검증 |
| n=0/1/2/3, 분수 가격·종류별 인덱스·형식/자리수 한계 | M.DefaultPrice_MatchesIndependentFixedFractions, IndependentKindsAndChangedParameters_DoNotUseFixedPricesOrOwnedCount, Price_InvalidExponent_IsExplicitFailure, Price_NumericBoundary_DoesNotFreezeOrApproximateNextPrice; Step 3 독립 산술 | 가격 계산과 지갑 차감/누적 구매 n 증가는 별도 책임 |
| 정확 비교/표시 분리·요청 공유 예산 | M.SameTruncatedPriceAndBalance_StillRejectExactInsufficientBalance(1/500 부족), SharedBudget_PriceDoesNotResetBudgetBeforeFollowingComparison | 부족/일치/직후 실제 구매·4회 차감 보존은 Step 3 수용 표→Phase 2 |
| 0/직전/경계/직후/긴 경과·몫/나머지·분할 동치·작은 생산량 보존 | M.Production_ExactCycleBoundaryAndRemainder, Production_FractionalSplitAndBatch_ConservePayoutAndProgress, Production_LongElapsedAndTinyPayout_UseExactCountsWithoutLosingSmallAmount | 실제 시간 원천/프레임·OS 중단 구간 처리는 후속 세션/플랫폼 |
| 추가 개체 진행 0·기존 진행 독립·소급 생산 금지 | M.Production_IndependentProgress_PreventsNewCopiesReceivingEarlierElapsed와 Step 4 시간선 | 실제 구매 시각의 구간 분할/그룹 생성·종류별 집계는 Phase 2 |
| 잘못된 수량/진행/음수 경과·Period 변경·예산 소진 | M.Production_InvalidInputs_PreserveDefinition, Production_PeriodTransitionOrExhaustedBudget_DoesNotConsumeCallerProgress; 기존 TimePolicyTests | 불변 입력 보존과 실제 지갑/시간/사실의 원자적 보존은 구분 |
| JSON 중복/문법/Unicode·정수 토큰·문자/깊이 경계·읽기 오류/탈출 | C.MalformedOrDuplicateJson_RejectsWithoutCandidate, NonIntegerSchemaTokens_AreNotRoundedOrCoerced, JsonCharacterAndDepthBounds_RejectBeforeSemanticValidation, JsonRootArrayOrScalar_IsNotAValidPolicy, ActualFileAdapter_UsesExistingRootedStoreAndPolicyCodecWithoutWrites, ReaderFailure_IsPropagatedWithoutDefaultPolicyOrCommit, ReaderInvalidPolicyText_DoesNotCommitOrChangeSource | 읽기 어댑터는 Apply/게임 초기화·설정 저장 구현이 아님 |
| 입력/가변 레이아웃 정책 값과 교차 조건 | V.UnsupportedInputBehavior_IsNotSilentlyAccepted, InputNumericRanges_AreValidated, LayoutCrossConstraints_RejectContradictoryDefinitions; Step 5 영역/이벤트 행렬 | PointerUp/멀티터치/취소/유지·UI 전파/피드백은 Phase 2 T1, 실제 터치는 Phase 3 |
| 실행 차단·낡은 요청·원자성·실패 재시도·중복/피드백 재지급 0 | 기존 실행 게이트 회귀+Step 3 실패 표·Step 4 보존 표·Step 5 입력 행렬 | 실제 GameSession/자원/기록 게시가 없으므로 Phase 2 명령/세션 NUnit. 미구현의 성공 증거로 집계하지 않음 |
| 테마/기능 구성 독립·수명·정확 수치/시간/ID 기존 회귀 | Roadmap 01 389+393+307=1,089개, 신규 109개와 분리하여 정적 목록 대조 | T2 실에셋·T3 확장 schema/역할/타입·T4 이펙트/UI/Object 교체는 Step 5 후속 순서 유지 |

정적 예정 **1,198개(기존 1,089+신규 109)**와 사용자 보고 실행/성공 **1,198개**가 일치한다. 이번 Step은 문서/감사만 추가하므로 같은 소스에 대한 사용자 보고를 재사용한다. XML·별도 발견/건너뜀 수·실행 Unity 버전은 미제공이다. 프로젝트 선언 버전은 6000.3.5f2이며 사용자 실행 버전으로 추정 기록하지 않는다. 임의 커버리지나 모든 결함 검출 성공을 선언하지 않는다.

## 7-3. 결함 검출 대응과 실험 결정

| 결함 후보 | 검출되어야 하는 단언/증거 | 현재 판단 |
|---|---|---|
| 0 주기 허용 | V.InvalidAutomationNumber_ReportsFieldAndPreservesSource(periodSeconds=0)의 NonPositivePrototypeNumber/경로·후보 없음 | Unit Test와 기존 host 오류 fixture 대응 |
| 가격을 초기 상수로 고정/보유 수로 n 대체 | M.DefaultPrice의 n=1/2/3 정확값과 IndependentKindsAndChangedParameters의 초기 수량 99, n=2→75/32 | 정적 단언 대응 |
| 잘못된 구매 인덱스 허용 | M.Price_InvalidExponent의 -1/2147483648→InvalidPurchaseIndex | 정적 단언 대응 |
| 계산 예산 새로 생성/자리수 근사 | M.SharedBudget의 다음 비교 실패, NumericBoundary의 5263 허용/5264 NumericLimitExceeded | 정적 단언 대응 |
| 표시값으로 부족 잔액 구매 허용 | M.SameTruncatedPriceAndBalance의 내부 비교 <0·부족 1/500 | 순수 비교만 현재 검증; 실제 구매 거부/변경 0은 Phase 2 |
| 주기 경계에서 `>` 사용/나머지 삭제 | M.Production_ExactCycleBoundaryAndRemainder의 1초→완료 1/진행 0, 1001/1000초→진행 1/1000 | 기존 TimePolicy 재사용·정적 단언 대응 |
| 새 개체에 이전 경과 지급 | M.Production_IndependentProgress의 새 개체 3/5초 지급 0/진행 3/5 | 실제 새 개체에 잘못된 경과를 전달하는 명령 결함은 Phase 2 |
| JSON 허용 경계/초과 혼동 | C.JsonCharacterAndDepthBounds의 문자 수 한계 일치/초과, leaf 3종 깊이 8 허용/9 거부 | 이전 테스트 입력 오류 수정 후 사용자 전체 성공 확인 |
| 잘못된 scope/ID/추가 필드 묵인 | V.ScopeCannotPromote…, InvalidOrDuplicateContentIdentity…, UnknownFields…의 명시 오류/후보 없음 | 현재 단언+host 오류 fixture 대응 |
| 읽기 실패에서 기본값/쓰기 대체 | C.ReaderFailure와 ReaderInvalidPolicyText의 원본 보존/Commits=0 | 현재 단언 대응 |
| 입력/정의 가변 참조 유출 | V.ValidAlternateAndFractionalValues의 원본 변경 후 225/4·6/7 유지, 읽기 전용 수정 거부 | 현재 단언 대응 |
| 차감 후 사실 생성 실패·낡은 게시·Off/중단/재시도에 시간 유실 | Step 3/4 실패 보존 표의 상태/진행/미처리 구간/사실 변경 0, 성공 게시 1회 | Phase 2 명령/세션이 생길 때 결함 실험 결정 |

위 표는 **새 C# 변이체를 실행한 결과가 아니라 코드와 검출 단언의 정적 대응**이다. 호스트의 정상/오류 fixture 실행은 기존 증거에 한정한다. 공용 수치/시간 primitive의 선행 회귀와 실제 전체 성공, 새 validator의 오류 단언 및 host 잘못된 입력 증거가 있어 이번 단계에서 제품 원본에 결함을 적용하는 추가 GUI 실험은 필수로 지정하지 않는다. 미구현 구매/게시/입력 알고리즘은 Phase 2 수용 사례와 함께 실험 범위를 정한다. 따라서 Step 8-2의 이번 필수 실험 목록은 비어 있다.

# 영향 범위

새 Step 7 Task·감사 ps1/json, 실행 계획/로드맵/Tasks 안내/Project Memory의 진행 상태·참조만 갱신한다. 런타임·테스트·정책 데이터·기존 도구·Scene은 변경하지 않는다. 과거 Step 6과 수정 감사의 결과는 역사적 증거로 보존한다.

# 검증 내용

감사 스크립트로 입력 지문·13종 현재 검사·5종 재사용 근거·예정 사례/소스 수·기존 GUID 동일성을 검증한다. 문서 작성 후 상대 링크/필수 섹션·단계 상태·공백을 추가 확인한다. Unity Editor·컴파일러/Emit·Test Runner·빌드·Scene 작업은 수행하지 않는다.

# 검증 결과

감사 결과 `CompletedWithKnownFindings`: 새 오류 0, 기존 GUID 6건 동일. C# 오류/경고 0·148 소스/7 어셈블리·1,198개 예정 유지. 사용자 컴파일/전체 성공 증거와 소스 지문이 대응한다. 7-1~7-3을 완료 처리할 수 있다. 실제 게임 구현·새 변이체 검출 성공·Phase 1 최종 완료로 확대하지 않는다.

# 후속 작업

다음은 **Step 8 사용자 실행 증거 최종 대조**이다. 현재 필수 추가 수동 작업은 없다. 기존 컴파일/1,198개 성공 원문과 지문을 재사용하고, 이번 필수 결함 실험 없음의 적용을 확인한다. Scene 연결·빌드·Android 실행은 이 단계에 필요하지 않다. Step 9에서 Phase 1 두 완료 조건과 Phase 2 수용/표현 T1~T4 인수인계를 최종 확인한다.

# 관련 문서

- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md) · [일반 Task 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md)
- [Roadmap 02](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_02.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md) · [AutomationPurchase](../../../../03_Features/AutomationPurchase.md) · [AutomaticProduction](../../../../03_Features/AutomaticProduction.md) · [TapResource](../../../../03_Features/TapResource.md)

# 관련 작업 기록

- [Step 3 가격/구매](20261130_12_Step03PurchasePolicy.md) · [Step 4 생산](20261130_13_Step04ProductionPolicy.md) · [Step 5 입력/UI/T1~T4](20261130_14_Step05InputPresentation.md)
- [Step 6 준비](20261130_15_Step06PolicyValidation.md) · [깊이 테스트 수정/실행 확인](20261130_16_JsonDepthBoundaryTestFix.md)

# 작성 완료 기준

검사·테스트·수용 사례·결함 대응이 연결되고 새 오류/기존 발견, 정적 대조/사용자 실행/변이 실험 미실행을 구분했다. Step 7 완료와 Step 8~9 대기를 분리한다.
