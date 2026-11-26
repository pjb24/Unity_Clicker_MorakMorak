# 시스템 개요

## 시스템명

StatisticsQuery

## 목적

게임 상태와 사실 기록을 수정하지 않고 통계·다음 목표 안내 데이터를 제공한다. 설계 정의이며 아직 제품 코드로 구현하지 않았다.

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

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.

