# 시스템 개요

## 시스템명

ConditionEvaluation

## 목적

여러 소비 기능이 같은 입력 상태에서 같은 공통 조건 결과를 공유하도록 한다. 설계 정의이며 아직 제품 코드로 구현하지 않았다.

# 시스템 책임

- 조건 정의와 읽기 전용 상태·기록·실제 기능 상태를 받아 공통 판정 결과를 반환한다.
- 미달성과 참조 기능 차단·정의 오류를 구분해 전달한다.
- 조건 결과의 입력 revision을 드러내어 다른 상태에서 계산한 결과가 섞이지 않게 한다.

# 시작 조건

GameSession이 특정 revision의 조건 재평가를 요청할 때.

# 종료 조건

달성·미달성·차단·오류 결과를 반환했을 때.

# 관리 대상

판정 결과의 값 데이터. 업적 지급 여부·보너스 적용 이력·영속 조건 상태는 소유하지 않는다.

# 입력

조건 정의, 같은 후보 revision의 GameStateSnapshot·FactSnapshot, FeatureStateSnapshot.

# 출력

GameSession을 통해 GameState의 업적·보너스·해금 핸들러가 소비할 공통 결과와 차단 이유.

# 시스템 경계

읽기 전용 조건 판정이다. 직접 보상 지급·아이템 차감·체크값 변경을 수행하지 않는다. [Conditions](../03_Features/Conditions.md)의 기능 규칙을 따른다.

# 관련 System

- [ProgressRecords](ProgressRecords.md)
- [FeatureAvailability](FeatureAvailability.md)
- [GameState](GameState.md)
- [GameSession](GameSession.md)

# 제약 사항

Core의 순수 판정이며 항상 제공되는 기반이다. 업적·통계 화면에 의존하지 않는다. AND/OR·시간 조건·달성 유지·복원 재평가 정책은 해당 후속 단계에서 정한다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.

