# 시스템 개요

## 시스템명

GameState

## 목적

게임 상태의 의미와 불변 조건을 소유하고 기능별 명령을 순수 상태 전이 후보로 계산한다. 설계 정의이며 아직 제품 코드로 구현하지 않았다.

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

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.

