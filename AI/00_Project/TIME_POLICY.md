# 목적

시간 원천·단위·수명·경계·실패 처리를 정의한다. 시간 측정과 게임의 생산·부스트 정책을 구분하며 관측한 유효 경과가 정산 실패나 분할 처리 때문에 사라지지 않도록 한다. 설계 계약이며 Unity 제품 코드 구현 완료가 아니다.

# 원천과 단위

| 용도 | 계약 |
|---|---|
| 실행 중 경과 | PlatformServices가 공급하는 단조 Counter/Frequency와 ClockEpoch |
| 실행 간·백그라운드 구간 | UTC Instant의 차이; 로컬 시각으로 계산하지 않음 |
| 공통 게임 시간·기간·주기·남은 시간 | [수치 정책](NUMERIC_POLICY.md)의 비음수 정확한 유리수 **초** |
| UTC 순간 저장 | .NET UTC ticks, 0001-01-01T00:00:00Z부터 100ns 단위의 정수 문자열 |
| 화면 시간 | 내부 값의 표시 변환일 뿐이며 정산 입력으로 되돌리지 않음 |

실행 중 공급 후보는 `Stopwatch.GetTimestamp()`·`Stopwatch.Frequency`이다. 기본 플랫폼의 카운터 성질과 주파수를 확인한 어댑터만 사용한다. IsHighResolution만으로 정확도·모든 플랫폼의 단조성을 보증했다고 판단하지 않는다. 단조 경과를 제공할 수 없으면 TimeSourceUnavailable이며 UTC·Unity scaled time으로 조용히 대체하지 않는다. 실제 플랫폼 검증은 구현 후 사용자 실행 대상이다. [Stopwatch 공식 문서](https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.stopwatch)

UTC 공급은 `DateTimeOffset.UtcNow.UtcDateTime.Ticks`를 사용한다. 저장 해상도 100ns는 실제 기기 시계의 정확도를 뜻하지 않는다. UTC는 사용자가 변경할 수 있는 기기 시각이며 서버 검증·시간 조작 방지를 보장하지 않는다.

# 표본과 변환

ClockSample은 ClockEpoch, signed Int64 Counter, positive Int64 Frequency를 갖는다. 경계 표본에는 UTC ticks를 함께 기록한다. ClockEpoch는 같은 카운터 원점·주파수의 유효 수명을 식별하는 불투명 토큰이며 콘텐츠 ID 정책을 선결정하지 않는다.

```text
elapsedSeconds = (BigInteger(currentCounter) - previousCounter) / frequency
```

- Counter는 Int64 전체 범위, Frequency는 1~Int64.MaxValue이다. 차이·곱은 먼저 BigInteger로 계산한다. Int64 뺄셈을 먼저 해서 overflow를 만들지 않는다.
- 같은 Epoch·주파수의 비감소 표본만 차감한다. 같은 Counter는 경과 0이며 유효하다.
- 카운터 1틱·Frequency 3이면 경과는 정확히 1/3초이다. 먼저 정수 ms·100ns·double 초로 잘라서 나머지를 버리지 않는다.
- CounterRegression·ClockDomainMismatch·FrequencyChanged·InvalidFrequency는 오류이다. 기존 앵커와 미처리 경과를 보존하고 잘못된 표본을 소비하지 않는다.
- 새 프로세스/재개 기준점에서는 새 단조 앵커를 만든다. 이전 프로세스의 Counter를 저장해 새 Counter와 차감하지 않는다. 실행 중 예상하지 못한 원천 교체는 자동 재기준화하지 않고 오류·복구 경계로 전달한다. 복구 때 미측정 구간을 성공한 0초로 숨기지 않는다.
- DateTime·TimeSpan·Unity Time을 Core/Application에서 직접 읽지 않는다. `deltaTime`·timeScale·프레임 수는 권위 있는 경과 시간의 대체 입력이 아니다.

# 논리 시간 축

| 시간 축 | 증가하는 구간 | 소비자 |
|---|---|---|
| ActivePlay | Running 중 유효 단조 경과 | 탭 간격·콤보, 활성 플레이 기록 |
| Simulation | ActivePlay + 정책이 승인한 오프라인 경과 | 생산 주기·쿨타임·기간제 생산 부스트 |
| UtcInstant | 기기 UTC 순간 | 저장 기준점·실행 간 구간 식별 |

