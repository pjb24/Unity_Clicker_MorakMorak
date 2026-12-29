# 시스템 개요

## 시스템명

GameSession

## 목적

외부 요청과 순수 전이를 조정하고 일관된 게임 상태·사실 기록을 한 세션으로 게시한다. 현재 제품은 기본 입력·자동 생산·시간 관측과 세션 게시를 연결한다. 진행 복원과 승인된 오프라인 구간의 영속 정산은 Roadmap03 Phase2 구현 범위다.

# 시스템 책임

- 세션 초기화·실행·종료 상태와 활성 구성/상태 revision을 소유한다.
- 실제 기능 상태·명령·시간/난수 표본을 순수 전이와 조건 판정에 전달한다.
- 같은 revision에서 계산한 상태·기록 후보를 조정해 한 루트로 게시하고 실패 후보는 폐기한다.
- 저장·화면 포트에 게시 결과를 전달하며 입력 거절·계산 오류·저장 결과를 구분한다.
- 구성은 초기화 시 검증/호환 확인 후 게시하며 실행·중단·종료 중 Apply는 거부한다. 구성/평가 revision과 소유 문맥이 낡은 실행 요청을 거부하고 실패 후보로 현재 루트를 바꾸지 않는다. 계약 원본은 [GameConfiguration](GameConfiguration.md)·[FeatureAvailability](FeatureAvailability.md)이며 실제 세션 구현은 후속 단계의 작업이다.
- [시간 정책](../00_Project/TIME_POLICY.md)의 마지막 관측 앵커·미처리 구간·논리 시간·영수증을 소유한다. 게임 상태 게시와 정산 완료 커서 갱신을 함께 확정하고 실패 시 미처리 시간을 보존한다. 오프라인 구간의 열기·닫기와 복귀 입력 입장은 같은 문서의 수명 전이 계약을 따른다. 오프라인 지급 후보의 파일 확인·세션 게시·보상 노출 순서는 [저장 정책](../00_Project/SAVE_POLICY.md)을 따른다.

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

진행 저장 소유/봉투·출처와 상태/사실·시간/관측/수명의 논리 필드/전체 캡처·복원 후보 검증·호환/명시 이전·확장/실패 보존·캡처/IO 입장·동시 요청/복원 채택·결과/재시도/알림·파일 쓰기/검증/교체·읽기/복구본 채택·예외/보장 원본은 [저장 정책](../00_Project/SAVE_POLICY.md)이다. GameSession은 같은 holder의 Applied/Definition·게임 문맥·최신 Pending을 캡처하는 책임을 가지며 물리 저장/직렬화를 직접 구현하지 않는다. 슬롯 입력/관측 경계 UTC 공급·일관 캡처 포트와 실제 복원 적용은 Phase2 구현이며 현재 공개 조회 snapshot만으로 완전 저장을 구성하지 않는다.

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

## Roadmap 02 Phase 2 실행 계약

Step 6~8의 구현 계약이다. 아래는 구현 전 설계 이력이며 현재 제품 연결은 뒤의 Step 8 조립 기록을 따른다. 기존 구성/미리보기 workspace와 순수 시간 후보를 전체 세션으로 보고하지 않는다.

### 단일 루트와 소유 문맥

