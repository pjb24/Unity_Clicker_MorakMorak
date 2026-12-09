# 작업 정보

- 작업명: Roadmap02 Phase3 완료 및 Roadmap03 인계
- 작업 일자: 2026-12-09
- 상태: **Step11-2·Phase3·Roadmap02 완료. 11개 상위 Step의 35개 실행 단위 모두 완료.**
- 범위: 기본 플레이 프로토타입과 합의된 Android 조기 검증. Roadmap03 및 전체 8단계 완료를 뜻하지 않는다.

# 작업 목적

Step11-1의 A/B 충족 판정을 완료 기록으로 확정하고 다음 로드맵에서 재사용할 기존 계약과 남은 책임을 연결한다.

# 작업 대상

[실행 계획](20261205_07_Roadmap02Phase03Plan.md), [누적 Evidence](Evidence.json), Project Memory, Roadmap02/03과 문서 진입점이다. 제품·테스트·도구·설정은 변경하지 않았다.

# 작업 전 상태

Phase1·Phase2 및 Phase3 Step1~10/11-1 완료, A/B 모두 SatisfiedWithinPhase3Scope, 필수 근거 누락/현 범위 차단 문제 0이었다. 마지막 11-2만 대기였다.

# 조사 내용

판정의 상세 출처는 Evidence.step11_1과 각 선행 Step이다. 사용자 실행 보고, 실제 산출물 지문, 정적 검증과 미측정 사항을 구분했다.

| 완료 조건 | 수용한 근거 | 최종 판정 |
|---|---|---|
|A. Android 기본 플레이|7-2 일반 APK 빌드/예상 밖 진단 없음, 7-3 AVD 시작·세로·탭1·10자원 구매/보유1/다음가격12·자연생산, 8-1 T1~T6/8-2 L1~L5 정상, 8-3 대표 Warm 및 기존 Editor/테마 근거|합의된 Phase3 범위 내 충족|
|B. 자원·구매·생산과 UI 및 필수 탭 반응|실제 Editor/AVD 표시·탭·취소·구매, 동일 원본 전체2235개 성공, 5-1 독립 정확 계산과 9-3 상태/사실/시간/조회·작성 UI 대조|합의된 Phase3 범위 내 충족|

# 작업 내용

완료 문서와 누적 Evidence를 기준으로 Phase3/Roadmap02 완료 및 다음 로드맵 선행 조건을 동기화했다. Memory의 오래된 현재 상태를 정리하고 세부 과거 기록은 로컬에 보존했다. 아래 인계는 기존 계약의 연결이며 새 저장/오프라인 정책을 결정하거나 Roadmap03 상세 계획·구현을 시작하지 않는다.

## 최종 기준선

| 항목 | 기준 |
|---|---|
|소스/회귀|C#336+asmdef8=344파일, 865메서드, 정적 예정2235개(Phase3 118개). 사용자 복원 후 전체2235개 시도/성공, 예상 밖 Error·Warning 없음|
|제품|game-0003/content·configuration revision1, 정책47, 제품지원 revision2, Warm/Cool schema v2 revision4|
|환경|Unity6000.3.5f2/기본 Android 지원, Android Studio AVD, ARM64/IL2CPP, min25/target36, 세로 고정, com.morakmorak.prototype.game0003|
|빌드|일반 APK. Development Build·Build App Bundle·Export Project OFF. Builds/Android/Roadmap2-Phase3-Step7-2/MorakMorak.apk, 38441625bytes|
|관측/결함 상태|현재 PlayerObservation.json enabled=false. 결함 Mode=None, 활성 원본 백업 없음. 검증 APK의 빌드 입력은 관측 ON이며 새 OFF APK는 빌드/실행하지 않음|
|최종 정적 근거|Step10-4의 24검사: 신규0/기존 GUID6, KnownFindingsOnly/strict exit1. 기존 metadata CS0618 경고4 유지|

SHA256:

