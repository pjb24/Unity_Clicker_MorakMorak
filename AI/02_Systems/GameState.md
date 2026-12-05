# 시스템 개요

## 시스템명

GameState

## 목적

게임 상태의 의미와 불변 조건을 소유하고 기능별 명령을 순수 상태 전이 후보로 계산한다. Step 2에서 불변 값·초기화/교차 검증 후보를 작성했으며 실제 명령 핸들러/세션 게시는 후속 Step이다.

# 시스템 책임

- 재화·자동화·강화·효과·보유 아이템·업적/해금·영구 성장의 값 상태와 일관성을 담당한다.
- 요청별 기능 핸들러에서 입력 상태를 수정하지 않고 새 게임 상태 후보·의미 있는 사실 delta·실패 이유를 반환한다.
- 함께 변하는 비용·수량·효과를 같은 후보로 표현한다. 기능별 미정 공식은 해당 구현 전 정의를 따른다.

# 시작 조건

GameSession이 검증된 정의·실제 기능 상태·같은 revision의 값 상태와 명령 또는 경과 입력을 전달할 때.

# 종료 조건

후보 전이 또는 실패 사유를 반환했을 때. 라이브 세션에 직접 게시하지 않는다.

# 관리 대상

GameStateSnapshot 데이터 계약과 전이 후보. 게시된 원본 상태의 저장·교체 소유자는 GameSession이며 이 System에 별도 가변 전역 저장소를 두지 않는다.

# 입력

GameDefinitionSnapshot, 게임 상태·조건 결과, FeatureStateSnapshot, 명시적 명령과 시간·난수 표본.

# 출력

GameSession으로 반환하는 게임 상태 후보·사실 delta·피드백 데이터 또는 실패. UI·저장·통계에 부수 효과를 직접 일으키지 않는다.

# 시스템 경계

도메인 전이 경계이다. 라이브 게시·외부 시각·파일·통계 화면·테마는 담당하지 않는다. 자동화 구매와 자동 생산, 업적과 보너스, 인벤토리 보관과 효과 적용은 독립 핸들러로 표현하며 단일 거대 클래스 구성을 요구하지 않는다.

# 관련 System

- [GameConfiguration](GameConfiguration.md)
- [FeatureAvailability](FeatureAvailability.md)
- [GameSession](GameSession.md)
- [ProgressRecords](ProgressRecords.md)
- [ConditionEvaluation](ConditionEvaluation.md)
- [StatisticsQuery](StatisticsQuery.md)

# 제약 사항

Core의 순수 계산이다. 생산이 구매 핸들러를 호출하거나 보너스가 업적 UI에 의존하지 않게 한다. 값·비교·나머지·실패는 [수치 정책](../00_Project/NUMERIC_POLICY.md), 기간·주기·경계는 [시간 정책](../00_Project/TIME_POLICY.md), ID는 [식별자 정책](../00_Project/IDENTIFIER_POLICY.md)을 따른다. 같은 조건 결과를 소비하는 효과의 중복·재평가 정책은 해당 후속 Feature에서 확정한다.

## Roadmap 02 Phase 2 실행 계약

아래는 Step 2~5의 값/후보 계약이다. 현재 작성 범위는 아래 Step 2 절을 따르며 게임 규칙은 Resource/TapResource/AutomationPurchase/AutomaticProduction을 따른다.

| 예정 Contracts 값 | 필수 내용·불변 조건 |
|---|---|
| `GameStateSnapshot` | 자원 ID/정확 비음수 잔액, 종류별 자동화 상태. 컬렉션은 방어 복사/읽기 전용이며 정의에 없는 ID·중복·누락을 거부 |
| `AutomationState` | contentId, 비음수 BigInteger 보유 수 `Owned`와 성공 구매 누계 `PurchaseIndex`. 초기 지급은 Owned만 증가시키며 둘이 같아야 한다는 조건은 없음 |
| `ProductionGroup` | automationId/resourceId, 양의 BigInteger 수량, 양수 Period/회당 생산량, `0≤Progress<Period`, 동작 정의 identity. 종류별 단일 그룹의 수량=Owned, Owned=0이면 그룹 없음 |
| `GameTransitionCandidate` | 같은 입력 문맥의 상태 후보와 사실 delta. 실패에는 후보가 없고 기존 상태/기록/시간을 수정하지 않음 |