- Application의 `SessionSnapshot` 한 개가 AppliedFeatureConfiguration(동일 객체), 검증된 정책/결합 identity, Contracts의 GameStateSnapshot/FactSnapshot/게시 시간 상태와 `SessionContext`를 묶는다. Contracts가 Application 타입을 역참조하지 않는다. UI에는 Contracts의 읽기 전용 `SessionReadSnapshot`/결과를 투영한다.
- SessionContext는 새 실행마다 새 불투명 Scope 참조, gameId, FeatureEvaluationStamp, 정책 결합 identity, 상태 revision을 식별한다. gameId/숫자 revision만 같아도 다른 Scope는 다른 실행이다. 상태 revision은 최초 루트 0, 상태/기록/논리 시간 게시마다 checked Int64 +1이며 상한은 `SessionRevisionExhausted`이다. 정지/재개/종료는 수명 검사와 입력 세대 무효화로 보호하며 새 게임으로 되돌리지 않는다.
- FeatureConfigurationWorkspace는 세션의 비공개 구성 실행 경계이다. 외부에 가변 workspace를 노출하지 않는다. 초기 후보 전체 검증→초기화 중 Apply→준비된 루트 게시→Running 순서로 실행을 연다. Apply 후 나머지 준비 실패 시 Running으로 전환하지 않고 이전 세션을 보존하며 후보만 닫는다. 새 초기화 실패를 기존 진행의 NewGame/성공으로 숨기지 않는다.
- 관측 상태(`ObservationState`: 마지막 앵커·순서 있는 pending)와 게시된 정산 커서는 세션의 같은 소유 문맥에 속한다. 관측은 루트 게임 revision을 바꾸지 않는 별도 원자 경계지만 외부 쓰기 경로는 없다. 정산 시 관측 revision도 검증해 pending 차감과 새 루트 교체를 한 번 확정한다. 조회는 게시 값만 읽고 pending을 지급으로 표시하지 않는다. 세션은 게시 root와 관측 상태를 함께 담는 비공개 불변 holder를 소유하고, 관측/정산 성공마다 이 holder 참조를 한 번 교체한다. 관측만 성공할 때는 같은 게임 root 참조/revision을 유지한다. 두 가변 필드를 순차 수정하거나 임의 콜백의 rollback에 기대지 않는다.

### 요청 순서와 revision

1. 주 스레드 동기 직렬 진입에서 세션 재진입을 먼저 거부한다(`SessionRequestInProgress`). 기존 구성 검사의 재진입→Running→동일 Applied→핸들러/기능→항목 순서/진단은 유지한다. GameplayPause는 구성 workspace의 새 enum을 만들지 않고 세션 부상태로 검사해 `GameplayPaused`를 반환한다.
2. 입력 admission은 부작용 없는 검사로 같은 Applied/기능·항목과 Scope/gameId/결합 identity/예상 상태 revision을 확인한다. 진입부터 낡은 요청은 `SessionOwnerMismatch`/`StaleSessionRevision`이며 생산을 처리했다는 이유로 자동 승격하지 않는다. Step 6에서 기존 workspace의 검사 로직을 공통 순수 검사 진입점으로 추출/재사용하고 최종 Execute 검사를 생략하지 않는다. 판정기를 복제하거나 무효 Action으로 게임 핸들러 성공을 흉내 내지 않는다.
3. 수신 command sequence는 0~Int64.MaxValue, 초기 미수신은 별도 bool이다. 동일 활성 실행에서 순증가하며 이미 수신/소비한 sequence 이하는 `DuplicateGameCommand`로 재실행하지 않는다. 실행에 입장한 명령은 실패도 소비하며 명시 재시도는 최신 문맥·새 sequence로 요청한다. 자동 재시도/무제한 입력 큐는 없다. 여러 동기 입력은 수신 순서이며 재진입은 예약하지 않는다.
4. admission을 통과한 입력의 처리 시각까지 한 번 관측한다. 앞선 유효 pending 전체를 순서대로 정산한 뒤 입력을 계산한다. 한 배치에 다 못 하면 입력은 `PendingTimeNotSettled`/원래 실패로 끝내고 먼저 처리 가능한 정확 prefix는 독립 Advance로 처리할 수 있다. 미래 입력을 보관해 나중 시각에 실행하지 않는다.
5. 선행 생산은 명령과 분리된 하나 이상의 원자 게시이다. admission에서 유효했던 예상 revision은 이 요청이 직접 성공시킨 선행 정산에 한해서 세션 내부 토큰으로 새 revision에 이어 준다. 다른 요청/세대/구성 변경을 허용하는 일반 rebase는 없다. 실제 입력 직전 마지막 Scope/Applied/루트 참조를 확인하고 Tap은 ExecuteFeature, 구매는 ExecuteItem을 정확히 한 번 도메인 전이 진입에 사용한다. 생산 게이트와 중첩 Execute를 하지 않는다.
6. 동일 입력 root에서 상태+기록+시간 후보/최신성 검증이 모두 성공한 뒤 루트 1회 게시한다. 게임 후보 실패는 그 입력 진입 루트를 보존한다. 이미 별도 게시한 선행 생산을 되돌리지 않는다. 다음 가격/조회 오류와 게시 후 알림/피드백 오류는 별도 결과이며 게임 성공을 실패로 바꾸어 재실행하지 않는다. 알림 호출까지 재진입 가드를 유지하고 각 구독자 예외를 경계에서 진단한다.

