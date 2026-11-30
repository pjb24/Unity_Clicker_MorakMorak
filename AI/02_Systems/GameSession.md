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
- 구성은 초기화 시 검증/호환 확인 후 게시하며 실행·중단·종료 중 Apply는 거부한다. 구성/평가 revision과 소유 문맥이 낡은 실행 요청을 거부하고 실패 후보로 현재 루트를 바꾸지 않는다. 계약 원본은 [GameConfiguration](GameConfiguration.md)·[FeatureAvailability](FeatureAvailability.md)이며 실제 세션 구현은 후속 단계의 작업이다.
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

## 구성 실행 연결의 현재 범위

Step 6의 인스턴스별 FeatureConfigurationWorkspace는 구성 후보/적용과 수명·현재 적용 표식의 실행 검사 경계를 제공한다. 전체 GameSession 루트 구현은 아니다. 현재 생산/구매/저장 게임 호출부가 없으므로 대역으로 전체 기능을 완료한 것으로 계산하지 않는다.

향후 GameSession은 이 구성 경계를 소유하고 게임 상태/사실 기록/시간 후보가 모두 유효한 뒤 구성과 같은 묶음을 유일한 SessionSnapshot으로 게시해야 한다. 구성 전용 Applied 값과 별도의 가변 게임 루트를 각각 독립 게시하는 구조를 만들지 않는다. 실제 핸들러 도입 시 같은 현재 적용 표식과 적절한 ExecuteFeature/ExecuteItem 진입점을 사용하는 것이 필수 인수 조건이다.

실행 검사는 Running 수명·동일 Applied 객체의 평가·실제 기능/해당 항목 제공 상태를 확인한 뒤 콜백을 한 번 호출한다. 차단/미구현/낡은 표식/없는 항목은 콜백을 호출하지 않는다. 테스트 콜백의 차감/기록 0회·정상 1회와 사용자 실행 근거는 [Phase 2 완료 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261129_02_Phase02Completion.md)을 따른다. 실제 게임 핸들러 연결은 후속 책임이며 기본 제품 작업 인스턴스는 테스트 지원 적용을 거부한다.

허용된 콜백의 게임 상태 전이·내구성은 이 검사기의 책임이 아니다. 콜백 예외는 전파하고 재진입 가드는 해제하며, 이미 일어난 임의 외부 부작용을 되돌렸다고 주장하지 않는다. 실제 GameState 핸들러는 기존 설계대로 불변 후보를 만들어 전체 성공 후 게시해야 한다. 진행 데이터 보존/이전은 Roadmap 03을 따른다.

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

Phase 3 Step 5의 PresentationCompositionWorkspace는 [Architecture](../00_Project/ARCHITECTURE.md)의 최소 조립 경계이며 전체 GameSession의 상태/기록/시간 게시 구현이 아니다. 구성·테마 모두 초기화 전 Apply만 허용하며 실행 중 표현만의 교체도 제공하지 않는다. 같은 현재 구성/판정·테마/자원/뷰를 함께 게시하고 테마 후보 준비 실패는 이전 적용과 기능 요청/제품 지원을 보존한다. 현재 진행 문맥을 NewGame으로 낮추거나 새 staging workspace로 revision 이력을 초기화할 수 없다. 현재 루트 참조를 사용하는 ExecuteFeature/ExecuteItem만 실행 경계에 연결한다. 미리보기 재시작은 진행 데이터 없는 명시적 실행에만 사용하며 실제 호스트는 Step 6 책임이다.

Application은 Core·Contracts만 참조한다. SaveData·PlatformServices는 Contracts 포트로 사용하며 Infrastructure 구현을 역참조하지 않는다. UI가 상태나 기록을 직접 바꾸는 경로를 제공하지 않는다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.

