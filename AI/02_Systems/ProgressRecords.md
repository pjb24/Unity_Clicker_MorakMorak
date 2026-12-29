# 시스템 개요

## 시스템명

ProgressRecords

## 목적

조건 판정과 집계에 필요한 사실 기록을 화면 기능과 독립적으로 유지할 수 있게 한다. Step 2에서 불변 사실·정확 집계 후보 모델을 작성했으며 실제 명령/세션 게시·영속 저장은 후속이다.

# 시스템 책임

- 게시 후보에 대응하는 획득·소비·보유 변화·유효 입력 등의 사실 delta를 기록 후보에 반영한다.
- 현재 상태와 누적 사실을 구분하고 같은 세션 revision에 대응하는 기록 스냅샷을 공급한다.
- 조건 소비자가 사용할 데이터의 의미를 관리한다. 구체 집계 기간·환생 초기화 범위는 후속 정책을 따른다.

# 시작 조건

GameSession이 성공 후보의 사실 delta와 이전 FactSnapshot을 전달할 때.

# 종료 조건

새 기록 후보 또는 기록 적용 실패를 반환했을 때.

# 관리 대상

FactSnapshot의 스키마·의미와 기록 갱신 후보. 라이브 루트 게시와 영속 저장은 담당하지 않는다.

# 입력

성공한 게임 전이의 의미 있는 사실 delta, 이전 기록과 필요한 구성 정보.

# 출력

GameSession에 기록 후보를, ConditionEvaluation·StatisticsQuery에 읽기 전용 사실 계약을 제공한다.

# 시스템 경계

기록 데이터의 책임이다. 조건 달성·보상 지급·통계 화면 표시 여부는 결정하지 않는다. GrowthStatistics Off만으로 활성 조건에 필요한 기록 갱신을 중단하지 않는다.

# 관련 System

- [GameState](GameState.md)
- [GameSession](GameSession.md)
- [ConditionEvaluation](ConditionEvaluation.md)
- [StatisticsQuery](StatisticsQuery.md)
- [SaveData](SaveData.md)

# 제약 사항

Core의 순수 갱신이다. 기록과 게임 상태는 GameSession이 함께 게시한다. 전체 이벤트 로그를 무조건 영구 보관하는 설계를 의미하지 않으며 필요한 집계·보존 정책은 후속 정의 대상이다.

## Roadmap 02 Phase 2 실행 계약

Step 2의 `FactSnapshot`/`FactDelta`는 Contracts의 불변 값, 검증/집계 후보 생성은 Core 책임이다. 전체 사실 이벤트를 영구 축적하지 않고 **현재 세션의 정확 누계와 이번 게시 delta**를 제공한다. 저장/환생별 보존 기간은 후속 로드맵에서 별도로 정의한다.

| 집계 키 | 보존할 값 |
|---|---|
| 자원 ID | Tap 획득 합, AutomaticProduction 획득 합, 전체 획득 합, AutomationPurchase 소비 합 |
| 유효 탭 | 성공 게시된 유효 탭 수(BigInteger), 획득 원인 `Tap` |
| 자동화 ID | 성공 구매 수/정확 소비 합, 자동 생산 획득 합, 완료 개체 회차 합 `Σ(completed×quantity)` |

- 획득/소비는 비음수 ExactValue, 횟수는 비음수 BigInteger로 4,096자리 한계를 지킨다. 상태의 n=해당 종류 성공 구매 누계, 잔액=정책 초기 잔액+획득 합−소비 합, Owned=정책 초기 보유+성공 구매 수를 같은 후보에서 대조한다. 첫 프로토타입의 다른 지급/판매/리셋은 없으며 후속 기능 추가 시 식을 명시 확장한다.
- 구매 delta는 대상/자원 ID, 원인 `AutomationPurchase`, 수량 1, 정확 소비 가격, 이전/새 Owned와 n을 가진다. 생산 delta는 그룹별 completed/적용 quantity/정확 지급 합과 원인 `AutomaticProduction`을 담는다. 그룹별 completed만 누적하면 병합 방식에 따라 값이 달라지므로 영구 누계는 completed×quantity이다. 추가 구매/초기 지급 자체는 완료 회차가 아니다.
- delta는 입력/출력 상태 revision·세션 소유 문맥 및 이번 정산 receipt 범위를 식별한다. 0회 생산의 진행/시간 변경은 허용하지만 획득/완료 누계를 올리지 않는다. 실패·차단·관측만의 성공은 탭/구매/생산 성공 사실이 아니다.
- 기록 후보도 전이의 동일 NumericBudget을 사용한다. 누계 초과·알 수 없는 ID/원인·중복 delta·상태/기록 모순은 `InvalidFactDelta`/`InconsistentGameState` 또는 원래 수치 오류로 전체 후보를 거부한다. 라이브 게시와 알림은 GameSession 책임이다.
- 이번 delta는 명령 결과/게시 알림에 한 번 제공한다. 늦은 구독자는 최신 누계를 조회하고 과거 효과/획득을 재생하지 않는다. 구독자가 로그를 보관할 수 있어도 제품 세션은 무제한 이벤트 이력을 갖지 않는다. GrowthStatistics Off와 필요한 기록의 수명은 독립이다.