메뉴를 열었다는 사실이나 timeScale 변경만으로 Running을 바꾸지 않는다. 명시적 GameplayPause에서는 두 게임 시간 축을 멈추며 관측 앵커는 갱신해 재개 때 정지 구간을 생산으로 합치지 않는다. 일시정지 시간을 잔여 생산으로 뒤늦게 지급하지 않는 것은 명시적 게임 정지 정책이며 작은 유효 생산량을 버리는 것과 구분한다.

부스트는 Simulation의 `[시작, 만료)` 구간에만 활성이다. 승인된 오프라인 시간이 있으면 그만큼 부스트의 남은 시간도 진행한다. Offline Off·제외 시간은 Simulation에 넣지 않는다. 오프라인 배율·상한·부스트별 생산 기여·보상 계산은 Roadmap 03과 해당 Feature에서 정한다. 승인되지 않은 원시 UTC 간격을 부스트·생산에 먼저 적용하지 않는다.

# 백그라운드·정지·재실행

1. Running→Suspended 경계에서 마지막 foreground Counter와 UTC 표본을 묶어 관측하고, 아직 미게시된 Running 경과를 원장에 남긴다.
2. Suspended 동안 단조 차이를 active 생산으로 넣지 않는다. 백그라운드 콜백이 발생해도 이 규칙은 같다.
3. Resume에서 UTC로 하나의 불변 wall interval 후보를 만들고 새 foreground Counter를 기준점으로 잡는다. 백그라운드 구간을 단조 경과와 UTC 양쪽으로 더하지 않는다.
4. 이전 미처리 Running 구간→오프라인 후보→새 Running 구간 순서를 유지한다. 앞선 구간을 건너뛰고 새 입력·생산을 먼저 게시하지 않는다.
5. 같은 수명 상태의 중복 Suspend/Resume는 no-op이다. 시작 직후 Suspend 없는 Resume 알림으로 오프라인 구간을 만들거나 기존 Running 앵커를 덮어쓰지 않는다.

Unity 연결에서는 OnApplicationPause를 주된 수명 입력으로 정규화한다. OnApplicationFocus(false)만으로 Suspend하지 않는다. Android 키보드 등에서도 focus 상실이 발생할 수 있다. Quit 알림 수신·저장 성공을 항상 보장하지 않는다. Scene/MonoBehaviour 연결·실제 콜백 검증은 사용자가 구현 단계에서 수행한다. [Unity 수명 콜백 설명](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/monobehaviour/onapplicationfocus)

GameplayPause와 Suspended는 별도 상태이다. 수동 정지 중 background 전환은 SuspendedPaused로 보존하고 복귀 후에도 Paused로 돌아온다. 그 wall interval은 명시적 정지 구간으로 제외하며 offline 생산으로 재분류하지 않는다. Pause·Suspend에 진입하면 진행 중인 탭 콤보는 종료한다. 복귀 후 새 탭은 새 콤보이며 실제 유효 탭 횟수·획득 기록은 삭제하지 않는다.

# UTC와 실행 간 간격

- UTC ticks의 유효 범위는 0~3155378975999999999이다. 뺄셈은 BigInteger로 수행하고 초로 나눌 때 분수로 보존한다.
- 텍스트 시각은 `yyyy-MM-ddTHH:mm:ss[.fffffff]Z` 또는 명시적 `±HH:mm` offset만 받는다. offset을 UTC로 정규화하고, offset 없는 로컬/Unspecified 시각은 AmbiguousTimestamp로 거절한다. 기기 시간대·DST 표시 변경으로 같은 순간의 길이가 달라지지 않는다.
- 같은 UTC 순간은 0초. 역행한 UTC는 **ClockRollback 진단과 경과 후보 0**을 반환한다. 유효한 양수 오프라인 생산으로 간주하지 않는다. 해당 원시 구간을 진단과 함께 닫고 재개 UTC를 새 기준으로 삼아 미래의 현재 시각까지 같은 구간을 반복 확장하지 않는다. 정상 보상 성공으로 숨기지 않는다.
- UTC가 크게 앞으로 갔다고 공통 시간 계층이 24시간 등으로 임의 절삭하지 않는다. 원시 구간 전체를 반환하며 승인/제외 시간·사유는 오프라인 정책에서 구분한다. 기기 UTC만으로 실제 부재 시간과 시계 변경을 완벽히 판별할 수 없음을 명시한다.
- 정책이 주는 승인 경과는 `0≤approved≤rawGap`이어야 한다. 잘못된 배분은 InvalidOfflineAllocation이다. 이 단계에서는 오프라인 배율·기본 상한을 선택하지 않는다.