- 소스 canonical: 1512c596c121212d91dd171d14fb1d4c3acd243a9dddb95fa1298abe67a99035 (상대 slash 경로 정렬, path/공백/SHA256, LF 및 마지막 LF).
- APK: 6b7d3ff486a59410c02e2f57bab92e0d5b560915b87975655ceb159c5144065a.
- 현재 관측 OFF: d6bf7711eabe5880f29216273ba636058315a0af04202225d0f27e275d5592be. 빌드 입력 ON: c23dff7857a98717f2d74e48994d7053e6561ee79462938ec5d57013ce8947c8.
- 현재 ProjectSettings.asset: c0f9b2c2f0a448796acc15ca1106eec1c84ba3f3a7f62911c07785246213e777. 빌드 직후 기록은 0a81852c54a9618dd7177bee1eac1bc3df4644fa5baed60fc840d6fb9b29cff4로 기존 InputActions 사전로드 참조 추가 차이였으며, 현재는 준비 지문이다. 변경 주체/시점과 native fileID 성공을 추정하지 않는다.
- 최종 Test-PresentationTools.ps1: 5d669fcc9884add3d3ac058e52a2b0cd7d4e1d4e7452b89ec5422ce08e00805c.

## 기존 계약 인계

| 경계 | 현재 계약 및 후속 책임 | 원본 |
|---|---|---|
|정확 수치|BigInteger 유리수의 분자/분모를 보존한다. 표시 문자열/float로 진행을 역산하지 않는다. 분자·분모4096자리/요청당 연산1024 안전 한계를 유지한다.|[수치 정책](../../../../00_Project/NUMERIC_POLICY.md)|
|상태/사실/시간 게시|GameSession의 단일 SessionSnapshot 루트에서 상태·사실·시간·조회가 일관되게 게시된다. SessionReadSnapshot은 조회용이며 완전한 진행 저장 형식이 아니다. 원자적인 영속 payload/복원은 후속 책임이다.|[GameSession](../../../../../Assets/MorakMorak/Runtime/Application/GameSession.cs), [SessionSnapshot](../../../../../Assets/MorakMorak/Runtime/Application/SessionSnapshot.cs), [SessionReadSnapshot](../../../../../Assets/MorakMorak/Runtime/Contracts/SessionReadSnapshot.cs)|
|구매/생산|Owned와 PurchaseIndex를 구분한다. 종류별 하나의 공유 주기로 Owned 수량을 생산하며 추가 구매 시 진행을 보존한다. 구매마다 별도 타이머로 바꾸지 않는다.|[AutomationPurchase](../../../../03_Features/AutomationPurchase.md), [AutomaticProduction](../../../../03_Features/AutomaticProduction.md)|
|시간/수명/실패|ActivePlay·승인된 Simulation·UTC를 구분한다. Suspend는 배경 단조 시간을 제외하며 focus=false만으로 Suspend가 되지 않는다. 기존 pending Running→승인 Offline→새 Running 순서를 유지한다. HeadConsumed/완료 receipt/pending을 상태와 함께 다뤄야 한다. 실패 요청의 sequence 소비 가능성을 자동 재시도로 덮지 않는다.|[시간 정책](../../../../00_Project/TIME_POLICY.md), [SessionTimeState](../../../../../Assets/MorakMorak/Runtime/Contracts/SessionTimeState.cs), [SessionLifecycleBinding](../../../../../Assets/MorakMorak/Runtime/Application/SessionLifecycleBinding.cs)|
|소유/revision/호환|저장 소유 키는 (gameId,slotId), 논리 경로는 saves/gameId/slotId/progress.json이다. 기존 envelope/saveSchema·numericSchema·timeSchema 및 contentRevision 호환 계약을 잇는다. 소유 불일치·미지원 버전·콘텐츠 revision 불일치는 원본 보존/검토 대상이다. GameplayStamp의 실행 소유/평가 표식과 메모리 참조를 영속 소유 키로 직렬화하지 않는다.|[식별자 정책](../../../../00_Project/IDENTIFIER_POLICY.md), [GameplayStamp](../../../../../Assets/MorakMorak/Runtime/Contracts/GameplayStamp.cs)|
|미구현 저장/오프라인|현재 구성 파일 IO는 제작자 구성용이며 진행 저장/Android crash 내구성이 아니다. LocalSave/OfflineProduction의 실제 조립, 정산 승인·중복 방지·원장·UTC 역행/상한·손상·마이그레이션 정책과 구현은 Roadmap03에서 수행한다. 프로세스 간 Stopwatch 값/단순 UTC 차이를 자동 지급 근거로 사용하지 않는다.|[LocalSave](../../../../03_Features/LocalSave.md), [OfflineProduction](../../../../03_Features/OfflineProduction.md), [Roadmap03](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_03.md)|
|표현/입력 수명|사전 제작 UXML/USS 원칙을 유지한다. UnityObject·효과 lease·입력 token·현재 generation·진단 버퍼는 진행 저장 데이터로 간주하지 않는다. Scene 연결은 사용자 책임이다.|[GamePresentation](../../../../02_Systems/GamePresentation.md), [기존 연결 안내](../Phase02/PresentationSetup.md)|