- 수량은 BigInteger지만 숫자 정책의 4,096자리 검사를 받는다. 증감·교차 합산·유효성 검사도 전이 요청의 NumericBudget 하나를 사용한다. DTO 생성과 Core 검증을 구분하고 직접 만든 DTO로 검증을 우회하지 못하게 한다.
- 종류별 통합 주기는 보유가 양수이면 정확히 한 그룹이고 수량=Owned이다. 같은 종류의 여러 그룹은 같은 진행이어도 InconsistentGameState로 거부한다. 여러 개체별 진행을 평균하거나 하나를 선택해 자동 이전하지 않는다. 미래 효과 전환은 이 통합 주기를 기준으로 별도 계약을 정의한다.
- 순서는 contentId Ordinal이다. 같은 종류의 다른 Period/생산량/identity는 현재 정의와 모순이므로 거부한다. 안정적인 키로 정렬하며 부동소수 변환·평균·개체별 Unity 객체를 사용하지 않는다.
- 초기 생성은 정책 InitialAmount/InitialCount를 읽고 n=0, 지급/사실 누계=0, 보유가 양수인 종류만 Progress=0 그룹을 만든다. 구매 후보는 n/Owned+1과 단일 그룹 수량 증가를 함께 계산한다. 최초 보유만 Progress=0으로 시작하며 추가 구매는 기존 진행을 유지한다.
- `GameplayStateLimits`(예정 Contracts)가 세션 전체 최대 정규화 그룹 1,024개와 정책의 자동화 정의 최대 64개를 검사한다. 입력 열거는 한계+1에서 중단하고, 현재 유효 그룹은 보유 종류당 하나이며 구매마다 그룹을 추가하지 않는다. 그룹 한계는 메모리 보호이며 플레이어 구매 수량/PurchaseLimit이 아니다. 초과는 `ProductionGroupLimitExceeded`, 잘못된 교차 합은 `InconsistentGameState`로 전체 후보를 거부한다. 그룹을 버리거나 보유를 줄여 성공시키지 않는다.
- 생산의 선택 시간 구간 128개와 그룹 수 한계는 별개다. 각 그룹/구간의 정확 계산·사실 후보가 공유 1,024회 예산을 초과하면 전체 요청 실패이다. 수량/회차마다 반복하지 않는다. 작은 정확 prefix로도 해결되지 않으면 진단과 원본을 유지하며 무음 한계 확대/부분 그룹 게시를 하지 않는다.
- 단건 명령은 `TapCommand` 또는 `PurchaseAutomationCommand`(targetId, quantity=1)의 값이다. UI 좌표·시계 접근·테마·게시 권한을 받지 않는다. 수명/소유/예상 revision과 명령 순서는 [GameSession](GameSession.md)이 검사하고 Core는 유효 정의·수량·정확 산술·사실 후보를 검사한다.
- 잔액/가격·그룹/기록 생성 중 어느 실패든 부분 후보를 반환하지 않는다. 다음 가격 조회/화면 포맷/피드백은 성공 후보의 추가 선행조건이 아니다.

## Step 2 값 모델 구현 범위

Contracts의 GameplayStamp/ProductionGroup/AutomationState/GameStateSnapshot/GameplaySnapshot과 GameplayStateLimits, Core의 GameplayStateValidator를 작성했다. CreateInitial은 정책의 초기 보유를 진행0/n0·빈 누계와 함께 생성한다. Validate는 소유/평가/동작 identity와 같은 revision의 상태·사실 교차 조건을 검사하고, 종류별 단일 주기를 검사한 contentId Ordinal 순서의 새 후보를 반환한다. CreateAutomation은 ExactValue 수량을 비음수 정수로 검사하는 입력 경계이며 완전한 정의/상태 검증이나 실행 허가가 아니다.

생성자 DTO는 방어 복사/열거 상한만 보장하며 로컬 음수·잘못된 참조/진행을 포함할 수 있다. 반드시 Core 검증 결과를 소비한다. BigInteger 필드는 분수를 담지 못하며 ExactValue 입력 경계에서도 분수 수량을 거부한다. 클래스 전체 입력 열거는 정해진 한계+1에서 중단하고, 전체 그룹 수는 산술 이전에 검사한다. 생성자 컬렉션 초과는 GameplayCollectionLimitExceeded, 전체 그룹 초과는 ProductionGroupLimitExceeded다. 입력 스트림 상한은 값 검증 전 메모리 보호이다. 여러 개체별 주기를 담은 기존 상태는 자동 변환하지 않는다.