# 주기·만료·같은 시각의 순서

Period는 정확한 양수 유리수 초, Progress는 `0≤progress<period`이다. Duration은 음수를 허용하지 않는다.

```text
total = progress + elapsed
completed = floor(total / period)       # 정확한 정수 회차
remainingProgress = total - completed * period
```

주기 직전은 미완료, 정확히 경계에서 완료한다. 긴 구간도 반복 회차를 한 번씩 무제한 루프하지 않고 몫·나머지로 계산한다. 같은 조건의 분할 정산과 일괄 정산은 완료 회차·잔여 진행이 같아야 한다.

기간제 타이머는 양수 Duration, 음수 없는 시작/현재 시각을 사용한다. 시작 전에는 NotStarted, `[start,end)`는 Active, `now≥end`는 Expired이다. 남은 기간은 만료 후 0이며 반복 조회가 효과를 재지급하지 않는다.

같은 논리 시각의 처리 순서는 **만료→생산 완료 회차→사용자 입력**, 동종 입력은 수신 sequence 순서이다. 만료 시각의 새 지급·입력에 만료 효과를 적용하지 않는다. 구간 안에서 효과·구성이 바뀌면 변경 지점으로 나누어 처리한다. per-cycle 효과·중첩의 실제 지급 공식은 해당 Feature에서 정한다.

현재 주기 도중 Period를 바꾸면서 진행을 암묵적으로 0으로 만들거나 새 주기에 임의 재해석하지 않는다. 시간 advance는 저장된 Period와 일치해야 하며 명시적 전환 정책 없이는 UnsupportedPeriodTransition이다. 강화가 현재/다음 회차 중 언제 적용되는지, 이산 생산에 어떤 효과를 적용하는지는 해당 강화 구현 전 Feature에서 정한다.

시간분 재화 아이템은 가상의 환산 Duration으로 재화를 계산할 뿐 ActivePlay·Simulation·쿨타임·부스트·콤보를 진행시키지 않는다.

# 관측·정산 원장과 실패

GameSession이 ClockAnchor, 관측 순서, 미처리 구간, 게시한 논리 시간과 정산 영수증을 한 세션 계약으로 소유한다. PlatformServices는 표본만 공급한다.

