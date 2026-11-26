# 시스템 개요

## 시스템명

FeatureAvailability

## 목적

제작자 설정을 보존하면서 구현 지원·의존 관계를 반영한 실제 기능·항목 상태를 제공한다. 설계 정의이며 아직 제품 코드로 구현하지 않았다.

# 시스템 책임

- 체크값, 구현 지원 목록과 의존성을 서로 다른 입력으로 취급한다.
- 기능·항목의 사용 가능 상태와 차단 원인·경로, 잘못된 구성 진단을 반환한다.
- 실제 실행과 화면이 같은 평가 revision의 결과를 사용하도록 읽기 전용 판정을 공급한다.

# 시작 조건

유효 구성 후보와 실제 구현 목록이 전달되거나 기능·항목 상태 판정이 요청될 때.

# 종료 조건

FeatureStateSnapshot 또는 구성 오류를 반환했을 때.

# 관리 대상

평가 revision의 기능·항목 상태와 진단. 제작자 체크값을 변경하거나 진행 데이터를 소유하지 않는다.

# 입력

GameConfiguration의 체크값·의존 정의, 구현된 핸들러의 지원 목록, 콘텐츠별 참조 기능 목록.

# 출력

GameSession·GameState·ConditionEvaluation·StatisticsQuery·GamePresentation에서 사용할 실제 상태와 원인·경로.

# 시스템 경계

기능 제공 가능성만 판정한다. 콘텐츠 조건 달성, 구매 재화·한도 검사, 상태 변경과 저장 정책은 다른 계약이다. 상세 규칙은 [FeatureConfiguration](../03_Features/FeatureConfiguration.md)을 따른다.

# 관련 System

- [GameConfiguration](GameConfiguration.md)
- [GameSession](GameSession.md)
- [GameState](GameState.md)
- [ConditionEvaluation](ConditionEvaluation.md)
- [StatisticsQuery](StatisticsQuery.md)
- [GamePresentation](GamePresentation.md)

# 제약 사항

Core의 순수 판정이다. 기능 의존 그래프와 어셈블리 참조 그래프를 혼동하지 않는다. 기본 체크값·라이브 적용 정책과 실제 판정기 구현은 Phase 2의 작업이다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.

