# 시스템 개요

## 시스템명

GamePresentation

## 목적

중립적인 게임 계약을 선택된 테마와 Unity 화면·입력·피드백으로 표현한다. 설계 정의이며 아직 제품 코드로 구현하지 않았다.

# 시스템 책임

- 테마 에셋·표시 문구·입력 영역·피드백 매핑과 화면 구독 수명을 소유한다.
- 사용자 입력을 GameCommand·조회 요청으로 변환하고 세션의 읽기 전용 결과를 표시한다.
- 기능 상태·콘텐츠 잠금·구매 조건·처리 오류의 서로 다른 상태를 표현할 수 있게 한다.
- 재화·가격·생산량의 공통 수치 표시는 [Resource](../03_Features/Resource.md)의 단위·길이 계약을 따른다. 표시를 위해 게임 원본 값이나 계산 정밀도를 바꾸지 않는다.

# 시작 조건

세션 조회/요청 포트와 표현 구성이 연결되어 표시를 시작할 때.

# 종료 조건

화면 비활성화·교체·세션 종료 때 구독과 입력 연결이 해제되었을 때.

# 관리 대상

ThemeDefinition·Unity 에셋 참조·화면 표시 상태·입력/구독 수명. 진행 데이터와 밸런스 정의는 소유하지 않는다.

# 입력

GameSession의 상태/조회/피드백 값, 실제 기능 상태, 테마 선택 키·표현 에셋과 사용자 입력.

# 출력

플레이어에게 화면·피드백을 제공하고 GameSession에 명시적 요청을 전달한다. 제작자 설정 UI의 표현은 Editor 계층에서 같은 판정 계약을 사용한다.

# 시스템 경계

표현 책임이다. 가격·재화·효과를 직접 계산·수정하거나 저장하지 않는다. 테마의 가격·확률·저장 키 변경을 허용하지 않는다. Theme Off/실패를 자원·생산의 상위 의존성으로 만들지 않는다.

# 관련 System

- [GameSession](GameSession.md)
- [FeatureAvailability](FeatureAvailability.md)
- [StatisticsQuery](StatisticsQuery.md)
- [GameConfiguration](GameConfiguration.md)

# 제약 사항

Presentation은 Contracts·Application을 참조하며 Core·Infrastructure를 직접 사용하지 않는다. Unity 객체 null 검사는 [Coding Style](../01_Rules/CODING_STYLE.md)을 따른다. 구체 테마 형식·중립 표현 정책은 Phase 3에서 정하며 Scene 연결은 사용자가 수행한다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.

