# 시스템 개요

## 시스템명

GameSession

## 목적

외부 요청과 순수 전이를 조정하고 일관된 게임 상태·사실 기록을 한 세션으로 게시한다. 설계 정의이며 아직 제품 코드로 구현하지 않았다.

# 시스템 책임

- 세션 초기화·실행·종료 상태와 활성 구성/상태 revision을 소유한다.
- 실제 기능 상태·명령·시간/난수 표본을 순수 전이와 조건 판정에 전달한다.
- 같은 revision에서 계산한 상태·기록 후보를 조정해 한 루트로 게시하고 실패 후보는 폐기한다.
- 저장·화면 포트에 게시 결과를 전달하며 입력 거절·계산 오류·저장 결과를 구분한다.
- [시간 정책](../00_Project/TIME_POLICY.md)의 마지막 관측 앵커·미처리 구간·논리 시간·영수증을 소유한다. 게임 상태 게시와 정산 완료 커서 갱신을 함께 확정하고 실패 시 미처리 시간을 보존한다.

# 시작 조건

Bootstrap이 구성·환경 포트를 전달해 세션을 시작하거나 화면·환경에서 요청을 받을 때.

# 종료 조건

요청 결과가 반환되거나 종료 요청으로 새 요청 수락과 구독 수명이 끝났을 때. 종료 저장 보장 정책은 후속 결정이다.

# 관리 대상

유일한 라이브 SessionSnapshot 루트, 수명 상태, 활성 revision과 요청 처리 상태. 각 데이터 의미·전이 규칙은 Core 계약에 위임한다.

# 입력

GameCommand·Advance·조회/저장 요청, 구성·기능 snapshot, IClockSource·IRandomSource·ISaveStore 등 Contracts 포트. 실제 인터페이스 시그니처는 후속 구현에서 정한다.

# 출력

호출자에 전이/거절/오류 결과·revision, 표현 포트에 읽기 전용 상태·피드백, 저장 포트에 일관된 값 스냅샷.

# 시스템 경계

처리 순서와 게시의 책임이다. 가격·생산 공식·조건 식·저장 직렬화·렌더링을 구현하지 않는다. 오프라인·자동 구매·환생의 조정 진입점을 제공하되 세부 정책은 해당 Feature에서 정한다.

# 관련 System

- [GameConfiguration](GameConfiguration.md)
- [FeatureAvailability](FeatureAvailability.md)
- [GameState](GameState.md)
- [ProgressRecords](ProgressRecords.md)
- [ConditionEvaluation](ConditionEvaluation.md)
- [StatisticsQuery](StatisticsQuery.md)
- [SaveData](SaveData.md)
- [PlatformServices](PlatformServices.md)
- [GamePresentation](GamePresentation.md)

# 제약 사항

Application은 Core·Contracts만 참조한다. SaveData·PlatformServices는 Contracts 포트로 사용하며 Infrastructure 구현을 역참조하지 않는다. UI가 상태나 기록을 직접 바꾸는 경로를 제공하지 않는다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.

