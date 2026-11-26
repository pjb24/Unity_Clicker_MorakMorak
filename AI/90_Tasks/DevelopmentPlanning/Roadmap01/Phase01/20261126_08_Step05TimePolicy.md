# 작업 정보

## 작업명

Roadmap 01 · Phase 1 · Step 5 시간 원천·계산·실패 보존 계약 확정

## 작업 일자

20261126

## 작업 담당자

Codex

## 상태

Step 5-1~5-7과 Step 5 전체 완료. 문서 계약·호스트 참조 검증 완료이며 실제 Unity 시간 어댑터·모바일 콜백·제품 Unit Test·저장 내구성 검증 완료를 의미하지 않는다.

# 작업 목적

실행 중 경과와 실행 간 UTC를 구분하고 작은 경과·주기 나머지·실패한 정산을 누락하지 않는 시간 계약을 정한다.

# 작업 대상

TIME_POLICY.md/JSON, 시간 기대값과 참조 모델, 관련 Architecture·Memory·System·생산/부스트/콤보/저장 Feature, Phase 1 계획·로드맵 상태.

# 작업 전 상태

Step 1~4는 완료했다. 수치 정책은 정확한 BigInteger 유리수·한계 실패·미처리 경과 보존을 요구했지만 시간 원천·단위·수명·역행·주기 경계는 미정이었다. 제품 시간 포트나 실제 게임 코드·Unit Test는 아직 구현하지 않았다.

# 조사 내용

기존 시간 소비 Feature와 System·수치 정책·작업 규칙을 대조했다. 실행 중 카운터와 재실행 시각의 목적, foreground 수동 정지와 실제 background 전환, 관측 커서와 정산 완료 커서를 구분했다.

공식 Stopwatch 문서로 Counter/Frequency 변환과 플랫폼 타이머 의존성을 확인했다. Unity의 focus/pause 설명에서 Android 키보드로도 focus 상실이 발생할 수 있음을 확인하여 FocusLost만으로 Suspend하지 않는 연결 계약을 택했다. 문서 근거는 TIME_POLICY에 연결했다. 실제 대상 플랫폼 콜백의 동작을 실행 확인한 것은 아니다.

Unity 6000.3.5f2의 4.8 참조 어셈블리를 메타데이터로 읽어 Stopwatch.GetTimestamp/Frequency와 DateTimeOffset.UtcNow/UtcDateTime 심벌을 확인했다. Core에서는 이 API를 직접 조회하지 않고 고정 표본을 전달받도록 했다.

# 작업 내용

| 세부 Step | 실제 수행 내용 | 산출물 | 상태 |
|---|---|---|---|
| 5-1 | 시간 소비 기능·원천·단위 역할 정리 | 단조 경과/UTC/게임 기간 구분 | 완료 |
| 5-2 | 표본·해상도·범위·역행/오류 정의 | Epoch/Counter/Frequency, 유리수 초, UTC ticks | 완료 |
| 5-3 | 실행·정지·백그라운드·복귀 경계 정의 | ActivePlay/Simulation·중복 수명 알림 처리 | 완료 |
| 5-4 | 주기·나머지·만료·동시각 순서 정의 | 정확한 완료 회차·잔여 진행·반열린 만료 구간 | 완료 |
| 5-5 | 관측/정산 원장·저장 기준·실패 보존 정의 | 캡처/게시 원자성·prefix·영수증 계약 | 완료 |
| 5-6 | 고정 입력·경계·오류·결함 검출 | 89개 사례·참조 모델·증거 JSON | 완료 |
| 5-7 | Project/System/Feature와 진행 상태 갱신 | 정의 연결·Step 완료 판정 | 완료 |

## 확정 사항과 범위 대조

- 실행 중 단조 Counter 차이를 Frequency로 나눈 정확한 유리수 초를 사용한다. 1틱이 1/3초여도 정수 ms로 잘라 버리지 않는다. 범위 검증과 BigInteger 뺄셈으로 Int64 중간 overflow를 피한다.
- 프로세스 간 시각은 UTC ticks로 저장한다. offset 없는 시각은 거절하고 시간대/DST 표현이 같은 순간을 다른 경과로 만들지 않도록 한다.
- 유효한 경과 0은 정상이다. 단조 원점·주파수 변경과 역행은 앵커·미처리 경과를 유지하는 오류이다. 단조성을 제공하지 못하는 원천을 UTC나 scaled Unity time으로 무음 대체하지 않는다.
- 수동 정지와 background를 구분한다. background 구간은 UTC 후보로 한 번만 만들며 단조 delta로도 더하지 않는다. 수동 정지 중 background는 정지 상태를 유지한다.
- UTC 역행은 ClockRollback 진단·0초 후보이며 유효한 양수 생산으로 만들지 않는다. 원시 구간을 닫고 재개 시각에 재기준화한다. 큰 순방향 gap은 공통 계층에서 임의 절삭하지 않는다.
- 생산·부스트는 Simulation, 콤보는 ActivePlay를 사용한다. 승인된 offline 시간만 Simulation에 들어간다. 실제 인정 상한·배율·효과별 생산 기여는 Roadmap 03의 후속 정책이다.
- 기간은 `[start,end)`로 적용하고 동일 시각은 만료→생산 완료 회차→입력 순서이다. Period 변경 때 기존 진행을 암묵적으로 초기화/재해석하지 않으며 실제 강화 전환 정책은 해당 Feature에서 정한다.
- 관측 앵커 갱신과 원장 추가도 함께 확정한다. 정산 실패 시 관측한 시간을 재캡처하거나 삭제하지 않는다. 상태·기록·논리 시간·영수증 게시와 원장 prefix 차감은 함께 성공/실패한다.
- 한 batch는 최대 128개 구간이고 수치 작업 예산 1,024회를 공유한다. 실패하면 구간·시간을 보존하고 다음에 정확한 작은 prefix로 나눈다. 처리 속도 제한을 생산량/경과 삭제로 바꾸지 않는다.
- 저장 기준 UTC는 마지막 관측 경계와 맞춘다. 저장된 미처리 Running 경과를 마지막 게시 시각부터 UTC로 다시 계산해 중복 적용하지 않는다.