잘못된 payload는 위 실행/문맥/중복 검사 후 Core의 AutomationPurchase 결정표 순서(대상·수량/카운터→정책/n→가격→정확 잔액→후보)를 따른다. 선행 관측/정산 실패면 입력 도메인을 호출하지 않는다. 명령 결과는 선행 정산 게시 revision과 입력 성공 여부/최종 revision을 구분해 UI가 결과를 합쳐 성공 횟수를 늘리지 않게 한다.

실패 결과의 예정 `GameplayFailure`는 Code/FieldPath와 확인된 대상 ID·SessionContext·명령 sequence/시간 receipt를 보존하고 기존 FeatureDiagnostic/PolicyException 코드를 임의 통합하지 않는다. 정상 취소/차단/부족은 기능 결과, 정의/시계/불변 조건 오류는 책임 경계의 진단이다. 게시 후 알림 오류는 별도 진단이며 실패한 게임 후보를 성공 알림으로 발행하지 않는다.

### 시간 관측·정산과 수명

- 첫 유효 시계 표본은 앵커만 만든다. 같은 Counter의 0초 관측은 새 생산/receipt를 만들지 않는다. 양수 Running delta는 route·Applied/정책 identity·관측 순서와 함께 pending에 추가하고 앵커/관측 revision을 같이 교체한다. 실패 시 둘 다 보존한다. 다음 관측은 마지막 **관측** 앵커부터 계산하므로 정산 실패 구간을 다시 추가하지 않는다.
- `SessionTimeState`(예정)는 게시된 ActivePlay/Simulation, 마지막 완료 receipt, pending 선두의 부분 소비 위치를 표현한다. receipt는 기존 1~Int64.MaxValue/Last=0 계약이고 오래된 것은 AlreadyApplied, 앞선 prefix를 건너뛰면 OutOfOrder다. 부분 분할도 정확 길이/나머지·관측 identity를 보존하며 receipt와 command sequence는 별개다.
- 선택 구간 최대 128개/동일 NumericBudget 1,024회를 유지한다. `SessionTimeLimits`(예정 Contracts)의 pending 구간 최대 4,096개는 배치 한계와 별개인 메모리 보호다. 추가 전에 같은 route/identity의 연속 구간을 정확 병합할 수 있고 초과/합산 실패는 `PendingTimeCapacityExceeded`/수치 오류로 앵커/pending을 보존한다. 알려진 경과를 절삭/삭제하지 않고 정산 후 재관측한다. 구조 한계/관측 revision 상한도 checked 실패다.
- 정산 prefix의 모든 그룹·기록·논리 시간·receipt 후보를 만들고 마지막 유효성 확인 후 **루트 교체+prefix 차감**을 함께 확정한다. 뒤 그룹 실패도 앞 그룹만 게시하지 않는다. ClockCaptureState/PendingTimeState의 순수 산술/실패 계약을 재사용하되 각자 따로 가변 Current를 두지 않는다. 현재 단일 Pending/Committed만으로 여러 route/두 시간 축/부분 소비를 표현할 수 없으므로 Step 5~6에서 값 모델을 보완한다.
- GameplayPause/Suspend 경계까지의 Running 경과 관측은 보존하며 정산 실패로 경계 전환을 취소해 이후 정지 시간을 Running으로 오인하지 않는다. 유효 경계 표본조차 얻지 못하면 시간 입력을 fault 상태로 막고 기존 앵커/pending·수명 경계를 보존해 명시 복구를 요구한다. 임의 재기준화/정상 0초 성공은 없다.
- Pause 중 유효 관측은 앵커만 이동하고 두 논리 축은 정지한다. Suspend는 UTC 경계와 이전 Pause 여부를 보존하고 background 단조 차이를 넣지 않는다. Resume는 새 foreground 앵커와 UTC 후보를 한 번 경계화한다. 이 프로토타입은 Offline Off이므로 UTC 후보는 명시 제외 진단으로 닫고 지급하지 않는다. 기존 유효 Running pending을 먼저 처리한다. 중복 Suspend/Resume는 no-op, focus 상실만은 입력 취소다.
- 생산 기능/해당 항목 차단은 그 소비자의 진행/사실을 바꾸지 않는다. 허용된 다른 시간 축은 진행할 수 있으나 차단 경과를 나중 소급하지 않는다. 제작자 flag는 실행 중 바꾸지 않는다. 예전 Applied의 유효 pending이 있는 구성 변경은 호환 검토로 보류하며 새 설정의 Off로 지우지 않는다.
- Closing은 새 입력/늦은 콜백을 막고 입력 세대/구독을 해제한다. Dispose는 자기 자원을 한 번 해제하며 자기 외의 workspace/공유 에셋을 파괴하지 않는다. 저장/재실행 내구성·오프라인 승인 서비스는 Roadmap 03, 모바일 실증은 Phase 3이다.

