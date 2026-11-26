# 시스템 개요

## 시스템명

ProgressRecords

## 목적

조건 판정과 집계에 필요한 사실 기록을 화면 기능과 독립적으로 유지할 수 있게 한다. 설계 정의이며 아직 제품 코드로 구현하지 않았다.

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

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.