## 수동 작업

없음. 현재 Step은 계약 문서와 고정 표본 참조 검증으로 완료할 수 있다. 실제 Clock 포트·NUnit 코드는 Step 8과 기능 구현 시 작성하고 사용자가 실행한다. Pause/Resume·기기 sleep·앱 종료/재실행은 실제 어댑터가 생긴 뒤 사용자 플랫폼 검증 대상으로 안내하며 지금 Scene 연결·빌드·기기 시간 변경을 요구하지 않는다.

# 영향 범위

Project 시간·수치 연결과 Memory·진입점, PlatformServices/GameSession/GameState/SaveData 책임 연결, 생산·offline·boost·combo·저장·강화·시간분 아이템의 시간 계약, Tasks·Roadmap, 호스트 검증 도구. 실제 제품 C#·asmdef·Assets·Packages·ProjectSettings·Scene·APK는 변경하지 않았다.

# 검증 내용

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-TimePolicy.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-NumericPolicy.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-Architecture.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-RuleDocuments.ps1
```

독립 기대값은 고정 정수·UTC 문자열·정확한 분수·명시적 상태 결과로 만들었다. 실제 sleep·프레임 속도·현재 기기 시각에 의존하지 않는다. 숫자 참조 스크립트에 LibraryOnly 모드를 추가하여 정확한 분수 helper를 재사용했고 기존 88개 숫자 사례도 회귀 확인했다.

시간 사례는 단조 0/분수/역행/원점·주파수 변경/Int64 전체 차이, UTC 100ns·동일 순간의 offset·DST 표현·큰 gap·역행·범위, 주기 직전/일치/직후·분할/아주 작은 주기·큰 경과, 만료 경계, 수명 중복·focus, 원장 prefix·중복 영수증·실패·batch 한계를 포함한다. 각 입력 자료가 검사 후에도 바뀌지 않는지 대조했다.

임시 스크립트 3종에 카운터 분수 버림·만료 경계 off-by-one·실패 경과 소비를 각각 넣어 관련 사례가 실패하는지 확인했다. 원본 모델을 변조하지 않았고 임시 파일은 제거했다. Unity Editor·Test Runner·빌드·Scene 작업은 수행하지 않았다.

# 검증 결과

- 시간 참조 **89개 모두 통과**, 예상 오류 **28개**를 지정된 코드로 거절했다. 입력 보존 **89건** 확인.
- 분수 경과 버림 결함은 4개, 만료 경계 결함은 3개, 실패한 정산 시간 소비 결함은 1개 사례 실패로 검출했다. 각 결함 모델 종료 코드 1, 정상 모델 종료 코드 0이다.
- 수치 참조 88개 회귀 통과, 입력 피연산자 보존 83건 유지.
- [기계 판독 증거](20261126_08_Step05TimeValidation.json)에 명령·범위·결함 검출·참조 API 확인을 기록했다. 호스트 실행 시간은 모바일 성능 보장이 아니다.
- 전체 상대 링크 608개, Step 5 완료 항목 7개·Step 6 대기 상태·Task 번호 중복 없음 검사를 통과했다. 구조 회귀(System 10개·어셈블리 8개·Feature 30개·섹션 130개)와 규칙 회귀(문서 8종·섹션 85개·링크 61개), 변경 파일 공백 검사·`git diff --check -- AI Tools`도 통과했다.
- 실제 모바일 단조성·수명 콜백·강제 종료 복구·durable 중복 지급 방지는 미검증이다. 이번 계약과 참조 검증을 플랫폼 실행 성공으로 기록하지 않았다.

# 후속 작업

Step 6의 콘텐츠 식별자와 게임별 데이터 구분을 정한다. Step 8의 제품 수치·시간 타입과 NUnit 구현/사용자 실행, Roadmap 03의 저장·오프라인 정책/복구/영수증 구현, 해당 기능의 기간·중첩·강화 전환 값이 남아 있다. Phase 1 전체는 미완료이다.

# 관련 문서

- [시간 정책](../../../../00_Project/TIME_POLICY.md)
- [시간 프로필](../../../../00_Project/TIME_POLICY.json)
- [독립 기대값](../../../../../Tools/Validation/Fixtures/TimePolicyCases.json)
- [시간 참조 검사기](../../../../../Tools/Validation/Test-TimePolicy.ps1)
- [Phase 1 계획](20261125_13_Roadmap01Phase01Plan.md)
- [Architecture](../../../../00_Project/ARCHITECTURE.md)
- [일반 Task 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Step 4 수치 계약](20261126_07_Step04NumericPolicy.md)
