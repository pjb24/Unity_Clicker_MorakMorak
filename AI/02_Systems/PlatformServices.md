# 시스템 개요

## 시스템명

PlatformServices

## 목적

실제 환경의 시계·난수·기기 저장·앱 수명 입력을 교체 가능한 포트로 제공한다. Phase 2 Step 7에서 시계 공급자/최소 수명 호스트를 작성했으며 제품 조립과 실제 Unity 연결은 후속이다. 난수/저장 등 나머지 서비스의 구현 완료를 뜻하지 않는다.

# 시스템 책임

- 실제 환경의 표본·저장 입출력과 오류를 값 계약으로 전달한다.
- Unity·OS 접근을 이 경계에 가두고 플랫폼 정보를 게임 계산에 직접 유출하지 않는다.
- 앱 수명 변화를 세션 수명 요청으로 전달할 수 있게 한다.

# 시작 조건

Bootstrap이 포트를 구성하고 GameSession·SaveData가 표본·저장 동작을 요청하거나 앱 수명 입력을 받을 때.

# 종료 조건

표본·저장 결과·오류를 반환하거나 애플리케이션 종료로 포트 수명이 끝났을 때.

# 관리 대상

실제 서비스 핸들·기기 경로·시계/난수 공급 상태·환경 구독 수명. 재화·업적·게임 상태는 관리하지 않는다.

# 입력

Contracts 포트의 시각·난수·물리 저장 요청과 실제 앱 수명 이벤트.

# 출력

GameSession·SaveData에 Epoch/Counter/Frequency·UTC 경계 표본과 바이트/문자열 등 저장 값·오류를 전달한다. 시간 값의 원본 단위와 변환은 [시간 정책](../00_Project/TIME_POLICY.md)을 따른다.

# 시스템 경계

환경 연결 책임이다. 생산량 계산·오프라인 보상·게임 초기화·상태 게시를 수행하지 않는다. 에디터 설정 변경·빌드·Scene 조작 도구를 이 System에 포함하지 않는다.

# 관련 System

- [GameSession](GameSession.md)
- [SaveData](SaveData.md)

# 제약 사항

Infrastructure에 두고 Contracts로만 외부와 연결한다. 테스트에서는 고정 시계·난수·메모리 저장 대역으로 교체할 수 있어야 한다. 시간 원천·단위·표본 오류와 수명 입력 정규화는 시간 정책을 따른다. 실제 플랫폼 카운터와 콜백의 적합성은 구현 후 별도 검증한다.

## Roadmap 02 Phase 2 실행 계약

- Step 7의 예정 Contracts `IClockSource.ReadMonotonic()`은 `FeatureValidationResult<MonotonicClockSample>`을 반환한다. sample은 불투명 Epoch·signed Int64 Counter·positive Int64 Frequency만 가진다. `ReadUtcBoundary()`는 UTC ticks 결과이며 시계 읽기 실패도 명시 결과다. Contracts 포트에 Core의 중첩 TimePolicy.ClockSample을 노출하지 않고 Application 어댑터에서 변환해 기존 정확 변환을 재사용한다.
- Infrastructure의 예정 `StopwatchClockSource`는 System.Diagnostics.Stopwatch.GetTimestamp/Frequency를 읽고 인스턴스 원점/주파수 수명 동안 Epoch를 유지한다. 다른 원천/새 원점은 다른 Epoch이다. 실제 오류를 UTC·Unity scaled delta로 대체하지 않는다. 수치 변환/정산 권한은 이 어댑터에 없다.
- Unity OnApplicationPause/OnApplicationFocus/Update/종료 입력의 수집은 Bootstrap의 얇은 MonoBehaviour 호스트가 소유하고 같은 세션의 수명/Advance/입력 취소 포트로 직렬 전달한다. Infrastructure가 Bootstrap/Presentation을 참조하지 않는다. focus만으로 생산을 정지하지 않으며 Pause true/false 중복은 세션이 정규화한다.
- 호스트 disable/종료/세션 교체는 세대 토큰을 무효화하고 자신이 등록한 콜백만 해제한다. 늦은 표본/콜백은 새 세션에 전달하지 않는다. 실제 Scene 생성/연결/콜백 재현은 구현 후 사용자 절차로 안내한다. 현재 Step에는 Scene 수동 작업이 없다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.


## Phase 2 Step 6 최소 시계 포트

세션 관측을 격리하기 위해 Contracts/IMonotonicClockSource.ReadMonotonic과 MonotonicClockSample을 먼저 추가했다. Epoch/Counter/Frequency와 실패 결과만 전달한다. Step 6 테스트는 합성 표본 공급자이며 실제 시계를 읽지 않는다. Step 7의 실제 시계/UTC 경계 포트는 이 단조 포트를 재사용·확장한다. [Step 6 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을 따른다.
## Roadmap 02 Phase 2 Step 7 실제 구현

Contracts/IClockSource는 기존 IMonotonicClockSource를 확장해 UtcBoundarySample을 전달한다. Infrastructure/StopwatchClockSource의 기본 생성자는 GUID 도메인과 Stopwatch.GetTimestamp/Frequency·DateTime.UtcNow.Ticks의 격리된 세 읽기 지점을 연결한다. 실패를 명시 결과로 반환하고 주파수 변경/범위 오류를 거부한다. Core/Application은 직접 환경 시각을 읽지 않는다. 주입 reader 생성자로 고정 표본/예외를 검증하며 실제 환경 읽기와 대조한다.

직접 시계 접근의 정적 예외는 ValidationPolicy.json에 이 파일의 세 callsite에 한해 정확 path/code/line/token/사유로 등록했다. 다른 계층/추가 호출은 예외가 아니며 이동/삭제된 허용 항목도 실패한다. 기존 ClockException/StaleException host fixture를 재사용한다.

Bootstrap/SessionLifecycleHost는 주입 SessionLifecycleBinding만 소유한다. Update/OnApplicationPause/OnApplicationFocus와 disable/destroy/quit를 전달하며 자체 NewGame/지원 등록을 하지 않는다. Attach는 활성 foreground 호스트에 한 번 설치하고 같은 binding 중복 설치는 no-op이다. 교체는 이전 binding을 닫은 뒤 수행하며 disable/종료는 참조를 끊고 Dispose한다. 재활성화가 새 게임을 자동 생성하지 않는다. 세대/차단·소유/빌림·재진입 중 지연 Dispose는 Application 바인딩에서 관리한다.

Bootstrap asmdef는 기존 설계 맵에 선언된 Contracts/Application 참조만 사용하며 Core/Infrastructure/Presentation에서 Bootstrap을 역참조하지 않는다. 실제 제품 공급은 Step 8이다. Inspector 컴포넌트 메뉴의 Editor 전용 Log Session Lifecycle은 현재 State/Generation/Faulted/Simulation/경계 진단을 Console에 한 번 출력하는 수동 관찰 보조다. Scene 연결/실제 콜백 확인 절차는 [Step 7 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을 따른다.