## Roadmap 04 강화 구매 사실

강화 단건 성공 사실에는 상품 ID와 소유 강화 기능, 효과 대상 범위와 필요한 대상 ID, 결제 자원 ID, 구매 수량 1, 실제 정수 소비액, 단계와 누적 성공 구매량의 변경 전후 값, 같은 실행의 입력·출력 리비전을 담는다. 진행에 적용한 효과 정책은 게시된 구성 문맥과 연결한다. 사실은 기존 자동화 보유 구매·탭·생산 획득과 구별한다.

상품별 성공 구매량 및 결제 자원별 실제 소비를 정확히 집계해 [구매 후보](GameState.md#roadmap-04-강화-구매-후보와-게시)의 잔액·단계·수량과 대조한다. 구매 사실은 게시된 성공에 한 번 반영된다. 통계 화면의 설정은 필수 기록 생성에 영향을 주지 않는다. 복원 검산에는 [강화 단계와 구매 저장 원본](../00_Project/SAVE_POLICY.md#roadmap-04-강화-단계와-구매-원본)의 대상별 누계를 사용한다.

[구매 한도의 공유 집계](../03_Features/PurchaseLimit.md#성공-수량의-원본과-공유-집계)는 상태의 구매 순번과 같은 게시 리비전의 구매 사실 누계를 대조한다. 구매 방식별 별도 누계를 한도 입력으로 만들지 않는다. 한도 미적용 중 성공한 구매도 대상의 성공 수량과 실제 소비를 기록한다.

## Step 2 사실 후보 구현 범위

Contracts의 GameplayFactKind/GameplayFact/FactDelta/AutomationFacts/FactSnapshot과 Core의 ProgressRecordModel을 작성했다. Apply는 같은 입력 문맥의 유효 상태/기록, 제안된 다음 상태와 타입별 사실 delta를 받아 새 정확 집계 후보를 만든다. Tap/단건 구매는 delta당 한 건, 생산은 receipt 순서의 여러 그룹 사실 또는 완료 없는 빈 시간 delta이다. 현재 섞인 명령 delta는 거부한다. receipt 범위는 기존 최대128개, delta 사실 항목 상한은1,024개로 GameplayStateLimits가 소유한다. 이 상한도 실제 요청의 1,024회 수치 예산을 늘리지 않는다.

구매 사실의 이전/새 Owned/n·정확 소비, 생산 사실의 완료 회차×적용 수량/금액·그룹 정의·receipt 범위/순서·같은 receipt/종류/진행 중복과 수량 합을 검사한다. 누계와 잔액·보유·n의 교차 조건이 어긋나거나 뒤 집계가 실패하면 부분 후보를 노출하지 않는다. 서로 다른 진행의 그룹은 별도 사실이고 같은 그룹의 다른 receipt는 별도 구간이다. 원본 누계나 입력 컬렉션은 변경하지 않는다.

이 모델은 제안된 사실의 의미/정확 집계를 검증한다. 가격 산출/단건 실행은 Step 4, 실제 시간/그룹별 완료 회차·진행 계산은 Step 5, 중복 요청/receipt의 라이브 소비·게시 권한은 Step 6이다. Apply를 같은 원본에 반복 호출하면 같은 후보를 계산할 수 있지만 이미 반영된 다음 기록에 과거 delta를 다시 적용하는 것은 revision 불일치로 거부한다. 내구 exactly-once/무제한 이벤트 저장·통계 메뉴 지원은 제공하지 않는다. [Step 2 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)에 테스트/정적 검증을 남긴다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.