# 영향 범위

문서 완료 상태·참조와 기존 계약 인계만 변경했다. Roadmap03의 개발 단계·정책/구현은 대기 상태를 유지한다.

# 검증 내용

현재 원본344파일·관측 OFF·APK·설정·최종 도구 지문 및 Mode=None/백업 없음을 기존 최종 근거와 대조했다. 완료 상태/선행 의존·A/B·상대 링크·과거 Evidence 보존과 문서 정적 검사를 수행한다.

# 검증 결과

- 35/35 실행 단위 완료, A/B 모두 범위 내 충족, Phase3 및 Roadmap02 완료.
- 사용자 실제 결함 검출은 Phase2 8종 재사용 + Phase3 2종이다. P3SafeAreaYOrigin의 HostFrame_FlipsPhysicalYThenProjectsOnceAndAppliesParentCoordinates는 기대(40,180)/실제(40,120), P3ObservationCadenceBypass의 FixedClock_EmitsAtMostOncePerSecondAndNeverCatchesUp는 기대1/실제3으로 실패했다. 원본 복원 후 사용자 전체2235개 성공으로 복원 정상 근거를 수용했다. 즉시 개별 복원 실행 순서·XML·발견/skip 수는 별도 미보고다.
- 신규 문제0과 기존 GUID6개/open·strict exit1, metadata 경고4개를 구분한다. GUID 존재/정적 통과를 native import·fileID·모든 기기 성공으로 해석하지 않는다.
- APK와 현재 OFF 소스의 차이는 Step10-4의 진단 전용 분류를 재사용한다. 게임 런타임 소스 변경 없음/비활성 경로 회귀를 근거로 추가 빌드를 요구하지 않으며 새 OFF APK 성공을 주장하지 않는다.
- Warm 복귀 파티클은 잠깐 이어진 뒤 사라졌다는 실제 보고를 보존한다. 즉시 native/audio 취소·정밀 위치 투영은 미측정이다. Cool/Off APK·G1~G3 중복 AVD·Logcat은 사용자가 제외한 범위다.
- 정밀 guest OS/API·물리 화면/safeArea·원시 Android 원장/revision/generation/정확 시간·독립 손가락 해제 순서·실기기/모든 크기/성능은 확인 범위를 넘는다. Scene/메타/빌드 Scene 목록과 APK 직렬화 Unity 자료는 조사하지 않았다.
- Step11-2의 문서 검사 결과는 Evidence.step11_2.checks에 기록한다. 기존 전체 NUnit/24종 결과를 이번 새 실행으로 계산하지 않는다.

# 후속 작업

추가 수동 작업은 없다. 다음 대상은 Roadmap03의 상세 계획 및 정책 결정이며 아직 시작하지 않았다. 기존 GUID6건은 KnownFindings의 담당/후속을 유지한다. 저장·복원/오프라인/Android 내구성 구현과 검증은 다음 로드맵에서 맡는다.

# 관련 문서

- [Roadmap02](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_02.md)
- [Roadmap03](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_03.md)
- [Project Memory](../../../../00_Project/PROJECT_MEMORY.md)

# 관련 작업 기록

- [Phase1 완료](../Phase01/20261130_19_Phase01Completion.md)
- [Phase2 완료](../Phase02/Completion.md)
- [Phase3 계획 및 단계별 결과](20261205_07_Roadmap02Phase03Plan.md)
- [Phase3 누적 Evidence](Evidence.json)

# 작성 완료 기준

최종 원본·실행/정적 근거·범위·남은 책임이 연결되고 35개 단위/A-B/Phase3/Roadmap02의 상태가 일치한다. 후속 로드맵은 완료된 선행 조건과 아직 시작하지 않은 작업을 구분한다.