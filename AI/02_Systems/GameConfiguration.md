# 시스템 개요

## 시스템명

GameConfiguration

## 목적

파생 게임의 동작 정의를 검증하여 공통 로직에 읽기 전용 구성으로 공급한다. 설계 정의이며 아직 제품 코드로 구현하지 않았다.

# 시스템 책임

- 콘텐츠·밸런스·기능 체크값·테마 선택 키의 원본을 검증하고 구성 revision과 오류를 반환한다.
- 표현 에셋 원본과 게임 동작 데이터를 분리하며 유효하지 않은 정의를 활성 구성으로 노출하지 않는다.

# 시작 조건

정의 로더가 파생 게임의 DefinitionBundle을 전달하거나 새 구성 후보의 검증을 요청할 때.

# 종료 조건

유효한 GameDefinitionSnapshot 또는 구조화된 구성 오류를 반환했을 때.

# 관리 대상

콘텐츠·밸런스 정의의 값 스냅샷, 구성 revision과 검증 진단. 실행 중 재화·구매 내역은 관리하지 않는다.

# 입력

Infrastructure의 정의 로더에서 받은 파생 게임·콘텐츠·밸런스·기능 선택 정의. 최소 필드·읽기 쉬운 ID·중복·타입 참조 검증은 [식별자 정책](../00_Project/IDENTIFIER_POLICY.md)을 따른다. 실제 에셋 작성 형식은 Phase 2~3에서 정한다.

# 출력

FeatureAvailability·GameState·GameSession에 전달할 값 스냅샷 또는 필드·대상·원인을 포함한 오류.

# 시스템 경계

정의 검증 책임이다. 실제 기능 사용 가능 판정은 FeatureAvailability, Unity 표현 에셋은 GamePresentation, 진행 데이터 복원은 SaveData가 담당한다.

# 관련 System

- [FeatureAvailability](FeatureAvailability.md)
- [GameState](GameState.md)
- [GameSession](GameSession.md)
- [GamePresentation](GamePresentation.md)

# 제약 사항

Core의 순수 값 영역이다. ScriptableObject·Scene·파일 시스템을 직접 읽지 않는다. 플레이 중 구성 변경 지원·기본 체크값은 Phase 2에서 확정한다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.