GameplayStamp는 불투명 실행 Scope·동일 FeatureEvaluationStamp 참조·결합 identity·상태 revision을 표현하는 Step 2 값 계약이다. 향후 SessionContext는 이를 구성/정책 출처/시간 루트와 함께 소유한다. 현재 DTO만으로 라이브 세션 게시/권한 검사를 제공하지 않는다. 같은 실행에서 다른 게임/구성/테마를 임의 재해석하지 않는다. 프로토타입 정책/contents의 완전 결합 검사는 Step 3이다. 현재 모델은 사용한 게임 값/ID/참조의 유효성만 검사하며 정책의 input/layout 전체 검증은 기존 PrototypePolicyValidator를 사용해야 한다.

수치/카운터/그룹 합산·검증은 호출자가 준 NumericBudget 하나를 공유한다. 구매/생산 핸들러·GameTransitionCandidate·세션/시계/제품 지원은 아직 구현하지 않았다. 작성/정적 근거와 실제 NUnit 실행 대기는 [Step 2 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을 따른다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.


## Roadmap 02 Phase 2 Step 4 실제 구현

TapResourceTransition과 AutomationPurchaseTransition은 GameplaySnapshot과 예상 GameplayStamp 명령을 받아 GameTransitionCandidate를 반환한다. 후보는 새 불변 상태·FactSnapshot·단일 FactDelta·정확 획득/소비 값을 함께 가진다. 원본은 변경하지 않으며 기록 적용/최종 교차 검증 실패에는 Value가 없다.

구매는 현재 종류별 PurchaseIndex로 PrototypePolicyMath.Price를 계산하고 정확 비교/차감·Owned/n 증가·종류별 통합 주기의 수량 증가를 수행한다. 최초 보유만 진행0이고 추가 구매는 기존 진행을 유지한다. 정책/상태 검사·가격·차감·그룹·기록 집계/최종 검증이 같은 NumericBudget을 소비한다. 다음 가격 조회는 후보 성공 조건에 포함하지 않는다. 기능 실행 허가·최신 root 게시·중복/재진입·시간 정산은 Step 6의 GameSession 책임이다.

[Step 4 구현/정적 검증](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)에 경계/실패 사례를 기록했다. 실제 NUnit 실행은 Step 9이며 UI/포인터/피드백은 후속이다.
## Roadmap 02 Phase 2 Step 5 실제 구현

AutomaticProductionTransition은 GameplaySnapshot·SessionTimeState와 ProductionAdvanceCommand로 그룹별 TimePolicy/PrototypePolicyMath의 몫/나머지를 계산한다. 무소유는 그룹/생산0이며 양수 그룹 계산에 수량0을 넘기지 않는다. 입력은 contentId 순서이며 종류별 하나의 주기/전체 수량을 계산한다. 진행 순서 재정렬은 필요 없다. 매 회차/개체 반복을 하지 않는다.

생산 명령은 영수증 선두와 정확 HeadConsumed·선택 구간 수·마지막 적용 길이를 지정한다. ProductionTransitionCandidate는 게임/기록/delta 후보와 시간/pending 차감 후보를 함께 반환하며 어떤 실패에도 Value가 없다. 같은 NumericBudget으로 모든 선택 구간·그룹·기록/시간을 검증한다. [Step 5 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)의 실제 NUnit 실행은 Step 9이다.
## 20261202 request-local validation proofs

GameplayStateValidator reuses only successful checks of the exact immutable state/facts references under the same validator and NumericBudget object. Original and normalized pairs share the checked result. Cached checks still consume one operation; uncached/new pairs and other budgets/validators perform full checks. ConditionalWeakTable ties bounded32-entry buckets to the budget lifetime, preserving in-flight proofs across observer query budgets. No numeric limit reset/increase or delta/permission/publication bypass is introduced. Evidence and pending runtime tests: [purchase-budget fix](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md).