- 관측은 마지막 관측 앵커에서 새 차이를 캡처해 원장에 넣고 앵커를 옮긴다. 이전 정산이 실패했다고 같은 표본 차이를 다시 캡처하지 않는다.
- delta의 원장 추가와 관측 앵커 갱신도 함께 확정한다. 원장 추가가 실패했는데 앵커만 앞으로 옮겨 시간을 잃지 않는다.
- 실제 전이는 미처리 원장의 순서 있는 prefix를 입력으로 사용한다. **게임 상태·사실 기록·논리 시간·영수증 게시와 prefix 차감은 함께 성공하거나 함께 실패**한다.
- 처리 예산·수치 한계·다른 전이 실패 시 기존 상태와 미처리 원장은 보존한다. 긴 프레임이나 추적 지연을 MaxDelta로 자르지 않는다. 다음 처리에서 더 작은 정확한 구간·prefix로 나눌 수 있지만 빠진 합이 없어야 한다.
- 한 번에 선택하는 구간은 초기 안전 프로필의 최대 128개이며 전체 수치 호출 예산은 별도로 [수치 정책](NUMERIC_POLICY.md)의 1,024회를 공유한다. 실패한 작업을 성공으로 바꾸기 위한 시간 삭제는 금지한다.
- 같은 interval receipt 재요청은 AlreadyApplied이며 시간·생산을 추가하지 않는다. 세션이 부여한 순서와 다른 앞서 처리할 수 없는 구간은 OutOfOrder다. 영수증/sequence는 게임별 콘텐츠 ID가 아니다. 저장 소유 범위와 버전은 [식별자 정책](IDENTIFIER_POLICY.md), durable 영수증 세대 구분·실제 보존 형식은 Roadmap 03에서 구현·검증한다.
- 정산 receipt sequence는 1~Int64.MaxValue, 초기 마지막 처리 sequence는 0이다. 같은 시각의 동종 이벤트 sequence는 비음수 Int64이며 중복을 허용하지 않는다. 음수·소수·범위 초과·비정수 prefix 개수는 InvalidTimeSequence로 거절하며 overflow로 감아 돌리지 않는다.
- 저장 스냅샷에는 논리 시간·미처리 구간·잔여 주기/기간·영수증과 **마지막 관측 경계의 UTC**를 함께 넣는다. 미정산 Running 구간을 저장했다면 실행 간 UTC gap은 그 관측 경계 이후부터 계산해야 한다. 마지막 게시 시각부터 다시 계산하여 미처리 구간을 중복 지급하지 않는다.

강제 종료·쓰기 실패·재시작을 포함한 durable exactly-once는 저장 프로토콜이 구현되어야 검증할 수 있다. 이번 원장 계약만으로 보장했다고 주장하지 않는다. 원천 오류로 측정할 수 없는 구간은 알려진 경과를 보존하고 진단·복구 대상으로 남기며 정상적인 시간 소비로 위장하지 않는다.

# 오류·한계와 후속 범위

InvalidFrequency, CounterOutOfRange, CounterRegression, ClockDomainMismatch, FrequencyChanged, TimeSourceUnavailable, TimestampOutOfRange, AmbiguousTimestamp, InvalidTimestamp, InvalidDuration, InvalidPeriod, InvalidProgress, UnsupportedPeriodTransition, InvalidOfflineAllocation, InvalidTimeRoute, InvalidLifecycleEvent, InvalidTimeSequence, TimeBatchLimitExceeded, OutOfOrder를 구분한다. ClockRollback은 0초와 함께 전달하는 명시적 진단이며 AlreadyApplied는 중복 적용하지 않는 결과이다. 수치 오류·작업 예산은 기존 수치 정책을 따른다.

표본 해상도 밖의 물리 시간을 복원하거나 신뢰할 수 없는 UTC의 정확성을 보장하지 않는다. 계약에 들어온 유효 표본의 유리수 변환·합산에서는 오차 0을 유지한다.

아직 결정하지 않은 것은 오프라인 최대 인정 시간·배율·효과 기여, 저장 시점·복구·영수증의 durable 적용, 게임별 콤보 window·부스트 지속시간·최소 쿨타임·강화 전환 정책이다. 시간 단위·원천·경계·실패 계약과 구분한다.

# 검증·관련 문서

[기계 판독 프로필](TIME_POLICY.json)과 [독립 기대값](../../Tools/Validation/Fixtures/TimePolicyCases.json)을 별도 스크립트와 실제 C# NUnit에 연결했다. TimePolicy·PendingTimeState·ClockCaptureState는 순수 계산/불변 후보 코드이며 실제 Unity 콜백·GameSession 게시·저장 내구성 구현은 아니다. 고정 표본·UTC·분수만 사용하고 실제 대기·프레임 속도·기기 시계 변경에 의존하지 않는다. [Step 8](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_13_Step08PolicyTests.md)에 사용자 기본 컴파일·EditMode 389개 통과 보고를 반영했다. 20261127 사용자 상세 로그로 결함 실패/복원 후 389개 성공까지 확인했다. XML 미제공은 기록하고 검증 규칙의 사용자 원문 증거를 채택했다.

- [Architecture](ARCHITECTURE.md)
- [수치 정책](NUMERIC_POLICY.md)
- [GameSession](../02_Systems/GameSession.md)
- [PlatformServices](../02_Systems/PlatformServices.md)
