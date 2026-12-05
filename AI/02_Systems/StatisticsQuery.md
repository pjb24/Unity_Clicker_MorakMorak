# 시스템 개요

## 시스템명

StatisticsQuery

## 목적

게임 상태와 사실 기록을 수정하지 않고 통계·다음 목표 안내 데이터를 제공한다. Step 2에서 기본 플레이 조회를 작성했으며 통계 메뉴·다음 목표 기능과 실제 세션 조회 포트는 후속이다.

# 시스템 책임

- 게시된 같은 revision의 상태·기록을 조회용 값으로 투영한다.
- 기능별 사용 가능 범주·미제공 원인을 구분하고 목표 추정에 필요한 입력을 읽는다.
- 추정 결과를 구매·보상 확정 상태처럼 저장하거나 실행하지 않는다.

# 시작 조건

GameSession이 활성 조회 기능의 통계·다음 목표 요청을 전달할 때.

# 종료 조건

조회 값 또는 계산 불가·차단 이유를 반환했을 때.

# 관리 대상

요청 단위 조회 결과. 라이브 게임 상태·조건 기록의 수집 수명을 소유하지 않는다.

# 입력

SessionSnapshot의 같은 revision 상태·사실 기록, 실제 기능 상태, 조회 범주·정의.

# 출력

GameSession·GamePresentation이 사용할 집계·범주·목표·추정값 또는 미제공 사유.

# 시스템 경계

읽기 전용 조회이다. 기록 갱신은 ProgressRecords, 게임 전이는 GameState, 메뉴·문자열·단위 표시는 GamePresentation의 책임이다.

# 관련 System

- [GameState](GameState.md)
- [ProgressRecords](ProgressRecords.md)
- [FeatureAvailability](FeatureAvailability.md)
- [GameSession](GameSession.md)
- [GamePresentation](GamePresentation.md)

# 제약 사항

Core에 두고 Unity 화면·테마에 의존하지 않는다. 탭/자동화 하위 범주의 차단이 전체 통계와 기록 수집을 차단하지 않는다. 집계 범위와 예상 시간 공식은 후속 Feature 정의를 따른다.

## Roadmap 02 Phase 2 실행 계약

기본 플레이 표시용 예정 `GameplayQuerySnapshot`은 같은 SessionReadSnapshot에서 자원 잔액·종류별 Owned/n·회당 생산량/Period·정확 현재 가격 또는 조회 오류·실제 가용성/사유를 반환한다. 환산 생산율은 허용된 보유 수×회당 생산량/Period의 정확 합이며 실제 지급/진행을 연속 생산으로 바꾸지 않는다. 전체 정의 생산율과 현재 허용 생산율은 명확히 구분한다.

Core의 기본 게임 조회와 Application의 세션 읽기 포트는 GrowthStatistics/NextGoal 기능을 새로 구현/지원 등록하는 것이 아니다. 통계 메뉴는 후속 로드맵이다. 조회/포맷은 명령의 NumericBudget과 별도 요청이며 가격/환산 조회 한계 실패를 잔액0/가격0/마지막 성공 캐시로 숨기지 않는다. 입력 성공 뒤 조회 실패도 이미 게시한 구매/획득을 취소하지 않는다. UI는 같은 revision 결과만 묶어 표시하고 낡은 결과를 새 구성과 합치지 않는다.

## Step 2 기본 조회 구현 범위

Contracts의 GameplayQuerySnapshot/AutomationQuery와 Core의 GameplayQuery를 작성했다. 같은 GameplaySnapshot/FeatureAvailabilitySnapshot 평가 문맥의 정규 상태를 읽어 종류별 보유/n·회당 생산량/Period·정확 가격 결과·기존 구매/생산 항목 가용성 및 전체 정의/현재 허용 생산율을 반환한다. 없는/중복 항목 요구·낡은 평가를 거부하고, 가격/생산율의 계산 한계는 해당 값의 FeatureValidationResult 오류로 노출한다. 실패한 조회값을 0/이전 캐시로 바꾸지 않는다.

조회는 별도의 호출자 예산 하나를 사용하며 게시/잔액/생산 진행/누계는 바꾸지 않는다. 전체 정의 생산율은 보유 수×회당 생산량/Period의 합이고 실제 허용 생산율은 기존 평가에서 해당 생산 기능/항목이 허용된 것만 합산한다. AutomationPurchase만 Off여도 허용 생산율은 유지된다. 이 기본 조회는 GrowthStatistics/NextGoal 구현/지원 등록이나 세션의 실제 조회 포트 완료가 아니다. SessionReadSnapshot 어댑터는 Step 6, 실제 UI 연결은 T1이다. [Step 2 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을 따른다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.

