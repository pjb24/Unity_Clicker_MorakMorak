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

## Roadmap 04 강화 단계와 구매 수량

현재 게임의 정의로 검증한 [강화 상품 ID](GameConfiguration.md#roadmap-04-공통-강화-상품-정의)를 기준으로 값을 관리한다. 같은 자동화 종류를 대상으로 해도 상품 ID별로 독립적이다. 단계·누적 구매량·가격 순번은 [수치 정책](../00_Project/NUMERIC_POLICY.md)의 비음수 정확 정수(`BigInteger`, 분모 1)와 자릿수 한계를 따른다.

|값|소유와 의미|새 게임|단건 구매 성공 시|
|---|---|---|---|
|강화 단계 `L`|GameState의 상품별 현재 강화 단계. 유효 효과의 산식에 전달한다.|0. 해당 상품으로 얻은 강화가 없는 단계다.|`L + 1`을 기본으로 한다. 효과별 상한과 단계 변경의 예외는 해당 Feature 정책이 명시한다.|
|누적 성공 구매량 `C`|상품 ID별로 성공 게시한 구매 수량의 합이다. ProgressRecords가 구매 사실을 집계하고 같은 리비전의 구매 상태와 일관성을 확인한다. 구매 한도 판정에 현재 `C`를 공급한다.|0|`C + 1`. 단건은 상품 1개를 구매한다.|
|다음 단건 가격 순번 `n`|가격 조회와 구매가 같은 상품의 현재 `C`에서 읽는 0부터 시작하는 파생값이다.|0. 첫 구매에 사용하는 순번이다.|이번 가격은 게시 전 `C`로 계산하고, 다음 조회는 1 증가한 구매 후 누적량을 순번으로 사용한다.|

- 새 게임에서 단계와 누적량이 모두 0으로 시작하고 성공한 1개 구매만 단계 1을 더하는 동안 `L = C`다. 이 조건이 성립하는 상품은 두 값을 같은 원본에서 읽을 수 있다. 비구매 지급이나 단계 초기화처럼 조건이 달라지는 예외를 채택하면 해당 정책에서 `L`의 변화와 보존을 정의하고 실제 성공 구매량과 독립적으로 검산한다. 상품 고유 단계 상한과 [구매 한도의 수량 집계](../03_Features/PurchaseLimit.md)는 각각의 정책을 적용한다.
- 조회·실패·차단은 세 값을 변경하지 않는다. 한 상품의 성공은 다른 상품의 단계·구매량·가격 순번에 영향을 주지 않는다. 초기 지급이나 외부 효과로 단계를 바꾸는 정책이 추가되어도 해당 변화 자체를 구매 성공으로 집계하지 않는다.
- 음수·분수는 `InvalidCount`로 거절한다. 증가 후보가 정수 자릿수 한계를 넘으면 수치 오류로 전이 전체를 거절한다. 가격식이 더 좁은 지수 범위를 요구하는 경우 변환 전에 순번을 검사한다. 가격식의 범위는 구매량이나 단계의 자료형 범위로 사용하지 않는다.
- 판매·환생에서 기존 성공량을 보존하거나 새 활성 범위를 여는 조건은 [구매 집계 수명과 이관](../03_Features/PurchaseLimit.md#집계-수명과-이관)을 따른다. 신규 강화 값의 이전·영속 표현은 저장 연계 정책에서 정의한다. 새 게임의 0을 기존 진행의 복원 기본값으로 사용하지 않는다.

## Roadmap 04 강화 가격과 차감

|경계|공통 계약|
|---|---|
|가격 입력|작성 정의의 `basePrice`와 상품 정책의 숫자 매개변수는 [수치 정책](../00_Project/NUMERIC_POLICY.md)의 정확 수치 문자열로 받는다. 정수·유한 십진·분수·십진 과학 표기 문자열을 정확 유리수로 해석하고, 숫자 토큰·누락·null·미지원 형식을 거절한다. `basePrice`는 양수이고 순번 0의 버림 전 값이다. 추가 매개변수의 필수 여부와 유효 범위, 반복 구매별 가격식은 해당 강화 정책이 정의한다. 상품 설정은 숫자 입력을 공급하며 수식 문자열이나 실행 코드를 받는 경계는 두지 않는다.|
|가격 순번과 차감 단위|상품의 현재 성공 구매량에서 [가격 순번](#roadmap-04-강화-단계와-구매-수량)을 읽는다. 정확 유리수는 가격식 계산에 쓰이며, **실제 강화 구매가 = floor(양수 가격식 결과)**다. 각 순번의 최종 결과를 결제 자원 1단위로 한 번 내린다. 가격식 결과가 1 미만이면 구매가 0을 허용하며, 구매 조건을 모두 통과한 성공은 수량 1과 실제 소비 0으로 기록한다.|
|조회·비교·기록|같은 상품 정의와 순번에는 조회와 명령이 같은 차감액을 산출한다. 구매 시 현재 세션 상태에서 다시 계산한 차감액을 정확 잔액과 비교한다. 성공 후보는 그 금액을 차감하고 소비 사실에도 같은 값을 기록한다. 표시의 단위 축약은 [자원 표시 규칙](../03_Features/Resource.md)을 따르며 가격·잔액·과거 구매 이력의 원본을 변경하지 않는다.|
|계산 실패|정의의 필수값 누락·잘못된 타입은 구성 오류이며 파싱·부호·분모 오류는 기존 수치 진단을 보존한다. 0인 기본 가격이나 비양수 가격식 결과는 `InvalidPricePolicy`로 거절한다. 좁은 지수 범위를 사용하는 식은 변환 전에 순번을 검사한다. 기존 `Power`를 쓰는 식의 지수 범위는 0~Int32.MaxValue이며 초과는 `InvalidPurchaseIndex`다. 입력·중간·최종 값은 수치 프로필의 크기 제한을 지키며, `NumericLimitExceeded`와 `OperationBudgetExceeded`는 별도 오류로 보고한다. 실패 결과를 가격 0이나 자원 부족으로 바꾸지 않는다.|
|공유 예산|구매 요청의 검증·시간 관측과 선행 정산·가격 연산·정확 비교와 차감·효과 및 사실 후보 계산·게시 전 수치 검증은 최대 1,024회의 예산 하나를 공유한다. `Power`의 내부 곱셈과 실제로 필요한 소수부 버림도 계상한다. 읽기 전용 조회는 별도 요청 예산을 사용한다. 다음 순번의 가격 계산 실패는 그 전에 성공 게시한 구매에 영향을 주지 않는다.|

기존 [자동화 단건 구매](../03_Features/AutomationPurchase.md)의 가격식과 적용 범위는 해당 기능 문서를 따른다. 이 계약은 탭·생산량·종류별 쿨타임 강화의 공통 경계다.

## Roadmap 04 강화 구매 허용과 거절

강화 단건 요청은 소유 기능과 상품 ID, 수량, 예상 실행 문맥을 사용한다. GameSession이 실행 문맥과 가용성을 검사한 뒤 GameState가 상품의 구매 조건을 검사한다. 앞선 검사에서 실패하면 해당 결과를 반환한다. 아래 진단은 강화 구매의 설계 계약이다. [세션 요청 순서](GameSession.md#요청-순서와-revision) · [기능과 항목의 가용성](FeatureAvailability.md#결과와-진단-계약)

|순서|검사|거절 결과|
|---|---|---|
|1|세션 진입과 구성 실행 문맥. 세션 재진입, 스레드, 종료, 복원 중 여부를 검사한 뒤 구성 재진입, Running, 현재 Applied 평가를 검사한다.|기존 세션·구성 진단을 반환한다. 낡은 적용 평가는 `StaleFeatureEvaluation`이다.|
|2|현재 평가에서 소유 기능과 그 기능에 속한 상품 항목의 가용성을 차례로 검사한다. 상품 항목 키는 소유 기능 ID와 강화 상품 ID로 조회한다. 실행 시 실제 핸들러도 확인한다.|기능 차단은 `FeatureUnavailable`과 평가의 차단 원인, 항목 차단은 `FeatureItemUnavailable`과 해당 원인을 제공한다. 알 수 없는 기능·항목이나 누락된 핸들러는 기존 구성 진단을 사용한다.|
|3|게임 일시정지, 예상 실행 소유·리비전, 필요한 입력 토큰, 명령 번호를 이 순서로 검사한다.|`GameplayPaused`, 소유 불일치 `SessionOwnerMismatch`, 오래된 리비전 `StaleSessionRevision`, 낡은 토큰 `StaleSessionInput`, 잘못되거나 재사용된 번호는 기존 명령 번호 진단을 반환한다.|
|4|입장한 요청의 시각까지 관측하고 선행 정산을 마친다. 정산 후 같은 실행의 최신 Applied와 상품 항목을 다시 검사하고 실행 게이트를 통과한다.|관측·정산 실패 또는 재검사 실패의 원래 진단을 반환한다. 이 요청이 직접 게시한 선행 정산만 예상 리비전에 이어 준다.|
|5|실행 게이트를 통과한 상품의 정의·소유 기능·효과 대상과 결제 자원이 유효한지 확인한다. 단건 수량은 정확히 1이고 현재 단계와 누적량은 유효한 비음수 정수여야 한다.|상품·목표·결제 참조·명령 형태 오류는 해당 정의 진단 또는 `InvalidPurchaseRequest`다. 음수·분수 수량과 상태값은 `InvalidCount`이며 수치 범위 오류는 원래 진단을 보존한다.|
|6|상품 고유의 구매 자격과 단계 상한을 검사한 뒤 [제작자 한도](../03_Features/PurchaseLimit.md#남은-한도와-구매-판정)에 구매 기능·상품 ID, 현재 누적 성공 구매량, 요청 수량 1을 전달한다. Off·설정 누락·명시적 무제한이면 제작자 수량 제한을 추가하지 않는다.|상품 자체 조건의 실패는 해당 정책의 사유를 반환한다. 유한한 남은 한도가 요청 수량보다 작으면 `PurchaseLimitReached`다. 요청 On의 유한 한도 실행 차단이나 판정 오류는 해당 진단을 반환한다.|
|7|현재 순번의 가격을 공유 예산에서 계산한다. [가격과 차감 계약](#roadmap-04-강화-가격과-차감)을 따른다.|가격 정책·순번·수치 범위·예산 오류의 원래 진단을 반환한다.|
|8|실제 정수 구매가를 같은 입력 상태의 정확 잔액과 비교한다.|잔액이 구매가보다 작으면 `InsufficientResource`다. 일치하거나 초과하면 구매 후보 계산으로 넘긴다.|

- 체크값 Off, 자체 미지원, 상위 의존성 차단은 같은 평가에 근거한다. 가용성이 닫혀 있으면 평가의 `RequestedOff`·`NotImplemented` 원인과 원인 기능·의존 경로를 유지한다. 같은 기능에 여러 원인이 있으면 모두 보존하며 제작자 체크값을 변경하지 않는다. 한도나 잔액으로 인한 구매 거절은 기능 가용성을 바꾸지 않는다.
- 여러 실패의 예로 기능 차단과 오래된 리비전이 겹치면 먼저 기능 차단을 반환한다. 요청이 실행에 들어간 뒤에는 상품 고유 조건 → 적용 한도 → 가격 산출 → 잔액 순으로 판정한다. 따라서 한도 도달과 잔액 부족이 겹치면 한도 도달이며, 가격을 계산하는 단계의 수치 오류는 잔액 비교보다 먼저 반환한다. 선행 정산이나 입력 검증에서 발생한 수치 오류는 그 검사 위치에서 즉시 반환한다.
- 거절한 구매는 비용·단계·누적량·효과·구매 사실을 게시하지 않는다. 이미 성공 게시된 선행 정산은 유지한다. 구매 허용은 후보 계산의 선행 조건이며, 후보 검증과 최종 게시 경계는 별도로 적용한다.

## Roadmap 04 강화 구매 후보와 게시

[강화 구매 허용 검사](#roadmap-04-강화-구매-허용과-거절)를 통과한 단건 요청은 선행 정산까지 반영된 동일한 입력 루트에서 계산한다. 아래 순서는 하나의 미게시 후보를 준비하고 검증하는 경계다.

|순서|담당과 처리|같은 게시에 포함할 값|
|---|---|---|
|1. 구매 상태 계산|GameState가 승인 판정에 사용한 정수 구매가를 정확 잔액에서 차감한다. 같은 상품의 단계와 누적 성공 구매량을 갱신하고, 해당 상품 정책에 따라 효과 변경과 영향을 받는 진행 상태를 계산한다.|변경된 잔액, 상품별 단계·누적량과 그로부터 읽는 다음 가격 순번, 대상 효과와 해당 진행 상태를 포함한다. 강화가 적용되지 않는 대상은 기존 값을 사용한다.|
|2. 구매 사실 대조|ProgressRecords가 같은 입력과 출력 리비전에 대응하는 [강화 구매 사실](ProgressRecords.md#roadmap-04-강화-구매-사실)을 적용한다. 실제 소비·수량·단계 전후가 구매 상태와 맞는지 대조한다.|상품별 구매 누계와 자원 소비 기록을 포함한다. 구매가 0인 유효 성공도 구매 수량 1을 기록한다.|
|3. 재검사와 게시|GameSession이 같은 요청 예산에서 후보의 상태·사실·시간 정합성을 검증한다. 현재 입력 루트와 소유·적용 구성·실행 상태가 아직 일치하고 출력이 입력에서 정확히 한 리비전 증가했을 때 루트를 한 번 교체한다.|상태·기록·시간 문맥은 같은 게시 리비전으로 결합한다. 구매 자체로 경과를 추가하거나 미처리 시간·오프라인 승인분을 소비하지 않는다. 정산과 효과 전환의 경계는 해당 강화 정책을 따른다.|

- 계산·기록 검산·수치 예산·최신성 검사 중 실패하면 전체 후보를 폐기한다. 이때 구매 후보에 전달된 입력 루트의 잔액·단계·누적량·효과·생산 진행·기록·리비전과 정산 소비 위치를 보존한다. 실패 원래 진단을 반환한다. 새로 관측된 미처리 경과와 이미 별도로 게시한 선행 생산은 각 확정 경계에 남는다.
- 강화 적용 시점, 진행 중인 생산 회차의 처리와 효과 산식은 각 강화 정책에서 확정한다. 런타임 상태와 사실을 저장할 필드, 이전 저장의 호환, 강화 소비와 오프라인 지급의 검산은 [저장 정책](../00_Project/SAVE_POLICY.md)에 연결하는 후속 결정이다.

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