## Roadmap 04 강화 구매 게시와 재요청

[강화 구매 후보](GameState.md#roadmap-04-강화-구매-후보와-게시)도 같은 세션의 동기 직렬 실행과 단일 루트 게시를 사용한다. 입장 전 거부는 명령 번호를 소비하지 않는다. 입장한 요청은 이후 정산·후보 계산·게시 검사가 실패하더라도 명령 번호를 소비한다. 같은 실행에서는 소비한 번호를 다시 실행할 수 없으며, 명시 재시도에는 새 번호와 현재 실행·리비전이 필요하다. 기존 검사 순서에서 이미 낡은 리비전이면 해당 진단을 먼저 반환한다.

성공한 루트를 게시한 뒤 구독 알림과 화면 피드백을 전달한다. 알림 중 재진입은 기존 세션 가드로 거절하며, 구독자나 화면 오류는 해당 진단으로 남긴다. 다음 가격 조회 오류와 후속 저장 결과도 성공 구매와 별개의 결과다. 이런 오류로 이미 게시한 상태나 구매 사실을 되돌리거나 같은 구매를 재실행하지 않는다. 결과는 선행 정산과 강화 구매의 게시 여부를 구별한다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.


## Step 5 시간 값/순수 정산 구현

Contracts의 GameplayTimeSegment는 실행 문맥·순증가 receipt·양수 정확 Duration·Running/GameplayPause/Suspended route·해당 구간의 허용 생산 ID를 방어 복사한다. 이 값은 실제 기능 허가가 아니며 Step 6이 같은 Applied의 허용 판정을 캡처해야 한다. 정책/구성 교체를 이 값으로 승인하지 않는다.

SessionTimeState는 같은 게임 revision의 두 논리 시간·마지막 완료 receipt·선두 부분 소비·최대4096개 pending을 보유한다. SessionTimeModel.Append는 새 불변 큐만 만들며 0초는 같은 값을 반환하고 receipt를 만들지 않는다. 연속 순서를 확인하며 가득 찬 큐/오류에는 원본을 보존한다. 기존 Application/PendingTimeState·ClockCaptureState는 단일 축/순수 계산의 기존 소비자를 위해 유지한다. Core가 Application을 역참조하지 않고 기존 TimePolicy의 정확 배분/주기 계약을 재사용한다.

선택 최대128개와 수치 예산1024회는 별개다. 선두부터 순서대로 마지막 구간만 정확 부분 소비할 수 있다. 부분 소비 receipt는 완료시키지 않고 원래 구간/길이와 HeadConsumed를 유지한다. 같은 receipt/소비 위치 재적용은 AlreadyApplied, 건너뛰는 위치는 OutOfOrder이다. 작은 prefix로 해결되지 않는 수치/그룹 오류는 실패로 남긴다. 자동 그룹 누락·시간 삭제/근사는 없다.

Running의 두 시간 축은 증가하며 생산 차단 ID의 진행/기록은 정지한다. GameplayPause/Suspended 구간은 두 축/생산에서 제외하고 앞선 Running pending은 유지한다. 오프라인 승인 route는 제공하지 않는다. 실제 관측 앵커/수명·최신성 검증과 한 번의 holder/root 교체는 Step 6~7에서 연결한다. 입력 전에 앞선 pending을 처리하고 기존 TimePolicy.OrderEvents의 만료→생산→입력 순서를 소비한다. 현재 활성 효과/부스트를 임의 구현하지 않는다.

[Step 5 구현/정적 검증](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을 따르며 실제 Unity/NUnit은 미실행이다.
## Roadmap 02 Phase 2 Step 6 실제 구현

Application/GameSession이 비공개 FeatureConfigurationWorkspace와 하나의 불변 holder를 소유한다. holder는 SessionSnapshot(Applied 객체·결합 정의·게임/사실·게시 시간), 관측 앵커/관측 revision·pending 시간, 수신 sequence와 pause/fault/closed 상태를 묶는다. 예정 SessionContext의 실행 소유/평가/결합 identity/revision은 기존 GameplayStamp를 사용한다. 별도 가변 게임/관측 필드를 순차 게시하지 않는다. 외부에는 Contracts/SessionReadSnapshot만 제공하며 관측 pending을 지급량으로 노출하지 않는다.

Create는 Step 3 로더가 검증한 결합 정의를 소비한다. CheckSessionDefinition으로 값/콘텐츠·정확 policy/binding identity·테스트 지원 경계를 재검사하고 같은 그래프/지원/정책 revision의 private workspace에서 초기화 Apply→게임/시간 후보→Running을 연다. 소스/제품 registry 검증과 실제 공급은 로더/Step 8 책임이다. 테스트 지원은 명시 allowTestSupport가 필요하며 제품 지원 목록을 변경하지 않는다. 기존 세션을 reset/re-Apply하는 API는 없다.

FeatureConfigurationWorkspace.CheckFeature/CheckItem은 Execute와 같은 순수 사전 검사를 사용한다. 무효 Action으로 허가를 흉내 내지 않는다. 세션의 재진입/스레드/종료 검사→기존 Running/동일 Applied/기능·항목→pause/예상 소유·revision→sequence 순서로 입장한다. 입장한 실패도 sequence를 소비하고 새 sequence의 명시 재시도만 허용한다.

입장한 입력은 주입 IMonotonicClockSource에서 한 번 관측한다. 앵커+pending 추가는 같은 holder 교체이며 게임 revision은 바뀌지 않는다. 앞선 pending이128개를 넘으면 PendingTimeNotSettled, 정산 산술/기록 실패면 원래 진단으로 입력 도메인 진입을 막는다. 독립 Advance로 정확 prefix/부분 길이를 정산할 수 있다. 관측 실패는 앵커/pending을 보존하며 정산 실패 후 다음 관측은 마지막 관측 앵커부터 시작한다.

선행 정산과 입력은 별도 게시이다. 이 요청이 직접 정산한 revision만 내부에서 이어 주고 외부의 낡은 예상 revision은 승격하지 않는다. 실제 입력은 최종 ExecuteFeature/ExecuteItem을 한 번 통과한다. 생산은 캡처된 모든 항목을 재검사하고 한 번의 비중첩 dispatch에서 전체 그룹 후보를 만든다. 모든 소비자가 제외된 구간은 지급/진행을 바꾸지 않는 시간 전용 후보로 처리한다. 게시 직전 게임/사실/시간을 같은 NumericBudget으로 최종 검증하고 holder/Applied/입력 stamp·다음 revision을 확인하여 holder를 한 번 교체한다.

GameSessionResult는 Error와 Current·EntryRevision·SettlementRevision·InputPublished·NotificationErrors를 분리한다. 실패 입력 앞에 이미 게시된 생산을 잃지 않도록 실패에도 Current와 정산 revision을 보존하는 결과이며 FeatureValidationResult의 후보 없음 계약과 구분한다. Published는 성공 root 교체 후 발생한다. 각 구독자 예외를 별도 진단에 담고 나머지 구독자에 전달하며 알림 동안에도 재진입을 막는다. 알림 실패는 게임 성공을 취소하거나 같은 명령을 재실행하지 않는다.

SetGameplayPaused는 경계 관측 후 pause 상태를 보존한다. 경계 관측 실패는 fault를 남겨 새 시간 입력을 막고 기존 유효 pending의 Advance는 허용한다. Close는 입력/관측/Advance와 늦은 요청을 차단하고 알림 구독을 해제한다. OS suspend/resume·시계 fault 복구/세대·실제 Unity 수명 어댑터·Dispose 소유는 Step 7에서 연결한다. 현재 포트만 존재하며 실제 Stopwatch/UTC를 읽지 않는다.

[Step 6 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)의 신규36개 NUnit은 작성/정적 분석만 완료했으며 실제 실행은 Step 9이다.
## Roadmap 02 Phase 2 Step 7 수명 연결

GameSession의 같은 불변 holder에 Suspended/UTC 시작 경계·입력 generation·제외 진단을 추가했다. GameplayPause와 SuspendedPaused를 보존하고 중복 pause/suspend/resume는 시계/receipt를 새로 만들지 않는다. Suspend는 직전 Running을 관측한 후 workspace를 Suspended로 전환한다. 경계 관측이 실패해도 수명 정지는 유지하고 새 시간 입력을 fault로 막는다. 기존 유효 pending은 그대로이며 foreground 복귀 후 정산한다.

Resume는 유효 UTC 경계와 새 foreground 단조 표본을 함께 준비한 뒤 Running/Paused로 돌아간다. background Counter 차이를 적용하지 않고 raw UTC gap은 OfflineProductionDisabled/GameplayPauseExcluded로 명시 제외한다. UTC 역행은 ClockRollback 진단·0 후보와 함께 구간을 한 번 닫으며 정상 지급 성공으로 취급하지 않는다. 실패한 복귀는 이전 경계/앵커/pending을 유지해 명시 재시도한다.

RecoverClock은 fault에서만 허용하는 명시 복구다. 새 앵커와 입력 generation을 만들되 알려진 pending은 보존한다. 측정 불가능한 경과를 0초 성공으로 숨기지 않고 ClockRecoveryExcludedUnmeasuredInterval 또는 ClockRecoveryExcludedUnmeasuredBoundaryAndWall로 구분한다. ExcludedWallDuration의 null은 미측정/미확정이며 실제 지급0과 다르다. 이 경로는 진행 reset·오프라인 승인·저장 복원이 아니다.

FocusChanged(false)는 시계를 읽거나 정지하지 않고 입력만 취소한다. pause/suspend/resume/복구 경계는 입력 generation을 바꾼다. SessionInputToken이 필요한 Tap/Purchase overload는 같은 세션/현재 generation을 검사한다. 기존 비토큰 API는 프로그램 서비스 요청 호환 경계이며 실제 플레이어 입력은 SessionLifecycleBinding이 발급한 SessionBindingInput으로 전달한다. 이 핸들은 binding 소유까지 확인하므로 빌린 같은 세션 재바인딩도 이전 포인터/콜백을 승격하지 않는다.

Tick은 한 요청 예산에서 관측과 최대 prefix(기본1개) 정산을 처리한다. Suspended Tick은 관측/지급하지 않는다. Dispose/Close는 한 번 종료하고 알림/입력 취소 구독을 해제한다. 바인딩 Dispose가 게시 알림 중 요청되면 현재 동기 요청 직후 소유 세션을 닫는다. session을 빌린 binding은 자신만 닫으며 세션/시계의 외부 소유를 침범하지 않는다. 실제 시계 공급자는 native handle/구독을 보유하지 않으며 세션이 주입 시계의 Dispose를 임의 호출하지 않는다.

[Step 7 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)의 신규30개 NUnit·합성 표본/정적 분석과 실제 Unity 콜백 증거를 구분한다. 실제 Scene/Editor 콜백은 Step 8 조립 후 Step 9/17에서 확인한다.
## Roadmap 02 Phase 2 Step 8 제품 조립

Bootstrap/PrototypeProductComposition이 실제 profile/graph/registry·구성/정책을 기존 codec/로더로 결합하고 고정 제품 지원과 IClockSource로 같은 GameSession·소유 binding·조회 포트를 준비한다. 시작 시 첫 단조 앵커를 검증하고 실패한 후보는 닫는다. GameSession.ReadGameplay는 같은 root의 게임/사실과 Applied.Availability를 캡처해 기존 GameplayQuery를 소비한다. 조회/다음 가격 실패는 게임 재실행이나 root 변경이 아니다.

PrototypeProductController.InitializeNewGame은 재진입/종료/실행 중 재적용을 먼저 거부하고 전부 준비된 후보를 ISessionBindingHost.Attach에 설치한 뒤 Current를 한 번 교체한다. 호스트 실패는 기존 binding/Current를 보존하고 후보만 Dispose한다. 다른 활성 host 소유는 기본적으로 교체하지 않는다. 기존 진행을 새 게임으로 낮추지 않으며 닫힌 실행 이후의 새 생성도 이름이 명시된 NewGame 요청이다.

PrototypeGameBootstrap은 배포 가능한 TextAsset 다섯 개와 SessionLifecycleHost를 명시 주입받는다. Start는 첫 새 실행만 초기화하며 disable/destroy는 컨트롤러를 닫는다. 재활성화가 자동 reset/새 실행을 만들지 않는다. 실제 입력은 준비된 binding, 읽기는 IGameplayQuerySource/Current를 사용하며 T1 UI는 후속이다. Scene은 사용자만 연결한다.

[Step 8 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)에 지원 범위·실제 조립/격리 테스트·Scene 연결을 기록했다. 신규26개 NUnit과 현재 전체 회귀는 아직 미실행이다.
## Step 9 제품 통합/실패 회귀 준비

## Step 10 Player UI의 명령/관찰 경계

GameSession.NextCommandSequence는 holder의 마지막 소비 번호를 기준으로 다음 값을 조회하며 최댓값 뒤는 null이다. binding의 sequence 생략 Tap/Purchase overload는 동일 직렬 요청 가드 안에서 이 값을 전달하고 한계는 GameCommandSequenceExhausted로 거부한다. 명시 sequence API/실패 소비/현재 stamp·Down input token 검사와 실행 게이트는 유지한다. UI 재연결이 새 명령 소유자나 새 게임을 만들지 않는다.

SessionLifecycleBinding.Subscribe는 기존 게시/입력 취소 관찰을 묶은 IDisposable lease를 반환한다. 구독자는 정확히 한 번 해제하고 폐기 후 콜백을 무효화한다. 조회/게시 관찰은 명령을 실행하지 않는다. 구체 구현/실제 확인은 [Step 10 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을 따른다. Step 9 실제 전체1,494개 성공은 확인 완료했고 Step 10 변경 후 신규45개를 포함한 전체1,539개는 사용자 실행 대기다. 아래 Step 9 준비 당시 기술은 이력이다.

실제 제품 composition과 고정 시계의 0.5초/탭 성장·종류별10초·반복/분수 설정·차단/중단/실패 회귀를 NUnit으로 작성했다. 제품 바인딩에서 이전 유효 pending을 명시 재시도할 수 있도록 SessionLifecycleBinding.Advance(maximumSegments,lastDuration)를 기존 GameSession.Advance에 연결했다. 이 요청은 새 관측/실패 입력 재실행 없이 수명/소유/재진입 경계를 유지한다.

[Step 9 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)의 작성/정적 근거와 실제 Unity 실행을 구분한다. 9-1/9-2 준비 완료이며 9-3 사용자 근거/Step 9 전체 완료는 대기다.
