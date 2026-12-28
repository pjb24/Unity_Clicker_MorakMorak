# 작업 정보

- 작업명은 Roadmap03 Phase 3 Android 종료·복귀 검증이다.
- 작성일은 2026-12-20이다. 2026-12-28에 상위 Step 24개와 Phase 3을 완료했다. [완료와 인계](Completion.md) · [누적 근거](Evidence.json)
- Phase 2의 Windows 저장·복원과 최종 Edit Mode 3,598건 통과를 기준선으로 사용한다. Android에서는 저장 게시 어댑터를 먼저 구현해야 제품 저장·복원을 검증할 수 있다. [Phase 2 완료](../Phase02/Completion.md) · [Android 인계](../Phase02/20261213_01_Roadmap03Phase02Plan.md#step-10-2-phase-3-android-인계-2026-12-20)

# 작업 목적

Android에서 저장된 진행과 확정 정산을 재실행 후 복원한다. 종료·복귀·복구 과정에서 같은 승인 구간을 다시 지급하지 않고, 결과를 확인할 수 없으면 원본을 보존한다. 저장 데이터와 시간 효과를 확장하는 후속 작업에 검증 기준을 넘긴다. [Roadmap03](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_03.md)

# 작업 대상과 기준선

- 현재 제품은 `Application.persistentDataPath`의 `ProgressSaveFileStore`를 사용한다. 기본 게시 어댑터의 파일 생성·회전·수리 보장은 Windows 로컬 고정 NTFS에서 제공된다. 공통 저장·정산 검증을 재사용해 Android 게시 경로와 기기 수명 동작을 검증한다. [저장 포트](../../../../../Assets/MorakMorak/Runtime/Contracts/IStoragePort.cs) · [제품 부트스트랩](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs)
- 기본 재현은 격리된 앱 데이터의 `game-0003 / slot-0001`에서 해당 빌드로 작성한 저장본을 사용한다. 제품 기본값은 오프라인 명시 On, 배율 1/1, 원래 부재 구간당 86,400초 상한이다. 재화·자동화 보유 수·부분 주기·정산 기준을 저장 전후에 기록한다. [제품 구성](../../../../../Assets/MorakMorak/Configuration/PrototypeGame.json) · [오프라인 정책](../../../../../Assets/MorakMorak/Resources/ProgressPolicies/OFFLINE_POLICY.json)
- Android 준비 프로필의 Unity 6000.3.5f2, 앱 ID `com.morakmorak.prototype.game0003`, 최소 SDK 25, 대상 SDK 36, ARM64·IL2CPP를 기준으로 삼는다. 실제 APK 설정과 기기·에뮬레이터의 OS/API·ABI는 사용자 결과로 확인한다. [Android 준비 프로필](../../../../../Tools/Validation/AndroidPreparation.json)

# 실행 순서

|Step|선행|수행 작업|검증 및 완료 기준|
|---|---|---|---|
|1|Phase 2|Phase 2 실행과 테스트 근거를 현재 소스·구성과 대조하고 Android 준비 환경, 제품 진입점, 저장 호출을 확인한다. [Step 1 실행 단위](#step-1-실행-단위)|1-1~1-5를 완료한다. Windows 제품 실행 결과, 전체 Edit Mode 3,598건, 비 Scene 정적 검사 결과와 기존 Renderer2D 지적을 인계 기준선으로 기록한다. 완료 (2026-12-21).|
|2|1|Android 앱 저장 경로에서 신규 생성·정상 회전·명시 수리에 사용할 게시 방법과 W4~W7 중단 시 상태 전이를 정한다. [Step 2 실행 단위](#step-2-실행-단위)|2-1~2-8을 완료한다. 기대 버전, 직전 C의 정확한 B 보존, 수리 시 B/Q 보존, flush·close와 디렉터리 변경의 중단·재실행 영향을 대조하고 모드별 보장 및 차단 조건을 명세한다. 완료 (2026-12-21).|
|3|1|기존 검사와 매니페스트를 확장해 Roadmap03 Phase 3 Unit Test를 등록·집계한다. [Step 3 실행 단위](#step-3-실행-단위)|3-1~3-5를 완료한다. 기존 집계 유지, Phase 3 등록, 중복·잘못된 Phase·미등록 사례 거부를 도구 회귀로 확인한다. 완료 (2026-12-21).|
|4|2, 3|Android 게시 어댑터가 사용할 플랫폼 호출 경계와 소유별 경로 검사를 구현한다. [Step 4 실행 단위](#step-4-실행-단위)|완료 (2026-12-21). 대역 회귀를 작성·등록하고 플랫폼별 참조와 조건부 컴파일을 정적으로 확인했다. [검증과 Step 5 인계](#step-4-8-결과-2026-12-21)|
|5|4|검증한 T로 빈 슬롯의 C를 생성하는 경로를 구현한다. [Step 5 실행 단위](#step-5-실행-단위)|완료 (2026-12-21). 기존 C 충돌, 입장 뒤 파일 출현, 실패·응답 불명과 W6 재읽기 회귀를 작성·등록하고 정적으로 검증했다. [통합 검증과 Step 6 인계](#step-5-5-결과-2026-12-21)|
|6|5|정상 회전에서 새 C를 게시하고 직전 C의 바이트·버전을 B에 보존한다. [Step 6 실행 단위](#step-6-실행-단위)|6-1~6-8을 완료한다. 정상·버전 충돌·중단·응답 소실·C/B 관계 불명의 회귀를 추가한다. 이전 B가 있을 때의 회전도 단언한다.|
|7|6|검증한 Q와 기존 B를 보존하는 명시 수리 경로를 구현한다. [Step 7 실행 단위](#step-7-실행-단위)|완료 (2026-12-22). 7-1~7-8의 수리 준비·실패·탐지 회귀를 등록하고 정적으로 대조했다. [통합 검증 결과](#step-7-8-결과-2026-12-22)|
|8|6, 7|정산 게시 근거를 Android 게시·복원 경로에 연결하고 후속 정상 회전에서도 근거를 유지한다. [Step 8 실행 단위](#step-8-실행-단위)|완료 (2026-12-23). 8-1~8-7을 완료하고, 근거 누락·변경·다른 소유, 최초 정산 세대의 회전, W6 이후 채택 전 중단, 영수증·소비 위치 복원과 재지급 방지의 예정 사례를 대조했다. [통합 검증과 Step 9 인계](#step-8-7-결과-2026-12-23)|
|9|8|Android 제품 조립에 게시 어댑터를 연결하고 보장 부족·일시정지 중 시작·복귀 처리를 확인한다. [Step 9 실행 단위](#step-9-실행-단위)|완료 (2026-12-24). 9-1~9-4에서 플랫폼 선택, `StorageCapabilityUnavailable`, 명시 새 게임과 복귀 후 한 번의 시작을 정적으로 대조하고 기기 확인 지점을 인계했다. [통합 검증과 Step 10 인계](#step-9-4-결과-2026-12-24)|
|10|9|기기 실증에 쓸 격리 슬롯, 파일 수집과 실패 주입 절차를 준비한다. [Step 10 실행 단위](#step-10-실행-단위)|완료 (2026-12-24). 격리 슬롯의 중단 지점과 파일 수집 기준을 정리하고 검증 전용 코드가 일반 배포 조건에서 제외됨을 정적으로 확인했다. [통합 절차와 기기 검증 인계](#step-10-5-결과-2026-12-24)|
|11|10|최종 정적 검사를 수행하고 사용자 Editor 컴파일·전체 Edit Mode·Android 검증 APK 결과를 확보한다. [Step 11 실행 단위](#step-11-실행-단위)|완료 (2026-12-24). 전체 Edit Mode 4,018건과 Android 검증 APK를 대조했다. [최종 결과와 Step 12 인계](#step-11-5-결과-2026-12-24)|
|12|11|Android 기기에서 빈 슬롯을 명시 시작하고 자동화 구매와 저장을 수행한 뒤 정상 종료·재실행한다. [Step 12 실행 단위](#step-12-실행-단위)|12-1~12-5를 완료한다. 같은 슬롯의 재화·구매·부분 주기·정산 기준과 C/B 관계를 확인하고 빈 슬롯과 기존 슬롯의 시작 화면을 대조한다.|
|13|12|백그라운드와 포그라운드 전환을 반복하고 정산 후 다시 실행한다. [Step 13 실행 단위](#step-13-실행-단위)|13-1~13-6을 완료한다. 기존 영수증·소비 위치·지급 횟수와 새 부재 구간을 대조한다. 중복 수명 콜백의 경계는 Unit Test로 단언한다.|
|14|12|격리한 구성에서 자동 생산만 차단하고 복귀한다. [Step 14 실행 단위](#step-14-실행-단위)|14-1~14-4를 완료한다. 오프라인 생산이 요청된 상태에서 자동 생산 의존성으로 차단되는 경로를 정적으로 확인한다. 기기 로그와 원장에서 오프라인 지급 0과 승인 소비 진행 0을 대조한다.|
|15|12|격리한 구성에서 로컬 저장만 차단해 제품을 시작한다. [Step 15 실행 단위](#step-15-실행-단위)|15-1~15-4를 완료한다. 기기에서 `restore.localSave` 차단, 저장본과 지급 부재를 확인한다. 자동 생산·로컬 저장 의존성의 가용성 계약을 Unit Test와 대조한다.|
|16|13|테스트 슬롯에서 게시 전 프로세스 중단을 재현한다. [Step 16 실행 단위](#step-16-실행-단위)|16-1~16-5를 완료한다. 기존 C/B 바이트, 임시 증거와 지급 여부를 대조한다. 중단된 후보가 게시되거나 지급되지 않았음을 확인한다.|
|17|16|W5 중단·응답 소실과 W6 확인 후 라이브 채택 전 중단을 검증한다. [Step 17 실행 단위](#step-17-실행-단위)|17-1~17-8을 완료한다. 확정 세대의 복원과 결과 불명 시 쓰기·재지급 보류를 확인한다. 기기에서 실제 중단 위치와 파일·근거를 기록하고 통제하기 어려운 분기는 Unit Test에 연결한다.|
|18|12|별도의 테스트 사본에서 전체 부재·부분 T·정상 C와 남은 증거를 재현한다. [Step 18 실행 단위](#step-18-실행-단위)|18-1~18-5를 완료한다. 명시 새 게임, 입장 보류, 정상 C 복원 후 쓰기 보류를 구분한다. 원본 삭제나 자동 T 승격이 없는지 확인한다.|
|19|18|손상 C와 유효 B, 불명 계보·정책 지문, 게시 근거 누락을 재현한다. 입장 조건을 충족한 경우 명시 수리를 확인한다. [Step 19 실행 단위](#step-19-실행-단위)|완료 (2026-12-27). 수리 전후 원본 바이트, B/Q, 기대 버전 및 진단을 대조했고 근거 부족 시 보류를 확인했다. [완료 판정과 인계](#step-19-9-완료-판정과-인계-2026-12-27)|
|20|13|UTC 정상·동일·역행·미측정과 상한 직전·일치·초과를 확인한다. [Step 20 실행 단위](#step-20-실행-단위)|완료 (2026-12-27). 고정 입력으로 UTC 경계, 승인 순서와 정확 정산을 검증했다. 기기의 정상 수명 전환과 실제 UTC 정산 기록을 대조했고 기기에서 관측하지 못한 경계를 기록했다. [완료 판정과 인계](#step-20-6-완료-판정과-인계-2026-12-27)|
|21|17|재부팅 이후 C/B와 게시 근거의 보존을 확인한다. 전원 중단 내구성은 제어 가능한 검증 환경에서 별도로 판정한다. [Step 21 실행 단위](#step-21-실행-단위)|완료 (2026-12-27). W6 및 W5 파일의 OS 재부팅 보존과 첫 복원·보류 결과를 확인했다. 물리 전원 중단은 미실증으로 기록했다. [보장 판정과 인계](#step-21-9-보장-판정과-인계-2026-12-27)|
|22|19, 20|후속 저장 데이터와 기간제 효과의 스키마·이전·정책 출처·정산 연계 확인표를 작성한다. [Step 22 실행 단위](#step-22-실행-단위)|완료 (2026-12-27). 기존 기기 관측, 테스트 단언과 호스트 fixture를 연결했고 제품 미실증 항목과 후속 확인 조건을 인계했다. [최종 확인표와 인계](#step-22-7-확인표-완료-판정과-step-23-인계-2026-12-27)|
|23|11, 14, 15, 17, 19, 20, 21, 22|Android 결과를 최종 소스·구성 및 테스트와 대조한다. 실패를 수정하고 영향을 받은 검증 결과를 다시 확보한다. [Step 23 실행 단위](#step-23-실행-단위)|완료 (2026-12-28). 필수 시나리오별 증거, 포트 보장과 미실증 범위를 Step 24에 인계했다. [종합 판정](#step-23-9-필수-시나리오-판정과-step-24-인계-2026-12-28)|
|24|23|복원·예외 처리와 후속 데이터·효과 확장 기준을 판정하고 Phase 3 완료 기록을 반영한다. [Step 24 실행 단위](#step-24-실행-단위)|완료 (2026-12-28). 완료 문서·누적 근거·로드맵·Tasks의 판정과 집계를 대조했다. [최종 반영](#step-24-3-로드맵과-tasks-완료-상태-반영-2026-12-28)|

## Step 1 실행 단위

Phase 2 결과 대조, Android 환경 점검, 제품 초기화와 수명 연결 추적, 저장 포트의 보장 확인은 각각 근거와 완료 기준이 다르다. 각 조사에서 결과를 기록하고 마지막 단위에서 정적 검사 결과와 함께 Step 2 설계 및 Step 3 테스트 등록에 인계한다. 아래 단위의 수행 담당은 AI다.

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|1-1 Phase 2 기준선 대조|Phase 2 완료|Phase 2 완료 기록과 실행 계획에 기록된 Windows 제품의 저장·복원과 중복 지급 방지 결과, 사용자 Edit Mode 실행 결과를 확인한다. 관련 소스·제품 구성·테스트 등록을 현재 작업 트리와 대조한다.|검증 기준 revision과 현재 비교 범위를 기록한다. Windows 제품 실행 결과와 전체 Edit Mode 3,598건(Phase 2 1,103건)의 근거를 각각 연결하고, 이후 변경이 있으면 근거 재사용에 미치는 영향을 기록한다. [대조 결과](#step-1-1-결과-2026-12-21)|완료 (2026-12-21)|
|1-2 Android 준비 환경 확인|Phase 2 완료|Android 준비 프로필을 비 Scene PlayerSettings, SDK·NDK·JDK 및 AVD 설정과 대조한다.|`Test-AndroidPreparation.ps1`의 종료 코드와 앱 ID, SDK, ARM64·IL2CPP, AVD API·ABI 설정을 기록한다. 실제 APK 설정, 기기 실행 및 내구성의 확인 상태를 명시한다. [대조 결과](#step-1-2-결과-2026-12-21)|완료 (2026-12-21)|
|1-3 제품 시작과 수명 연결 추적|1-1|`PrototypeGameBootstrap`과 `PrototypeProductComposition`에서 제품 구성, 슬롯 소유 키 및 `Application.persistentDataPath` 연결을 확인하고, `SessionLifecycleHost`의 시작·일시정지·복귀·종료 전달을 추적한다.|시작 복원부터 세션 바인딩이 설치되고 수명 이벤트가 전달되는 경로를 파일과 호출 근거로 기록한다. 저장·정산 요청의 진입점을 식별한다. [추적 결과](#step-1-3-결과-2026-12-21)|완료 (2026-12-21)|
|1-4 저장 포트와 게시 보장 추적|1-3|정상 저장·정산·명시 수리에서 `ProgressSaveWritePreparation`과 `IStoragePort`를 거쳐 `ProgressSaveFileStore`의 게시 및 결과 재확인으로 이어지는 호출을 추적한다.|기본 `WindowsProgressSavePublication`의 보장 범위, 보장 부족 시 진단·차단 위치, Android에서 구현할 연결점과 재사용할 공통 경로를 기록한다. [추적 결과](#step-1-4-결과-2026-12-21)|완료 (2026-12-21)|
|1-5 정적 검증과 인계|1-1~1-4|`Test-StaticProject.ps1`, `Test-Architecture.ps1`과 `Test-ProjectBaseline.ps1`을 실행한다. 1-1~1-4의 근거와 검사 결과를 이 계획에 종합한다.|검사 범위, 종료 코드, 기존 Renderer2D GUID 지적 6건과 신규 지적 여부를 기록한다. Step 2에는 게시 설계의 제약과 미확인 보장을, Step 3에는 기존 테스트 등록과 집계 기준을 인계한다. [검증과 인계 결과](#step-1-5-결과-2026-12-21)|완료 (2026-12-21)|

### Step 1-1 결과 (2026-12-21)

- Phase 2 기준 커밋은 `94ead924c4696672e046047184e79e2451bf4505`다. `git diff --quiet HEAD -- Assets/MorakMorak Packages ProjectSettings Tools/Validation AI/00_Project`의 종료 코드는 0이고, 추적되지 않은 프로젝트 파일도 없었다. 제품·테스트 소스와 어셈블리 정의, 제품 구성과 정책, 패키지·프로젝트 설정, 테스트 등록과 검사 도구가 기준 커밋과 일치한다. 현재 기본 소유 키는 `game-0003 / slot-0001`이다. [제품 구성](../../../../../Assets/MorakMorak/Configuration/PrototypeGame.json) · [슬롯 지정](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs)
- Phase 2 사용자 Windows x64 Mono·로컬 NTFS 실행에서 동일 슬롯의 자동화 1 보유 한 개를 복원했고, 새 구간 18을 정산한 뒤에도 기존 구간 10의 영수증은 한 건이었다. AutoOff는 지급·소비 위치 변경 없이 유지됐고, SaveOff는 `restore.localSave`에서 시작이 보류됐다. 이 결과는 해당 Windows 실행의 기준선으로 이어받는다. [수정 후 Windows 실행](../Phase02/20261213_01_Roadmap03Phase02Plan.md#step-9-8-수정-후-사용자-검증-2026-12-20) · [완료 조건별 근거](../Phase02/20261213_01_Roadmap03Phase02Plan.md#step-10-1-phase-2-완료-조건-판정-2026-12-20)
- Phase 2 사용자 Edit Mode 실행은 전체 3,598건, 그중 Roadmap 03 Phase 2 1,103건이 모두 통과했고 실패·건너뜀은 0건이었다. XML 지문과 메서드별 대조 결과는 기존 완료 기록을 사용했다. 현재 소스에 `Test-Phase02Contracts.ps1`을 실행한 결과 종료 코드 0, 오류 0건이며 예정 사례는 전체 3,598건(1,391개 메서드), Phase 2 1,103건(466개 메서드)으로 일치했다. [Phase 2 실행 근거](../Phase02/Completion.md#최종-검증) · [등록 검사](../../../../../Tools/Validation/Test-Phase02Contracts.ps1)
- 현재 변경이 Phase 2 근거의 재사용에 미치는 영향은 확인되지 않았다. Step 1-1을 완료했으며 이 실행 단위에 필요한 사용자 작업은 없다. Android 환경과 기기 검증은 후속 실행 단위에서 확인한다.

### Step 1-2 결과 (2026-12-21)

- `Test-AndroidPreparation.ps1`의 종료 코드는 0이고 오류는 0건이다. `StaticInputsReady`는 `true`다. Unity `6000.3.5f2`, 앱 ID `com.morakmorak.prototype.game0003`, 최소 SDK 25, 대상 SDK 36, ARM64·IL2CPP가 비 Scene 프로젝트 설정과 일치한다. Input System `1.17.0`과 URP `17.3.0`은 패키지 선언 및 잠금 파일과 일치한다. [준비 프로필](../../../../../Tools/Validation/AndroidPreparation.json) · [준비 검사](../../../../../Tools/Validation/Test-AndroidPreparation.ps1)
- Unity Android 모듈에서 SDK `android-36`, Build Tools `36.0.0`, Command-line Tools `16.0`, Platform Tools `36.0.0`, NDK `27.2.12479018`, OpenJDK `17.0.9+9`에 해당하는 파일과 버전 메타데이터를 확인했다. `Medium_Phone_API_37.0`은 `x86_64` AVD이며 설치된 API 37 이미지의 ABI 목록은 `x86_64`, `arm64-v8a`다. 이미지 설정에서 `libndk_translation.so` 사용 및 native bridge 실행 활성화를 확인했다.
- 일반 APK와 Development Build Off는 준비 프로필의 설정 의도다. 실제 Editor 빌드 설정과 APK는 Step 11에서 확인한다. 현재 APK 설치 및 기기·에뮬레이터 런타임 호환성, 저장 게시와 내구성은 기기 검증 단계에 남겨둔다. Step 1-2를 완료했으며 이 실행 단위에 필요한 수동 작업은 없다.

### Step 1-3 결과 (2026-12-21)

- **제품 조립.** `PrototypeGameBootstrap.Start → InspectStartup`이 구성 `TextAsset`과 `Resources/ProgressPolicies`의 정책을 읽고 `StopwatchClockSource`를 공급한다. `CreateProgressStorage`는 절대 경로인 `Application.persistentDataPath`를 `ProgressSaveFileStore`의 루트로 넘긴다. `PrototypeProductComposition.Prepare`는 검증한 구성의 게임 ID와 요청 슬롯을 `ProgressSaveKey`로 묶는다. 기본 키는 `game-0003 / slot-0001`이다. `PrototypeProductProgress.Prepare`는 이 키의 배타 바인딩에 복원, 저장, 요청 서비스를 연결한다. [부트스트랩](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [제품 조립](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductComposition.cs) · [진행 서비스](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductProgress.cs)
- **시작 복원과 호스트 설치.** `PrototypeProductController.Inspect`는 `SessionProgressRestore.Begin → ReadProductStartup`을 호출한다. `ReadReady`는 `Apply`로 적용한다. `NoData`는 `AtomicCreate` 보장을 확인하고 새 게임 선택을 대기하며, `BackupAvailable`은 읽기 버전을 가진 백업 선택을 대기한다. `ConfirmStartup`은 선택에 따라 `StartNewGame` 또는 `SelectBackup → Apply`를 호출한다. 적용과 lease 해제 확인을 마치면 `Publish`가 `SessionLifecycleHost.Attach → ConfirmProgressBinding → EnableProductSaving`을 거쳐 `Current`에 후보를 게시한다. 일시정지 중 `InspectStartup`은 시작을 보류하고 복귀 후 `Update`가 예약된 검사를 재시도한다. [시작 판정](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductController.Startup.cs) · [복원 적용](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressRestore.Apply.cs) · [게시 순서](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductController.cs)
- **자동 저장과 일시정지.** 호스트의 `Update → SessionLifecycleBinding.Tick`은 처리할 오프라인 작업을 먼저 확인하고, 그 뒤 세션 진행과 `SessionSavePump.Tick → SessionSaveRequests.EvaluateForeground`로 이어진다. 저장 정책의 30초 주기에 변경된 진행이 있으면 `RequestAutomaticSave`로 요청한다. `OnApplicationPause(true)`는 `ApplicationPause → GameSession.Suspend`에서 부재 시작 관측을 만들고, 수명 상태가 바뀌면 `RequestBoundary("Suspend") → SessionSavePump.AfterBoundary`로 저장을 요청한다. `OnApplicationFocus`는 `FocusChanged`로 전달되어 포커스 상실 시 이전 입력을 취소한다. [수명 호스트](../../../../../Assets/MorakMorak/Runtime/Bootstrap/SessionLifecycleHost.cs) · [세션 바인딩](../../../../../Assets/MorakMorak/Runtime/Application/SessionLifecycleBinding.cs) · [저장 요청](../../../../../Assets/MorakMorak/Runtime/Application/SessionSaveRequests.cs) · [세션 수명](../../../../../Assets/MorakMorak/Runtime/Application/GameSessionLifecycle.cs)
- **복귀와 정산.** `OnApplicationPause(false) → ApplicationPause → GameSession.Resume`이 부재 종료 관측을 처리한다. 수명 상태가 전이되면 `SessionSavePump.OnResume`이 정산을 예약할 수 있으며, 예약한 작업은 다음 `Tick`에서 `ProcessOffline → ApplySettlement → SessionProgressSave.PrepareOfflineSettlement`로 이어진다. 시작 복원에서도 확인된 저장 기준과 남은 구간이 있으면 `EnableOffline`이 처리를 예약한다. 상태 전이가 없는 반복 pause·resume 콜백은 경계 저장을 다시 요청하지 않는다. [복귀 관측](../../../../../Assets/MorakMorak/Runtime/Application/GameSession.Absence.cs) · [오프라인 작업](../../../../../Assets/MorakMorak/Runtime/Application/SessionSavePump.Offline.cs)
- **정상 종료와 인계.** 호스트의 `OnApplicationQuit`, `OnDisable`, `OnDestroy`는 `ReleaseBinding → Dispose → Close`로 이어진다. 부트스트랩도 같은 콜백에서 컨트롤러를 해제한다. 바인딩은 `PrepareClose → GameSession.Close → FinishClose → AfterBoundary(closing: true)`를 호출하며, 확보된 경계 작업은 인라인으로 처리한다. Step 1-4에는 정상 저장의 `SessionProgressSave.Execute`, 정산의 `PublishOfflineWrite`, 시작 백업 선택의 `SelectBackup → Apply` 경계를 인계해 실제 게시·수리 호출을 추적한다. [종료 요청](../../../../../Assets/MorakMorak/Runtime/Application/SessionSaveRequests.Lifecycle.cs) · [저장 작업 실행](../../../../../Assets/MorakMorak/Runtime/Application/SessionSavePump.cs)

위 연결은 소스에서 확인했다. Step 1-3에 필요한 사용자 작업은 없다. Android의 실제 수명 콜백과 종료 시 파일 결과는 기기 검증 단계에서 확인한다.

### Step 1-4 결과 (2026-12-21)

- **정상 저장.** `SessionProgressSave.Execute → Write`는 `ProgressSaveWritePreparation`의 `Prepare → Stage → ConfirmForPublication → Publish → VerifyPublication → FinalizePublication`을 호출한다. 승인된 빈 슬롯은 `Create`로 C를 생성하고 기존 정상본은 `Rotate`로 직전 C를 B에 남긴다. `Prepare`는 활성 작업과 기대 파일 상태를 확인하고 lease를 확보한다. `Stage`는 같은 소유 디렉터리에 T를 `CreateNew`로 작성하고 flush·닫기 후 바이트와 후보를 재검증한다. [정상 저장 호출](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.cs) · [저장 포트](../../../../../Assets/MorakMorak/Runtime/Contracts/IStoragePort.cs)
- **오프라인 정산.** `StageOfflineSettlement`와 `PublishOfflineWrite`는 같은 작성기와 회전 경로를 사용한다. 원장에 재시작 검증 이력이 필요하면 `ProgressSaveFileStore`가 W5 전에 T의 독립 사본을 후보·기존 C/B 버전에 묶어 보관하며, W6에서 해당 근거도 재확인한다. 정산은 `WriteConfirmed` 뒤에도 `AdoptOfflineWrite`의 새 lease·소유·정산 입장 재확인과 세션 채택을 거쳐야 지급 통지로 이어진다. [정산 게시](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.OfflinePublication.cs) · [게시 이력](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.PublicationEvidence.cs) · [세션 채택](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.OfflineAdoption.cs)
- **명시 수리.** 제품 시작의 `SelectBackup → Apply`는 검증한 백업을 세션에 복원하며 `StorageExplicitRecoveryRequired`로 쓰기를 보류한다. 파일 수리는 별도의 `ProgressSaveWritePreparation.Request(Repair)` 경로가 담당하며 제품 시작 호출에서 이 요청을 만들지 않는다. 수리는 명시 선택된 후보의 정확한 바이트로 T를 만들고, 손상 C가 있으면 먼저 Q에 원본을 작성해 재읽는다. 게시 시 B/Q를 보존하며, C가 없으면 B를 유지한 채 `AtomicCreate`로 C를 생성한다. [백업 선택](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveRecovery.cs) · [수리 준비](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.cs) · [수리 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveRepairTests.cs)
- **W4~W7과 차단.** W4는 활성 ticket, lease와 T 소유, C/B/T/Q 기대 버전·부재 및 디렉터리 집합을 대조한다. W5의 `IStoragePort.Publish → ProgressSaveFileStore.Publish`는 lease와 모드별 보장을 확인하고 기대 파일을 다시 검사한 뒤 어댑터를 호출한다. 필요 보장은 `CooperativeLease`, `FileFlush`와 모드별 원자 게시 보장이다. 부족하면 작성기의 준비·게시 직전 또는 파일 포트 입장에서 `StorageCapabilityUnavailable`을 반환한다. 빈 슬롯 시작은 `AtomicCreate`, 정산 입장은 `AtomicReplaceWithBackup`을 미리 확인한다. W6는 포트의 성공 반환 뒤 새 C와 정확한 B, 필요한 Q·게시 근거 및 디렉터리를 재읽어 확인한다. W5 영향 불명이나 W6 불일치에는 `OutcomeUnknown`으로 같은 소유의 후속 쓰기를 보류한다. W7은 파일 판정과 lease 해제·정리 진단을 각각 기록한다. [게시 직전 확인](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Prepublication.cs) · [파일 포트 게시](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs) · [재읽기](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Verification.cs) · [결과 확정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Finalization.cs)
- **Windows 기준선과 Android 연결점.** 기본 `WindowsProgressSavePublication`은 로컬 고정 NTFS의 일반 드라이브 경로에서 재분석 지점·장치 경로를 제외하고 `AtomicCreate`, `AtomicReplaceWithBackup`, `AtomicRepairPreservingBackup`을 제공한다. 신규는 `MoveFileExW`의 덮어쓰기 없는 호출, 회전은 B 경로를 지정한 `ReplaceFileW`, 기존 C 수리는 B 경로를 넘기지 않는 `ReplaceFileW`를 사용한다. `DirectorySync`는 보고하지 않는다. 제품의 `CreateProgressStorage`는 현재 기본 생성자를 사용하므로 Android용 보장이 없다. Android는 `ProgressSaveFileStore(root, IProgressSaveFilePublication publication)`과 제품 부트스트랩을 연결점으로 삼고, 공통 소유·lease·후보 검증·게시 이력·W6/W7을 재사용할 수 있다. 실제 Android 원자 게시, 회전·수리 중단 시 상태 및 디렉터리 내구성은 Step 2 설계와 후속 기기 검증에서 판정한다. [Windows 어댑터](../../../../../Assets/MorakMorak/Runtime/Infrastructure/WindowsProgressSavePublication.cs) · [포트 조립 경계](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.cs) · [저장 정책](../../../../00_Project/SAVE_POLICY.md)

위 호출과 보장 범위는 소스에서 확인했다. Step 1-4에 필요한 사용자 작업은 없으며, Step 1-5에 Android 설계 제약과 제품 수리 연결 상태를 인계한다.

### Step 1-5 결과 (2026-12-21)

검증 기준은 Phase 2 커밋 `94ead924c4696672e046047184e79e2451bf4505`다. 제품·테스트 소스, 프로젝트 설정, 패키지와 검증 도구는 기준 커밋과 일치했다. Phase 2의 Windows 저장·복원 및 사용자 Edit Mode 3,598건은 기존 실행 기록에서 이어받는다. Android SDK·AVD 준비 상태는 1-2의 정적 검사로, 제품 수명과 저장 포트 호출은 1-3~1-4의 소스 추적으로 확인했다. [Phase 2 완료 기록](../Phase02/Completion.md#최종-검증) · [Android 준비 결과](#step-1-2-결과-2026-12-21)

|검사|종료 코드|결과|
|---|---|---|
|`Test-StaticProject.ps1`|0|문서·상대 링크, 프로젝트 소스와 실제 asmdef 8개에서 오류 0건.|
|`Test-Architecture.ps1`|0|설계 그래프, System 10개와 Feature 주 담당 연결 30개에서 오류 0건.|
|`Test-ProjectBaseline.ps1`|1|패키지 잠금과 비 Scene 에셋·입력 참조 검사에서 `Renderer2D.asset`의 GUID 미해결 6건. 작업 트리 기준 절대 경로를 상대 경로로 정규화한 뒤 경로와 GUID를 기존 등록 메시지에 대조했다. 기존 6건이 모두 일치했고 신규 지적은 0건이다.|
|`Test-Phase02Contracts.ps1`|0|등록·C# AST 검사 오류 0건. Roadmap 03 Phase 1은 2개 suite의 예정 255건, Phase 2는 62개 suite의 예정 1,103건이다. 전체 Edit Mode 예정 3,598건과 1,391개 테스트 메서드를 확인했다.|

Renderer2D 지적은 열린 상태로 유지한다. `ProjectBaseline`의 엄격 검사 종료 코드 1은 기존 지적을 재현한 결과이며 Step 1의 조사·인계 완료 기준을 충족한다. [검증 도구](../../../../../Tools/Validation/README.md) · [기존 지적](../../../../../Tools/Validation/KnownFindings.json)

- **Step 2 인계.** Android 어댑터는 앱 소유 경로에서 C 덮어쓰기 없는 생성, 직전 C의 정확한 B 회전, 명시 수리 시 B와 검증한 Q 보존을 모드별로 입증해야 한다. 공통 lease·기대 버전·W6 재확인과 게시 이력을 재사용한다. W5 이후 결과 불명과 W7 해제 진단을 기록하고, flush·close와 디렉터리 변경의 재실행·전원 중단 내구성을 각각 검토한다. 현재 Android 모드별 보장과 디렉터리 동기화는 미확인이다. 시작 화면의 백업 복원과 파일 수리 경로에는 별도의 제품 연결 판단이 필요하다. [저장 포트 추적](#step-1-4-결과-2026-12-21)
- **Step 3 인계.** 현재 `Roadmap03Verification.json`의 64개 suite는 Phase 1·2에 등록되어 있다. 확장 시 기존 Phase별 예정 건수와 메서드별 등록을 유지하고 Phase 3를 별도로 집계한다. 기존 전체 예정 3,598건을 회귀 비교에 사용한다. [Roadmap 03 등록 목록](../../../../../Tools/Validation/Roadmap03Verification.json) · [테스트 등록 검사](../../../../../Tools/Validation/Test-Phase02Contracts.ps1)

Step 1-5와 상위 Step 1을 완료했다. 이 실행 단위의 수동 작업은 없다. 실제 Android 검증 APK와 기기 실행 결과는 계획의 후속 단계에서 확보한다.

## Step 2 실행 단위

신규 생성은 기존 C를 덮어쓰지 않는 조건, 정상 회전은 직전 C의 정확한 B 보존, 명시 수리는 기존 B와 검증한 Q 보존을 각각 판정해야 한다. 파일 연산의 보장 범위를 확인한 뒤에도 디렉터리 내구성과 중단 후 재실행 시 채택할 상태를 검토해야 한다. 각 결과가 다음 설계의 입력이 되므로 여덟 실행 단위로 나눈다. 설계·정적 검토와 기록은 AI가 담당하며 APK·기기 실증은 Phase 3 후속 단계에서 수행한다.

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|2-1 공통 게시 계약과 W4 입장 조건|Step 1 완료|정책과 현재 저장 포트를 대조해 Android 앱 저장 경로에서 유지할 소유 키, 같은 디렉터리, 활성 lease와 C/B/T/Q의 기대 버전·부재 조건을 정리한다.|모드별 W4 입장 상태와 충돌 시 보존할 파일을 기록한다. 공통 작성기·저장 포트가 이미 검증하는 조건과 플랫폼 호출 경계에서 추가 확인할 조건을 식별한다. [대조 결과](#step-2-1-결과-2026-12-21)|완료 (2026-12-21)|
|2-2 Android 파일 연산 후보의 보장 확인|2-1|Android 대상 API·ABI 및 앱 저장 경로에서 사용할 수 있는 파일 연산 후보를 조사한다. 후보별 접근 가능 여부, 적용 전제, 오류 반환과 파일 변경 가능성을 확인한다.|후보별 지원 근거와 검증이 더 필요한 조건을 기록한다. 단일 파일 이름 교체, 여러 파일의 상태 유지, 파일 및 디렉터리 내구성에 대한 근거를 각각 명시한다. [후보 대조 결과](#step-2-2-결과-2026-12-21)|완료 (2026-12-21)|
|2-3 신규 생성 설계|2-2|검증한 T에서 빈 슬롯의 C를 게시하는 연산 순서와 기존 C 충돌 처리를 정한다.|W4 뒤 C가 새로 생기는 경우에도 원본이 보존되는지 대조한다. 정상 경로의 새 C·B 부재와 호출 실패·응답 불명 시 기대 상태 및 W6 확인 조건을 기록한다. [생성 설계 결과](#step-2-3-결과-2026-12-21)|완료 (2026-12-21)|
|2-4 정상 회전 설계|2-2|새 C를 게시하면서 직전 정상 C를 정확한 B로 남기는 연산 순서를 정한다. 기존 B가 있는 경우와 없는 경우를 검토한다.|각 연산 전후와 사이에 남을 수 있는 C/B/T 및 게시 이력을 기록한다. 직전 C의 정확한 바이트·버전을 W6에서 판정하는 기준과 보존 보장이 부족할 때의 차단 조건을 명시한다. [회전 설계 결과](#step-2-4-결과-2026-12-21)|완료 (2026-12-21)|
|2-5 명시 수리 설계|2-2|C가 부재하거나 손상된 두 경우의 수리 절차를 정한다. 명시 선택 버전과 기존 B를 고정하고 손상 C가 있을 때 Q를 확보·검증하는 순서를 검토한다.|Q 확보 실패, 선택 뒤 버전 변경, 수리 호출 중단 시 C/B/Q의 보존과 보류 조건을 기록한다. 백업을 세션에 복원하는 시작 경로와 파일 수리 요청이 만나는 지점도 확인한다. [수리 설계 결과](#step-2-5-결과-2026-12-21)|완료 (2026-12-21)|
|2-6 flush·close와 디렉터리 내구성 설계|2-3~2-5|각 모드의 T·Q·게시 근거 파일 flush 및 닫기, 이름·디렉터리 변경의 순서와 실패 영향을 대조한다.|프로세스 중단·재부팅·전원 중단별로 현재 근거가 있는 보장과 기기에서 검증할 보장을 기록한다. `DirectorySync` 등 제공할 보장의 조건과 관련 호출 실패의 판정 기준을 명시한다. [내구성 설계 결과](#step-2-6-결과-2026-12-21)|완료 (2026-12-21)|
|2-7 W4~W7 중단 상태와 재실행 판정|2-6|모드별 상태를 한 표에 대조한다. W4 충돌, W5의 각 파일 변경 전후와 응답 소실, W6 재읽기 실패·확인 후 중단, W7 해제·정리 실패를 검토한다.|기존·게시 상태를 입증할 C/B/T/Q와 게시 근거, `NotApplied`·`OutcomeUnknown`·`WriteConfirmed` 판정, 재실행 시 복원·보류·재개 조건을 기록한다. 확인된 정산의 재지급 방지와 미확인 임시본 보존을 검토한다. [중단 상태 대조 결과](#step-2-7-결과-2026-12-21)|완료 (2026-12-21)|
|2-8 모드별 보장 확정과 구현 인계|2-7|앞선 설계를 모드별로 대조해 어댑터 연결점, 제공 가능한 보장, 근거 부족 시 차단 조건을 확정한다.|신규 생성·정상 회전·명시 수리마다 채택 또는 보류 판정의 근거를 기록한다. 플랫폼 호출·파일 경로 구현과 회귀 사례, 기기 실증에 넘길 미확인 항목을 기존 계획에 연결한다. [설계 판정과 구현 인계](#step-2-8-결과-2026-12-21)|완료 (2026-12-21)|

### Step 2-1 결과 (2026-12-21)

W4는 봉인한 후보를 W5로 넘기기 직전의 입장 검사다. `ProgressSaveKey`의 게임·슬롯과 `StorageOperation`의 작업 ID를 관측부터 게시 후 확인까지 유지한다. C(현재본), B(직전 정상본), 작업 소유 T(임시 후보)와 필요한 Q(원본 보존 사본)는 앱 저장 루트 아래 `saves/<gameId>/<slotId>`의 같은 디렉터리에서 처리한다. 존재하는 파일의 기대 버전은 관측한 원본 바이트의 지문이다. 새로 발견한 값으로 기대 상태를 갱신하지 않는다. [저장 정책](../../../../00_Project/SAVE_POLICY.md) · [저장 소유 키](../../../../../Assets/MorakMorak/Runtime/Contracts/ProgressSaveKey.cs) · [저장 포트 계약](../../../../../Assets/MorakMorak/Runtime/Contracts/IStoragePort.cs)

|모드|W4의 C와 B|W4의 T와 Q|W5에 필요한 보장과 충돌 시 보존|
|---|---|---|---|
|신규 생성 `Create`|명시 새 게임 입장을 승인한 `NoData` 기준에서 C·B 모두 부재|이번 lease로 작성·검증한 T 존재, Q 부재. 다른 작업의 잔여 파일이나 해석하지 못한 증거가 있으면 입장 보류|`AtomicCreate`. 새 C나 B가 나타나면 해당 파일과 남은 증거를 보존하고 게시를 보류한다. C의 덮어쓰기 방지는 실제 생성 연산에도 적용한다.|
|정상 회전 `Rotate`|쓰기 보류가 없는 `ReadReady` 기준. 검증된 C는 기대 버전, B는 관측한 기대 버전 또는 부재|이번 lease로 작성·검증한 T 존재, Q 부재|`AtomicReplaceWithBackup`. 충돌 시 C와 기존 B를 교체하거나 삭제하지 않는다. 게시 성공에는 직전 C의 정확한 바이트·버전이 B에 남아야 한다.|
|명시 수리 `Repair`, C 부재|명시 선택된 복구 후보의 기준에서 C 부재, 검증된 B가 기대 버전으로 존재|선택 후보의 정확한 바이트로 작성·검증한 T 존재, Q 부재|`AtomicCreate`. 새 C가 나타나거나 B가 바뀌면 게시를 보류한다. 성공 시 기존 B를 그대로 보존한다.|
|명시 수리 `Repair`, 손상 C 존재|C는 확인된 손상 원본의 기대 버전, B는 검증된 기대 버전으로 존재|선택 후보의 정확한 바이트로 작성·검증한 T와 손상 C의 원본 바이트를 보존한 이번 lease의 검증된 Q가 존재|`AtomicRepairPreservingBackup`. C/B 또는 Q가 바뀌면 게시를 보류하고 관측된 파일을 보존한다. 성공 시 B와 Q를 그대로 보존한다.|

- **공통 작성기 검사.** `Prepare`는 동일 소유·활성 ticket·현재 쓰기 입장과 모드별 복구 기준을 대조한다. 수리는 명시 선택 결과(`BackupReady` 또는 `SuccessorReady`)와 같은 후보를 요구한다. `ConfirmForPublication`은 세션·소유·ticket·쓰기 입장과 lease의 T 소유를 파일 대조 전후에 확인한다. C/B/T/Q의 존재·버전, T의 봉인 바이트와 필요한 Q의 손상 원본 바이트, 관측된 역할 파일 집합과 미분류 엔트리를 대조한다. `progress.lock`과 인식된 게시 이력은 역할 파일 집합과 별도로 다룬다. 같은 세션이 정상 진행한 사실만으로 봉인 후보를 교체하지 않는다. [요청 준비](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.cs) · [W4 검사](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Prepublication.cs) · [파일 집합 관측](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.cs)
- **공통 포트 검사.** `ProgressSaveFileStore`는 저장소가 발행하고 아직 유효한 lease인지 확인하며, 해당 소유 디렉터리와 잠금 마커를 다시 해석한다. 디렉터리·파일 종류와 정확한 이름을 검사하고, `Publish`에서 T/Q의 lease 소유, C/B/T/Q 기대 상태, 모드별 보장과 W6 재읽기 예산을 확인한 뒤 플랫폼 호출로 넘긴다. 회전에 게시 이력이 필요하면 그 보관 작업 후 C/B/T와 새 근거를 다시 확인한다. 위 상태가 불일치하거나 확인할 수 없으면 W5를 호출하지 않는다. 활성 작업의 T라도 안전한 정리 조건이 확인되기 전에는 남기며, Q와 다른 작업의 증거는 보존한다. [lease 검증](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Lease.cs) · [포트 게시 직전 검사](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs)
- **Android 호출 경계와 2-2 인계.** 공통 경로는 `CooperativeLease`와 `FileFlush`에 더해 표의 모드별 보장을 요구한다. Android 후보는 실제 작업 대상이 검증한 앱 소유 디렉터리·파일시스템 안에서 유지되는 조건, 협조 lease의 적용 범위, W4 검사와 실제 연산 사이에 대상이 변할 때 기대 상태를 지킬 수 있는 범위를 확인해야 한다. 현재 하위 게시 인터페이스에는 디렉터리 또는 경로 문자열이 전달되며 lease나 기대 버전은 전달되지 않는다. 2-2에서 이 경계로 제공 가능한 보장과 추가 확인이 필요한 조건을 대조한다. 보장이 없으면 `StorageCapabilityUnavailable`로 게시를 차단하고, 호출 영향이 불명확하면 `OutcomeUnknown`으로 보존·재확인 경로에 넘긴다. [게시 요청 형태](../../../../../Assets/MorakMorak/Runtime/Contracts/StoragePublishRequest.cs) · [현재 하위 게시 인터페이스](../../../../../Assets/MorakMorak/Runtime/Infrastructure/WindowsProgressSavePublication.cs)

Step 2-1은 정책·소스 대조로 완료했다. 이 실행 단위에 필요한 사용자 작업은 없다. Android 파일 연산 선택과 실기기에서 제공하는 보장은 후속 실행 단위에서 확인한다.

### Step 2-2 결과 (2026-12-21)

제품의 현재 Android 경로는 `Application.persistentDataPath` 아래의 `saves/<gameId>/<slotId>`다. Unity 6000.3은 Android에서 보통 `Context.getExternalFilesDir`로 앱 전용 외부 저장소 경로를 얻는다. 마운트 상태, 읽기 전용 여부와 경로가 통과하는 저장 계층에 따라 가능한 연산이 달라진다. AOSP는 `Android/data`가 FUSE를 우회하는 구성도 설명한다. 반면 참조 MediaProvider FUSE 구현에는 하드링크 핸들러가 등록되어 있지 않고 이름 변경 플래그는 `RENAME_NOREPLACE`만 허용한다. 이 소스 관측을 제품 경로 전체의 지원 여부로 해석하지 않고 실제 대상 디렉터리에서 확인한다. [Unity 경로 문서](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Application-persistentDataPath.html) · [Android 앱 전용 저장소](https://developer.android.com/training/data-storage/app-specific) · [AOSP 저장 경로](https://source.android.com/docs/core/storage/scoped) · [MediaProvider 이름 변경](https://android.googlesource.com/platform/packages/providers/MediaProvider/+/refs/heads/main/jni/FuseDaemon.cpp#1354) · [MediaProvider 연산 등록](https://android.googlesource.com/platform/packages/providers/MediaProvider/+/refs/heads/main/jni/FuseDaemon.cpp#2348)

최소 SDK 25, 대상 SDK 36, ARM64·IL2CPP를 전제로 Unity 내장 NDK `27.2.12479018`의 `aarch64-linux-android/<API>/libc.so`를 `llvm-nm -D --defined-only`로 읽었다. API 25·26·29·30 스텁 모두에 `link`, `linkat`, `rename`, `renameat`, `unlink`, `unlinkat`, `openat`, `fsync`, `close`가 있었고, `renameat2`는 API 30부터 확인했다. 내장 NDK의 최상위 ARM64 스텁인 API 35에도 `renameat2`가 있었다. 대상 SDK 36 설정과 별개인 스텁 확인 결과다. API 30 전용 후보를 채택할 경우 구버전에서도 라이브러리가 로드되도록 심벌 접근을 조건부로 하고, 심벌 확인과 실제 경로의 연산 지원을 각각 판정한다. [Android 준비 결과](#step-1-2-결과-2026-12-21) · [Bionic API 이력](https://android.googlesource.com/platform/bionic/+/refs/heads/main/docs/status.md#bionic-function-availability) · [NDK API 가용성](https://developer.android.com/ndk/guides/using-newer-apis)

|연산 후보|문서·스텁으로 확인한 범위|적용 전제와 실패 시 확인할 상태|
|---|---|---|
|`renameat2(RENAME_NOREPLACE)`|API 30부터 노출되는 덮어쓰기 없는 이름 변경 후보. 지원 파일시스템에서 C가 이미 있으면 `EEXIST`로 충돌을 반환한다.|같은 소유 디렉터리에서 검증한 T와 실제 마운트의 플래그 지원이 필요하다. 심벌 부재, 파일시스템·플래그 미지원, 경로·권한·I/O 오류를 구분한다. 충돌은 C를 보존하고, 반환이 불명확하면 C와 T를 다시 관측한다. [Linux rename](https://man7.org/linux/man-pages/man2/rename.2.html)|
|`link`·`linkat`, 후속 `unlink`|`Os.link`는 API 21부터 제공된다. 지원 파일시스템에서 새 이름 C가 이미 있으면 덮어쓰지 않고, 성공하면 T와 C가 같은 파일을 가리킨다.|하드링크가 허용되는 같은 마운트에서만 후보가 된다. 링크 생성과 T 제거는 두 연산이어서 중단 시 C와 T가 함께 남을 수 있다. T 제거 실패·응답 불명은 C 생성까지 실패했다는 뜻으로 처리할 수 없으며 현재 W6의 예상 역할 집합으로도 바로 확정할 수 없다. [Android Os.link](https://developer.android.com/reference/android/system/Os#link(java.lang.String,%20java.lang.String)) · [Linux link](https://man7.org/linux/man-pages/man2/link.2.html)|
|`rename`·`renameat`|`Os.rename`은 API 21부터 제공된다. 지원하는 같은 마운트에서 기존 C 이름을 원자적으로 교체할 수 있다.|대상이 있으면 교체하므로 빈 슬롯의 덮어쓰기 방지에 사용할 수 없다. 이름 하나를 교체하며 직전 C의 B 보존이나 기대 버전의 조건부 검사를 함께 수행하지 않는다. 수리에서는 검증한 Q와 기존 B를 유지하는 조건을, 정상 회전에서는 별도 보존 연산의 중간 상태를 설계해야 한다. [Android Os.rename](https://developer.android.com/reference/android/system/Os#rename(java.lang.String,%20java.lang.String)) · [Linux rename](https://man7.org/linux/man-pages/man2/rename.2.html)|
|`renameat2(RENAME_EXCHANGE)`|양쪽 이름이 존재할 때 지원 파일시스템에서 두 이름을 원자적으로 교환한다.|T와 C를 교환하면 직전 C는 T 이름에 남는다. 직전 C가 B로 가는 후속 연산까지 원자적인 것은 아니므로 기존 B, 교환 뒤 T, 중단 후 판정 근거를 확인해야 한다. 이 플래그를 거부하는 저장 계층도 있다. [Linux rename](https://man7.org/linux/man-pages/man2/rename.2.html)|
|`Files.move(ATOMIC_MOVE)`|API 26부터 제공된다. 대상이 있으면 교체할지 오류로 끝날지는 구현에 따라 달라지며 다른 이동 옵션을 무시한다.|API 25 기본 경로와 덮어쓰기 없는 생성의 보장 근거로 사용하지 않는다. 원자 이동이 불가능하면 `AtomicMoveNotSupportedException`이 발생하며, 비원자 이동 실패 뒤에는 남은 파일 상태를 다시 확인해야 한다. [Android Files.move](https://developer.android.com/reference/java/nio/file/Files)|
|파일 `fsync`·`close`, 디렉터리 `fsync`|`Os.fsync`는 API 21부터 제공된다. 파일의 동기화와 닫기 결과는 파일 쓰기 근거다. 이름의 영속성을 확인하는 데는 디렉터리 파일 디스크립터에 대한 별도 동기화가 필요하다.|실제 앱 경로에서 디렉터리 열기·동기화 가능 여부와 실패를 확인한다. 변경이 발생한 뒤 동기화·닫기에서 오류가 나면 무변경으로 판정할 수 없다. 파일 및 디렉터리 동기화 순서와 프로세스 중단·재부팅·전원 중단의 검증 범위는 2-6에 인계한다. [Android Os.fsync](https://developer.android.com/reference/android/system/Os#fsync(java.io.FileDescriptor)) · [Linux fsync](https://man7.org/linux/man-pages/man2/fsync.2.html) · [Linux close](https://man7.org/linux/man-pages/man2/close.2.html)|

디렉터리 기준 `*at` 호출은 관측한 소유 디렉터리와 실제 이름 연산을 연결하는 후보이며, C/B의 기대 지문을 원자적으로 비교하는 기능은 아래 모드 설계에서 제공 범위를 별도로 검토한다. 실제 경로와 마운트, API/ABI, 협조 lease의 동시 접근 제어, 덮어쓰기 충돌과 오류 뒤 파일 상태를 격리 슬롯에서 확인할 항목으로 남긴다. 경로·마운트 불일치나 미지원은 보장 부족으로 판정하고, 파일 변경이 시작된 뒤 효과가 불명확하면 `OutcomeUnknown`을 유지한다. 플랫폼 보장 플래그는 후보가 문서상 존재한다는 이유로 등록하지 않는다. [W4 계약](#step-2-1-결과-2026-12-21) · [Linux renameat](https://man7.org/linux/man-pages/man2/rename.2.html)

후보와 적용 한계를 대조해 Step 2-2를 완료했다. 이 실행 단위에 필요한 사용자 작업은 없다. 모드별 연산 선택과 적용 순서는 2-3~2-5에서 정하고, APK와 실제 저장 경로에서의 연산 결과는 후속 검증에서 확인한다.

### Step 2-3 결과 (2026-12-21)

신규 C 게시에는 실제 앱 저장 경로에서 지원이 확인된 `renameat2(RENAME_NOREPLACE)`를 우선 사용한다. API 30 이상에서 심벌과 이 플래그의 해당 경로 지원을 모두 확인한다. 이 연산을 사용할 수 없는 환경은 `linkat`과 작업 소유 T에 대한 `unlinkat` 조합을 조건부로 사용한다. 이 조합은 해당 경로의 하드링크 지원과 동일 파일·유효 lease 확인을 전제로 한다. 두 방식을 사용할 수 없으면 신규 게시 보장을 제공하지 않고 `StorageCapabilityUnavailable`로 보류한다. 방식은 W5 전에 결정하며, 호출 결과가 불명인 동일 작업을 다른 방식으로 다시 호출하지 않는다. [후보 대조](#step-2-2-결과-2026-12-21) · [Linux rename](https://man7.org/linux/man-pages/man2/rename.2.html) · [Linux link](https://man7.org/linux/man-pages/man2/link.2.html)

**호출 순서**

1. 공통 시작 경로에서 소유 슬롯의 `NoData`와 명시 새 게임 승인을 확인한다. 같은 소유 디렉터리에 T를 작성·flush·닫기하고 전체 후보를 재읽어 검증한다. W4에서는 활성 ticket·lease, C/B 부재, T의 기대 버전·바이트, Q 및 미해결 증거 부재를 확인한다. 관측 실패를 파일 부재로 처리하지 않는다. [새 게임 시작](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressRestore.Apply.cs) · [W4 계약](#step-2-1-결과-2026-12-21)
2. W5 직전에 같은 디렉터리에서 기대 상태를 다시 확인한다. 우선 방식은 덮어쓰기를 금지한 이름 변경 한 번으로 T를 C로 옮긴다. 대체 방식은 먼저 검증한 T의 링크를 C 이름으로 만든다. 링크가 성공했다면 같은 lease에서 C와 T가 검증한 동일 파일을 가리키는지, T 이름이 여전히 이번 작업 소유인지 확인한 후 T 이름만 제거한다. 두 링크가 공존하는 중간 상태에서 중단될 수 있다. 현재 포트는 네이티브 호출 직전에 T의 일반 정리 권한을 해제하므로, 이 제거는 같은 게시 호출 내부에서 증명한 작업 소유권으로만 수행한다. [포트 호출 경계](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs) · [Linux unlink](https://man7.org/linux/man-pages/man2/unlink.2.html)
3. W6는 C의 바이트·버전이 봉인한 T와 일치하고 소유·출처·전체 후보가 유효하며, B·T·Q가 부재하고 관측된 역할 집합이 기대와 일치하는지 활성 lease 아래 확인한다. 이 확인을 통과해야 `WriteConfirmed`로 처리한다. W7의 lease 해제 진단은 파일 확정과 별도로 남긴다. 디렉터리 동기화 순서와 전원 중단 내구성은 2-6에서 판정한다. [게시 재읽기](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Verification.cs) · [결과 확정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Finalization.cs)

|충돌·중단 시점|기대 상태와 판정|
|---|---|
|W4 또는 포트의 최종 검사에서 C/B·T·lease가 달라짐|W5 호출을 중단한다. 새로 관측된 C/B 또는 다른 작업의 증거를 보존한다. 기대 버전을 바꾸어 재시도하거나 빈 슬롯으로 재분류하지 않는다.|
|최종 검사 뒤 C가 출현하여 이름 변경 또는 링크가 `EEXIST`로 거절됨|해당 연산이 C를 수정하지 않았고 이 작업의 선행 변경이 없다는 반환을 확인하면 `NotApplied`로 기록한다. 기존 C와 T를 보존하며 이번 작업은 끝낸다. 현재 포트의 예외는 일괄 `OutcomeUnknown`으로 전달되므로, Android에서 확인된 무변경 거절을 분리해 전달할 수 있어야 한다.|
|W5 호출 결과가 불명확하거나 링크 성공 뒤 T 제거가 실패·중단됨|C는 부재 또는 후보일 수 있고 T는 남아 있거나 이동·제거됐을 수 있다. 링크 경로에서는 C와 T가 함께 남을 수 있다. `OutcomeUnknown`으로 보류하고 같은 슬롯의 재게시와 T의 자동 삭제를 막는다.|
|최종 검사 뒤 B가 출현하거나 W6에서 C·B·디렉터리 상태 확인 실패|두 후보의 단일 C 생성 연산은 B의 부재까지 한 번에 확정할 수 없다. B는 수정하지 않는다. W5 이후 B가 관측되거나 C/T 상태가 기대와 다르면 `OutcomeUnknown`으로 남기고 파일을 보존한다.|
|호출 응답 소실 후 재관측|확인 가능한 원 작업과 새 관측의 C가 정확히 대응하고 B·T·Q가 부재해야 게시 결과 대조를 진행한다. C와 T가 함께 남으면 현재 재확인 경로는 보류하며 내용이 같다는 이유만으로 T를 삭제하지 않는다. C/B가 없어도 T나 미해결 증거가 남으면 `NoData`로 판정하지 않는다. 재실행 판정과 명시 정리 조건은 2-7에 인계한다.|

Step 4~5의 구현·회귀에는 최종 검사 뒤 기존 C 충돌, B 출현, 무변경 거절과 응답 소실, 링크 뒤 T 제거 실패, 새 C와 B 부재의 W6 확인을 넘긴다. 기존 파일 포트 및 게시 재읽기 사례를 재사용한다. 설계와 소스 대조로 Step 2-3을 완료했으며 이 실행 단위에 필요한 수동 작업은 없다. [파일 게시 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveFilePublicationTests.cs) · [게시 확인 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSavePublicationVerificationTests.cs) · [결과 불명 재확인](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Reconciliation.cs)

### Step 2-4 결과 (2026-12-21)

정상 회전은 **검증된 직전 C의 원본 바이트를 임시 사본으로 확보 → T를 새 C로 원자 교체 → 임시 사본을 B로 게시**하는 순서로 설계했다. 지원되는 같은 디렉터리의 `renameat`은 이름 하나의 교체를 원자적으로 수행한다. 두 이름 변경의 결과는 각각 검증하며, 그 사이의 중단은 아래 상태표로 판정한다. 이 순서에서는 새 C가 게시될 때까지 기존 B를 유지한다. [저장 정책](../../../../00_Project/SAVE_POLICY.md) · [Linux rename](https://man7.org/linux/man-pages/man2/rename.2.html)

1. **W4 입장과 보존 준비.** 쓰기 보류가 없는 `ReadReady` 상태에서 검증한 직전 C와 기존 B의 기대 버전 또는 B 부재, 새 T의 바이트·버전, 활성 lease와 같은 소유 디렉터리를 확인한다. 필요한 게시 이력을 공통 포트에서 보존한 뒤, 직전 C의 정확한 바이트를 같은 디렉터리의 작업별 임시 사본에 `CreateNew`로 쓰고 flush·닫기 후 재읽는다. 작업 소유와 기존 C/B·새 T 기대 상태에 사본을 연결하며, 복원 후보 T나 수리 증거 Q와 역할을 구분한다. 사본 작성과 재읽기, W6 확인까지 공통 I/O 예산에 포함한다. 보존·예산·출처 대조에 실패하면 C/B를 교체하지 않는다. [W4 계약](#step-2-1-결과-2026-12-21) · [게시 직전 공통 검사](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs)
2. **W5의 C 교체.** 사본을 확인한 후 소유·lease와 C/B/T의 기대 상태를 다시 확인한다. 같은 디렉터리에서 `renameat(T, C)`로 새 C를 게시한다. 기존 C의 기대 버전 대조와 이름 변경은 별개 연산이므로, 같은 슬롯을 쓰는 경로가 공통 lease로 직렬화된다는 전제가 필요하다. 호출 응답이 불명확하면 B 게시를 진행하지 않는다. [저장 포트 계약](../../../../../Assets/MorakMorak/Runtime/Contracts/IStoragePort.cs) · [Linux rename](https://man7.org/linux/man-pages/man2/rename.2.html)
3. **W5의 B 게시.** 새 C의 봉인 버전, T 부재, 기존 B의 기대 상태, 직전 C 사본의 작업 소유·바이트·버전을 확인한다. B가 검증된 기대 버전으로 이미 있으면 사본을 B로 원자 교체한다. B가 부재하면 Step 2-3의 덮어쓰기 없는 게시 방식을 적용한다. 하드링크 경로에서는 B와 사본 이름이 함께 남을 수 있으므로, 승인된 lease에서 사본 이름의 제거가 확인된 뒤에만 정상 W6으로 넘긴다. 중간에 B가 나타나거나 기존 B가 변경되면 발견한 B를 보존하고, C는 이미 교체됐을 수 있으므로 `OutcomeUnknown`으로 둔다. [덮어쓰기 없는 생성](#step-2-3-결과-2026-12-21) · [Linux link](https://man7.org/linux/man-pages/man2/link.2.html)

|연산 경계|C|B|T와 회전용 임시 사본|게시 이력과 판정|
|---|---|---|---|---|
|W4 직후, 보존 준비 전|직전 정상본|기존 정상본 또는 부재|T는 검증된 새 후보, 사본 부재|기존 게시 이력을 유지한다. 새 쓰기 확정 전이다.|
|게시 근거 또는 사본을 작성하는 중|직전 정상본|기존 정상본 또는 부재|T 유지, 사본은 부분본 또는 검증된 직전 C|필요한 새 게시 근거가 쓰였거나 잔여 파일이 남을 수 있다. 보존 준비 실패 시 C/B는 그대로 두고 남은 증거를 보존한다.|
|사본 검증 완료, C 교체 전|직전 정상본|기존 정상본 또는 부재|T와 검증된 직전 C 사본이 모두 존재|필요한 경우 새 후보·기대 C/B에 연결된 게시 근거가 확보되어 있다. 게시 전 상태로 취급한다.|
|C 교체 확인 후, B 게시 전|새 후보|기존 정상본 또는 부재|T 부재, 직전 C 사본 존재|새 C는 관측 가능하나 아직 B 회전이 확인되지 않았다. 여기서 중단되면 `OutcomeUnknown`으로 보류한다.|
|B 하드링크 생성 후, 사본 이름 제거 전|새 후보|직전 C와 같은 파일|T 부재, 사본 이름은 B와 함께 남음|사본 이름 제거가 실패하거나 결과가 불명확하면 추가 쓰기를 보류한다. 재실행에서 임의 삭제하지 않는다.|
|B 게시 완료 후, W6 전|새 후보|직전 C의 정확한 원본|T와 사본 부재|게시 근거는 요구된 범위에서 재읽기 대상이다. C 또는 B 호출의 응답이 소실되면 이 상태를 추정하지 않고 실제 파일을 대조한다.|
|이름 변경 중 또는 응답 소실|관측하기 전에는 직전 정상본 또는 새 후보로 미확정|관측하기 전에는 기존 정상본·부재 또는 직전 C로 미확정|T와 사본의 존재·버전을 다시 확인한다.|C 교체와 B 게시 중 어디까지 적용됐는지 확인할 수 없으면 모두 보존하고 `OutcomeUnknown`으로 둔다. 어느 롤백이나 재호출도 자동 수행하지 않는다.|

**W6 확정과 차단.** 활성 lease에서 C가 봉인한 T와 같은 바이트·버전·출처·후보인지 확인하고, B는 W4에서 검증한 직전 C의 **원본 바이트와 버전 모두**와 일치해야 한다. 디렉터리에는 예상한 C/B와 허용되는 게시 이력만 남아야 한다. 원장이 이력을 요구하면 기존 `publication-v1` 계약에 따라 새 C·직전 C·기존 B 기대 버전과 결합한 근거를 읽고, 정산 복원에 필요한 이력을 후속 회전에서도 유지한다. 새 C만 확인되거나 B·회전용 임시 사본·게시 이력의 상태가 불명이면 `WriteConfirmed`를 내지 않는다. 검증된 보존 사본, 같은 디렉터리에서의 원자 교체, 적용 범위의 lease, 상태 관측을 제공할 수 없는 경로는 `AtomicReplaceWithBackup`을 제공하지 않고 `StorageCapabilityUnavailable`로 게시를 보류한다. [W6 확인](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Verification.cs) · [게시 이력](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.PublicationEvidence.cs)

파일·디렉터리 동기화가 필요한 경계는 2-6에, 회전용 임시 사본의 재시작 분류와 C/B가 불명일 때의 읽기·쓰기 보류 판정은 2-7에 인계한다. 구현 회귀는 B 존재·부재, 사본 보존 실패, 각 이름 변경 응답 소실, B 버전 충돌, W6 바이트 불일치와 게시 이력 누락을 다룬다. 설계 대조로 Step 2-4를 완료했으며 이 실행 단위에 필요한 수동 작업은 없다. [파일 게시 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveFilePublicationTests.cs) · [게시 확인 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSavePublicationVerificationTests.cs)

### Step 2-5 결과 (2026-12-21)

**제품 연결.** 시작의 `ReadProductStartup → BackupAvailable → SelectBackup`에서 확인한 소유 슬롯, 선택 버전과 C/B 관측 상태를 두 경로의 공통 입력으로 사용한다. 현재 ‘이전 저장 복원’은 `Apply`로 세션을 복원하고 `StorageExplicitRecoveryRequired`에 따라 쓰기를 보류한다. 파일 수리는 그 복원 동작과 별도의 명시 확인을 받아 `StoragePublishMode.Repair`로 연결한다. 선택과 관측의 기대 상태를 보존하고 복원 작업을 종료한 뒤, 같은 슬롯의 쓰기 lane에서 수리 작업 ID와 lease를 새로 확보하고 기대 상태를 재대조한다. 기존 선택과 다른 상태라면 재관측하여 새 선택을 받는다. 현재 제품에 이 수리 호출 연결은 없으므로 Step 7 구현 범위로 인계한다. [제품 시작과 백업 선택](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductController.Startup.cs) · [복구 판정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveRecovery.cs) · [수리 정책](../../../../00_Project/SAVE_POLICY.md#명시-복구-선택원본-보존수리-경계)

**공통 입장.** C는 확인된 부재 또는 같은 소유의 확인된 손상 원본이어야 하고, B는 검증된 정상본의 기대 버전이어야 한다. 일반 경로의 후보는 명시 선택한 `BackupReady`다. 기존 작성기가 받는 `SuccessorReady`는 동일 owner와 B의 원본 및 직계 세대 관계가 검증된 확정 후속본 근거가 있을 때만 유지한다. 새 수리 작업은 선택 후보의 바이트를 작업별 T로 복사하고, flush·닫기와 재읽기·전체 검증을 수행한다. B는 작업 전후 같은 바이트·버전으로 보존하며, 기존 게시 근거도 보존한다. [수리 준비](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.cs) · [정산 후속본 선택](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressRestore.OfflineSuccessor.cs)

|분기|W4 전 준비와 W4 확인|W5 게시|W6 파일 확정 조건|
|---|---|---|---|
|C 부재|C 부재, 기존 B의 기대 버전, 이번 lease의 검증된 T, Q 부재를 확인한다.|`AtomicCreate`가 지원될 때 덮어쓰기 없는 생성으로 T를 C에 게시한다. C가 뒤늦게 나타나면 그 파일을 보존한다. 링크 방식이라면 C 생성과 작업 소유 T 이름 제거를 모두 확인한다.|C는 선택 후보와 바이트·버전·소유·출처가 일치한다. B는 기존과 동일하고 T와 Q는 부재다.|
|손상 C 존재|T를 작성하기 전에 손상 C의 정확한 바이트로 이번 작업의 Q를 `CreateNew`로 작성한다. Q의 flush·닫기 및 재읽기 후 원본 C와 바이트·버전이 일치해야 T 준비를 시작한다. W4에서 C/B의 기대 버전과 T/Q의 작업 소유·버전 및 디렉터리 집합을 다시 확인한다.|`AtomicRepairPreservingBackup`이 지원될 때 같은 디렉터리에서 T로 C 이름만 원자 교체한다. 정상 회전에서 사용하는 B 교체 경로는 호출하지 않는다.|C는 선택 후보와 일치하고 B와 Q는 게시 직전의 정확한 바이트·버전을 유지하며 T는 부재다.|

Q의 기록·flush·닫기·재읽기 또는 예산 확인이 실패하면 C/B를 유지하고 부분 Q를 보존한다. 선택 이후 C/B/T/Q, 소유 또는 lease가 바뀌거나 필수 보장이 부족하면 게시를 보류한다. W5가 시작된 뒤 효과나 W6의 C/B/Q 대응을 확인할 수 없으면 `OutcomeUnknown`으로 같은 슬롯의 후속 쓰기·수리 재시도·정산 지급을 보류한다. 호출 전후의 파일 상태가 불명인 동안 C/B/T/Q를 보존하며 Q를 자동 삭제하지 않는다. W6 파일 판정과 W7 lease 해제 진단은 별도로 기록한다. [Q 보존·T 검증](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Staging.cs) · [W6 재읽기](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Verification.cs) · [덮어쓰기 없는 생성](#step-2-3-결과-2026-12-21)

**재실행과 인계.** 현재 공통 복구는 Q가 남은 슬롯을 보류하며, Q가 없어도 C와 B가 같은 후보이면 `OfflineBackupLineageUnresolved`로 쓰기를 막는다. 기존 결과 재확인 경로도 Q가 있는 수리를 자동 확정하지 않는다. 따라서 W6의 파일 수리 확정과 세션 복원·쓰기 재개는 별도 판정으로 둔다. 특히 선택한 B보다 뒤에 정산이 확정됐는지 확인할 수 없으면 원장·영수증·소비 위치를 새로 만들거나 이전 위치에서 재지급하지 않는다. Q와 디렉터리 동기화는 2-6에, Q가 남은 수리의 재관측 및 계보·정산 보류는 2-7과 Step 8·19에 인계한다. Step 7 회귀에는 C 부재·손상, Q 확보 실패, 선택 버전 변경, 보장 부족, 응답 소실과 W6 B/Q 불일치를 포함한다. [결과 재확인](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Reconciliation.cs) · [정산 입장](../../../../../Assets/MorakMorak/Runtime/Application/OfflineIntervalEligibility.cs) · [기존 수리 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveRepairTests.cs)

정책과 현재 소스에 대조해 Step 2-5 설계를 완료했다. 이 실행 단위에 필요한 수동 작업은 없으며, 수리 호출 연결과 Android 기기 검증은 후속 단계에서 수행한다.

### Step 2-6 결과 (2026-12-21)

**파일과 이름 변경.** T, 손상 원본 보존용 Q, 회전용 임시 사본과 정책이 요구하는 게시 근거는 각각 전체 바이트 작성 → 파일 flush 또는 `fsync` → 쓰기 핸들 닫기 → 재읽기 순으로 확인한다. 현재 공통 저장소는 T/Q에 `Flush(true)`와 닫기를 사용하고, 필요한 게시 근거도 작성·동기화·닫기 후 재읽는다. `FileFlush` 비트가 포함돼도 결과가 `PartiallyApplied`면 파일 준비를 통과시키지 않는다. 파일 동기화는 파일 내용의 근거이며, 이름 생성·교체·제거의 영속 순서에는 소유 디렉터리의 별도 동기화를 적용한다. [T/Q 기록](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Lease.cs) · [게시 근거 기록](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.PublicationEvidence.cs) · [Linux fsync](https://man7.org/linux/man-pages/man2/fsync.2.html) · [Linux close](https://man7.org/linux/man-pages/man2/close.2.html)

**디렉터리 전제.** 검증된 소유 디렉터리의 열린 디스크립터에 `fsync`를 적용한다. 작업 중 새로 만든 `saves/<gameId>/<slotId>` 구성 요소는 추가된 이름을 가진 각 부모 디렉터리도 동기화 대상으로 포함한다. 디렉터리 생성과 동기화에 필요한 범위를 확인한 뒤 활성 lease 아래 다음 순서를 적용한다. 해석된 경로와 실제 마운트가 달라지거나 필요한 디렉터리 동기화를 수행할 수 없는 경우 해당 보장을 제공하지 않는다. [Android Os API](https://developer.android.com/reference/android/system/Os) · [Linux fsync](https://man7.org/linux/man-pages/man2/fsync.2.html)

|모드|첫 현재본 변경 전|게시 중과 W6 전|
|---|---|---|
|신규 생성|검증된 T의 이름과 필요한 새 부모 엔트리를 동기화한다.|덮어쓰기 없는 이름 변경 후 소유 디렉터리를 동기화한다. 링크 방식은 C 이름의 추가를 먼저 동기화하고 작업 소유 T 이름을 제거한 뒤 다시 동기화한다. W6에서 새 C와 B/T/Q 부재를 확인한다.|
|정상 회전 및 정산 게시|T, 검증된 직전 C의 임시 사본, 필요한 게시 근거 파일의 내용·이름과 기존 C/B 상태를 확인하고 소유 디렉터리를 동기화한다. 기존 정책에 따라 정리한 게시 근거가 있으면 해당 이름 변경도 동기화 범위에 포함하며, 회전에 필요한 근거는 보존한다.|새 C를 게시한 뒤 소유 디렉터리를 동기화하고, 확인된 C와 사본을 기준으로 B를 게시한다. B가 부재해 링크 방식을 쓰면 B 이름을 동기화한 뒤 사본 이름을 제거한다. B 게시와 필요한 이름 제거가 끝나면 다시 동기화한다. W6에서 새 C, 직전 C와 동일한 B 및 요구된 게시 근거를 확인한다.|
|명시 수리, C 부재|검증된 T의 이름을 동기화하고 기존 B와 보존해야 할 게시 근거를 확인한다.|신규 생성과 같은 이름 동기화 순서를 적용하며, W6에서 새 C·기존 B와 T/Q 부재를 확인한다.|
|명시 수리, 손상 C 존재|손상 원본과 정확히 일치하는 Q 및 검증된 T의 내용과 이름을 소유 디렉터리에서 동기화한 뒤 손상 C의 교체를 허용한다.|C 이름 교체를 동기화한 후 W6에서 선택 후보와 동일한 C 및 기존 B/Q의 바이트·버전을 확인한다. Q는 W7에서 제거하지 않는다.|

**보장 표시와 실패.** 현재 공통 입장은 `CooperativeLease | FileFlush`와 모드별 원자 게시 보장을 요구한다. `DirectorySync`는 플래그로 정의되어 있으나 기본 어댑터는 이를 제공하지 않고, 공통 `Publish`는 모드별 보장만 결과에 실어 보낸다. Android에서는 검증한 경로에서 필요한 디렉터리 동기화를 제공할 수 있는 조건과, 해당 호출에서 실제로 완료한 단계를 별도로 전달해야 한다. 위 순서상 증거 보존과 이름 변경에 필요한 동기화가 지원되지 않으면 그 게시 경로를 제공하지 않는다. 이는 현재 Windows 입장을 변경하는 요구가 아니다. [저장 포트 보장](../../../../../Assets/MorakMorak/Runtime/Contracts/IStoragePort.cs) · [현재 입장 검사](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.cs) · [현재 게시 반환](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs)

- C/B 게시 전 파일·디렉터리 동기화, 닫기 또는 재읽기 실패로 보존 근거를 준비하지 못하면 W5를 호출하지 않는다. C/B 무변경이 확인된 범위만 `NotApplied`로 기록하며, 부분 사본과 불명 근거는 그대로 보존한다.
- C 또는 B 게시 이후 필요한 동기화가 실패하거나 응답이 불명확하면, 재읽기에서 이름이 보이더라도 `OutcomeUnknown`으로 보류한다. 다음 이름 교체나 정산 채택·지급을 진행하지 않는다. 마지막 동기화가 확인됐더라도 W6의 기대 바이트·버전·게시 근거가 불일치하면 같은 판정을 유지한다.
- 필요한 동기화와 W6가 확인된 뒤 W7에서 해제·정리가 실패하면 `WriteConfirmed`와 별도 후속 진단을 유지한다. 필요한 디렉터리 동기화 실패를 W7 정리 오류로 넘기지 않는다. [게시 재읽기](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Verification.cs) · [W7 결과 분리](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Finalization.cs)

|확인 범위|현재 근거와 후속 검증|
|---|---|
|프로세스 중단·재실행|공식 연산 계약과 위 순서가 근거다. 격리 슬롯에서 동기화 전후와 두 이름 변경 사이에 프로세스를 중단해 C/B/T/Q·회전 사본·게시 근거와 영수증을 대조한다. 프로세스 종료 결과는 OS 캐시를 넘어 보존됐다는 근거에 포함하지 않는다.|
|기기 재부팅|현재 Android 실증이 없다. 종료 방식, 실제 경로·파일시스템·OS/API·ABI, 마지막으로 확인한 동기화 단계와 재부팅 뒤 파일·원장 관계를 기록한다.|
|전원 중단|현재 Android 실증이 없다. 제어 가능한 환경에서 동기화 경계 전후의 중단과 저장장치 재기동 결과를 따로 기록한다. 파일·디렉터리 동기화 호출 성공이나 정상 재부팅으로 모든 기기의 내구성 또는 여러 파일의 일괄 원자성을 확정하지 않는다.|

Step 2-7에는 각 동기화 전후와 W6 이후의 중단 상태를 인계한다. 실패 주입과 기기 증거는 Step 10·17·21에서 수집하며, 제어하지 못한 중단 유형은 미실증으로 기록한다. Step 2-6은 정책·소스·플랫폼 계약 대조로 완료했으며 이번 실행 단위에 필요한 수동 작업은 없다.

### Step 2-7 결과 (2026-12-21)

아래 표는 같은 소유 디렉터리의 C(현재본), B(직전 정상본), T(게시 후보), Q(손상 원본 사본)와 정상 회전용 임시 사본을 대조한 설계 기대값이다. 중단 시점에 남을 수 있는 형태를 나타내며, 다음 실행은 실제 파일·이력의 안정 관측과 모드별 보장 근거로 판정한다. 수리는 C 부재와 C 손상 경로를 각각 적용한다. [생성 설계](#step-2-3-결과-2026-12-21) · [회전 설계](#step-2-4-결과-2026-12-21) · [수리 설계](#step-2-5-결과-2026-12-21) · [동기화 순서](#step-2-6-결과-2026-12-21)

|중단·확인 경계|신규 생성|정상 회전·정산 게시|명시 수리|판정과 재실행 처리|
|---|---|---|---|---|
|W4 이전 중단 또는 W4 충돌|C/B 부재였으며 T가 부분 또는 완성본으로 남을 수 있다. 충돌하면 새로 출현한 C/B를 보존한다.|기존 C와 B(또는 부재)를 유지한다. T·회전 사본·새 게시 근거가 일부 또는 전부 남을 수 있다.|C 부재 또는 손상 C와 기존 B를 유지한다. 손상인 경우 Q가 부분 또는 완성본으로 남을 수 있다.|W5 미호출과 이번 작업의 C/B 무변경이 확인되면 `NotApplied`다. 변동한 기대 파일·잔여 증거가 있으면 새 쓰기를 보류한다. 재실행 시 T가 유효해도 자동 승격하지 않는다.|
|W5 첫 이름 변경 직전 또는 무변경 거절|C/B 기대 부재, 검증한 T. `EEXIST`이면 기존 C를 보존한다.|기존 C/B와 검증된 T·직전 C 사본, 요구된 게시 근거가 남는다.|C/B 기대 상태, 검증한 T 및 손상 분기의 검증된 Q가 남는다. 부재 분기에서 출현한 C를 보존한다.|호출 미진입이나 해당 호출의 무변경이 입증될 때만 `NotApplied`를 기록한다. 기존 상태의 무변경 판정이 남은 증거의 정리 권한을 부여하지 않는다.|
|W5 첫 이름 변경 후, 다음 동기화·연산 전|새 C와 B 부재. 하드링크 방식에서는 T와 C가 같은 파일을 가리킬 수 있다.|새 C, 기존 B 또는 부재, T 부재, 검증된 직전 C 사본과 요구된 게시 근거가 남는다.|새 C와 기존 B. 부재 분기의 링크 방식이면 T가 함께 남을 수 있고, 손상 분기는 검증된 Q를 유지한다.|일부 이름 변경이 확인돼도 전체 결과는 미확정이다. 중단 시 `OutcomeUnknown`으로 보존한다. 동기화 결과 불명이나 C/B 불일치가 있으면 후속 이름 변경을 시작하지 않는다.|
|W5 하드링크 후 이름 제거 또는 회전 B 게시 중|새 C와 T가 함께 남거나 T가 제거됐을 수 있다. 중간에 출현한 B는 보존한다.|B는 기존 B·부재 또는 직전 C일 수 있다. B 링크가 생성된 뒤 사본 이름이 함께 남을 수 있다.|부재 분기는 새 C와 T가 함께 남거나 T가 제거됐을 수 있다. 손상 분기는 기존 B와 Q를 보존한다.|반환 소실, 예외 또는 필수 동기화 실패는 `OutcomeUnknown`이다. 중단 위치를 모르면 남은 파일과 근거를 전부 관측한다. 자동 재호출·롤백·임시 이름 제거를 하지 않는다.|
|W5 정상 반환 후 W6 전 또는 W6 읽기 실패|예상은 새 C와 B/T/Q 부재다.|예상은 새 C와 직전 C의 정확한 B, T·사본 부재, 요구된 게시 근거 존재다.|예상은 선택 후보의 C와 기존 B, T 부재, 손상 분기에서 검증한 Q 유지다.|예상 모습이나 포트 성공 반환만으로 확정하지 않는다. W6의 바이트·버전·소유·계보·집합 또는 동기화 근거가 부족하면 `OutcomeUnknown`으로 남긴다.|
|W6 전체 확인 후, 라이브 채택·응답 전 중단|검증한 초기 C를 복원할 수 있다.|검증한 C와 직전 C의 B 및 요구된 게시 근거로 확인된 세대를 복원한다.|확인된 C/B/Q를 보존한다. 파일 수리 확정 뒤 세션 복원과 쓰기 재개는 별도로 판정한다.|필수 동기화와 W6가 확인된 원 작업은 `WriteConfirmed`다. 재실행에서는 검증한 파일 세대를 복원한다. 이전 응답을 재구성하거나 같은 작업을 다시 게시하지 않는다.|
|W7 lease 해제·정리·알림 실패|확인된 C를 유지한다.|확인된 C/B와 정산 이력을 유지한다.|확인된 C/B와 보존 대상 Q를 유지한다.|W6 확정은 유지하고 해제·정리·전달 진단을 별도로 남긴다. 파일·lease 근거가 해결될 때까지 새 쓰기를 보류한다. 알림 재전달은 기존 확정 결과에 연결한다.|

**재실행 판정.** 활성 작업과 충돌하지 않는 관측 입장에서 같은 소유 디렉터리를 열고 파일 역할·존재·정확한 버전과 바이트, 계보 및 게시 근거를 확인한다. 재조회 동안 바뀐 파일, 알 수 없는 역할, I/O 오류는 부재로 해석하지 않는다. 원래 작업 정보가 남아 있으면 같은 owner와 원래 기대 C/B·T·Q의 대응, 모드별 증거와 확인된 동기화 범위를 확인한다. 현재 공통 `InspectPublication`의 확정 경로는 깨끗한 C/B 관측으로 제한되므로, 회전용 임시 사본이나 Q가 남은 상태는 이 경로에서 자동 해소하지 않는다. [안정 관측](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveStorageObserver.cs) · [현재 결과 재확인](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Reconciliation.cs)

- **기존 상태 유지와 재개.** 기존 C/B와 원래 정산 소비 위치가 확인되고 해당 게시·지급이 없었다는 근거가 있을 때만 기존 상태에서 재입장한다. 빈 슬롯은 C/B 부재와 미해결 T/Q·회전 사본·게시 근거 부재가 함께 확인된 경우에만 `NoData`로 취급하고, 새 게임은 명시 확인을 받는다. 안전한 정리는 해당 작업의 소유와 기대 버전, C/B 및 복구 증거에 대한 무영향을 입증한 파일에만 적용한다. [저장 정책](../../../../00_Project/SAVE_POLICY.md) · [복구 판정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveRecovery.cs)
- **게시 상태 복원.** 완전히 검증된 현재본과 모드별 B/Q·계보·게시 이력을 기준으로 아직 채택되지 않은 파일 세대를 복원한다. 콜드 스타트에서는 현재 자료를 새 관측으로 검증하며 잃어버린 메모리 ticket을 복원하지 않는다. 첫 세대를 지난 정상 C는 현재 제품 경로에서 검증된 직전 B를 요구한다. C/B가 서로 같은 수리 결과나 Q가 남은 경우는 수리 증거가 처리되기 전까지 쓰기·정산을 보류한다. [제품 시작 복원](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressRestore.cs) · [수리 연결과 재실행 범위](#step-2-5-결과-2026-12-21)
- **정산 재지급 방지.** 같은 소유·원래 부재 구간과 승인 범위, 확정 영수증·소비 위치, 파일 세대와 게시 근거가 일치해야 정산을 복원한다. 최초 정산 세대가 C/B에서 빠졌다면 검증된 후속 계보와 상세 영수증 또는 검증된 요약이 같은 범위의 소비를 뒷받침해야 한다. 확인된 구간의 지급을 다시 계산하지 않고, 남은 승인분만 기록된 소비 위치·배율·상한 기준으로 재개한다. 최신 증거를 잃어 지급 여부를 알 수 없으면 과거 B를 근거로 새 부재 구간·영수증을 만들거나 자동 재지급하지 않는다. [정산 재확인](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.OfflineReconciliation.cs) · [정산 복원 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductRestartTests.cs)

Step 2-8에는 위 판정에 필요한 파일 분류와 게시 결과·동기화 근거, 이름 변경 중단의 관측 한계를 인계한다. Step 17·21에는 중단 위치별 파일 상태, 재실행에서의 일치·보류와 내구성 증거를 넘긴다. 정책·소스·기존 회귀와 대조해 Step 2-7을 완료했다. 이 실행 단위에 필요한 수동 작업은 없다.

### Step 2-8 결과 (2026-12-21)

**모드별 설계 판정.** 아래 방식은 구현 대상으로 채택했다. 현재 Android 제품 경로에서 제공이 확인된 새 capability는 없다. 실제 앱 저장 경로에서 해당 연산과 협조 lease·`FileFlush`·필수 디렉터리 동기화 순서를 제공할 수 있어야 모드별 보장을 보고한다. 지원하지 않는 모드는 W5 전에 `StorageCapabilityUnavailable`로 보류한다. 이 판정에는 Android 앱의 현재 저장 루트와 실제 파일시스템을 사용한다. [공통 입장 조건](#step-2-1-결과-2026-12-21) · [API·ABI 및 경로 근거](#step-2-2-결과-2026-12-21) · [동기화 설계](#step-2-6-결과-2026-12-21)

|모드|채택한 구현 설계|보고 조건과 보류 기준|
|---|---|---|
|신규 생성|확인된 `renameat2(RENAME_NOREPLACE)`를 우선 사용한다. 해당 연산을 사용할 수 없는 경로에는 하드링크 지원과 삭제 전후 동기화가 확인된 `linkat`·작업 소유 T 이름 제거 조합을 사용한다.|`AtomicCreate`는 C의 덮어쓰기 방지가 실제 연산에서 제공되며 새 C, B/T/Q 부재와 디렉터리 상태를 W6에서 검증할 수 있을 때 보고한다. API 25~29 또는 플래그 미지원 경로에서 두 번째 방식도 제공할 수 없으면 신규 생성을 보류한다. [신규 생성 설계](#step-2-3-결과-2026-12-21)|
|정상 회전·정산 게시|직전 C의 검증된 임시 사본과 필요한 게시 이력을 확보한 뒤 새 C를 교체하고, 직전 C 사본을 B에 게시한다. 기존 B의 기대 버전을 대조하고 B가 없으면 덮어쓰기 없는 생성 규칙을 적용한다.|`AtomicReplaceWithBackup`은 지원하는 경로에서 원자적 C 교체와 직전 C의 정확한 B 보존을 제공할 때 보고한다. 중간 상태가 생기면 사본과 게시 이력을 보존한다. B 관계·사본·정산 이력을 검증할 수 없으면 쓰기와 정산을 보류한다. [정상 회전 설계](#step-2-4-결과-2026-12-21)|
|명시 수리, C 부재|명시 선택한 후보로 별도 T를 준비하고 기존 B를 유지한 채 C를 덮어쓰기 없이 생성한다.|`AtomicCreate`와 기존 B의 예상 상태를 요구한다. 새 C 출현, B 버전 변경 또는 명시 선택 불일치 시 보류한다. 일반 빈 슬롯 생성과 수리 입장을 구분한다. [명시 수리 설계](#step-2-5-결과-2026-12-21)|
|명시 수리, 손상 C 존재|손상 C의 정확한 Q를 검증·동기화하고 검증한 T로 C 이름만 교체한다. B와 Q를 유지한다.|`AtomicRepairPreservingBackup`은 C 교체와 기존 B/Q의 정확한 보존을 모두 제공할 때 보고한다. Q 확보·검증 실패, 선택 뒤 변경, 필요한 보장 부족 시 원본을 보존하고 수리를 보류한다. 수리 확인만으로 정산 계보가 확정되지는 않는다. [명시 수리 설계](#step-2-5-결과-2026-12-21)|

**포트 연결.** 제품 연결 지점은 `PrototypeGameBootstrap.CreateProgressStorage`와 `ProgressSaveFileStore`의 게시 어댑터 주입 경계다. Android 플레이어에서만 플랫폼 호출을 선택한다. 공통 작성기와 저장소의 owner·ticket·lease, 기대 파일 상태, I/O 예산, W6 재읽기와 W7 결과 기록을 유지한다. 현재 하위 `MoveNew`·`ReplaceExisting`은 경로를 받는 `void` 메서드이므로, Android의 여러 파일 연산을 하나의 반환으로 숨기면 무변경 거절과 부분 적용, 실제 동기화 확인을 전달할 수 없다. Step 4에서 Android 게시 경계가 검증된 소유 디렉터리와 원 작업 문맥을 사용하고, 변경 전 거절·변경 영향 불명·요구 단계 완료를 `StorageMutationResult`에 정확히 연결하도록 설계한다. `GetCapabilities`의 경로별 지원과 실제 게시의 `ObservedGuarantees`를 각각 기록한다. 현재 Windows 조립과 보장 범위는 유지한다. [제품 연결점](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [공통 파일 저장소](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.cs) · [현재 하위 게시 인터페이스](../../../../../Assets/MorakMorak/Runtime/Infrastructure/WindowsProgressSavePublication.cs) · [저장 포트 결과](../../../../../Assets/MorakMorak/Runtime/Contracts/IStoragePort.cs)

**파일 결과와 후속 처리.** 무변경이 확인된 거절만 `NotApplied`로 처리한다. 필수 동기화 또는 파일 상태가 변경 후 불명확하면 `OutcomeUnknown`으로 남기고 증거를 보존하며 자동 재호출·롤백·재지급을 보류한다. W6에서 새 C, 기대 B/Q, 필요한 게시 근거를 확인해야 `WriteConfirmed`가 된다. W7 정리·해제 진단은 이 결과와 별도로 기록한다. `DirectorySync`는 해당 경로의 필요한 디렉터리 동기화가 확인된 범위에만 보고한다. 이 플래그나 예상한 파일을 재읽은 결과만으로 전원 중단 후 보존이나 여러 이름 변경의 일괄 원자성을 판정하지 않는다. [중단 상태와 재실행 판정](#step-2-7-결과-2026-12-21)

|인계 단계|구현 및 검증 근거|
|---|---|
|Step 3~4|기존 테스트 집계를 유지하면서 Phase 3 등록을 확장한다. 대역으로 잘못된 소유·경로·lease, API·심벌·파일시스템 미지원, 확인된 충돌, 호출 결과 불명과 동기화 실패를 구분한다. 플랫폼 분기와 Windows 회귀를 대조한다.|
|Step 5~7|신규 C 충돌과 링크 뒤 잔여 T, 회전 중 새 C·기존 B·직전 C 사본 조합, 수리 시 Q 실패·선택 버전 변경 및 B/Q 보존을 검증한다. W4 충돌과 W6 역할·바이트·버전 불일치를 포함한다.|
|Step 8~9|정산 게시 이력 누락·변경, 최초 정산 세대가 C/B에서 빠진 경우, W6 이후 세션 채택 전 중단을 검증한다. 부트스트랩의 플랫폼 선택과 보장 부족 진단, 명시 시작 및 복귀 경로를 확인한다.|
|Step 10~11·16~17·19·21|검증 APK와 격리 슬롯에서 실제 경로·파일시스템·API·ABI, 제공/관측 보장, 중단 위치별 C/B/T/Q·회전 사본 및 게시 이력의 버전·세대·영수증을 기록한다. 프로세스 중단, 재부팅, 제어 가능한 전원 중단을 각각 판정한다. 기기에서 확인할 수 없는 조건은 미실증으로 남긴다.|

Step 2-8과 상위 Step 2를 설계 완료 처리했다. 이 실행 단위에 필요한 수동 작업은 없다. Step 3부터 기존 테스트 등록을 확장하고 Step 4부터 Android 어댑터를 구현한다. APK와 실제 파일시스템 보장은 후속 사용자 빌드·기기 실증에서 확인한다.

## Step 3 실행 단위

현재 도구는 Roadmap 03의 Phase 1·2를 허용하고, 기존 격리 회귀는 `phase: 3` 거부를 기대한다. 따라서 변경 전 기준선을 확보한 뒤 등록·집계 로직을 확장하고, 정상 등록과 잘못된 등록을 각각 검증해야 한다. 실제 프로젝트 집계와 격리 회귀를 대조해 다음 구현에 인계할 수 있도록 다섯 단위로 나눈다. 도구 수정과 정적 검증은 AI가 담당한다.

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|3-1 기존 등록과 집계 기준선 확인|Step 1 완료|현행 `Roadmap03Verification.json`, `Test-Phase02Contracts.ps1`과 기존 격리 회귀에서 Phase 제한, 메서드 분류와 합산 항목을 대조하고 변경 전 실제 정적 집계를 확보한다.|Roadmap 03 Phase 1·2의 suite·메서드·예정 사례와 전체 예정 사례, 기존 Roadmap 01·02 출력 항목을 기록한다. 현재 Phase 3 거부를 기대하는 격리 사례를 식별한다. [대조 결과](#step-3-1-결과-2026-12-21)|완료 (2026-12-21)|
|3-2 Phase 3 등록과 집계 확장|3-1|기존 Roadmap 03 매니페스트 형식에 `roadmap: 3`, `phase: 3`, 양의 정수 상위 `step`을 허용하고, 예정 사례를 별도 출력해 전체 합계에 반영한다.|실제 작성된 Phase 3 suite가 없는 현재 프로젝트에서 신규 집계는 0이어야 한다. 기존 Phase별 예정 수와 메서드 분류·전체 합계가 기준선과 일치해야 한다. [확장 결과](#step-3-2-결과-2026-12-21)|완료 (2026-12-21)|
|3-3 정상 등록 도구 회귀|3-2|기존 격리 검증 도구에 Phase 3 단독·기존 Phase와 혼합·Phase 3 비어 있음의 등록 사례를 추가하거나 확장한다.|격리 메타데이터의 Roadmap·Phase·Step과 메서드별 예정 수, Phase 3 집계와 전체 증가량이 일치하고 기존 Phase 집계가 유지되는지 확인한다. [정상 등록 회귀 결과](#step-3-3-결과-2026-12-21)|완료 (2026-12-21)|
|3-4 잘못된 등록 거부 회귀|3-2|갱신된 범위 밖 Phase 거부 사례에 더해, Phase 3 중복 등록·잘못된 Phase 및 미등록 사례를 격리 입력으로 대조한다.|동일·다른 매니페스트의 중복 suite, 허용 범위 밖이거나 잘못된 타입의 Phase, AST에서 확인되지 않는 등록 suite와 미등록 파일의 테스트가 비정상 종료 코드와 예상 진단으로 거부되는지 확인한다. [거부 회귀 결과](#step-3-4-결과-2026-12-21)|완료 (2026-12-21)|
|3-5 정적 결과 종합과 등록 인계|3-3, 3-4|실제 프로젝트 AST 집계와 격리 회귀를 실행해 기존 기준선을 대조하고, 검증 도구 안내와 계획에 확장된 등록·보고 계약을 반영한다.|기존 집계와 입력 보존, Phase 3 출력, 성공·오류 회귀의 종료 코드 및 진단을 기록한다. 이후 Step에서 실제 작성한 suite를 등록하는 기준을 남기고 예정 사례와 실제 Unity 실행 결과를 구분한다. [최종 대조와 등록 인계](#step-3-5-결과-2026-12-21)|완료 (2026-12-21)|

### Step 3-1 결과 (2026-12-21)

기준 커밋은 `94ead924c4696672e046047184e79e2451bf4505`다. 테스트 소스, 검증 도구·매니페스트, 패키지 및 프로젝트 설정에 기준 커밋 대비 변경이 없다. 현행 Roadmap 03 등록 계약은 `schemaVersion` 1, `roadmap` 정수 3, `phase` 정수 1 또는 2, `step` 양의 정수 상위 Step이며, 경로를 제외한 `.cs` 파일명과 비어 있지 않은 `contract`를 요구한다. 검사기는 세 로드맵의 suite를 파일명으로 대조해 중복·미등록을 거부하고, Roslyn AST와 등록된 사례 공급자에 따라 메서드별 예정 수를 합산한다. [Roadmap 03 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json) · [등록과 집계 검사](../../../../../Tools/Validation/Test-Phase02Contracts.ps1)

`Test-Phase02Contracts.ps1`은 종료 코드 0, 오류 0건이었다. `ActualDiscovered`와 `ActualExecuted`는 `null`, `NUnitExecuted`는 `false`다. 아래 전체 예정 3,598건은 Step 1 기준선과 일치한다. [Step 1 기준선](#step-1-5-결과-2026-12-21)

|로드맵·Phase|예정 사례 출력 필드|suite|메서드|예정 사례|
|---|---|---:|---:|---:|
|01 Phase 1|`Phase1PlannedCases`|4|9|389|
|01 Phase 2|`Phase2PlannedCases`|8|166|393|
|01 Phase 3|`Phase3PlannedCases`|11|131|307|
|02 Phase 1|`Roadmap2Phase1PlannedCases`|3|37|109|
|02 Phase 2|`Roadmap2Phase2PlannedCases`|51|462|919|
|02 Phase 3|`Roadmap2Phase3PlannedCases`|10|65|123|
|03 Phase 1|`Roadmap3Phase1PlannedCases`|2|55|255|
|03 Phase 2|`Roadmap3Phase2PlannedCases`|62|466|1,103|
|전체|`TotalPlannedCases`|151|1,391|3,598|

`Roadmap3ManifestSuiteCount`는 64이며 현재 Roadmap 03 Phase 3 집계 필드는 없다. 메서드 목록의 비교 지문은 `b0428df156812513022e6be2b48f0ceb73d11af4c52955c05ff28a8779901c8e`다. 각 행의 `Roadmap`, `Phase`, `Step`, `File`, `Name`, `PlannedCases`를 탭으로 연결하고 행을 ordinal 순서로 정렬한 뒤, 줄 끝 추가 없이 LF로 구분한 UTF-8 데이터의 SHA-256을 계산했다.

`Test-Roadmap02InventoryTools.ps1`은 작업 트리의 `.utmp`에서 쓰기 제한으로 중단되어 같은 검사기에 시스템 임시 폴더를 `-ProjectRoot`로 지정해 다시 실행했다. 재실행은 종료 코드 0, **52건 중 52건 통과**, 전체 입력 보존이었다. 이 중 `Roadmap3WrongPhase`는 Roadmap 03 suite에 `phase: 3`을 넣었을 때 종료 코드 1과 `Roadmap 3 manifest InvalidPhase: roadmap03Manifest.suites[0].phase`를 반환했다. 이 입력은 3-3의 정상 등록으로 검토하고, 3-4의 범위 밖 Phase 거부는 실제로 허용 범위를 벗어난 값을 사용한다. `Roadmap3MixedPhases`는 기존 Phase 1·2 분류를 확인하는 정상 회귀다. [기존 격리 회귀](../../../../../Tools/Validation/Test-Roadmap02InventoryTools.ps1)

Step 3-2에는 기존 출력 필드와 메서드 분류를 유지하고 Roadmap 03 Phase 3의 별도 예정 사례 필드를 추가하는 기준을 인계한다. 현행 소스에 Phase 3 suite가 없으므로 추가 후 예상 집계는 0건이고 전체 예정 수와 기존 메서드 목록은 일치해야 한다. Step 3-1을 완료했으며 이번 실행 단위에 필요한 수동 작업은 없다.

### Step 3-2 결과 (2026-12-21)

`Test-Phase02Contracts.ps1`의 Roadmap 03 등록 범위를 정수 `phase` 1·2·3으로 확장하고, 기존 합산 로직에 Phase 3 예정 사례 항목을 추가했다. `Roadmap3Phase3PlannedCases`로 별도 출력하며 `TotalPlannedCases`에도 포함한다. `schemaVersion` 1과 양의 정수 상위 `step` 계약은 유지한다. 기존 등록 목록에 새 suite를 추가할 테스트 소스가 아직 없어 `Roadmap03Verification.json`의 64개 suite를 그대로 사용했다. [등록과 집계 검사](../../../../../Tools/Validation/Test-Phase02Contracts.ps1) · [등록 계약](../../../../../Tools/Validation/README.md#roadmap-03-suite-등록)

현재 프로젝트에서 등록 검사는 종료 코드 0, 오류 0건이었다. Roadmap 03 Phase 3는 0건이며 Phase 1의 255건, Phase 2의 1,103건과 Roadmap 01·02 출력 값은 기준선과 일치했다. 전체 예정 3,598건과 메서드 1,391개의 분류 지문 `b0428df156812513022e6be2b48f0ceb73d11af4c52955c05ff28a8779901c8e`도 일치했다. [변경 전 기준선](#step-3-1-결과-2026-12-21)

허용 범위 변경과 함께 기존 `Roadmap3WrongPhase` 입력을 `phase: 3`에서 `phase: 4`로 바꿨다. 시스템 임시 폴더에서 실행한 기존 격리 회귀는 종료 코드 0, 52건 모두 통과 및 입력 보존이었으며, 해당 사례의 종료 코드 1과 `InvalidPhase` 진단도 확인했다. Phase 3 정상 등록 조합은 3-3, Phase 3 전용 잘못된 등록 사례는 3-4에서 확장한다. [격리 등록 도구](../../../../../Tools/Validation/Test-Roadmap02InventoryTools.ps1)

Step 3-2를 완료했다. 이번 실행 단위에 필요한 수동 작업은 없다. 위 사례 수는 정적 집계 결과다.

### Step 3-3 결과 (2026-12-21)

기존 격리 검증 도구에 Roadmap 03의 Phase 3 단독 및 Phase 1·2·3 혼합 사례를 추가했다. Phase 1·2만 등록하는 기존 사례와 나머지 정상 사례에서도 Phase 3 집계가 0건이고 Phase 3 메서드가 없음을 확인하도록 했다. 양수 집계 사례는 격리 suite 하나를 `roadmap: 3`, `phase: 3`, `step: 5`로 등록한다. 두 메서드의 전체 이름, 파일명 및 계약과 개별 예정 수 4건·1건을 대조해 합계 5건을 확인한다. 기존 Roadmap 01·02 집계와 Roadmap 03 Phase 1·2 분류도 같은 검사에서 확인했다. [격리 등록 도구](../../../../../Tools/Validation/Test-Roadmap02InventoryTools.ps1)

|격리 사례|Roadmap 03 Phase 1|Phase 2|Phase 3|Roadmap 03 suite 수|전체 예정 사례|
|---|---:|---:|---:|---:|---:|
|`Roadmap3Phase3Only`|0|0|5|1|415|
|`Roadmap3MixedPhases`|3|2|0|2|415|
|`Roadmap3AllPhases`|3|2|5|3|420|

시스템 임시 폴더를 격리 실행 루트로 사용했다. 종료 코드 0, **54건 모두 통과**, 54건의 격리 입력과 원본 검증 입력 보존을 확인했다. 위 세 정상 사례의 개별 종료 코드도 0이다. 실제 프로젝트의 AST 집계는 Phase 3 **0건**, 전체 **3,598건**, 메서드 **1,391개**이며 메서드 목록 지문도 3-1과 일치했다. 위 격리 예정 수는 검증 도구에 넣은 메타데이터 대역의 값이다. [변경 전 기준선](#step-3-1-결과-2026-12-21) · [실제 프로젝트 집계 검사](../../../../../Tools/Validation/Test-Phase02Contracts.ps1)

Step 3-3을 완료했다. 이 실행 단위에 필요한 수동 작업은 없다. Phase 3의 잘못된 등록을 거부하는 추가 회귀는 Step 3-4에서 다룬다.

### Step 3-4 결과 (2026-12-21)

기존 격리 등록 도구에 Roadmap 03 Phase 3 전용 거부 사례 다섯 개를 추가했다. Roadmap 03의 같은 매니페스트와 Roadmap 02 매니페스트에 등록된 파일의 중복을 각각 검증하고, `phase: "3"` 및 등록과 AST 메타데이터가 맞지 않는 두 방향의 입력을 검증했다. 이미 존재하는 범위 초과 `phase: 4` 사례도 함께 실행했다. 아래 여섯 입력은 모두 종료 코드 1, 예상 진단 각 한 건을 반환했다. [격리 등록 도구](../../../../../Tools/Validation/Test-Roadmap02InventoryTools.ps1)

|격리 사례|검증한 입력|관측한 진단|
|---|---|---|
|`Roadmap3Phase3DuplicateSuite`|동일 매니페스트 내 Phase 3 suite 중복|`Duplicate or undocumented suite`|
|`Roadmap3Phase3CrossManifestDuplicate`|Roadmap 02 Phase 3에 등록된 파일명을 Roadmap 03 Phase 3에 재등록|`Duplicate or undocumented suite`|
|`Roadmap3WrongPhase`|등록 범위 밖 `phase: 4`|`Roadmap 3 manifest InvalidPhase: roadmap03Manifest.suites[0].phase`|
|`Roadmap3Phase3StringPhase`|정수 대신 문자열 `"3"`을 Phase로 입력|`Roadmap 3 manifest InvalidVersion: roadmap03Manifest.suites[0].phase`|
|`Roadmap3Phase3MissingSuite`|매니페스트에 등록했으나 AST 대역에 해당 suite가 없음|`Missing suite ProgressPublicationTests.cs`|
|`Roadmap3Phase3UnregisteredMetadata`|AST 대역에 테스트 메서드가 있으나 매니페스트에 파일 등록이 없음|`Unmapped NUnit suite: ProgressPublicationTests.cs`|

시스템 임시 폴더에서 기존 정상 사례를 포함한 격리 회귀 **59건 모두 통과**했다. 도구 전체 종료 코드는 0이며, 59건의 격리 입력과 원본 검증 입력이 보존됐다. 이 단계의 검증은 격리 매니페스트와 AST 메타데이터 대역을 사용했다. 실제 프로젝트 집계와 전체 회귀 결과를 종합하는 작업은 Step 3-5로 인계한다. Step 3-4를 완료했으며 이 실행 단위에 필요한 수동 작업은 없다.

### Step 3-5 결과 (2026-12-21)

|검사|종료 코드|최종 대조|
|---|---|---|
|실제 프로젝트 `Test-Phase02Contracts.ps1`|0|오류 0건. Roadmap 03 등록 64개, Phase 1 예정 255건, Phase 2 예정 1,103건, 신규 `Roadmap3Phase3PlannedCases` 0건. Roadmap 01·02와 기존 Roadmap 03 출력, 전체 예정 3,598건과 메서드 1,391개가 3-1 기준선과 일치했다. 메서드 분류 지문도 `b0428df156812513022e6be2b48f0ceb73d11af4c52955c05ff28a8779901c8e`로 일치했다.|
|격리 `Test-Roadmap02InventoryTools.ps1`|0|시스템 임시 폴더에서 59건 모두 통과하고 59건의 격리 입력과 원본 검증 입력을 보존했다. 정상 입력 9건은 종료 코드 0, 거부 입력 50건은 종료 코드 1과 예상 진단으로 끝났다. Phase 3 단독·혼합·미등록 집계와 중복, 범위 및 타입 오류, 테스트 메타데이터 누락·미등록을 기존 회귀와 함께 재확인했다.|

실제 매니페스트에는 Phase 3 suite가 아직 없다. AST 보고서의 `ActualDiscovered`와 `ActualExecuted`는 `null`, `NUnitExecuted`는 `false`다. 격리 입력의 예정 사례와 Phase 2 사용자 Unity 실행 기록은 각각의 근거로 유지한다. [기존 기준선](#step-3-1-결과-2026-12-21) · [정상 등록 사례](#step-3-3-결과-2026-12-21) · [잘못된 등록 진단](#step-3-4-결과-2026-12-21)

후속 구현에서 실제 작성한 Phase 3 Edit Mode suite 파일은 `Roadmap03Verification.json`에 한 번 등록한다. `roadmap: 3`, `phase: 3`, 양의 정수 상위 `step`, 경로를 제외한 `file`과 검증 계약 `contract`를 기록한다. 예를 들어 Step 4에서 작성한 suite는 `step: 4`로 등록한다. 추가한 suite의 메서드별 예정 수와 `Roadmap3Phase3PlannedCases`·`TotalPlannedCases` 증가량을 대조한다. 사용자 Edit Mode 실행은 Step 11에서 실제 발견·실행·성공·실패·건너뜀을 별도로 대조한다. [후속 등록 안내](../../../../../Tools/Validation/README.md#roadmap-03-suite-등록)

Step 3-5와 상위 Step 3을 완료했다. 이 실행 단위에 필요한 수동 작업은 없으며, Step 4 Android 저장 게시 어댑터의 플랫폼 호출과 소유 경로 검사 구현에 등록 기준을 인계한다.

## Step 4 실행 단위

현재 게시 경계는 경로를 받은 파일 연산이 완료되거나 예외를 던지는 형태다. Android 구현에서는 같은 소유 디렉터리와 활성 작업을 보장하는 검사, 대상 API에서 호출할 수 있는 플랫폼 연산, 무변경 거절과 결과 불명을 전달하는 저장 포트 계약을 각각 검증해야 한다. 구현과 검증의 선행 관계에 따라 여덟 단위로 나눈다. 모드별 파일 게시 순서는 Step 5~8, 제품 부트스트랩 연결은 Step 9에서 구현한다. 소스·테스트 작성 및 정적 검사는 AI가 맡고 실제 Unity 실행과 기기 검증은 후속 단계에서 수행한다.

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|4-1 호출 경계와 기존 호출자 확인|Step 2·3 완료|`ProgressSaveFileStore`의 게시 경계, Windows 구현과 테스트 대역의 호출자, 어셈블리 참조를 대조한다. Android에 전달할 소유 디렉터리·작업 문맥, 포트 결과와 보장 값의 흐름을 정한다.|현재 호출자가 기대하는 경로, 모드별 보장·오류 결과와 재사용할 검사를 기록한다. Windows 조립을 유지하면서 Android에서 필요한 계약 변경 범위와 회귀 대상을 특정한다. [호출 경계 대조 결과](#step-4-1-결과-2026-12-21)|완료 (2026-12-21)|
|4-2 문맥을 전달하는 게시 경계 구현|4-1|게시 경계가 검증한 소유 디렉터리, 작업 및 필요한 기대 상태를 플랫폼 경로에 전달하고, 호출 결과를 `StorageMutationResult`에 연결할 수 있도록 계약을 보완한다.|기존 Windows 구현과 대역 호출이 같은 의미를 유지하는지 대조한다. Android 호출 후 알려진 무변경과 영향 불명을 표현할 수 있고, W6 재확인과 W7 기록은 공통 경로로 이어져야 한다. [구현과 검증 결과](#step-4-2-결과-2026-12-21)|완료 (2026-12-21)|
|4-3 앱 소유 경로와 파일 역할 검사|4-1|공통 경로 검사를 재사용해 앱 저장 루트에서 게임·슬롯 디렉터리를 해석하고, 대상 파일과 디렉터리의 소유·종류·같은 디렉터리 조건을 검사한다.|다른 소유 디렉터리, 루트 밖 경로, 지원하지 않는 엔트리·마운트가 실제 게시 호출 전에 거부되는지 확인할 입력과 진단을 정리한다. 저장 루트 존재나 문자열 경로 일치만으로 파일시스템 보장을 판정하지 않는다. [구현과 검증 결과](#step-4-3-결과-2026-12-21)|완료 (2026-12-21)|
|4-4 활성 lease와 작업 소유 검증|4-2, 4-3|공통 lease 발급·검사를 재사용해 검증한 디렉터리와 활성 작업, 해당 작업의 임시 파일을 같은 플랫폼 호출에 연결한다.|해제된 lease, 다른 저장소·소유·작업의 lease, 소유가 달라진 임시 파일은 플랫폼 호출에 전달되지 않아야 한다. 협조 lease의 적용 범위를 기록한다. [구현과 검증 결과](#step-4-4-결과-2026-12-21)|완료 (2026-12-21)|
|4-5 Android 플랫폼 호출과 가용성 확인|4-2|검증된 디렉터리에서 사용할 파일 연산·동기화 호출을 대역으로 치환할 수 있게 구현한다. Android 플레이어 조건과 API·심벌·경로별 지원 확인을 연결한다.|최소 SDK 25에서 선택적 심벌의 접근이 보호되고 Editor·Windows에서는 Android 호출이 선택되지 않아야 한다. API 접근 가능과 실제 파일시스템 지원을 구분한다. [구현과 검증 결과](#step-4-5-결과-2026-12-21)|완료 (2026-12-21)|
|4-6 호출 결과와 지원 보장 연결|4-4, 4-5|경로별 `GetCapabilities`와 실제 호출의 `ObservedGuarantees`를 구분하고, 경로·연산 미지원, 무변경 거절, 부분 변경·영향 불명, 필요한 동기화 실패를 공통 결과 계약에 연결한다.|미지원과 결과 불명이 성공으로 집계되지 않아야 한다. 모드별 게시가 구현되지 않은 경로에는 해당 보장을 보고하지 않는다. [구현과 검증 결과](#step-4-6-결과-2026-12-21)|완료 (2026-12-21)|
|4-7 포트 대역 회귀 작성과 등록|4-6|잘못된 소유·경로·파일 역할·lease, API·심벌·파일시스템 미지원과 호출 실패, Windows의 기존 호출 경로를 대역으로 검증하는 회귀를 작성한다.|거부 입력에서 변경 호출 횟수가 0인지, 호출 실패의 결과와 진단이 구분되는지 단언한다. 실제 작성한 suite를 `roadmap: 3`, `phase: 3`, `step: 4`로 등록한다. [작성 및 등록 결과](#step-4-7-결과-2026-12-21)|완료 (2026-12-21)|
|4-8 정적 검증과 게시 모드 구현 인계|4-7|C# 정적 분석, 어셈블리·플랫폼 조건, 등록 집계와 영향 범위의 정적 검사를 대조한다.|변경 전후 참조와 기존 집계, Step 4 신규 예정 사례 및 미실행 검증을 기록한다. Step 5에 사용할 게시 호출 경계와 차단 조건을 인계한다. [검증과 인계](#step-4-8-결과-2026-12-21)|완료 (2026-12-21)|

### Step 4-1 결과 (2026-12-21)

**기존 호출자와 보존할 계약**

|호출자 또는 구현|현재 경로와 보존할 결과|
|---|---|
|`PrototypeGameBootstrap.CreateProgressStorage`|`Application.persistentDataPath`의 절대 경로를 `ProgressSaveFileStore(root)`로 넘긴다. 현재 기본 생성자와 쓰기 스트림 대역을 받는 생성자는 Windows 게시 구현을 사용한다. Android 플레이어에서 어댑터를 선택하는 제품 조립은 Step 9에서 연결한다. [제품 진입점](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [파일 저장소 생성자](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.cs)|
|`ProgressSaveFileStore.Publish`와 `WindowsProgressSavePublication`|저장소가 검증한 소유 디렉터리에서 C가 부재하면 `MoveNew(T, C)`를, C가 있으면 `ReplaceExisting(T, C, backup)`을 호출한다. B 경로는 `Rotate`에만 전달한다. 따라서 C 부재 수리도 `AtomicCreate`를 사용하며, 기존 손상 C 수리의 `ReplaceExisting`은 B를 넘기지 않는다. Windows 로컬 고정 NTFS의 모드별 보장과 정상 반환 시 해당 보장만 관측 결과에 포함하는 동작, 네이티브 예외의 `StoragePublicationUnknown`과 원인 정보는 유지한다. [게시 호출](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs) · [Windows 어댑터](../../../../../Assets/MorakMorak/Runtime/Infrastructure/WindowsProgressSavePublication.cs)|
|테스트 대역 `PublicationDouble`과 `InterruptedRotation`|현재 하위 게시 인터페이스를 직접 구현하는 프로젝트 내 대역은 이 두 종류다. 앞쪽은 사전 거부 때 호출 횟수 0과 변경 전후 예외·T 소유권 상실을 확인한다. 뒤쪽은 정상 교체 전후의 응답 소실을 주입하고 제품 재시작에서 C/B 관측으로 복원 또는 보류를 판정한다. 기본 저장소를 쓰는 lease·경로 검사와 로컬 NTFS 회귀도 기존 기준이다. [파일 게시 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveFilePublicationTests.cs) · [제품 재시작 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductRestartTests.cs) · [lease 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveFileLeaseTests.cs)|

**4-2 계약 범위.** 기존 `IProgressSaveFilePublication`과 이를 받는 공개 생성자를 Windows와 기존 대역의 진입점으로 유지한다. Android에 사용할 문맥 기반 게시 경계를 Infrastructure에 추가한다. 저장소는 활성 `FileLease` 확인 구간 안에서 검증한 소유 루트·슬롯 디렉터리, 기존 `StorageOperation`의 owner·작업 ID·공통 I/O 예산, `StoragePublishRequest`의 모드·C/B/T/Q 기대 버전과 부재·게시 이력 요구를 한 호출에 연결한다. 실제 파일 이름은 작업 ID와 파일 역할에서 저장소가 결정한다. 하위 경계에서 작업을 별도 큐에 보관하거나 새 소유·예산을 발급하지 않는다. lease 핸들의 소유와 해제는 계속 저장소가 담당한다. Android에서 검증한 디렉터리의 동일성을 유지하는 방식과 lease 검증은 4-3~4-4가 구현한다. [저장 작업](../../../../../Assets/MorakMorak/Runtime/Contracts/StorageOperation.cs) · [게시 요청](../../../../../Assets/MorakMorak/Runtime/Contracts/StoragePublishRequest.cs) · [lease 확인](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Lease.cs)

**보장과 결과 흐름.** `IStoragePort.GetCapabilities(owner)`는 해당 경로가 제공할 수 있는 보장의 조회이며 디렉터리 생성 전에도 호출된다. `Publish`는 실제 lease에서 디렉터리를 해석하고 지원 보장과 기대 상태를 재확인한다. Android 경계는 무변경이 확인된 거절에 `NotApplied`, 변경 영향이 불명확할 때 원인 진단과 `OutcomeUnknown`, 필요한 연산이 완료됐을 때 실제 관측 보장과 `Applied`를 전달한다. 알려진 부분 변경은 상세 상태를 보존하되 공통 작성기의 확정 판정에서는 결과 불명으로 처리한다. 결과가 불명확하거나 변경이 시작된 작업의 T는 자동 재게시·삭제에 사용하지 않는다. `DirectorySync`는 지원과 실제 동기화 완료를 구분하며, 기존 `IStoragePort.Publish`와 공통 W6 재읽기·W7 결과 기록을 사용한다. [저장 포트 결과](../../../../../Assets/MorakMorak/Runtime/Contracts/IStoragePort.cs) · [공통 결과 판정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Publication.cs) · [동기화 설계](#step-2-6-결과-2026-12-21)

**어셈블리 경계와 회귀 인계.** Infrastructure는 Contracts만 참조하고 `noEngineReferences`를 사용한다. Application은 Contracts·Core를 통해 저장 포트를 호출하며, Unity 경로와 플랫폼 선택은 이미 Infrastructure를 참조하는 Bootstrap에 둔다. Edit Mode 어셈블리는 기존 Infrastructure·Bootstrap 참조를 사용해 포트 대역과 제품 재시작 회귀를 연결할 수 있다. Step 4-2에서 새 어셈블리 간 참조 없이 하위 게시 계약을 보완하고, Step 4-7에서 소유·경로·lease 거부, 모드별 미지원, 호출 실패 전후 및 결과 전달을 대조한다. [Infrastructure 어셈블리](../../../../../Assets/MorakMorak/Runtime/Infrastructure/MorakMorak.Infrastructure.asmdef) · [Application 어셈블리](../../../../../Assets/MorakMorak/Runtime/Application/MorakMorak.Application.asmdef) · [Bootstrap 어셈블리](../../../../../Assets/MorakMorak/Runtime/Bootstrap/MorakMorak.Bootstrap.asmdef) · [Edit Mode 어셈블리](../../../../../Assets/MorakMorak/Tests/EditMode/MorakMorak.Tests.EditMode.asmdef) · [테스트 등록 인계](#step-3-5-결과-2026-12-21)

Step 4-1은 현재 소스·의존성 추적으로 완료했다. 이 실행 단위에 필요한 수동 작업은 없다. 계약 구현은 Step 4-2에서 진행한다.

### Step 4-2 결과 (2026-12-21)

- `ProgressSaveFileStore.CreateWithPublicationContext`를 통해 `IContextualProgressSaveFilePublication`을 선택할 수 있다. 저장소가 활성 lease, 모드별 보장, 기대 파일 상태·이력과 I/O 예산을 확인한 뒤 동기 게시 호출에 루트·소유 디렉터리, 같은 `StorageOperation`과 `StoragePublishRequest`, 저장소가 정한 C/B/T/Q 파일명을 전달한다. 가용성 조회는 루트와 소유 디렉터리로 수행하며, 소유 디렉터리 생성 전 조회도 유지한다. [저장소 연결점](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.cs) · [문맥 기반 계약](../../../../../Assets/MorakMorak/Runtime/Infrastructure/IContextualProgressSaveFilePublication.cs) · [게시 문맥](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFilePublicationContext.cs)
- 문맥 기반 호출의 `StorageMutationResult`는 관측 보장과 진단을 포함해 그대로 전달한다. 반환이 누락되거나 호출에서 예외가 나면 `StoragePublicationUnknown`으로 처리한다. 게시 경계에 진입할 때 기존과 같이 작업의 T 재게시·일반 정리 권한을 해제하며, 결과를 받은 공통 작성기가 W6 재확인과 W7 처리를 담당한다. 기존 공개 생성자, Windows 어댑터 및 기존 `MoveNew`·`ReplaceExisting` 대역의 경로·호출·예외 처리는 유지했다. 제품에 Android 구현을 선택하는 조립은 아직 기존 설계에 따라 Step 9 범위다. [게시 결과 전달](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs) · [공통 결과 판정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Publication.cs)
- C# 정적 분석은 8개 어셈블리·519개 소스에서 오류·경고가 모두 0건이었다. `StaticProject`와 `Architecture`도 종료 코드 0이며 참조 변경이 없다. 정적 등록 검사는 Phase 3 예정 0건, 전체 3,598건, 메서드 1,391개로 통과했다. 이번 단계에서는 새 suite를 추가하지 않았고, 실제 호출 결과를 단언하는 대역 회귀는 4-7에 인계한다. [검증 도구](../../../../../Tools/Validation/README.md)

Step 4-2를 완료했다. 이번 실행 단위에 필요한 수동 작업은 없다. 새 C# 파일의 `.meta`는 사용자가 Unity Editor에서 프로젝트를 가져올 때 생성된다. 다음은 Step 4-3 앱 소유 경로와 파일 역할 검사다.

### Step 4-3 결과 (2026-12-21)

- 문맥 기반 저장소는 완전히 지정된 절대 저장 루트를 요구한다. 소유 경로는 `ProgressSaveKey`의 게임·슬롯으로 `saves/<gameId>/<slotId>`에서만 해석한다. `GetCapabilities`는 디렉터리를 생성하지 않고 공통 `FindOwnerDirectory`로 존재하는 경로 구성 요소의 종류를 검사한다. 문맥 기반 경로에서 엔트리 종류가 잘못됐거나 읽기 오류가 있으면 가용성은 `None`이다. 정상적인 미생성 슬롯은 예정 경로를 어댑터 조회에 넘긴다. 기존 Windows 게시 경로의 조회와 호출은 유지한다. [소유 경로와 가용성 조회](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.cs) · [저장 소유 키](../../../../../Assets/MorakMorak/Runtime/Contracts/ProgressSaveKey.cs)
- 문맥 기반 `Publish`는 활성 lease에서 해석한 디렉터리를 공통 `Observe`로 검사한다. C/B와 현재 작업에 허용된 T/Q만 역할 파일로 받으며, 분류할 수 없는 엔트리와 잔여 T/Q는 보존하고 호출을 거부한다. 잠금 마커와 인식한 게시 이력은 기존 관측 규칙을 사용한다. `CheckExpectedFile`로 정확한 파일명·엔트리 종류·버전과 부재를 대조하고, 게시 이력을 작성한 경우 역할 집합을 다시 확인한다. 이 검사는 같은 `StorageOperation`의 I/O 예산에 포함되며, 어댑터에는 저장소가 유도한 슬롯 디렉터리와 역할별 파일명만 전달한다. [게시 사전 검사](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs)

|후속 회귀 입력|기대 결과|
|---|---|
|상대 저장 루트 또는 드라이브·현재 디렉터리에 상대적인 루트|문맥 기반 저장소 생성 시 `ArgumentException`. 플랫폼 호출 없음.|
|루트 밖 요소를 포함한 게임·슬롯 ID 또는 다른 슬롯 작업|유효한 소유 키를 발급할 수 없거나 해당 작업의 소유 디렉터리만 사용한다. 다른 슬롯의 파일을 요청 경로로 유도할 수 없다. 활성 lease와 소유의 연결 검증은 4-4에서 대조한다.|
|디렉터리 대신 파일, 재분석 지점·장치 또는 파일 역할 자리에 디렉터리|공통 종류 검사에서 `StoragePathRejected`. 가용성 조회가 경로 구성 요소에서 거부되면 `None`, 게시에서는 변경 호출 0회가 기대된다.|
|분류되지 않은 이름 또는 다른 작업의 T/Q가 소유 디렉터리에 존재|각각 `StorageUnclassifiedEntries`·`StorageObservationChanged`로 보류하고 원본과 남은 증거를 보존한다.|
|역할 파일 존재·버전 불일치 또는 실제 마운트가 연산을 지원하지 않음|공통 파일 대조에서 `StorageVersionChanged`를 반환한다. 경로별 어댑터 조회에서 필수 보장이 빠지면 `StorageCapabilityUnavailable`로 보류한다.|

이 구현은 관리 코드에서 관측 가능한 경로·엔트리와 역할을 검사한다. 검증한 경로의 디렉터리 동일성을 활성 호출에 묶는 작업은 4-4, 실제 Android 마운트·네이티브 파일 종류와 연산 지원 확인은 4-5, 포트 대역 회귀 등록은 4-7에서 진행한다. 경로 문자열이나 디렉터리 존재 여부로 플랫폼 보장을 올리지 않는다. [플랫폼 연산 근거](#step-2-2-결과-2026-12-21)

C# 정적 분석은 8개 어셈블리·519개 소스의 오류·경고가 각각 0건이었다. `StaticProject`, `Architecture`, 등록 검사 모두 종료 코드 0이며 예정 사례는 전체 3,598건, Phase 3 0건이었다. Step 4-3을 완료했다. 이 실행 단위에 필요한 수동 작업은 없다.

### Step 4-4 결과 (2026-12-21)

- 게시 준비는 lease에 연결된 `StorageOperation`을 게시 요청에도 전달한다. 문맥 기반 경로에서 다른 저장소의 lease와 해제된 lease는 `StorageLeaseNotOwned`, 발급받은 작업 인스턴스와 연결되지 않은 요청은 `StorageLeaseMismatch`로 거절한다. 기존 요청 생성자는 레거시 게시 경로에서도 계속 사용할 수 있다. [게시 준비](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.cs) · [게시 요청](../../../../../Assets/MorakMorak/Runtime/Contracts/StoragePublishRequest.cs)
- 게시 전에 lease에 기록한 슬롯 디렉터리와 `progress.lock` 경로를 다시 확인한다. 같은 작업의 T/Q에 대해 lease가 기록한 버전과 디스크에서 읽은 버전을 요청의 기대 버전과 대조한다. 파일 역할 목록을 게시 직전에 한 번 더 검사하며 모든 검사에 같은 작업의 I/O 예산을 사용한다. [게시 검사](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs)
- 문맥 기반 게시 중에는 같은 스레드에서 재진입해도 lease 해제와 lease가 관리하는 임시본·격리본 변경을 `StorageLeaseUnavailable`의 `PublicationInProgress` 상세로 거절한다. 동기 호출이 끝나면 상태를 해제한다. `CooperativeLease`의 적용 범위는 동일 슬롯 경로에서 잠금 규약을 따르는 작업이다. 같은 경로의 실제 디렉터리 객체 식별과 잠금 규약을 따르지 않는 외부 변경에 대한 배제는 이 검사로 보장할 수 없다. Android 네이티브 연산은 4-5에서 구현하며 해제·소유 불일치·임시본 변경·재진입의 대역 회귀는 4-7에서 검증한다. [lease 구현](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Lease.cs)
- `StaticProject`, `Architecture`, C# 정적 분석 및 등록 검사가 종료 코드 0으로 통과했다. C# 8개 어셈블리·519개 소스의 오류와 경고는 0건이었고 등록된 예정 사례는 전체 3,598건, Roadmap03 Phase 3은 0건이었다. Step 4-4를 완료했다. 이 실행 단위에 필요한 수동 작업은 없다.

### Step 4-5 결과 (2026-12-21)

- Android 플레이어 전용 ARM64 팩터리와 대역으로 치환할 수 있는 파일 연산 경계를 추가했다. API 25에서 제공되는 `openat`, `fstat`, `faccessat`, `mkdirat`, `renameat`, `linkat`, `unlinkat`, `fsync`, `close`는 Bionic 호출로 연결한다. 선택 연산 `renameat2`는 API 30부터 `dlsym`으로 확인한 함수 주소가 있는 경우에만 호출한다. 기존 Windows 구현과 제품 조립 코드는 유지하며 Android 제품 조립에서 실제 SDK 수준을 전달하는 작업은 Step 9다. [파일 연산 경계](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSaveFileOperations.cs) · [NDK의 선택 API 접근 방법](https://developer.android.com/ndk/guides/stable_apis)
- 루트와 계층의 각 구성 요소를 심벌릭 링크를 따라가지 않는 디렉터리 디스크립터로 연다. 소유 경로가 루트와 같은 장치 및 마운트 ID에 있는지 검증하며 파일 검사 시 같은 마운트의 일반 파일만 인정한다. 지원을 조회할 때 슬롯이 없으면 기존의 가장 가까운 소유 경로에서 쓰기·탐색 접근 및 디렉터리 동기화를 확인한다. 실제 게시에서는 존재하는 슬롯을 열어 두고 사용할 수 있다. 마운트 ID를 읽을 수 없으면 경로 검사를 실패로 반환한다. [디렉터리와 파일 검사](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSaveDirectory.cs) · [마운트 ID](https://man7.org/linux/man-pages/man5/proc_pid_fdinfo.5.html)
- 저장 루트의 같은 마운트에 충돌 없는 전용 검사 디렉터리를 만들고 일반 교체, `RENAME_NOREPLACE`의 충돌 보존과 신규 이동, 하드링크의 충돌 보존·동일 파일·원래 이름 제거를 각각 실행해 errno를 남긴다. 파일 및 디렉터리 동기화와 정리 실패도 보고한다. 검사 디렉터리를 `saves` 밖에 두어 중단으로 남아도 저장 파일 역할 목록에 들어가지 않는다. 이 결과는 해당 경로의 지원 후보를 판정하는 근거다. 실제 슬롯의 게시 호출과 동기화 결과를 보장 플래그로 연결하는 작업은 Step 4-6이다. [경로별 지원 검사](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePathProbe.cs)
- 내장 NDK의 ARM64 API 25·30 스텁에서 기본 심벌과 API 25의 `dlsym`, API 30의 `renameat2`를 확인했다. NDK 헤더로 ARM64 파일 옵션과 `stat` 구조를 대조했다. C# 정적 분석은 기본 Editor와 Android 대상 Editor 조건에서 각각 8개 어셈블리·522개 소스, Android 플레이어 조건에서 관련 2개 어셈블리·151개 소스의 오류·경고가 0건이었다. 프로젝트 구조·아키텍처·등록 검사를 통과했다. Step 4-5에 필요한 수동 작업은 없다. 새 C# 파일 세 개의 메타데이터는 Unity Editor가 가져올 때 생성하며, 실제 기기에서 확인할 경로별 지원과 게시 결과는 후속 실증에 남긴다.

### Step 4-6 결과 (2026-12-21)

- Android 어댑터의 `GetCapabilities`는 경로 검사에 통과하고 게시가 구현된 모드의 보장만 제공한다. 신규 생성과 C가 비어 있는 수리는 `AtomicCreate`를 공유하므로 실제 게시 요청에서는 모드를 한 번 더 확인한다. 현재 Android 팩터리에는 게시 모드 구현이 연결돼 있지 않아 게시 보장을 반환하지 않는다. 모드별 연산 순서는 Step 5~8, 제품 조립은 Step 9에서 연결한다. [Android 게시 경계](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs)
- 호출 시 실제 슬롯을 열어 변경 전 동기화와 C/B/T/Q의 존재·종류·마운트를 다시 확인한다. 이 파일 검사는 공통 I/O 예산을 사용하고 W6 재확인에 필요한 엔트리 여유를 남긴다. `Applied`와 `ObservedGuarantees`는 이름 변경, 모드에서 보고한 필수 보장, 최종 디렉터리 동기화 및 닫기 결과를 확인해 반환한다. 닫기만 실패한 경우 이미 확인된 `DirectorySync`를 담되 `OutcomeUnknown`으로 처리한다. 그대로 이어지는 W6에서 바이트·버전과 역할 집합을 확인해야 저장이 확정된다. [게시 실행과 결과](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs) · [공통 게시 판정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Publication.cs)
- 미구현 모드, 지원되지 않는 경로·연산, 선행 변경 없는 덮어쓰기 금지 충돌은 `NotApplied`다. 선행 이름 변경 뒤 확정 거절은 포트의 `PartiallyApplied`, 효과 불명이나 변경 후 필수 동기화 실패는 `OutcomeUnknown`이며 공통 작성기는 둘 다 결과 불명으로 보존한다. 문맥 기반 게시가 명시적으로 `NotApplied`를 반환한 경우에만 작업의 임시본을 다시 버전 확인 후 정리할 수 있다. 수리용 증거에는 기존 보존 절차가 적용된다. [임시본 정리 연결](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs) · [이름 변경과 충돌](https://man7.org/linux/man-pages/man2/rename.2.html) · [하드링크와 충돌](https://man7.org/linux/man-pages/man2/link.2.html)
- 기본 Editor와 Android 대상 Editor에서 각각 8개 어셈블리·524개 소스, Android 플레이어에서 관련 2개 어셈블리·153개 소스의 C# 오류·경고가 0건이었다. 프로젝트 구조·아키텍처·테스트 등록 검사를 통과했다. Step 4-6에 필요한 수동 작업은 없다. 새 C# 파일 두 개의 메타데이터는 Unity Editor가 가져올 때 생성한다. 대역 회귀 작성과 등록은 Step 4-7에서 진행한다.

### Step 4-7 결과 (2026-12-21)

|테스트 모음|정적 예정 사례|테스트에서 단언하는 계약|
|---|---:|---|
|[ContextualProgressSavePublicationTests](../../../../../Assets/MorakMorak/Tests/EditMode/ContextualProgressSavePublicationTests.cs)|16|해제된 lease·다른 저장소·다른 소유자·다른 작업 인스턴스의 거부, 역할 또는 임시본 변경 시 게시 호출 0회, 호출 중 lease 해제·정리 재진입 거부, 무변경 거절과 불확실한 결과의 임시본 처리, Windows 기존 생성·회전·수리 호출의 인수와 보장|
|[AndroidProgressSavePublicationTests](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidProgressSavePublicationTests.cs)|34|API 25~29의 선택 심벌 조회 차단, API 30의 심벌 유무, Editor 조건, 경로·마운트·파일 역할·예산·초기 동기화 실패 시 슬롯 변경 호출 0회, 하드링크 대안, 미구현 모드 차단, 충돌·부분 변경·영향 불명·최종 동기화와 닫기 실패의 결과와 관측 보장|

API 분기에서 사용하는 심벌 조회를 대역으로 주입할 수 있게 분리하고 Infrastructure 내부 접근은 기존 Edit Mode 테스트 어셈블리에 제공했다. Android 대역은 검사 디렉터리와 실제 슬롯의 호출을 구분해 경로 지원 검사에서 발생한 이름 변경을 슬롯 게시 호출 수에 합산하지 않는다. [API 분기](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSaveFileOperations.cs) · [테스트 어셈블리 접근](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AssemblyInfo.cs)

두 파일을 `roadmap: 3`, `phase: 3`, `step: 4`로 등록했다. AST 등록 검사에서 12개 메서드·50개 예정 사례를 확인했다. 전체 예정 사례는 3,598에서 3,648로 증가했고 Roadmap03 Phase 1·2는 각각 255·1,103건이었다. C# 정적 분석은 8개 어셈블리·527개 소스에서 오류·경고 0건이며, 프로젝트 구조와 아키텍처 검사도 통과했다. [Roadmap03 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json)

Step 4-7의 작성과 등록을 완료했다. 이 실행 단위에 필요한 수동 작업은 없다. 실제 Edit Mode 발견 및 실행은 미확인 상태다. 후속 Unity 검증에서 사용자는 Test Runner의 EditMode 탭에서 위 두 테스트 모음을 실행해 새 50개 사례의 발견·성공 여부를 확인한다. 새 C# 파일 세 개의 메타데이터는 Unity Editor가 프로젝트를 가져올 때 생성한다.

### Step 4-8 결과 (2026-12-21)

기준 커밋과 비교해 8개 asmdef, 0개 asmref 및 패키지 manifest·lock과 PlayerSettings가 일치했다. Infrastructure는 Contracts만 참조하며 Unity 엔진 어셈블리 참조를 제외한다. Infrastructure의 내부 테스트 접근은 기존 EditMode 어셈블리 이름으로 제한되며 어셈블리 참조 방향은 기준 커밋과 일치한다. 제품 부트스트랩은 기존 생성자를 사용하며 Android 제품 조립은 Step 9에서 연결한다. 실행 계획의 기준 커밋 표기에서 앞에 붙은 오기 한 글자를 바로잡았다. [Infrastructure asmdef](../../../../../Assets/MorakMorak/Runtime/Infrastructure/MorakMorak.Infrastructure.asmdef) · [EditMode asmdef](../../../../../Assets/MorakMorak/Tests/EditMode/MorakMorak.Tests.EditMode.asmdef)

|Roslyn 정적 분석 조건|어셈블리·소스|Bionic 분기|오류·경고|
|---|---:|---|---|
|기본 Editor|8·527|비활성|0·0|
|Android 대상 Editor|8·527|비활성|0·0|
|Windows 플레이어|6·345|비활성|0·2|
|Android 플레이어 및 IL2CPP 기호|6·345|활성|0·2|

플레이어 조건의 경고는 기준 커밋과 동일한 `ThemeAssetCatalogV2`의 직렬화 필드 `_descriptor`, `_validatedFingerprint`에 대한 `CS0649` 두 건이다. 해당 필드의 코드 할당은 Editor 분기에 있다. 프로젝트 구조, 아키텍처, Android 준비, 저장·오프라인 프로필, 등록 검사 및 `git diff --check`를 통과했다. Android 준비 검사는 고정 SDK·ABI·도구 입력까지 확인했으며 호환성은 `Unverified`다. [정적 분석 도구](../../../../../Tools/Validation/Test-CSharpAnalysis.ps1) · [기존 경고 소스](../../../../../Assets/MorakMorak/Runtime/Presentation/ThemeAssetCatalogV2.cs) · [Android 준비 검사](../../../../../Tools/Validation/Test-AndroidPreparation.ps1)

AST 등록에서 기준 Roadmap 03 테스트 모음 64개와 기존 등록 항목을 확인했고, Step 4 모음 2개·12개 메서드·50개 예정 사례가 추가됐다. Roadmap 03 Phase 1·2 예정 사례는 각각 255·1,103건이며, 전체는 1,391개 메서드·3,598건에서 1,403개·3,648건이 됐다. 실제 발견·실행은 미확인 상태다. [등록 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json)

**Step 5 신규 생성 인계.** 공통 저장소가 확인한 소유 디렉터리·활성 lease·작업·T와 같은 I/O 예산을 `ProgressSaveFilePublicationContext`로 전달한다. 신규 생성 모드는 `AndroidSavePublicationModes.Create`로 연결하고, 실제 경로에서 `RenameNoReplace` 또는 `Link`·`Unlink`와 필요한 동기화를 확인한 경우에만 신규 게시를 허용한다. 두 후보가 모두 불가하거나 기존 C/B·예상 역할·버전이 달라졌으면 게시를 차단한다. 하드링크 분기는 같은 T와 C의 파일 동일성을 확인하고 필요한 동기화 뒤 작업 소유 T만 제거한다. 이름 변경 후 영향 불명에서는 방식 전환·재호출·자동 정리를 보류하며, 최종 성공은 공통 W6 재읽기와 W7 결과 기록에 연결한다. `AtomicCreate`를 공유하는 C 부재 수리는 해당 수리 모드 구현까지 차단한다. [신규 생성 설계](#step-2-3-결과-2026-12-21) · [Android 게시 경계](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs) · [실행과 결과 판정](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs)

Step 4-8과 상위 Step 4를 완료했다. 이 실행 단위에 필요한 수동 작업은 없다. 후속 사용자 검증에서 EditMode 테스트 모음 2개의 발견·실행을 확인하며, Android 빌드와 실제 경로의 연산 지원·중단 뒤 보존은 기기 실증에서 확인한다.

## Step 5 실행 단위

신규 생성은 하나의 게시 모드다. 빈 슬롯 판정은 공통 시작·저장 경로에서 이뤄지고, 이름 변경과 하드링크는 실패 시 남는 파일과 필요한 동기화 순서가 다르다. 게시 완료 후에는 W6에서 실제 파일을 다시 확인해야 한다. 각 경계의 실패를 따로 검증할 수 있도록 실행 단위를 다섯 개로 나눈다. 연산별 핵심 회귀는 해당 실행 단위에 작성하고 마지막 단위에서 전체 흐름과 등록을 대조한다. [신규 생성 설계](#step-2-3-결과-2026-12-21) · [동기화 순서](#step-2-6-결과-2026-12-21) · [Step 4 구현 인계](#step-4-8-결과-2026-12-21)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|5-1 빈 슬롯 입장과 게시 직전 검사|4|명시 새 게임 승인과 `NoData`부터 공통 W4 및 Android 경계까지 이어지는 검사를 대조해 빈 곳을 보완한다. 활성 작업·lease·소유 슬롯, 봉인한 T의 버전, C/B/Q 및 다른 작업의 임시본·미해결 증거 부재를 확인한다.|관측 오류나 불명 증거를 빈 슬롯으로 분류하지 않는다. 입장 후 W5 전 C/B가 나타나거나 T·lease가 달라지면 변경 호출은 0회다. 기존 파일과 관측된 증거를 보존한다. [구현 및 확인 결과](#step-5-1-결과-2026-12-21)|완료 (2026-12-21)|
|5-2 덮어쓰기 없는 이름 변경|5-1|Android 어댑터의 `Create` 모드에 `RenameNoReplace`를 연결한다. API·심벌·해당 경로의 연산과 디렉터리 동기화 지원을 확인한 뒤 W5 전에 방식을 선택한다. 변경 전 준비와 변경 후 동기화는 공통 게시 경계를 재사용한다.|성공 시 T가 C로 이동하고 B/Q는 부재다. 최종 검사 뒤 C가 나타나 `EEXIST`가 반환되면 기존 C를 보존하고 확인된 무변경으로 기록한다. 효과 불명이나 변경 후 동기화 실패에서 다른 방식으로 재호출하지 않는다. 구현된 방식이 미지원인 경로에는 신규 게시 보장을 제공하지 않는다. [구현 및 확인 결과](#step-5-2-결과-2026-12-21)|완료 (2026-12-21)|
|5-3 하드링크를 이용한 대체 생성|5-2|W5에 들어가기 전에 이름 변경 방식이 미지원으로 확인된 경우, 같은 경로에서 지원이 확인된 `Link`·`Unlink` 조합을 선택한다. 링크 후 같은 lease에서 C/T가 검증한 동일 파일인지 확인한다. C 이름을 동기화한 뒤 작업 소유 T만 제거하고 다시 동기화한다.|기존 C와의 충돌은 덮어쓰기 없이 거절한다. 링크 성공 후 동일성 확인, 동기화, T 제거가 실패하면 결과 불명으로 보존하고 후속 변경·자동 정리를 중단한다. 두 방식이 모두 미지원이면 `StorageCapabilityUnavailable`로 차단한다. [구현 및 확인 결과](#step-5-3-결과-2026-12-21)|완료 (2026-12-21)|
|5-4 W6 재읽기와 결과 보존|5-2, 5-3|두 게시 방식을 공통 W6/W7 경로로 대조하고 필요한 연결을 보완한다. 활성 lease에서 새 C의 소유·바이트·버전과 B/T/Q 부재 및 최종 파일 역할을 확인한다.|W6가 통과해야 `WriteConfirmed`가 되고 W7 해제 진단은 별도로 남는다. 게시 직후 B가 나타나거나 C 검증이 실패하거나 T가 남으면 결과 불명으로 보류한다. 응답 소실·부분 변경에서는 재게시나 자동 삭제를 하지 않으며, C/B가 없어도 잔여 T 등 미해결 증거가 있으면 `NoData`로 분류하지 않는다. [구현 및 확인 결과](#step-5-4-결과-2026-12-21)|완료 (2026-12-21)|
|5-5 통합 회귀 등록과 정적 검증|5-4|두 방식과 공통 W4~W7 경로를 통합 회귀로 대조한다. Step 5에서 작성한 테스트 모음을 `roadmap: 3`, `phase: 3`, `step: 5`로 등록하고 정적 분석·등록 집계·영향 범위를 기록한다.|충돌·호출 중단·동기화 실패·최종 역할과 바이트 불일치 사례가 어느 테스트에서 다뤄졌는지 확인한다. 기존 Windows 게시 계약과 C 부재 수리의 차단을 함께 대조한다. 실제 EditMode 실행과 기기 검증 및 제품 부트스트랩 연결은 계획의 후속 단계에 둔다. [통합 검증과 인계](#step-5-5-결과-2026-12-21)|완료 (2026-12-21)|

### Step 5-1 결과 (2026-12-21)

- 새 게임 진입은 해당 소유 키에 대한 명시 승인과 확인된 `NoData`를 요구한다. 복원 경계에서 관측을 활성 lease로 다시 확인하고, 쓰기 준비에서 같은 소유와 활성 ticket·작업, 봉인한 T와 기대 역할을 확인한다. C/B/T가 부재하더라도 게시 이력이 남아 있으면 복구 증거로 판정한다. 공통 W4도 신규 생성 요청에서 게시 이력의 부재를 확인한다. [명시 새 게임 승인](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressRestore.Apply.cs) · [복구 판정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveRecovery.cs) · [공통 W4 검사](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Prepublication.cs)
- Android 신규 생성은 작업 소유 슬롯과 경로를 대조한다. 경로 지원 확인과 변경 전 디렉터리 동기화 뒤, 활성 lease의 동기 호출 안에서 저장소의 마지막 검사를 한 번 실행한다. 이때 잠금 경로, C/B/Q 및 다른 작업의 임시본·게시 증거 부재, T의 버전을 같은 I/O 예산으로 재확인하고 W6에 필요한 엔트리·파일·바이트 여유를 보존한다. Android에서 슬롯 경로를 다시 열어 게시에 사용할 디스크립터와 장치·마운트·inode가 일치하는지 확인한 다음 실제 역할을 확인한다. 실패하면 저장 파일을 변경하기 전에 `NotApplied`로 반환한다. [공통 저장소 재확인](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs) · [Android 게시 경계](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs) · [디렉터리 동일성 검사](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSaveDirectory.cs)
- 대역과 격리 파일로 늦은 C/B·Q·다른 작업의 T·게시 이력 출현, T 버전 변경, 관측 불가 역할, 다른 슬롯 경로 및 같은 마운트의 디렉터리 교체를 검사하도록 작성했다. 신규 모음의 예정 사례 12건을 `roadmap: 3`, `phase: 3`, `step: 5`로 등록했다. AST 집계는 Phase 3 62건, 전체 3,660건이며 실제 EditMode 실행은 미확인이다. [회귀 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveCreateAdmissionTests.cs) · [등록 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json)
- C# 정적 분석은 Editor 8개 어셈블리·528개 소스와 Android 플레이어 기호의 관련 4개 어셈블리·299개 소스에서 오류·경고가 0건이었다. 프로젝트 구조·아키텍처·저장 정책·등록 검사를 통과했다. Step 5-1을 완료했으며 수동 작업은 없다. 마지막 확인 이후 C가 나타나는 경우의 덮어쓰기 방지는 Step 5-2의 이름 변경 연산에서 검증한다.

### Step 5-2 결과 (2026-12-21)

- Android 플레이어 팩터리에 신규 생성 구현을 연결했다. `GetCapabilities`와 W5 입장은 경로 검사에서 `RenameNoReplace` 및 필요한 디렉터리 동기화가 확인된 경우에 신규 게시를 허용한다. API·심벌 또는 경로에서 해당 연산이 미지원이면 `StorageCapabilityUnavailable`를 반환한다. 하드링크만 지원되는 경로의 대체 생성은 5-3에서 연결하며 C 부재 수리는 별도 모드로 차단한다. [Android 게시 어댑터](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs) · [경로별 지원 검사](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePathProbe.cs)
- W5는 사전 동기화와 5-1의 최종 입장 검사 이후 열린 소유 디렉터리에서 작업 소유 T를 C로 이름 변경하는 호출을 한 번 보낸다. 최종 검사 뒤 C가 나타나 `EEXIST`면 기존 C와 T를 보존하고 `NotApplied`와 `StoragePublicationConflict`를 반환한다. 응답 소실이나 변경 후 동기화 실패는 `OutcomeUnknown`으로 전달하며 대체 연산을 호출하지 않는다. 최종 동기화와 디스크립터 닫기까지 성공하면 `Applied`와 관측 보장 `AtomicCreate | DirectorySync`를 반환해 공통 W6 재읽기로 넘긴다. [네이티브 호출 결과 및 동기화](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs) · [신규 생성 설계](#step-2-3-결과-2026-12-21)
- 운영 어댑터를 파일 연산 대역에 연결해 심벌·플래그·경로 미지원, C 충돌, 변경 성공 뒤 응답 소실, 변경 후 동기화 실패와 호출 횟수를 검증하는 예정 사례 10건을 작성했다. `roadmap: 3`, `phase: 3`, `step: 5`로 등록했으며 AST 집계는 Phase 3 72건, 전체 3,670건이다. 실제 테스트 실행은 미확인이다. [회귀 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveCreateRenameTests.cs) · [등록 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json)
- C# 정적 분석은 Editor 8개 어셈블리·529개 소스와 Android 플레이어 기호의 관련 4개 어셈블리·299개 소스에서 오류·경고가 0건이었다. 프로젝트 구조·아키텍처·등록 검사도 통과했다. Step 5-2를 완료했으며 수동 작업은 없다. 제품 부트스트랩 연결과 실제 Android 파일시스템 실증은 후속 단계에서 수행한다.

### Step 5-3 결과 (2026-12-21)

- Android 신규 생성은 경로 검사에서 `RenameNoReplace`가 확인되면 이를 선택한다. 이름 변경의 미지원이 확인되고 같은 경로에서 링크·이름 제거가 지원되는 경우에만 하드링크를 선택한다. 이름 변경 지원 검사 자체의 I/O 오류나 두 방식 미지원에서는 게시를 차단하며, 선택한 이름 변경이 W5에서 실패하더라도 하드링크로 전환하지 않는다. [경로 검사 결과](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePathProbe.cs) · [Android 신규 생성 방식 선택](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs)
- 활성 lease 아래 열린 슬롯에서 작업 소유 T의 장치·마운트·inode를 읽은 뒤 `Link`로 C를 만든다. C와 T가 링크 전의 T와 동일한 일반 파일인지 확인하고, C 이름을 동기화한다. 두 이름의 동일성을 다시 확인한 후 T 이름만 제거한다. 공통 경계의 마지막 디렉터리 동기화와 닫기가 성공해야 `AtomicCreate | DirectorySync`를 전달한다. 동일성 검사에 같은 I/O 예산을 사용하고 W6에 필요한 확인 여유를 남긴다. [하드링크와 동기화 순서](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs) · [디렉터리 디스크립터 검사](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSaveDirectory.cs)
- `EEXIST`는 확인된 무변경 충돌로 반환한다. 링크 후 동일성 확인·동기화·임시 이름 제거에 실패하거나 응답을 잃으면 `OutcomeUnknown`을 반환하며 후속 변경·자동 정리를 중단한다. 링크가 이미 적용된 경우 두 이름이 함께 남을 수 있으며, 남은 파일 증거는 공통 재확인 대상으로 유지한다. [신규 생성 중단 판정](#step-2-3-결과-2026-12-21) · [공통 게시 결과 처리](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Publication.cs)
- 선택 조건, 동기화 순서, 충돌, 동일성 변경과 중단, 예산 부족을 검증하도록 대역 회귀 예정 사례 14건을 작성해 `roadmap: 3`, `phase: 3`, `step: 5`로 등록했다. AST 집계에서 Phase 3 86건 및 전체 3,684건을 확인했다. Editor 8개 어셈블리·530개 소스와 Android 플레이어 기호의 관련 4개 어셈블리·299개 소스의 C# 정적 분석에서 오류·경고가 0건이며 프로젝트 구조·아키텍처·등록 검사도 통과했다. [대역 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveCreateHardLinkTests.cs) · [등록 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json)
- Step 5-3을 완료했으며 필요한 수동 작업은 없다. 실제 EditMode 테스트 실행과 Android 경로의 연산 지원은 후속 검증에 남긴다. 다음은 Step 5-4의 W6 재읽기와 결과 보존이다.

### Step 5-4 결과 (2026-12-21)

- 덮어쓰기 없는 이름 변경과 하드링크 신규 생성 모두 W5의 완료와 관측 보장을 받은 뒤 공통 W6에서 확인한다. 활성 lease에서 새 C의 소유·후보 유효성·봉인한 T와의 바이트 및 버전 일치, B/T/Q 부재, 게시 이력 및 미분류 엔트리 부재를 확인한다. 후보 검증 뒤 C를 다시 읽고 슬롯의 역할 목록을 재조회해 그 사이 발생한 변경을 확인한 후 lease를 재검사한다. 저장소는 게시 전에 이 추가 재읽기와 관측에 필요한 공통 I/O 예산을 확인한다. [공통 W6 확인](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Verification.cs) · [W6 예산 확인](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs)
- W6 불일치와 W5 응답 소실·부분 변경은 `OutcomeUnknown`으로 유지한다. 같은 작업의 반복 게시와 자동 임시본 정리를 차단하고, 새 관측에서 C/B가 비어 있어도 남은 T 또는 게시 증거가 있으면 결과를 보류한다. W6가 성공하면 `WriteConfirmed`를 기록하고 W7에서 발생한 lease 해제 실패는 별도 진단과 미해결 증거 상태로 남긴다. [게시 결과 분류](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Publication.cs) · [결과 재확인](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Reconciliation.cs) · [W7 확정 처리](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Finalization.cs)
- Android 연산 대역을 공통 작성기의 게시 포트에 연결한 테스트에서 두 신규 생성 방식, 늦은 파일·이력 변경, W7 해제 실패, 응답 소실과 링크 뒤 T 잔류에 관한 예정 사례 14건을 작성했다. `roadmap: 3`, `phase: 3`, `step: 5`로 등록했으며 AST 집계는 Phase 3 100건, 전체 3,698건이다. Editor 8개 어셈블리·531개 소스와 Android 플레이어 기호의 관련 4개 어셈블리·299개 소스에서 C# 정적 분석 오류·경고가 없었다. 프로젝트 구조·아키텍처·저장 정책·등록 검사도 통과했다. [W6/W7 회귀 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveCreateVerificationTests.cs) · [등록 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json)
- Step 5-4를 완료했으며 필요한 수동 작업은 없다. 실제 EditMode 테스트 실행과 Android 기기 검증은 후속 단계에서 확인한다. 다음은 Step 5-5의 통합 회귀 등록과 정적 검증이다.

### Step 5-5 결과 (2026-12-21)

|검사 범위|등록된 테스트 모음과 단언|메서드·예정 사례|
|---|---|---:|
|빈 슬롯 입장과 W4|[AndroidSaveCreateAdmissionTests](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveCreateAdmissionTests.cs)의 늦은 C/B·복구 증거 출현, 임시본 변경, 다른 소유 슬롯과 디렉터리 교체. 명시 승인·승인 뒤 C/B 출현은 기존 [SessionNewGameTests](../../../../../Assets/MorakMorak/Tests/EditMode/SessionNewGameTests.cs)에서 다룬다.|4·12|
|W5 이름 변경|[AndroidSaveCreateRenameTests](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveCreateRenameTests.cs)의 기존 C 충돌, 연산 미지원, 응답 소실, 변경 후 동기화 실패. `AtomicCreate`를 제공하는 경로에서 C 부재 수리의 진입 거부도 단언한다.|3·10|
|W5 하드링크|[AndroidSaveCreateHardLinkTests](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveCreateHardLinkTests.cs)의 경로 지원, 기존 C 충돌, 동일 파일 확인, T 제거 전후 동기화, 후속 호출 중단과 예산 부족.|4·14|
|W6 재읽기와 W7 보존|[AndroidSaveCreateVerificationTests](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveCreateVerificationTests.cs)의 두 방식 결과 전달, 최종 역할 및 C 바이트·버전 불일치, 응답 소실·잔여 T 보존, W7 해제 진단 분리.|3·14|

위 네 모음의 14개 메서드·50개 예정 사례를 `roadmap: 3`, `phase: 3`, `step: 5`로 대조했다. 기준 커밋의 Roadmap 03 등록 64개와 Step 4의 등록 2개·50건을 포함해 현재 Roadmap 03 등록은 70개다. Roadmap 03 Phase 3은 100건이며 전체는 1,417개 메서드·3,698건이다. 실제 발견·실행 필드는 미확인 상태다. [등록 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json) · [AST 등록 검사](../../../../../Tools/Validation/Test-Phase02Contracts.ps1)

기준 커밋에서 Windows 어댑터, 기존 Windows 파일 게시 테스트, 제품 부트스트랩, 어셈블리 정의·참조, 패키지 manifest·lock 및 PlayerSettings가 일치한다. Windows 생성·회전·수리 인수와 보장은 기존 대역 회귀로 대조했다. 기본 Editor와 Android 대상 Editor 각각 8개 어셈블리·531개 소스, Windows 및 Android 플레이어 기호 각각 저장 관련 4개 어셈블리·299개 소스에서 C# 정적 분석 오류·경고가 0건이었다. Bionic 분기는 Android 플레이어 기호에서만 활성화됐다. 프로젝트 구조·아키텍처·저장 정책·오프라인 정책·Android 준비 및 등록 검사를 통과했다. [Windows 기존 어댑터](../../../../../Assets/MorakMorak/Runtime/Infrastructure/WindowsProgressSavePublication.cs) · [Windows 호출 대역 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ContextualProgressSavePublicationTests.cs) · [검증 도구](../../../../../Tools/Validation/README.md)

**Step 6 정상 회전 인계.** 직전 C의 정확한 바이트와 버전을 작업 소유 사본으로 확인한 뒤 새 C를 게시하고 그 사본을 B로 게시한다. 기존 B에 대한 기대 상태와 B가 부재한 경우의 덮어쓰기 금지, 각 이름 변경 사이의 동기화와 중단 시 파일 보존을 함께 검증한다. 정상 회전이 구현되고 대상 경로에서 필요한 연산이 확인될 때 `AtomicReplaceWithBackup`을 제공한다. 최종 C/B 확인과 결과 기록은 공통 W6/W7 경로를 사용한다. [정상 회전 설계](#step-2-4-결과-2026-12-21) · [동기화 설계](#step-2-6-결과-2026-12-21)

Step 5-5와 상위 Step 5를 완료했다. 이번 실행 단위에 필요한 수동 작업은 없다. 실제 EditMode 테스트 실행은 후속 Unity 검증에서 확인하고, 제품 부트스트랩 연결은 Step 9, 실제 Android 파일시스템과 중단 후 결과는 기기 실증에서 확인한다.

## Step 6 실행 단위

정상 회전은 직전 C를 사본으로 보존하고, 새 C를 게시한 뒤, 그 사본을 B로 게시한다. 두 게시 사이에 중단되면 새 C와 기존 B가 함께 남을 수 있고, B가 부재한 경우에는 덮어쓰기 금지와 별도의 동기화 순서가 필요하다. 각 변경을 시작하는 조건과 중단 시 남는 파일을 따로 검증할 수 있도록 여덟 단위로 나눈다. 각 구현 단위에 해당 경계의 회귀를 작성하고 마지막 단위에서 경로별 지원과 전체 흐름을 대조한다. [정상 회전 설계](#step-2-4-결과-2026-12-21) · [동기화 순서](#step-2-6-결과-2026-12-21) · [중단 후 판정](#step-2-7-결과-2026-12-21) · [Step 5 구현 인계](#step-5-5-결과-2026-12-21)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|6-1 회전 입장과 사본 역할|5|쓰기 보류가 없는 `ReadReady`부터 W4까지의 정상 회전 검사를 대조한다. 소유 슬롯·작업·lease, 검증된 직전 C, 기존 B의 기대 버전 또는 부재, 봉인한 T를 같은 게시 요청에 연결한다. 회전용 사본의 이름·역할·작업 소유 판정을 추가하고 기존 게시 이력 계약을 대조한다.|기대 상태, 소유 또는 lease가 달라지거나 미해결 증거가 있으면 회전을 거부한다. 사본은 일반 게시 후보 T나 수리 증거 Q의 역할로 분류되지 않는다. [구현 및 확인 결과](#step-6-1-결과-2026-12-21)|완료 (2026-12-21)|
|6-2 직전 현재본 사본 준비|6-1|같은 슬롯 디렉터리에 직전 C의 정확한 원본 바이트를 작업별 사본으로 `CreateNew`한다. 파일 동기화·닫기·재읽기 후 사본의 버전과 바이트를 검증하고, 요청에 필요한 기존 게시 이력과 함께 이름 변경 전에 동기화한다. 사본 작성·재읽기와 이후 W6 확인 비용을 같은 I/O 예산에 반영한다.|재직렬화 없이 원본과 일치하며 기존 이름을 덮어쓰지 않는다. 이름 충돌, 쓰기·동기화·닫기·재읽기 실패, 예산 부족에서 C/B를 변경하지 않고 남은 증거를 보존한다. [구현 및 확인 결과](#step-6-2-결과-2026-12-21)|완료 (2026-12-21)|
|6-3 새 현재본 교체와 동기화|6-2|사본의 소유·버전과 C/B/T 기대 상태를 다시 확인한 뒤 열린 같은 디렉터리에서 T를 C로 교체한다. 새 C의 봉인 버전, T 부재, 필수 동기화의 성공을 후속 B 게시 조건으로 연결한다.|C 교체 전 충돌은 변경 호출을 차단한다. C 교체의 효과나 동기화가 불명확하면 B 게시 호출은 0회이며 기존 B와 사본을 보존한다. [구현 및 확인 결과](#step-6-3-결과-2026-12-21)|완료 (2026-12-21)|
|6-4 기존 백업 교체|6-3|B가 존재하는 분기에서 새 C·T 부재, 직전 C 사본의 소유·버전, 기존 B의 기대 버전을 다시 확인한다. 사본으로 B를 교체하고 해당 이름 변경을 동기화한다.|정상 경로에서는 B가 직전 C의 정확한 바이트·버전이 된다. 기존 B가 바뀌었거나 후속 호출 결과가 불명확하면 발견한 파일을 보존하고 전체 회전 확정을 보류한다. [구현 및 확인 결과](#step-6-4-결과-2026-12-21)|완료 (2026-12-21)|
|6-5 백업 부재 시 덮어쓰기 없는 게시|6-3|B가 부재한 분기에 Step 5의 덮어쓰기 없는 이름 변경과, 경로 지원이 확인된 하드링크 대안을 적용한다. 링크 방식은 B와 사본의 동일성을 확인해 B 이름을 동기화한 뒤 사본 이름만 제거하고 다시 동기화한다.|검사 뒤 B가 출현하면 보존한다. 링크 후 동일성 확인·이름 제거·필수 동기화가 실패하면 남은 이름을 보존하고 다른 방식으로 다시 호출하지 않는다. [구현 및 확인 결과](#step-6-5-결과-2026-12-21)|완료 (2026-12-21)|
|6-6 W6 재읽기와 W7 결과 기록|6-4, 6-5|두 B 분기를 공통 W6/W7에 연결한다. 활성 lease에서 새 C와 봉인한 T, 새 B와 W4에서 읽은 직전 C의 바이트·버전, 잔여 사본·T·Q 부재 및 요청한 게시 근거를 확인한다.|최종 역할·내용에 불일치가 있으면 확정을 보류한다. W6 성공은 `WriteConfirmed`로 기록하며 W7 lease 해제 진단은 별도로 남긴다. [구현 및 확인 결과](#step-6-6-결과-2026-12-21)|완료 (2026-12-21)|
|6-7 중단 결과 보존과 재관측|6-6|사본 준비 중, C 교체 전후, B 교체나 링크의 효과가 불명확한 상태를 기존 재관측·쓰기 보류 경로에 연결한다. 새 C와 기존 B, B와 같은 회전 사본, 미확인 C/B 관계의 회귀를 작성한다.|W5에서 변경 영향이 불명확하거나 일부만 적용된 경우 전체 결과를 `OutcomeUnknown`으로 보류한다. 사본과 기존 증거를 자동 게시·롤백·삭제하지 않으며 재관측에서 파일과 원 작업의 대응이 확인되기 전에는 회전을 확정하지 않는다. [구현 및 확인 결과](#step-6-7-결과-2026-12-21)|완료 (2026-12-21)|
|6-8 회전 지원 연결과 통합 정적 검증|6-7|완성한 회전 모드를 Android 어댑터에 연결하고 실제 경로에 필요한 연산과 동기화 지원을 확인한다. 기존 B의 존재·부재를 포함한 전체 회귀를 대조하고 새 테스트 모음을 `roadmap: 3`, `phase: 3`, `step: 6`으로 등록한다.|구현과 경로 지원을 모두 확인한 경우에 회전 보장을 제공한다. 신규 생성·Windows 게시 계약과 등록 집계를 정적으로 대조한다. 명시 수리, 정산 근거의 제품 연결, 부트스트랩 연결 및 실제 Unity·기기 검증은 계획의 후속 단계에서 수행한다. [구현 및 확인 결과](#step-6-8-결과-2026-12-21)|완료 (2026-12-21)|

### Step 6-1 결과 (2026-12-21)

- 정상 회전은 쓰기 보류가 없는 `ReadReady`에 입장한다. 준비·W4가 같은 작업과 lease, 직전 C·기존 B의 기대 버전 또는 B 부재, 봉인한 T의 버전·바이트를 대조하고, 관측 이후 게시 이력이 달라지면 보류한다. Android 문맥의 마지막 검사에는 작업 소유 슬롯, 활성 lease, C/B/T 및 요청이 요구한 `publication-v1`의 재확인을 연결했다. [회전 쓰기 준비](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.cs) · [W4 입장](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Prepublication.cs) · [게시 직전 검사](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs)
- 회전용 사본의 식별자는 `StorageFileId.RotationCopy(operationId)`이며 같은 슬롯에서 `progress.<작업 ID>.rotation-copy`로 관측된다. 게시 요청이 이름을 작업에 묶고, 작업 ID가 같아도 입장 시 이미 존재하는 사본은 미해결 증거로 보류한다. 관측은 사본을 복원 후보로 읽어 채택하지 않으며 W4와 저장소는 잔여 사본이 있을 때 쓰기를 차단한다. 사본의 실제 생성과 lease에 생성 결과를 묶는 검증은 6-2에서 적용한다. [파일 역할 계약](../../../../../Assets/MorakMorak/Runtime/Contracts/StorageFileState.cs) · [게시 요청](../../../../../Assets/MorakMorak/Runtime/Contracts/StoragePublishRequest.cs) · [안정 관측](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveStorageObserver.cs)
- 등록한 회귀 13건은 B 존재·부재의 정상 입장, 같은 작업과 다른 작업의 잔여 사본, W4 이후 C/B/T와 게시 이력 변경, C/B가 없는 슬롯의 사본을 다룬다. AST 집계는 Roadmap03 Phase 3 113건, 전체 3,711건이다. Editor 8개 어셈블리·532개 소스와 Android 플레이어 기호의 관련 4개 어셈블리·299개 소스에서 C# 정적 분석 오류·경고 0건이었다. 프로젝트 구조·아키텍처·저장 정책·등록 검사도 통과했다. [회귀 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationAdmissionTests.cs) · [등록 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json)
- Step 6-1을 완료했으며 수동 작업은 없다. 실제 EditMode 실행은 후속 검증에 남긴다. 다음은 Step 6-2의 직전 현재본 사본 준비다.

### Step 6-2 결과 (2026-12-21)

- 게시 직전 검사를 통과한 활성 작업에서 확인한 직전 C의 바이트로 같은 슬롯의 작업별 회전 사본을 `CreateNew`한다. 파일 동기화·닫기 뒤 재읽어 원본 버전과 바이트를 대조한다. 사본 준비는 해당 lease의 동기 게시 호출 안에서 한 번만 가능하다. 쓰기와 재읽기, 네이티브 파일 확인, W6에 필요한 비용을 같은 I/O 예산으로 검사한다. 충돌과 준비 실패는 C/B 변경 전에 거절하며 이미 남은 파일은 보존한다. [게시와 사본 준비](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs) · [공통 파일 기록](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Lease.cs)
- Android 회전 경계는 준비한 사본의 버전·파일 역할과 슬롯 동일성을 확인하고 디렉터리를 동기화한다. 이 동기화에 사본과 요청이 보존한 게시 이력의 이름이 포함된다. 확인이나 동기화가 실패하면 회전 모드를 호출하지 않는다. 새 C 교체는 6-3, 제품 어댑터의 회전 보장 연결은 6-8에서 수행한다. [Android 회전 준비 경계](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs)
- 원본 바이트의 보존, 게시 이력, 이름 충돌, 부분 쓰기, flush·닫기 실패, 재읽기 바이트 불일치, 예산 부족, 이름 동기화 순서의 회귀 예정 사례 10건을 등록했다. AST 집계는 Roadmap03 Phase 3 123건, 전체 3,721건이다. Editor 8개 어셈블리·533개 소스와 Android 플레이어 기호의 관련 4개 어셈블리·299개 소스에서 C# 정적 분석 오류·경고 0건이었다. 프로젝트 구조·아키텍처·저장 정책·등록 검사도 통과했다. [사본 회귀 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationCopyTests.cs) · [등록 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json)
- Step 6-2를 완료했으며 필요한 수동 작업은 없다. 실제 EditMode 실행과 Android 기기 검증은 후속 단계에서 확인한다. 다음은 Step 6-3의 새 현재본 교체와 동기화다.

### Step 6-3 결과 (2026-12-21)

- 회전용 사본을 준비하고 디렉터리를 동기화한 뒤 활성 lease 아래 C/B/T와 사본의 기대 버전·부재를 다시 확인한다. 열린 슬롯과 현재 슬롯 경로의 동일성, 각 파일의 종류와 마운트를 대조한 다음 같은 디렉터리에서 `renameat(T, C)`를 한 번 호출한다. 이 확인과 교체 뒤 재읽기 비용을 W6과 같은 I/O 예산에 반영한다. [저장소 검사](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs) · [Android 현재본 교체](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs)
- C 교체 뒤 디렉터리 동기화, 새 C와 원래 T의 파일 동일성, 봉인한 T 버전, T 이름의 부재를 확인한 경우에만 백업 단계에 진입한다. 교체 전 불일치는 변경 호출 없이 거절한다. 교체 응답이 불명확하거나 변경 후 동기화·검증에 실패하면 `OutcomeUnknown`으로 보류하고 B와 사본에 대한 후속 변경을 차단한다. B 게시의 두 분기는 6-4와 6-5에서 구현하며 Android 플레이어의 회전 보장은 6-8에서 연결한다. [Android 어댑터 순서](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs)
- 새 회귀 모음 8건과 기존 사본 회귀의 늦은 사본 변경 사례 1건을 추가했다. 교체 전 버전·역할 충돌, 교체 응답 소실, 동기화 실패, 새 C 동일성·버전 불일치, 잔여 T와 후속 호출 차단을 다룬다. AST 집계에서 Roadmap03 Phase 3 132건, 전체 3,730건을 확인했다. Editor 8개 어셈블리·534개 소스와 Android 플레이어 기호의 관련 4개 어셈블리·299개 소스에서 C# 정적 분석 오류·경고가 0건이었다. 프로젝트 구조·아키텍처·저장 정책·등록 검사도 통과했다. [현재본 교체 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationCurrentTests.cs) · [사본 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationCopyTests.cs)
- Step 6-3을 완료했으며 필요한 수동 작업은 없다. 실제 EditMode 실행 및 Android 기기 검증은 후속 단계에 남긴다. 다음은 Step 6-4의 기존 백업 교체다.

### Step 6-4 결과 (2026-12-21)

- 새 C의 교체와 동기화가 확인되고 요청에서 기존 B가 존재할 때 백업 교체에 진입한다. 같은 lease에서 새 C의 봉인 버전, T 부재, 기존 B의 기대 버전과 검증한 작업 소유 사본을 다시 확인한다. 검사와 백업 재읽기 비용은 C 교체 전에 W6 예산과 함께 확보한다. [저장소의 백업 교체 검사와 예산](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs)
- 열린 같은 슬롯 디렉터리에서 사본을 B로 한 번 이름 변경하고 디렉터리를 동기화한다. B가 바이트 검증을 마친 사본과 같은 파일인지, 사본 이름이 사라졌는지, B의 버전이 직전 C와 일치하는지 확인한 뒤 게시 완료를 반환한다. B 변경 전 버전 충돌이면 발견한 B와 사본을 보존한다. 응답 소실, 교체 후 동기화·재읽기 실패, 또는 이미 C가 바뀐 상태에서 B 교체가 거절되면 전체 결과를 `OutcomeUnknown`으로 넘긴다. [Android 백업 교체 경로](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs)
- 백업 분기 대역 9건과 저장소 버전·원본 바이트 회귀 3건을 추가했다. 정적 등록은 Roadmap03 Phase 3 144건, 전체 3,742건이다. Editor 8개 어셈블리·535개 소스와 Android 플레이어 기호의 관련 4개 어셈블리·299개 소스에서 C# 오류·경고 0건이었다. 프로젝트 구조·아키텍처·저장 정책·등록 검사도 통과했다. [백업 교체 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationBackupTests.cs) · [사본 및 바이트 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationCopyTests.cs)
- Step 6-4를 완료했으며 수동 작업은 없다. 실제 EditMode와 기기 검증은 후속 단계에서 확인한다. 다음은 Step 6-5의 백업 부재 시 덮어쓰기 없는 게시다.

### Step 6-5 결과 (2026-12-21)

- B 부재 분기는 C 교체 전 경로 검사에서 덮어쓰기 없는 이름 변경을 우선 선택한다. 이름 변경 미지원이 확인됐고 링크·이름 제거가 지원되는 경우에 하드링크를 선택한다. 지원을 확인할 수 없으면 C 교체 전에 보류한다. 새 C의 교체와 동기화를 확인한 뒤 활성 lease에서 B 부재와 사본의 소유·버전을 대조하고 선택한 방식으로 B를 게시한다. [Android 경로 판정](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs) · [저장소의 확인과 예산](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs)
- 하드링크는 사본과 B의 동일성을 확인해 B 이름을 동기화하고, 동일성을 한 번 더 확인한 뒤 사본 이름만 제거한다. 마지막 동기화 뒤 B가 직전 C의 사본과 동일하고 사본 이름이 사라졌는지 재확인한다. B가 뒤늦게 나타나면 발견한 B와 사본을 보존한다. 교체 호출이나 링크 동일성·이름 제거·동기화의 결과가 불명확하면 남은 파일을 보존하고, 다음 호출과 다른 방식으로의 재시도를 중단해 전체 회전을 `OutcomeUnknown`으로 넘긴다. [백업 게시 실행](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs)
- 새 대역 회귀 11건과 저장소 회귀 2건을 추가했다. AST 집계는 Roadmap03 Phase 3 157건, 전체 3,755건이다. Editor 8개 어셈블리·536개 소스와 Android 플레이어 기호의 관련 4개 어셈블리·299개 소스에서 C# 오류·경고 0건이었다. 프로젝트 구조·아키텍처·저장 정책·등록 검사도 통과했다. [백업 부재 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationNewBackupTests.cs) · [저장소 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationCopyTests.cs)
- Step 6-5를 완료했으며 필요한 수동 작업은 없다. 실제 EditMode 실행 및 기기 검증은 후속 단계에서 확인한다. 다음은 Step 6-6의 W6 재읽기와 W7 결과 기록이다.

### Step 6-6 결과 (2026-12-21)

- 기존 B 교체와 B가 없는 경우의 이름 변경·하드링크 게시가 공통 W6/W7로 이어진다. W6는 새 C를 봉인한 T와, 새 B를 W4의 직전 C와 바이트·버전 단위로 비교한다. 후보 검증 뒤 활성 lease에서 C/B, 디렉터리 역할 및 요청한 게시 이력을 다시 확인한다. 잔여 회전 사본·T·Q, 게시 이력의 누락·중복·내용 불일치, 예산 부족 등으로 파일을 확정할 수 없으면 `OutcomeUnknown`으로 보류한다. W5는 두 차례 확인에 드는 비용을 파일 게시 전에 계산한다. [W6 재읽기](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Verification.cs) · [저장소 예산](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs)
- W6가 성공하면 W7에서 `WriteConfirmed`를 기록한다. lease 해제 실패 시 파일 확정은 유지되고 해제 진단과 `UnresolvedEvidence`가 기록된다. Android W6/W7 예정 사례 15건, 요청 이력 예정 사례 5건, 예산 예정 사례 2건을 작성했다. AST 집계는 Phase 3 172건, 전체 3,777건이다. [W7 확정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Finalization.cs) · [Android 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationVerificationTests.cs) · [게시 이력 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineWritePublicationTests.cs) · [예산 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveFilePublicationTests.cs)
- Editor 8개 어셈블리·537개 소스와 Android 플레이어 기호의 관련 4개 어셈블리·299개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 정책·등록 검사도 통과했다. Step 6-6에 필요한 수동 작업은 없다. Unity 빌드, EditMode 테스트 실행, 기기 검증은 미실행 상태다. 다음은 Step 6-7의 중단 결과 보존과 재관측이다.

### Step 6-7 결과 (2026-12-21)

- 회전 사본 준비가 시작됐거나 게시 이력을 남긴 뒤 C 교체 전에 거절된 경우, 해당 작업의 T를 자동 삭제할 권한을 복구하지 않는다. C/B에 대한 무변경이 확인된 거절은 `NotApplied`와 미해결 증거로 기록한다. C 교체나 B 교체·링크의 적용 여부가 불확실하면 `OutcomeUnknown`으로 보류하고 재호출, 롤백, 자동 정리를 차단한다. [저장소 게시 경계](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs) · [공통 게시 판정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Publication.cs)
- 재관측은 별도 작업과 lease에서 C/B의 정확한 버전·바이트·계보, 잔여 사본·T·Q의 부재, 원 작업의 게시 이력을 대조한다. W5 진입 시 디렉터리 동기화 보장을 제공한 회전 경로는 최종 이름 변경의 동기화 근거까지 확인해야 새 C/B를 확정한다. 디렉터리 동기화가 불명확하거나 재관측 중 파일이 달라지면 쓰기 보류를 유지한다. 기존 C/B가 남은 경우에도 새 게시 이력이 남아 있으면 보류한다. [원 작업 재확인](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Reconciliation.cs) · [관측 안정성](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveStorageObserver.cs)
- Android 중단·재관측 예정 사례 15건과 공통 게시 이력 예정 사례 3건을 추가했다. AST 집계는 Roadmap03 Phase 3 187건, 전체 3,795건이다. Editor 8개 어셈블리·537개 소스와 Android 플레이어 기호의 관련 4개 어셈블리·299개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 정책·등록 검사도 통과했다. [Android 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationVerificationTests.cs) · [이력 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineWriteReconciliationTests.cs)
- Step 6-7에 필요한 수동 작업은 없다. Unity 빌드, EditMode 테스트 실행과 Android 기기에서의 중단·내구성 검증은 미실행 상태다. 다음은 Step 6-8의 회전 지원 연결과 통합 정적 검증이다.

### Step 6-8 결과 (2026-12-21)

- Android 플레이어용 팩터리가 만드는 기본 어댑터에 `Rotate`를 연결했다. 저장 경로의 접근과 디렉터리 동기화, 같은 마운트의 검사용 디렉터리에서 검증한 이름 교체, B가 없을 때 쓸 덮어쓰기 없는 이름 변경 또는 하드링크·이름 제거가 함께 지원될 때 `AtomicReplaceWithBackup`을 제공한다. 게시 직전 경로를 다시 검사하고 지원이 사라지면 회전 사본 준비와 C/B 교체 전에 거절한다. B가 이미 있는 경우에도 두 분기를 모두 제공할 수 있는 경로에서 회전 보장을 노출한다. [기본 Android 어댑터](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs) · [경로 검사](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePathProbe.cs)
- 경로 지원 조건과 게시 직전 지원 상실의 예정 사례 13건을 추가했다. 기존 B 교체, B 부재 시 이름 변경·하드링크, W6/W7 및 중단 후 재관측 사례가 기본 어댑터를 사용한다. 신규 생성은 기존의 덮어쓰기 금지와 호출별 관측 보장을 대조했다. Windows의 신규·회전·수리 호출 인수와 보장은 기존 회귀에 대조했고 Windows 어댑터 및 제품 부트스트랩은 기준 커밋과 일치했다. [경로 지원 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationCapabilityTests.cs) · [W6/W7 및 재관측 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationVerificationTests.cs) · [Windows 게시 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ContextualProgressSavePublicationTests.cs)
- Step 6은 `roadmap: 3`, `phase: 3`, `step: 6`으로 등록된 7개 모음, 17개 메서드, 100개 예정 사례를 대조했다. Phase 3은 200건, 전체는 1,437개 메서드와 3,808건이다. 기본 Editor와 Android 대상 Editor 각각 8개 어셈블리·538개 소스, Windows와 Android 플레이어 기호 각각 저장 관련 4개 어셈블리·299개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 및 오프라인 정책·Android 준비·등록 검사도 통과했다. [등록 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json) · [검증 도구](../../../../../Tools/Validation/README.md)
- Step 6-8과 상위 Step 6을 완료했다. 이번 단계에 필요한 수동 작업은 없다. Unity 빌드와 EditMode 테스트 실행, 실제 Android 저장 경로 및 중단 내구성은 후속 검증으로 남긴다. 제품 부트스트랩 연결은 Step 9 범위이며 다음은 Step 7 명시 수리다.

## Step 7 실행 단위

2026-12-22에 Step 7을 여덟 실행 단위로 나눴다. 공통 작성기에는 명시 선택 입장과 Q/T 준비, 게시 후 검증이 있고, Android 어댑터의 기본 구현은 신규 생성과 회전을 제공한다. C가 없으면 기존 B를 유지한 채 C를 덮어쓰기 없이 생성하고, 손상 C가 있으면 그 원본을 Q에 보존한 뒤 C 이름만 교체해야 한다. 두 분기의 준비물과 실패 시 남는 파일이 다르다. 파일 확정과 재관측, 제품의 별도 수리 확인은 각각 독립된 경계에서 검증한다. [명시 수리 설계](#step-2-5-결과-2026-12-21) · [동기화 설계](#step-2-6-결과-2026-12-21) · [중단 후 판정](#step-2-7-결과-2026-12-21) · [기존 수리 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveRepairTests.cs)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|7-1 명시 수리 입장과 선택 근거|6|명시 선택한 `BackupReady`, 또는 동일 소유·직계 후속 세대로 검증된 `SuccessorReady`를 공통 수리 요청에 연결한다. 소유 슬롯, 선택한 후보, C의 확인된 부재 또는 손상 버전, 검증된 B의 버전을 새 쓰기 작업과 lease에 묶는다.|백업 제안만 남은 상태, 다른 소유·버전·세대, 선택 후 상태 변경, 필요한 보장 부족에서 수리 입장을 거절한다. 기존 세션 복원 선택은 별도 파일 수리 승인을 발급하지 않는다. [구현 및 확인 결과](#step-7-1-결과-2026-12-22)|완료 (2026-12-22)|
|7-2 Q/T 준비와 게시 직전 검사|7-1|손상 C는 정확한 원본 바이트로 작업별 Q를 작성하고 flush·닫기·재읽기를 확인한 뒤 T를 준비한다. C 부재 분기는 Q가 없어야 한다. 두 분기 모두 T를 봉인하고 W4와 W5의 이름 변경 직전에 lease와 C/B/T/Q의 기대 상태·작업 소유, 보존할 기존 게시 이력과 I/O 예산을 대조한다.|Q의 쓰기·flush·닫기·재읽기 실패 또는 예산 부족 시 C/B를 건드리지 않고 남은 Q를 보존한다. 기대 파일이나 소유가 바뀌면 이름 변경을 차단한다. [구현 및 확인 결과](#step-7-2-결과-2026-12-22)|완료 (2026-12-22)|
|7-3 현재본 부재 수리|7-2|Android의 수리 요청에서 검증된 B를 보존하고, T를 C에 덮어쓰기 없는 이름 변경 또는 지원이 확인된 하드링크 방식으로 게시한다. 하드링크는 C 이름 동기화, 동일성 재검사, 작업 소유 T 이름 제거 및 재동기화 순서로 연결한다.|C가 뒤늦게 나타나면 보존한다. 성공 시 C와 기존 B가 남고 T/Q는 부재다. 응답 불명이나 링크 후 동기화·제거 실패에서는 남은 증거를 보존하고 다른 방식으로 다시 호출하지 않는다. [구현 및 확인 결과](#step-7-3-결과-2026-12-22)|완료 (2026-12-22)|
|7-4 손상 현재본 교체|7-2|같은 슬롯에서 검증한 Q와 T의 이름을 동기화한 뒤 T로 C 이름만 원자 교체한다. 교체 전 손상 C와 B/Q의 기대 버전 및 파일 역할을 확인하고 교체 후 디렉터리를 동기화한다.|성공 시 B와 Q의 원본 바이트·버전이 유지되고 T는 부재다. B 교체·삭제 호출이 없어야 한다. 교체 전 불일치는 변경을 차단하고 교체 후 결과나 동기화가 불명확하면 보류한다. [구현 및 확인 결과](#step-7-4-결과-2026-12-22)|완료 (2026-12-22)|
|7-5 공통 W6 재읽기와 W7 기록|7-3, 7-4|활성 lease에서 새 C를 봉인한 후보와, 기존 B를 수리 전 관측값과 비교한다. 손상 분기의 Q는 손상 C 원본과 비교하고 부재 분기는 Q 부재를 확인한다. T·예상하지 않은 역할과 기존 게시 이력도 대조한다.|파일 역할·바이트·버전이 일치할 때만 `WriteConfirmed`를 기록한다. W7의 lease 해제 진단은 파일 확정과 별도로 기록하며 Q를 자동 삭제하지 않는다. [구현 및 확인 결과](#step-7-5-결과-2026-12-22)|완료 (2026-12-22)|
|7-6 중단 결과 보존과 재관측|7-5|Q 준비 중, 게시 전후, 하드링크 뒤, 동기화 또는 응답 소실에서 남은 C/B/T/Q를 기존 재관측 경로에 연결한다. 원 작업의 선택·기대 상태·확인된 동기화 근거와 재관측 결과를 비교한다.|적용 결과나 파일 관계가 불명확하면 `OutcomeUnknown` 또는 증거 보류를 유지한다. 잔여 Q/T, 확인되지 않은 계보 또는 정산 근거가 있을 때 자동 재게시·삭제·쓰기 재개·재지급을 차단한다. [구현 및 확인 결과](#step-7-6-결과-2026-12-22)|완료 (2026-12-22)|
|7-7 제품의 별도 수리 확인|7-6|제품의 ‘이전 저장 복원’과 별개로 수리 승인을 받는 호출 경계를 연결한다. 선택한 슬롯·버전을 유지하고, 복원 작업을 종료한 뒤 같은 슬롯의 쓰기 작업으로 명시 수리를 요청한다.|복원만 했을 때 파일 게시가 없어야 한다. 오래되거나 반복된 승인, 선택 후 파일 변화, 수리 실패에서 다시 선택하거나 보류한다. 수리 확정과 세션 채택·쓰기 재개 판단을 각각 확인한다. [구현 및 확인 결과](#step-7-7-결과-2026-12-22)|완료 (2026-12-22)|
|7-8 Android 수리 지원 연결과 통합 정적 검증|7-7|두 수리 분기를 기본 Android 어댑터에 연결하고 대상 경로에서 필요한 이름 변경·동기화 보장을 점검한다. 신규 생성·정상 회전·Windows 게시 계약을 대조하고 수리 회귀를 `roadmap: 3`, `phase: 3`, `step: 7`로 등록한다.|수리 분기별 구현과 경로 지원이 확인될 때만 게시를 허용한다. 신규 생성 보장만으로 미지원 수리가 시작되지 않아야 한다. 예정 사례와 정적 검사 결과를 기록하고 실제 Unity·기기 검증은 Step 11·19 등 계획된 단계에 인계한다. [구현 및 확인 결과](#step-7-8-결과-2026-12-22)|완료 (2026-12-22)|

Step 7-3과 7-4는 7-2를 마친 뒤 각각 구현과 회귀를 완료할 수 있다. 정산 게시 근거의 제품 연동은 Step 8, Android 제품의 플랫폼별 어댑터 선택은 Step 9에서 수행한다. 제품 수리 확인에 Scene 연결이 필요한 경우 해당 단위에서 사용자 편집 절차를 안내한다.

### Step 7-1 결과 (2026-12-22)

- 공통 작성기는 명시 선택한 백업 또는 검증된 직계 후속본과 관측에 포함된 검증된 B를 대조한다. 복원 관측과 다른 작업 ID를 가진 활성 쓰기 요청만 허용하고, 새 lease에서 소유 슬롯과 C/B의 버전·바이트를 다시 확인한다. C 부재는 `AtomicCreate`, 손상 C 교체는 `AtomicRepairPreservingBackup`을 요구한다. 입장을 통과하면 선택 원본의 정확한 바이트를 수리 후보로 전달한다. 세션 복원과 별도 수리 승인의 제품 연결은 Step 7-7에 인계한다. [공통 수리 입장](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.cs) · [후속본 선택](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressRestore.OfflineSuccessor.cs)
- 새 쓰기 lease, 작업 ID 재사용, 다른 소유·세대, 비활성 작업, 필수 보장 부족과 선택 뒤 C 출현을 다루는 예정 사례 9건을 등록했다. 기존 수리와 후속본 회귀를 새 작업 경계에 맞추고, 제품의 백업 선택이 파일 수정 없이 세션을 복원하는 경로를 정적으로 대조했다. AST 집계는 Phase 3 209건, 전체 3,817건이다. [수리 입장 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveRepairAdmissionTests.cs) · [후속본 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineBackupRecoveryTests.cs) · [제품 복원 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductStartupTests.cs)
- Editor 8개 어셈블리·539개 소스와 Android 플레이어 기호의 저장 관련 4개 어셈블리·299개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 정책·등록 검사도 통과했다. 이번 단계에 필요한 수동 작업은 없다. Unity 빌드, EditMode 테스트 실행 및 기기 검증은 미실행 상태다. 다음은 Step 7-2의 Q/T 준비와 게시 직전 검사다.

### Step 7-2 결과 (2026-12-22)

- 수리 준비를 시작할 때 활성 lease에서 선택 당시의 C/B와 게시 이력을 다시 확인한다. 손상 C는 작업별 Q로 정확히 복사하고 flush·닫기 및 바이트·버전 재읽기를 통과한 뒤에만 T를 쓴다. C가 없는 분기는 Q 부재를 확인한다. Q 또는 T 준비가 실패하면 게시를 중단하고 남은 증거를 보존한다. [수리 준비](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Staging.cs) · [공통 파일 기록](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Lease.cs)
- W4는 C/B/T/Q의 바이트·버전과 파일 역할, 기존 게시 이력 및 남은 I/O 예산을 대조한다. 저장소는 W5에서 기존 게시 이력의 목록과 내용을 확인하고, Android 어댑터의 이름 변경 직전 검사에도 수리의 활성 lease, C/B/T/Q의 기대 상태, 작업 소유 Q와 예산 확인을 연결했다. 수리 게시가 거절되면 이미 준비한 Q/T를 보존한다. [W4 확인](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Prepublication.cs) · [W5 저장소 경계](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs) · [Android 어댑터](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs)
- 준비 실패, 늦은 파일·이력 변경, 예산 부족과 Android 수리 입장 거절을 다루는 예정 사례 22건을 등록했다. AST 집계는 Phase 3 231건, 전체 3,839건이다. Editor 8개 어셈블리·540개 소스와 Android 플레이어 기호의 저장 관련 4개 어셈블리·299개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 정책·등록 검사도 통과했다. [수리 준비 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveRepairPreparationTests.cs)
- 이번 단계에 필요한 수동 작업은 없다. Unity 빌드, EditMode 테스트 실행 및 Android 기기 검증은 미실행 상태다. C 부재 수리 게시와 손상 C 교체는 Step 7-3과 7-4에서 각각 연결한다.

### Step 7-3 결과 (2026-12-22)

- Android 어댑터의 C 부재 수리 분기에서 W5의 lease·기대 파일 확인을 통과한 T를 덮어쓰기 없는 이름 변경으로 C에 게시한다. 이름 변경이 미지원으로 확인되고 링크·이름 제거가 가능한 경로에서는 하드링크를 사용한다. B를 변경하지 않으며, 하드링크에서 C 이름을 동기화한 뒤 C/T가 같은 파일이고 B가 유지됐는지 확인하고 T 이름만 제거해 다시 동기화한다. 최종적으로 C가 원래 T와 동일하고 B가 유지됐으며 T 이름이 사라졌는지 확인한다. [Android 게시 분기](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs) · [이름 변경과 하드링크](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs)
- C가 뒤늦게 나타나면 덮어쓰기를 거절한다. 경로 지원이나 확인 예산이 부족하면 이름 변경 전에 차단한다. 호출 응답이나 동기화가 불명확하거나 게시 중 파일 동일성이 달라지면 `OutcomeUnknown`과 남은 파일을 보존한다. 같은 게시에서 다른 방식으로 재시도하지 않는다. 기본 Android 어댑터의 수리 활성화는 Step 7-8에 인계한다. [현재본 부재 수리 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRepairMissingTests.cs)
- 예정 사례 21건을 등록했다. AST 집계는 Phase 3 252건, 전체 3,860건이다. Editor 8개 어셈블리·541개 소스와 Android 플레이어 기호의 저장 관련 4개 어셈블리·299개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 정책·등록 검사도 통과했다. 이번 단계에 필요한 수동 작업은 없다. Unity 빌드, EditMode 테스트 실행 및 Android 기기 검증은 미실행 상태다. 다음은 Step 7-4 손상 현재본 교체다.

### Step 7-4 결과 (2026-12-22)

- 손상 C가 있는 Android 수리에서 Q/T가 있는 슬롯 디렉터리를 먼저 동기화한다. 같은 마운트의 C/B/Q/T가 각각 독립 파일임을 확인하고, 공통 W5의 lease·기대 버전 확인 전후로 같은 파일을 가리키는지 대조한다. 경로에 이름 교체 지원과 남은 확인 예산이 있으면 `renameat(T, C)`를 한 번 호출한다. [Android 게시 분기](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs) · [교체 순서](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs)
- B와 Q에 이름 변경이나 삭제를 호출하지 않는다. C 교체 뒤 디렉터리를 다시 동기화하고 새 C가 원래 T와 같은 파일인지, B와 Q가 교체 전 파일을 가리키는지, T 이름이 사라졌는지 확인한다. 교체 전 불일치나 예산 부족은 게시를 차단한다. 교체 응답·동기화·후속 확인의 결과가 불명확하면 `OutcomeUnknown`으로 남기고 보존 증거를 유지한다. 두 수리 분기의 최종 바이트·버전 대조와 W7 기록은 Step 7-5에 인계한다. [손상 현재본 교체 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRepairOccupiedTests.cs)
- 예정 사례 24건을 등록했다. AST 집계는 Phase 3 276건, 전체 3,884건이다. Editor 8개 어셈블리·542개 소스와 Android 플레이어 기호의 저장 관련 4개 어셈블리·299개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 정책·등록 검사도 통과했다. 이번 단계에 필요한 수동 작업은 없다. Unity 빌드, EditMode 테스트 실행 및 Android 기기 검증은 미실행 상태다.

### Step 7-5 결과 (2026-12-22)

- 두 수리 분기에서 활성 lease로 새 C, 기존 B, 손상 분기의 Q를 읽어 봉인한 후보·수리 전 백업·손상 원본과 각각 바이트와 버전을 대조한다. 후보 검증 후 파일과 기존 게시 이력을 다시 읽는다. 디렉터리는 마지막에 재조회해 T와 예상하지 않은 파일의 부재, C 부재 수리의 Q 부재, 기존 게시 이력의 목록과 버전을 확인한다. 불일치할 때는 `OutcomeUnknown`을 기록하고 보존 증거를 유지한다. [공통 W6 재읽기](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Verification.cs)
- 디렉터리 동기화 보장을 제공하는 수리 경로는 W5 응답에도 실제 동기화가 관측돼야 W6에 진입한다. 저장소는 파일과 이력의 두 차례 재읽기 및 목록 조회 비용을 W5 변경 전에 확보한다. W6를 통과하면 `WriteConfirmed`를 유지하며 W7 lease 해제 실패는 별도 진단과 미해결 증거로 남긴다. Q는 보존한다. [공통 게시 결과](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Publication.cs) · [저장소 예산](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs) · [W7 기록](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Finalization.cs)
- Android 통합 예정 사례 21건과 저장소 예산 예정 사례 2건을 추가했다. AST 집계는 Phase 3 297건, 전체 3,907건이다. Editor 8개 어셈블리·543개 소스와 Android 플레이어 기호의 저장 관련 4개 어셈블리·299개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 정책·등록 검사도 통과했다. [Android W6/W7 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRepairVerificationTests.cs) · [예산 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveFilePublicationTests.cs)
- 이번 단계에 필요한 수동 작업은 없다. Unity 빌드, EditMode 테스트 실행 및 Android 기기 검증은 미실행 상태다. 다음은 Step 7-6 중단 결과 보존과 재관측이다.

### Step 7-6 결과 (2026-12-22)

- Q 준비나 C 게시가 중단되면 기존 복구·재관측 경로에서 남은 Q/T와 C/B를 읽는다. 잔여 Q/T가 있으면 확정을 보류하고, 손상 원본 보존이 필요한 수리에서 기대 Q가 사라진 경우도 보류한다. C/B의 정확한 바이트·버전이 원 작업과 일치하더라도 필수 디렉터리 동기화 또는 수리 전 게시 이력이 확인되지 않으면 쓰기 보류를 유지한다. 게시를 반복하거나 파일을 자동 정리하지 않는다. [수리 결과 재확인](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Reconciliation.cs) · [공통 복구 판정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveRecovery.cs)
- 복원한 C가 B와 같아 후속 계보를 증명할 수 없는 경우 기존 계보 보류를 유지한다. 정산 이력이 필요한 후속본은 보존된 게시 기록이 선택 후보와 직전 B의 버전을 함께 뒷받침해야 불명 결과를 해소할 수 있다. 해당 기록이 없으면 재관측 결과를 라이브 채택이나 정산 재개에 넘기지 않는다. 정산 게시 근거의 제품 연동은 Step 8에서 이어서 다룬다. [정산 후속본 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineBackupRecoveryTests.cs)
- Android 중단·보존·재관측 예정 사례 13건과 정산 후속본 사례 1건을 추가했다. AST 집계는 Phase 3 310건, 전체 3,921건이다. Editor 8개 어셈블리·544개 소스와 Android 플레이어 기호의 저장 관련 4개 어셈블리·299개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 및 오프라인 정책·등록 검사도 통과했다. [Android 중단 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRepairReconciliationTests.cs)
- 이번 단계에 필요한 수동 작업은 없다. Unity 빌드, EditMode 테스트 실행 및 Android 기기의 중단 검증은 미실행 상태다. 다음은 Step 7-7 제품의 별도 수리 확인이다.

### Step 7-7 결과 (2026-12-22)

- 제품에서 **Restore Previous Save**로 세션 복원을 마친 뒤 별도의 **Repair Current Save** 선택을 제공한다. **Keep Playing**으로 닫으면 복원한 세션과 파일 상태를 유지한다. 수리 선택은 복원한 슬롯과 백업 버전에 묶이며 한 번만 사용할 수 있다. 기존 부트스트랩 화면 코드를 사용한다. [제품 확인](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductController.Startup.cs) · [부트스트랩 화면](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs)
- 승인하면 같은 슬롯의 새 쓰기 작업과 lease에서 선택한 파일 상태를 재확인하고 공통 수리 경로를 호출한다. 취소·재사용된 승인, 선택 뒤 C/B 변경, 필요한 보장 부족은 게시 전에 차단한다. 파일 확정과 lease 해제 진단은 화면에 전달하고, 현재 세션과 쓰기 보류 상태는 유지한다. 게시 결과가 불명확한 경우 후속 쓰기를 보류하고 Q/T를 보존한다. [수리 쓰기 작업](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.Repair.cs)
- 제품 경계 회귀 예정 사례 8건을 추가했다. AST 집계는 Phase 3 318건, 전체 3,929건이다. 기본 Editor와 Android 대상 Editor 각각 8개 어셈블리·546개 소스의 C# 정적 분석에서 오류·경고 0건을 확인했다. Android 플레이어 기호의 6개 런타임 어셈블리·346개 소스에서는 오류 0건, 기준 커밋과 동일한 `ThemeAssetCatalogV2.cs`의 직렬화 필드 관련 CS0649 경고 2건을 확인했다. 프로젝트 구조·아키텍처·저장 및 오프라인 정책·등록 검사도 통과했다. [제품 수리 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductRepairTests.cs) · [기존 경고 위치](../../../../../Assets/MorakMorak/Runtime/Presentation/ThemeAssetCatalogV2.cs)
- 이번 단계에 필요한 수동 작업이나 Scene 설정은 없다. Unity 빌드, EditMode 테스트 실행 및 Android 기기 검증은 미실행 상태다. 다음은 Step 7-8 Android 수리 지원 연결과 통합 정적 검증이다.

### Step 7-8 결과 (2026-12-22)

- Android 기본 어댑터에 C 부재 수리와 손상 C 교체를 연결했다. C 부재 수리는 덮어쓰기 없는 이름 변경 또는 이름 변경 미지원이 확인된 경로의 하드링크·이름 제거가 필요하다. 손상 C 교체는 기존 C 이름을 교체하는 연산이 필요하다. 두 분기 모두 대상 경로의 디렉터리 동기화가 확인돼야 한다. 공통 작성기와 저장소는 요청한 수리 분기의 지원을 따로 질의하고, Android는 게시 직전에도 경로를 검사한다. 포트가 신규 생성 보장을 제공해도 요청한 수리의 지원이 확인되지 않으면 준비 전에 거절한다. [기본 Android 어댑터](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs) · [저장 포트의 수리 보장](../../../../../Assets/MorakMorak/Runtime/Contracts/IStoragePort.cs) · [공통 수리 입장](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.cs)
- 기본 어댑터의 수리 보장과 게시 직전 지원 상실, 제품과 저장소에서의 생성 전용 보장 차단에 관한 예정 사례 13건을 추가했다. Step 7의 8개 모음, 25개 메서드, 예정 사례 130건을 등록·대조했다. Phase 3은 331건, 전체는 1,465개 메서드·3,942건이다. 신규 생성·정상 회전·수리의 요청별 게시 보장과 Windows의 호출 인수를 기존 회귀와 대조했다. Windows 어댑터, 패키지 manifest·lock, PlayerSettings와 어셈블리 정의·참조가 기준 커밋과 일치했다. [수리 보장 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRepairCapabilityTests.cs) · [저장소와 Windows 계약 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ContextualProgressSavePublicationTests.cs) · [등록 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json)
- 기본 Editor와 Android 대상 Editor 각각 8개 어셈블리·547개 소스, Windows 플레이어 기호의 저장 관련 4개 어셈블리·300개 소스에서 C# 정적 분석 오류·경고가 없었다. Android 플레이어 기호의 6개 런타임 어셈블리·346개 소스에서는 오류 0건과 기준 커밋과 동일한 `ThemeAssetCatalogV2.cs`의 CS0649 경고 2건을 확인했다. 프로젝트 구조·아키텍처·저장 및 오프라인 정책·Android 준비·등록 검사도 통과했다. [기존 경고 위치](../../../../../Assets/MorakMorak/Runtime/Presentation/ThemeAssetCatalogV2.cs) · [검증 도구](../../../../../Tools/Validation/README.md)
- Step 7-8과 상위 Step 7을 완료했다. 이번 단계에 필요한 수동 작업이나 Scene 설정은 없다. Unity 빌드·EditMode 테스트 실행과 실제 Android 경로 검증은 Step 11·19 등 후속 검증에 인계한다. 제품에서 Android 어댑터를 선택하는 부트스트랩 연결은 Step 9 범위다. 다음은 Step 8 정산 게시 근거 연동이다.

## Step 8 실행 단위

2026-12-22에 Step 8을 일곱 실행 단위로 나눴다. 기존 저장소에는 후보 T와 기대 C/B 버전을 연결하는 `publication-v1` 기록이 있고, 공통 작성기는 W6에서 게시 파일과 근거를 대조한다. Android의 게시 전 동기화, 후속 회전 뒤 근거 보존, 재시작에서의 복원과 실제 지급 채택은 확인할 상태와 실패 결과가 서로 다르다. 각 경계에서 기존 계약을 대조하고 필요한 구현과 회귀를 확인한 뒤 마지막 단위에서 전체 흐름을 검증한다. [게시 근거 저장소](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.PublicationEvidence.cs) · [정산 중단 후 판정](#step-2-7-결과-2026-12-21) · [제품 재실행 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductRestartTests.cs)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|8-1 정산 후보와 게시 근거 요청 연결|6, 7|정산과 원장 요약 후보가 공통 회전 요청으로 넘어가는 경로를 확인한다. 재시작 이력이 필요한 후보를 식별하고, 소유 슬롯·활성 작업·봉인한 T·기대 C/B를 기존 게시 근거 계약에 연결한다.|같은 작업의 후보 바이트와 버전만 근거로 사용할 수 있다. 소유·후보·기대 버전이 달라지거나 필요한 저장 보장이 없으면 게시 입장을 거절한다. [검증 결과](#step-8-1-결과-2026-12-23)|완료 (2026-12-23)|
|8-2 Android 게시 전 근거 보존과 동기화|8-1|작업 소유 T에서 독립적인 게시 근거를 작성하고 flush·닫기·재읽기를 확인한다. 필요한 이름 변경을 Android 슬롯의 C 교체 전 디렉터리 동기화에 포함하고 같은 I/O 예산에서 소유·버전을 다시 확인한다.|근거 작성·재읽기·동기화 또는 예산 확인에 실패하면 C/B 교체를 차단한다. 남은 근거와 기존 C/B를 보존한다. [검증 결과](#step-8-2-결과-2026-12-23)|완료 (2026-12-23)|
|8-3 게시 후 파일과 근거의 공통 확인|8-2|활성 lease에서 W6의 새 C, 직전 C로 보존한 B, 요청한 게시 기록의 후보·직전 C·기존 B 버전과 내용을 대조한다. T·회전 사본 잔류와 W7 결과도 함께 확인한다.|근거 누락·변경, 파일 불일치, 미확인 동기화는 `OutcomeUnknown`으로 보류한다. 확인된 파일 결과와 lease 해제 진단을 구분하고, 파일 확인 후에만 세션 채택을 검토한다. [검증 결과](#step-8-3-결과-2026-12-23)|완료 (2026-12-23)|
|8-4 후속 정상 회전과 원장 요약의 근거 보존|8-3|정산 세대 뒤의 정상 회전과 원장 요약에서 어떤 게시 기록과 계보가 필요한지 기존 정책과 대조한다. 최초 정산 세대가 C/B에서 빠진 상태를 만들어 남은 후속 기록의 상세 영수증 또는 검증된 요약을 확인한다.|필요한 기록을 보존하고, 정리할 수 있는 기록은 검증된 후속 근거가 있는 경우에만 기존 정책에 따라 처리한다. 최초 정산 세대가 빠져도 승인 범위와 소비 위치를 확인할 수 있어야 한다. [검증 결과](#step-8-4-결과-2026-12-23)|완료 (2026-12-23)|
|8-5 제품 재시작에서 게시 근거로 복원|8-4|제품 재시작이 같은 소유 슬롯의 C/B와 게시 기록을 읽고, 저장 버전·원본 바이트·계보를 확인해 검증된 영수증과 소비 위치를 복원하도록 대조한다. 회전 및 명시 수리에서 보존한 근거도 확인한다.|정산 직후와 후속 회전 뒤 같은 세대·영수증·소비 위치를 복원한다. 기록 누락·변경·다른 소유 또는 확인되지 않은 계보에서는 복원과 쓰기·정산을 보류한다. [검증 결과](#step-8-5-결과-2026-12-23)|완료 (2026-12-23)|
|8-6 채택 전 중단과 재지급 방지|8-5|W6 이후 라이브 세션 채택 전 중단과 채택 뒤 응답 소실을 분리한다. 활성 작업이 남은 재관측과 새 세션의 복원에서 원래 정산의 영수증·승인 범위·소비 위치를 대조한다.|검증한 지급은 한 번만 채택하고 재실행이나 반복 채택에서 동일 범위를 다시 지급하지 않는다. 근거가 충분하면 승인된 잔여 범위만 이어 가며, 불명확하면 쓰기와 지급을 보류한다. [검증 결과](#step-8-6-결과-2026-12-23)|완료 (2026-12-23)|
|8-7 통합 정적 검증과 제품 연결 인계|8-6|Android 경로 대역의 게시·후속 회전·재시작을 기존 Windows 및 공통 회귀와 대조한다. 새 테스트를 `roadmap: 3`, `phase: 3`, `step: 8`로 등록하고 경계별 예정 사례와 정적 검증 결과를 집계한다.|게시 근거 보존부터 영수증·소비 위치 복원 및 재지급 차단까지 확인 범위를 기록한다. Android 제품의 플랫폼별 어댑터 선택은 Step 9에, Unity 실행 및 기기 중단·복원 실증은 계획된 후속 단계에 인계한다. [통합 검증과 Step 9 인계](#step-8-7-결과-2026-12-23)|완료 (2026-12-23)|

### Step 8-1 결과 (2026-12-23)

- 정산과 원장 요약의 봉인된 후보 모두 공통 회전 요청을 사용한다. 기존 `RequiresStartupHistory` 판정을 충족한 회전은 같은 소유 슬롯의 활성 작업과 함께 봉인된 후보 T, 회전 전 현재본 C, 직전 정상본 B의 기대 버전을 전달한다. B가 없으면 부재 상태를 전달한다. 기존 `publication-v1`의 저장과 조회는 요청의 동일한 근거를 참조한다. [오프라인 저장 진입](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.OfflineStaging.cs) · [게시 요청](../../../../../Assets/MorakMorak/Runtime/Contracts/StoragePublishRequest.cs)
- 근거 읽기를 지원하지 않는 저장 포트는 T를 쓰기 전에 준비를 거절한다. 게시 저장소는 근거가 필요한 회전에서 요청과 활성 lease가 같은 작업을 가리키는지 검사한다. 게시 준비 확인에서 T의 봉인 바이트와 회전 전 C/B의 관측 바이트를 대조한다. [준비](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.cs) · [게시 전 확인](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Prepublication.cs) · [저장소 게시 진입](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs)
- 정산·원장 요약의 근거 요청과 같은 버전으로 반환된 다른 C 바이트의 거절을 다루는 예정 사례 3건을 등록했다. Phase 3 예정 사례는 334건, 전체는 3,945건이다. Editor 8개 어셈블리·548개 소스와 Android 플레이어 기호의 저장 관련 4개 어셈블리·300개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 및 오프라인 정책·등록 검사도 통과했다. [입장 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/OfflinePublicationEvidenceAdmissionTests.cs) · [등록 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json)
- 이 실행 단위를 완료하는 데 필요한 수동 작업은 없다. Unity Editor 빌드와 Test Runner 실행은 사용자 검증으로 남는다. Step 8-2에서 근거 파일 보존과 C 교체 전 Android 디렉터리 동기화를 다룬다.

### Step 8-2 결과 (2026-12-23)

- 활성 lease가 소유한 T의 버전을 확인하고 같은 작업의 I/O 예산으로 독립적인 `publication-v1` 파일을 생성한다. 기존 파일 쓰기 경계를 재사용해 flush와 닫기를 마친 뒤 근거를 다시 읽어 T의 바이트·버전과 대조한다. 동일 후보의 근거가 이미 있으면 입장을 보류한다. 근거 생성이 시작된 뒤에는 이번 작업의 T와 남은 근거를 복구에 사용할 수 있도록 보존한다. [근거 파일 작성](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.PublicationEvidence.cs)
- Android는 근거와 직전 C 사본을 슬롯 디렉터리의 C 교체 전 동기화에 포함한다. 동기화 전후에 같은 근거 파일인지 확인하며, 교체 직전에 활성 lease·슬롯·C/B/T 버전과 근거 바이트를 다시 대조한다. 누락·교체·T와 같은 파일을 가리키는 근거·동기화 실패·I/O 예산 소진은 C/B 교체 전에 거절한다. [회전 확인](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.Publish.cs) · [Android 동기화와 파일 식별](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs)
- 정상 준비와 쓰기·flush·닫기·재읽기·충돌·동기화·예산 실패를 다루는 예정 사례 15건을 등록했다. Phase 3 예정 사례는 349건, 전체는 3,960건이다. Editor 8개 어셈블리·549개 소스와 Android 플레이어 기호의 저장 관련 4개 어셈블리·300개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 및 오프라인 정책·등록 검사도 통과했다. [회귀 사례](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSavePublicationEvidencePreparationTests.cs)
- 이 실행 단위의 별도 수동 작업이나 Scene 설정은 없다. Unity 실행과 실제 Android 파일시스템 내구성 확인은 후속 기기 검증에 인계한다. 다음은 Step 8-3 게시 후 파일과 근거의 공통 확인이다.

### Step 8-3 결과 (2026-12-23)

- 공통 W6는 활성 lease에서 새 C의 버전·바이트를 봉인한 T와, 새 B의 버전·바이트를 회전 전 C와 대조한다. 게시 근거는 요청의 후보·직전 C·기존 B 버전과 일치하는 단일 기록이어야 하며, 기록 본문도 봉인한 T와 일치해야 한다. 회전에서는 근거를 다시 읽은 뒤 마지막 C/B 읽기와 슬롯 열거를 수행한다. 이때 근거 목록 변경과 T·회전 사본 잔류를 확인하고 lease를 다시 확인한다. [공통 W6 검증](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Verification.cs)
- 준비 단계에 확인한 디렉터리 동기화 보장을 게시 시점에도 요구한다. 게시 전 보장 상실은 호출 전에 거절하고, 게시 응답에서 필수 동기화가 확인되지 않으면 `OutcomeUnknown`으로 보류한다. W6 확인을 마친 경우에만 검증된 저장본을 넘기며, W7 lease 해제 실패는 파일 결과와 별도 진단으로 기록한다. [게시 보장 판정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Publication.cs) · [W7 확정과 해제](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Finalization.cs)
- 근거를 마지막으로 읽는 동안 발생한 파일·기록 변경, 읽기와 lease 실패, 동기화 및 해제 결과를 다루는 예정 사례 13건을 등록했다. Phase 3 예정 사례는 362건, 전체는 3,973건이다. Editor 8개 어셈블리·550개 소스와 Android 플레이어 기호의 저장 관련 4개 어셈블리·300개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 및 오프라인 정책·등록 검사도 통과했다. [게시 후 검증 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/OfflinePublicationEvidenceVerificationTests.cs)
- 이 실행 단위의 별도 수동 작업이나 Scene 설정은 없다. Unity 실행과 실제 Android 기기 검증은 후속 단계에 인계한다. 다음은 Step 8-4 후속 정상 회전과 원장 요약의 근거 보존이다.

### Step 8-4 결과 (2026-12-23)

- 정상 저장은 검증한 직전 세대의 상세 영수증과 승인 구간·소비 위치를 이어받는다. 원장 요약은 승인분을 모두 소비한 연속 구간을 요약해 마지막 정리 구간과 누적 소비량·생산량을 유지한다. 같은 구간의 재승인은 `RetiredInterval`로 차단한다. [저장 정책](../../../../00_Project/SAVE_POLICY.md) · [계보 검증](../../../../../Assets/MorakMorak/Runtime/Core/ProgressSaveHistoryWitness.cs) · [원장 요약](../../../../../Assets/MorakMorak/Runtime/Core/OfflineHistoryCompaction.cs)
- 회전 요청에 검증한 근거 목록을 담고, 저장소는 활성 lease에서 해당 목록과 현재본·백업 근거의 바이트를 다시 대조한다. 이미 C/B에서 빠진 기록은 두 후속본의 근거가 그 기록에 연결되고 새 근거가 쓰기·재읽기를 마친 경우에만 정리한다. 목록이 달라지거나 미확정 후보로만 남은 기록이 있으면 회전을 보류한다. W6는 보존 대상인 회전 전 C/B의 기록도 확인한다. Android 경로는 초기 목록을 재사용하고 변경 직전 검사에 I/O 예산을 사용한다. [근거 보존](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.PublicationEvidence.cs) · [W6 근거 확인](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Verification.cs)
- Android 파일 호출 대역과 격리 저장소를 조합한 예정 사례 4건을 등록했다. 최초 정산이 C/B와 기록에서 빠진 뒤 상세 영수증 또는 요약으로 소비를 확인하는 두 경로와, 검증 목록이 없거나 변경된 경우 원본을 보존하는 경로를 다룬다. Phase 3 예정 사례는 366건, 전체는 3,977건이다. Editor 8개 어셈블리·551개 소스와 Android 플레이어 기호의 저장 관련 4개 어셈블리·300개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 및 오프라인 정책·등록 검사도 통과했다. [근거 보존 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSavePublicationHistoryRetentionTests.cs)
- 이 실행 단위의 별도 수동 작업이나 Scene 설정은 없다. Unity 실행과 실제 Android 파일시스템 검증은 후속 단계에 인계한다. 다음은 Step 8-5 제품 재시작에서 게시 근거로 복원이다.

### Step 8-5 결과 (2026-12-23)

- 제품 시작은 현재본 C와 백업 B의 버전·바이트를 같은 슬롯에서 읽은 게시 근거와 대조하고, B에서 C로 이어지는 세대와 복원 가능한 영수증·소비 위치를 확인한다. C/B에서 밀려났지만 보존된 기록도 활성 관측 lease에서 같은 소유 슬롯의 저장본으로 읽고 검증한 B의 직전 세대인지 확인한다. 다른 슬롯의 기록, 갈라진 계보 또는 C/B에 게시되지 않은 후보만 남은 경우 제품 시작을 보류한다. [저장 관측](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveStorageObserver.cs) · [제품 시작](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductController.Startup.cs)
- 명시 수리로 검증된 정산 백업을 C에 복사해도 정산 근거와 B를 보존한다. C와 B가 같은 경우 후속 계보 보류를 유지하며, 손상 현재본을 보존한 Q가 남은 경우에도 자동 복원을 보류한다. [복원 판정](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressRestore.cs) · [파일 수리](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.Repair.cs)
- 정산 직후와 후속 회전의 재시작, 다른 소유·갈라진 계보·미게시 기록, 현재본 부재·손상 분기의 명시 수리를 다루는 예정 사례 7건을 등록했다. 파일을 다루는 제품 회귀는 기존 Windows NTFS 격리 저장소를 재사용한다. Phase 3 예정 사례는 373건, 전체는 3,984건이다. Editor 8개 어셈블리·552개 소스와 Android 플레이어 기호의 저장 관련 4개 어셈블리·300개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 및 오프라인 정책·등록 검사도 통과했다. [제품 재시작 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductPublicationHistoryRestartTests.cs)
- 이 실행 단위의 별도 수동 작업이나 Scene 설정은 없다. Unity 실행과 실제 Android 기기 검증은 후속 단계에 인계한다. 다음은 Step 8-6 채택 전 중단과 재지급 방지다.

### Step 8-6 결과 (2026-12-23)

- W6 파일 확인과 lease 해제를 마쳤더라도 세션 채택을 미루거나 세션이 교체되면 원래 정산 작업을 보존한다. 재관측은 해당 작업의 C/B, 게시 근거와 회전 전 보존 대상 기록을 확인한다. 원래 세션과 소비 위치가 그대로면 한 번만 채택할 수 있고, 세션이 달라지거나 소비 기준이 바뀌면 확인된 저장본의 복원을 요구한다. 근거가 누락되거나 내용이 달라지면 쓰기와 정산을 보류한다. [저장 입장](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveAdmission.cs) · [정산 재관측](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.OfflineReconciliation.cs)
- 새 세션의 제품 시작 경로는 저장된 잔액과 원래 정산 영수증·소비 위치를 복원한다. 채택 뒤 알림 응답이 소실된 경우에도 반복 채택과 전달을 차단한다. 전부 소비한 승인은 재개를 거절하고, 일부 소비한 승인은 저장된 소비 위치부터 남은 범위만 준비하고 지급하는 경로를 대조했다. [정산 채택](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.OfflineAdoption.cs) · [승인 잔여분 복원](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.OfflinePolicyRecovery.cs)
- 채택 전 재관측, 세션 교체, 게시 근거 누락·변경, 채택과 응답 소실 전후의 재시작을 다루는 예정 사례 10건을 등록했다. Phase 3 예정 사례는 383건, 전체는 3,994건이다. Editor 8개 어셈블리·553개 소스와 Android 플레이어 기호의 저장 관련 4개 어셈블리·300개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. 프로젝트 구조·아키텍처·저장 및 오프라인 정책·등록 검사도 통과했다. [정산 중단 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineSettlementInterruptionTests.cs)
- 이 실행 단위의 별도 수동 작업이나 Scene 설정은 없다. Unity 실행과 실제 Android 기기의 중단 검증은 후속 단계에 인계한다. 다음은 Step 8-7 통합 정적 검증과 제품 연결 인계다.

### Step 8-7 결과 (2026-12-23)

- 실제 제품 시작·저장 경로에 Android 파일 호출 대역을 연결한 저장소와 Windows NTFS 저장소를 각각 주입하는 통합 회귀를 추가했다. 정산 후 세 번 회전하여 최초 정산의 기록이 정리된 슬롯을 다시 연다. 남은 게시 근거가 있으면 최신 세대와 원래 영수증·소비 위치를 복원하고 재지급이 없는지 단언한다. 현재본의 근거를 제거한 경우에는 제품 시작이 보류되고 기존 C/B와 남은 기록을 보존하는지 단언한다. Android 대역은 C를 교체하기 전에 근거 파일의 바이트와 디렉터리 동기화 호출 순서도 확인한다. [통합 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductSettlementPublicationIntegrationTests.cs)

|경계|예정 사례|대조 범위|
|---|---:|---|
|8-1 요청 입장|3|봉인된 정산·요약과 같은 작업의 C/B 버전|
|8-2 Android 게시 전|15|독립 근거 작성·재읽기, 동기화·충돌·예산 실패|
|8-3 W6/W7|13|C/B와 근거, 잔여 파일, 동기화 및 lease 해제|
|8-4 후속 회전·요약|4|상세 영수증·요약으로 이어지는 계보와 근거 정리 보류|
|8-5 제품 재시작·수리|7|영수증·소비 위치 복원과 다른 소유·불명 계보 보류|
|8-6 채택 중단·응답 소실|10|원 작업 재관측, 교체 세션 복원과 승인 잔여분 지급|
|8-7 제품 통합 경로|4|Android 파일 호출 대역과 Windows NTFS의 재시작 및 근거 누락|
|합계|56|7개 모음·16개 메서드|

- AST 등록 검사에서 Step 8의 56건, Phase 3의 387건, 전체 1,481개 메서드·3,998건을 대조했다. Windows 제품 재시작 12건과 공통 게시·재관측·완료·재시작·복구 정책·요약 73건을 관련 회귀로 대조했다. Unity Test Runner의 실제 발견·실행 결과는 후속 검증에서 기록한다. [등록 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json) · [Windows 재시작 기존 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductRestartTests.cs)
- 기본 Editor와 Android 대상 Editor 각각 8개 어셈블리·554개 소스에서 C# 정적 분석 오류·경고 0건을 확인했다. Windows와 Android 플레이어 기호 각각 6개 런타임 어셈블리·346개 소스에서 오류 0건과 기존 `ThemeAssetCatalogV2.cs` 직렬화 필드 CS0649 경고 2건을 확인했다. 기준 커밋 `94ead92`와 해당 파일, Windows 게시 어댑터, 패키지·PlayerSettings·어셈블리 정의를 대조했다. [기존 경고 위치](../../../../../Assets/MorakMorak/Runtime/Presentation/ThemeAssetCatalogV2.cs)
- 프로젝트 구조·아키텍처·저장 및 오프라인 정책·Android 준비 프로필 검사와 저장 fixture 63건, 저장 교차 검증 56건 및 예산 경계 3건, 오프라인 fixture 55건, 시간 fixture 89건을 통과했다. Android 준비 프로필 검사는 설치 파일과 설정을 확인했다. [검증 도구](../../../../../Tools/Validation/README.md)
- Step 8-7과 상위 Step 8을 완료했다. 이 단계의 수동 작업이나 Scene 설정은 없다. Step 9는 `PrototypeGameBootstrap.CreateProgressStorage`에서 Android 플레이어의 실제 API·ABI로 `AndroidProgressSavePublication.CreateForPlayer`를 확인하고 컨텍스트 저장소를 연결한다. 플랫폼 미지원과 보장 부족, 일시정지 중 시작과 복귀를 함께 검증한다. Step 11은 사용자 Unity Editor 빌드·Edit Mode XML·Android APK를, Step 17·19·21은 기기의 중단·복원·수리·내구성 실증을 담당한다. [제품 조립 진입점](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [Android 팩터리](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs)

## Step 9 실행 단위

플랫폼별 저장소 선택은 제품의 저장소 조립 단계에 있고, 새 게임 승인과 게시 보장 검사는 제품 시작 절차에 있다. 일시정지와 복귀는 호스트와 부트스트랩 사이의 상태 전이다. 현재 부트스트랩은 기본 저장소 생성자를 사용하고, 기존 일시정지 회귀는 필수 입력 누락으로 복귀 후 한 번의 시작 시도를 확인한다. 조립을 먼저 구현한 뒤 제품 승인과 수명 주기를 각각 확인하도록 네 단위로 나눈다. [저장소 조립](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [제품 시작과 승인](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductController.Startup.cs) · [호스트 일시정지 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/SessionLifecycleHostTests.cs)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|9-1 플랫폼별 저장소 조립|8|제품의 `CreateProgressStorage`에서 Android 플레이어의 실제 API 수준을 기존 팩터리에 전달하고, 팩터리의 ABI 검사 결과에 따라 컨텍스트 저장소를 연결한다. Unity 플랫폼 정보는 제품 조립 경계에서 확인한다.|지원되는 Android 플레이어가 Android 게시 어댑터를 선택하고, 미지원 API·ABI 또는 팩터리 실패를 제품에서 진단할 수 있어야 한다. Windows 경로와 Android 대상으로 설정된 Editor의 분석·테스트 경로를 각각 대조한다. [검증 결과](#step-9-1-결과-2026-12-23)|완료 (2026-12-23)|
|9-2 게시 보장과 명시적 시작 승인|9-1|선택된 저장소를 제품 시작에 공급해 슬롯 소유자와 작업별 보장이 승인에 어떻게 반영되는지 확인한다. 빈 슬롯의 신규 생성과 기존 슬롯의 복원·후속 쓰기 조건을 기존 정책과 대조한다.|보장 부족은 해당 쓰기 경계에서 `StorageCapabilityUnavailable`로 판정한다. 빈 슬롯은 지원이 확인되고 사용자가 해당 슬롯의 새 게임을 명시 승인한 뒤에만 초기 저장을 요청한다. 확인 전 보장 상실, 승인 재사용 및 다른 슬롯 승인에서 게시가 발생하지 않는지 대조한다. [검증 결과](#step-9-2-결과-2026-12-24)|완료 (2026-12-24)|
|9-3 일시정지 중 시작 보류와 복귀|9-2|부트스트랩의 시작·재시작 요청과 호스트의 일시정지 상태를 대조한다. 실제 저장소 선택과 제품 시작을 연결한 경로에서 복귀 처리와 명시 승인 대기를 확인한다.|일시정지 동안 저장 관측·제품 연결·새 게임 승인을 진행하지 않는다. 복귀한 뒤 보류된 슬롯을 한 번만 조사하고, 반복 업데이트·복귀 알림으로 시작이나 초기 저장이 중복되지 않음을 회귀로 단언한다. [검증 결과](#step-9-3-결과-2026-12-24)|완료 (2026-12-24)|
|9-4 통합 정적 검증과 기기 절차 인계|9-3|플랫폼 선택, 시작 승인, 복귀 흐름을 연결한 뒤 Android·Windows와 공통 저장 정책 회귀를 대조한다. 새 회귀를 `roadmap: 3`, `phase: 3`, `step: 9`로 등록하고 경계별 예정 사례를 집계한다.|Editor와 플레이어 기호별 분석에서 오류와 기존 경고를 구분하고, Step 10에 격리 슬롯과 어댑터·게시 보장·진단 확인 지점을 넘긴다. Unity Editor 빌드와 Edit Mode 실행은 Step 11, 기기 시작·복귀 실증은 Step 12~13에 인계한다. [통합 검증과 Step 10 인계](#step-9-4-결과-2026-12-24)|완료 (2026-12-24)|

### Step 9-1 결과 (2026-12-23)

- 제품 부트스트랩은 Android 플레이어에서 `android.os.Build.VERSION.SDK_INT`를 읽어 기존 `AndroidProgressSavePublication.CreateForPlayer`에 전달한다. 팩터리의 최소 API·실행 프로세스 ARM64 검사에 통과하면 `Application.persistentDataPath`에 문맥 기반 파일 저장소를 연결한다. Windows 플레이어와 Android 대상 Editor는 기본 파일 저장소를 선택한다. [제품 저장소 조립](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [Android 팩터리](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs) · [Android SDK_INT](https://developer.android.com/reference/android/os/Build.VERSION#SDK_INT)
- 제품 시작은 공유 저장소 조립 결과를 사용한다. 미지원 API·ABI와 API 조회·팩터리 실패는 `StorageCapabilityUnavailable`로 돌려주며 API 조회와 어댑터 선택의 진단 필드를 구분했다. 부적절한 저장 경로는 `ProductStorageUnavailable`로 판정한다. 슬롯 경로의 작업별 게시 보장과 명시적 시작 승인은 Step 9-2에서 대조한다.
- API 값 전달, Editor 기본 경로, 미지원 환경, 조회·팩터리 실패와 저장 경로 검증의 예정 사례 8건을 등록했다. Phase 3은 395건, 전체는 4,006건이다. 기본 Editor와 Android 대상 Editor 각각 8개 어셈블리·555개 소스에서 오류·경고 0건이었다. Android와 Windows 플레이어 기호 각각 6개 런타임 어셈블리·346개 소스에서 오류 0건과 기존 테마 직렬화 필드 CS0649 경고 2건을 확인했다. 프로젝트 구조·아키텍처·Android 준비 프로필·등록 검사도 통과했다. [조립 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductStorageSelectionTests.cs)
- 이 실행 단위의 별도 수동 작업이나 Scene 설정은 없다. Unity Editor 빌드·Edit Mode 실행과 실제 기기의 어댑터 선택 확인은 후속 검증에 인계한다.

### Step 9-2 결과 (2026-12-24)

- 제품은 승인할 빈 슬롯에 `CooperativeLease`, `FileFlush`, `AtomicCreate`를 요구한다. 보장이 부족하면 복원 준비를 취소해 같은 슬롯을 다시 조사할 수 있다. 명시 승인 시 활성 lease에서 빈 슬롯을 재확인하고 초기 저장 요청을 확정하기 직전에 생성 보장을 다시 검사한다. 조회 뒤 보장이 사라지면 `StorageCapabilityUnavailable`을 반환한다. [제품 시작과 승인](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductController.Startup.cs) · [승인 확정](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressRestore.Apply.cs)
- 해당 슬롯의 현재 승인만 초기 저장 요청을 하나 등록한다. 다른 슬롯의 승인과 사용한 승인은 게시를 시작할 수 없다. 검증된 기존 슬롯은 생성 보장과 별개로 복원할 수 있으며, 후속 저장은 `AtomicReplaceWithBackup`을 요구한다. 초기 저장 작업의 생성 보장 재검사와 C/B 보존은 기존 게시 경로에서 담당한다. [공통 쓰기 준비](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.cs) · [제품 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductStartupCapabilityTests.cs)
- 보장 부족과 재조사, 승인 직전 보장 상실, 다른 슬롯·재사용 승인과 기존 슬롯 쓰기의 예정 사례 8건을 등록했다. Phase 3은 403건, 전체는 4,014건이다. 기본 Editor와 Android 대상 Editor 각각 8개 어셈블리·556개 소스에서 정적 분석 오류·경고 0건이었다. Android와 Windows 플레이어 기호 각각 6개 런타임 어셈블리·346개 소스에서 오류 0건과 기존 테마 직렬화 필드 CS0649 경고 2건을 확인했다. 프로젝트 구조·아키텍처·저장 및 오프라인 정책·등록 검사도 통과했다.
- 이 실행 단위의 별도 수동 작업이나 Scene 설정은 없다. Unity Editor 빌드·Edit Mode 실행과 기기 확인은 후속 검증에 인계한다. 다음은 Step 9-3 일시정지 중 시작 보류와 복귀다.

### Step 9-3 결과 (2026-12-24)

- 부트스트랩은 시작 전에 호스트 일시정지를 확인하고, 저장소 선택 직후에도 같은 상태를 확인한 뒤 제품의 슬롯 조사를 호출한다. 보류된 요청은 복귀 후 한 번 처리한다. 이미 조사한 슬롯의 승인이 대기 중이면 일시정지 중 승인을 차단하고 복귀 후 같은 선택을 유지한다. 초기 저장 요청은 명시 승인 뒤에 생긴다. [제품 부트스트랩](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [호스트 수명 경계](../../../../../Assets/MorakMorak/Runtime/Bootstrap/SessionLifecycleHost.cs)
- 시작 전에 일시정지된 경우와 저장소 선택 중 일시정지가 감지된 경우를 컨텍스트 저장소와 격리 슬롯을 사용하는 회귀로 등록했다. 기본 슬롯과 다른 요청 슬롯을 사용해 일시정지 중 저장 관측이 없고 복귀 뒤 요청 슬롯을 한 번만 조사하는지 단언한다. 승인 보류, 반복 복귀·업데이트, 명시 승인 뒤 신규 게시 한 건을 함께 다룬다. [부트스트랩 복귀 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeBootstrapStartupResumeTests.cs)
- 예정 사례 2건을 등록했다. Phase 3은 405건, 전체는 4,016건이다. 기본 Editor와 Android 대상 Editor 각각 8개 어셈블리·557개 소스에서 정적 분석 오류·경고 0건이었다. Android와 Windows 플레이어 기호 각각 6개 런타임 어셈블리·346개 소스에서 오류 0건과 기존 테마 직렬화 필드 CS0649 경고 2건을 확인했다. 프로젝트 구조·아키텍처·저장 정책·시간 기준 사례 89건과 등록 검사도 통과했다.
- 이 실행 단위의 별도 수동 작업이나 Scene 설정은 없다. Unity Editor 빌드·Edit Mode 실행과 기기의 일시정지·복귀 확인은 후속 검증에 인계한다. 다음은 Step 9-4 통합 정적 검증과 기기 절차 인계다.

### Step 9-4 결과 (2026-12-24)

- Android 플레이어의 실제 API·ABI 선택, Windows와 Android 대상 Editor의 기본 저장소 선택, 슬롯 단위 시작 승인과 일시정지 후 재개를 대조했다. 복귀 후 새 게임 승인 전에 생성 보장이 사라지는 두 경우를 통합 회귀에 추가했다. 초기 저장을 보류하고, 보장을 되찾은 슬롯을 다시 조사해 새로 제시된 승인으로만 초기 저장을 요청하는지 단언한다. [부트스트랩](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [제품 시작 승인](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductController.Startup.cs) · [통합 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeBootstrapStartupResumeTests.cs)

|경계|예정 사례|확인 범위|
|---|---:|---|
|9-1 플랫폼별 조립|8|실제 API 전달, 팩터리 실패 진단, Editor 기본 저장소|
|9-2 보장과 시작 승인|8|해당 슬롯의 승인, 생성 보장 상실, 기존 슬롯 복원과 회전 보장|
|9-3 일시정지와 복귀|2|시작 전과 저장소 선택 중의 일시정지, 복귀 시 한 번의 관측과 승인 대기|
|9-4 통합 경계|2|복귀 뒤 생성 보장 상실, 이전 승인 차단과 새 승인으로 초기 저장|
|합계|20|3개 모음·10개 메서드|

- AST 등록 검사에서 Step 9 예정 사례 20건, Phase 3 407건, 전체 1,491개 메서드·4,018건을 대조했다. 기존 포트·제품 시작·수명·수리와 Android 대역 및 Windows NTFS 정산 통합의 관련 회귀 8개 모음·76건을 함께 대조했다. 실제 Unity Test Runner 발견·실행은 Step 11에서 기록한다. [등록 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json)
- 기본 Editor와 Android 대상 Editor 각각 8개 어셈블리·557개 소스에서 오류·경고 0건을 확인했다. Android와 Windows 플레이어 기호 각각 6개 어셈블리·346개 소스에서 오류 0건, 기존 `ThemeAssetCatalogV2.cs`의 CS0649 경고 2건을 확인했다. 해당 파일과 Windows 게시 어댑터, 패키지, PlayerSettings, 어셈블리 정의는 기준 커밋 `94ead92`와 일치했다. 프로젝트 구조·아키텍처·Android 준비·저장 및 오프라인 정책과 저장 fixture 63건, 교차 검증 56건 및 예산 경계 3건, 오프라인 fixture 55건, 시간 fixture 89건을 통과했다. [검증 도구](../../../../../Tools/Validation/README.md) · [기존 경고 위치](../../../../../Assets/MorakMorak/Runtime/Presentation/ThemeAssetCatalogV2.cs)

#### Step 10 인계

|확인 지점|기기 절차에서 남길 근거|
|---|---|
|격리 슬롯|테스트용 `game-0003 / slot-0002`를 후보로 삼고, 앱의 `persistentDataPath` 아래 실제 게임·슬롯 경로와 초기 C/B/T/Q·게시 근거 목록을 기록한다. 빈 슬롯 시작과 기존 저장본 복원에 각각 격리된 저장 상태를 사용한다.|
|어댑터 선택|조립 시 `SDK_INT`, 실행 프로세스 ABI, 선택된 게시 어댑터를 기록한다. API 조회·팩터리 실패 시 `bootstrap.storage.androidApi`·`bootstrap.storage.androidPublication` 필드와 진단을 확인한다.|
|슬롯별 보장|승인 및 쓰기 전 `GetCapabilities`의 해당 슬롯 보장과 W5 결과의 `ObservedGuarantees`를 각각 수집한다. 명시 수리는 C 존재 여부에 맞는 수리 보장도 대조한다. `StorageCapabilityUnavailable`이면 진단 필드와 단계, C/B 및 게시 근거의 변동 여부를 기록한다.|
|승인과 복귀|일시정지·복귀·사용자 승인·최초 게시 순서와 횟수를 기록한다. 복귀가 보류 슬롯의 한 번의 관측으로 이어지고 새 게임 승인 전에는 C와 B를 게시하지 않는지 확인한다.|

- Step 9-4와 상위 Step 9를 완료했다. 이 실행 단위에 별도 수동 작업이나 Scene 설정은 없다. Unity Editor 빌드·Edit Mode XML은 Step 11에, 기기 시작·복귀 실증은 Step 12~13에 인계한다.

## Step 10 실행 단위

증거 수집은 격리 슬롯과 검증 빌드에서 접근 가능한 경로가 정해진 뒤 설계할 수 있다. 실패 주입은 파일 변경과 세션 채택 사이의 관측 지점을 먼저 정해야 하며, 주입점이 일반 배포본에서 제외되는지는 별도로 정적 검증해야 한다. 산출물과 검증 기준에 따라 다섯 단위로 나눈다. [Step 9 인계](#step-10-인계) · [게시·중단 판정 기준](#step-2-7-결과-2026-12-21)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|10-1 격리 슬롯과 검증 환경|9|Step 9가 넘긴 격리 슬롯 후보, 앱 저장 경로, APK 설정, 실제 실행 API·ABI 확인 지점을 대조한다. 빈 슬롯과 기존 저장본을 각각 어떻게 준비하고 재현할지 정한다.|각 시나리오의 앱·슬롯·저장 루트·초기 C/B 상태와 일반 배포 설정 및 검증 빌드의 사용 범위를 기록한다. 실제 기기에서 확인할 수 있는 항목과 설치 설정으로만 확인한 항목을 구분한다. [Android 준비 프로필](../../../../../Tools/Validation/AndroidPreparation.json) · [격리 환경과 초기 상태](#step-10-1-결과-2026-12-24)|완료 (2026-12-24)|
|10-2 저장 파일과 게시 근거 수집|10-1|중단 직전, 중단 후 재실행 전, 재실행 후의 C/B/T/Q·회전 사본·게시 기록을 수집하는 절차를 정한다. 슬롯 접근 조건과 파일 역할별 기록 항목을 정리한다.|원본을 보존하면서 부재·읽기 실패를 구분하고, 복사본의 바이트 길이·해시·세대·영수증·소비 위치를 비교할 수 있어야 한다. 게시 기록의 후보·이전 C/B 버전과 작업 식별자를 함께 대조한다. [수집 절차와 대조 기준](#step-10-2-결과-2026-12-24)|완료 (2026-12-24)|
|10-3 실패 주입과 중단 위치 설계|10-1, 10-2|W4 이전, W5의 이름 변경·동기화 사이, W6 확인 뒤 세션 채택 전을 구분한다. 각 지점의 관측 신호와 중단 또는 실패를 유발할 방법을 기존 게시 순서에 맞춰 정한다.|작업별 예상 파일 상태, 보장과 진단, 영수증·소비 위치의 판정 기준을 기록한다. 기기에서 재현 가능한 중단과 대역으로 확인할 실패를 구분한다. [관측 지점과 판정 기준](#step-10-3-결과-2026-12-24)|완료 (2026-12-24)|
|10-4 검증 전용 주입점 연결과 배포본 검사|10-3|필요한 주입점과 관측 신호를 검증 경로에 연결하고 일반 배포본과 검증 빌드의 조건부 경계를 확인한다.|검증 입력이 해당 작업과 격리 슬롯에만 적용되며, 일반 배포 조건에서 주입을 실행할 수 없음을 기호별 정적 분석으로 확인한다. 관련 대역과 공통 저장 문맥도 대조한다. [주입점과 검증 APK 준비](#step-10-4-결과-2026-12-24)|완료 (2026-12-24)|
|10-5 절차 통합과 기기 검증 인계|10-2, 10-4|시나리오별 준비·중단·수집·재실행 순서와 결과 기록 양식을 묶는다. 예상 진단과 파일 증거를 기준표에 연결한다.|Step 11의 빌드·Test Runner 기록과 Step 16~17·19·21의 기기 실증에 사용할 절차를 인계한다. 프로세스 중단·재부팅·전원 중단의 증거 범위를 구분하고 통제하지 못한 지점의 기록 방법을 명시한다. [통합 절차](#step-10-5-결과-2026-12-24)|완료 (2026-12-24)|

### Step 10-1 결과 (2026-12-24)

#### 앱과 저장 슬롯

Android 일반 시작은 `game-0003 / slot-0001`을 사용한다. 시작 화면은 새 게임·이전 저장본 복원·재시도를 제공한다. `InspectStartup(slotId)`는 별도 슬롯을 받을 수 있으므로, Step 9의 `slot-0002` 후보는 Step 10-4에서 검증 전용 슬롯 지정 경로를 연결하고 확인한 뒤 사용한다. 일반 APK는 테스트 전용 AVD 또는 기기의 전용 앱 데이터에서 기본 슬롯을 그대로 사용한다. [시작 및 저장소 조립](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs)

|실증 환경|앱과 슬롯|실제 저장 루트 및 슬롯 디렉터리|
|---|---|---|
|일반 APK 기본 동작|`com.morakmorak.prototype.game0003`, `game-0003 / slot-0001`|일반 APK에서 관측한 `Application.persistentDataPath` 아래 `saves/game-0003/slot-0001/`|
|실패 주입용 검증 APK|실제 빌드의 앱 ID를 기록한다. 검증 전용 경로 확인 후 `game-0003 / slot-0002`를 사용한다.|검증 APK에서 관측한 `Application.persistentDataPath` 아래 `saves/game-0003/slot-0002/`. 일반 APK와 다른 전용 앱 데이터에서 준비한다.|

각 실행은 환경 식별자, APK 지문과 앱 ID, 절대 저장 루트, 게임·슬롯을 함께 기록한다. 같은 앱 ID를 쓰는 일반 APK와 검증 APK는 서로 다른 전용 AVD 또는 기기의 격리된 앱 데이터에서 실행한다. 사용자 플레이 데이터가 있는 환경은 실증에 사용하지 않는다. [저장 경로와 파일 역할](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.cs)

#### 빈 슬롯과 기존 저장본 준비

|시나리오|초기 상태 및 준비|재현 시 확인|
|---|---|---|
|빈 슬롯에서 신규 시작|위 표에서 해당 APK의 슬롯을 선택하고 새 전용 앱 데이터에서 준비한다. C(`progress.json`), B(`progress.last-good.json`), T(임시본), Q(격리본), 회전 사본과 `publication-v1.*`가 모두 부재하는 상태에서 시작한다.|첫 시작의 빈 슬롯 안내를 확인한다. 명시 승인 전에는 C/B가 부재하고, 승인으로 최초 게시가 W6에서 확인되면 C는 세대 1, B는 부재한다. 반복할 때는 빈 준비 상태의 전용 인스턴스를 다시 사용한다.|
|정상 C가 있는 슬롯에서 재실행|같은 종류의 APK와 해당 슬롯의 별도 전용 상태에서 새 게임을 승인하고 최초 저장을 확인한다. 일반 플레이로 상태를 바꾼 뒤 정상 저장을 한 번 이상 완료해 C/B가 모두 있는 기준 상태를 확보한다. W6에서 확인한 C 세대 N과 바로 전 B 세대 N−1을 기록한다. 최초 회전 직후에는 각각 2와 1이다.|같은 앱 데이터와 슬롯에서 재실행해 C가 복원되는지 확인한다. 반복 실증의 시작점은 보존한 전용 기준 상태나 같은 방법으로 만든 새 기준 상태로 맞춘다. B 선택 복원은 Step 19 등의 별도 사례에서 다룬다.|

기존 저장본 기준 상태에는 미해결 T/Q·회전 사본이 없어야 한다. 오프라인 정산이 발생한 경우 게시 근거와 지급 영수증 상태도 함께 기록한다. `progress.lock`은 저장본 집계에서 제외한다. 파일 목록을 읽을 수 없는 경우는 확인 불가로 기록한다. Step 10-2에서 접근 가능한 수집 경로와 부재·읽기 실패의 기록 방법을 정한다. [게시 근거 파일](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.PublicationEvidence.cs) · [저장 세대 생성 규칙](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.cs)

#### 정적 확인과 기기 확인

|증거|확인 범위|
|---|---|
|프로젝트 설정 및 설치 파일|Unity 6000.3.5f2, 앱 ID `com.morakmorak.prototype.game0003`, IL2CPP·ARM64, 최소 SDK 25·대상 SDK 36을 확인했다. APK와 Development Build 끔은 일반 배포 기준으로 기록했다. 실제 Editor Build Profile 및 산출 APK 설정은 Step 11에서 확보한다.|
|AVD 이미지 설정|준비 프로필의 `Medium_Phone_API_37.0`은 API 37, x86_64 이미지이며 `x86_64`, `arm64-v8a` ABI 목록과 native bridge 설정을 갖는다. 해당 이미지에서 APK 설치·기동 및 앱 프로세스 ABI는 미확인이다.|
|기기에서 수집할 실행 근거|실제 `SDK_INT`, 앱 실행 프로세스 ABI, 게시 어댑터 선택, 슬롯의 `GetCapabilities`와 게시 결과의 `ObservedGuarantees`를 남긴다. 소스의 선택 조건은 Android 플레이어의 API 25 이상·Arm64 실행 프로세스다. 선택 실패 시 `StorageCapabilityUnavailable`과 `bootstrap.storage.androidApi` 또는 `bootstrap.storage.androidPublication`의 해당 진단을 기록한다.|

일반 APK는 정상 시작·저장·재실행의 기준으로 사용한다. 실패 주입과 추가 진단은 Step 10-3~10-4의 검증 APK에 한정한다. 검증 전용 진입 경로와 수집 방법은 후속 Step에서 확정하고 일반 배포 조건에서 주입이 제외되는지 확인한다. [Android API·프로세스 조건](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSaveFileOperations.cs)

- `powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-AndroidPreparation.ps1` 종료 코드 0, `StaticInputsReady=true`, 오류 0건이다. 검사 결과의 `RuntimeCompatibility`는 `Unverified`다.
- `powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-StaticProject.ps1` 종료 코드 0, 오류 0건이다. 이번 변경은 절차 문서이므로 Unity 실행 증거는 후속 Step에서 확보한다.
- 격리 환경과 초기 저장 상태를 문서화해 Step 10-1을 완료했다. 이번 실행 단위의 별도 수동 작업이나 Scene 설정은 없다. Step 10-2에 슬롯별 파일 수집 절차를, Step 11에 사용자 Editor 빌드와 APK 확인을, Step 12 이후에 기기 재현을 인계한다.

### Step 10-2 결과 (2026-12-24)

#### 수집 경로와 시점

- Step 10-1의 전용 환경에서 기기 식별자, APK 지문·앱 ID, 게임·슬롯, 실제 `Application.persistentDataPath`를 먼저 맞춘다. 승인된 읽기 접근이 되는 경로에서 Android Studio Device Explorer의 저장 기능 또는 `adb -s <기기-시리얼> pull "<실제-슬롯-절대경로>" "<시점별-새-로컬-디렉터리>"`로 복사한다. 일반 APK의 접근 가능 여부는 기기에서 확인하며 접근이 막히면 제품 실행 결과와 확인 가능한 진단을 남긴다. 중단 후 재실행 전의 파일 확인에는 앱을 기동하지 않고 이용할 수 있는 읽기 경로가 필요하다. 그 경로가 없으면 해당 시점을 미실증으로 기록한다. [Device Explorer](https://developer.android.com/studio/debug/device-file-explorer) · [ADB 파일 복사](https://developer.android.com/tools/adb#copyfiles)
- 실행별로 중단 직전, 중단 후 재실행 전, 재실행 후의 디렉터리를 호스트에 따로 만들고 원래 파일명을 유지한다. 각 시점에 원본 디렉터리 목록과 복사 결과, 수집 시작·종료 시간, 관측 위치·진단을 함께 남긴다. 비교와 JSON 분석은 복사본에서 실행한다.

|시점|수집 조건|
|---|---|
|중단 직전|Step 10-3에서 정할 관측 신호를 기록한다. 해당 경계에서 쓰기가 멈춰 있고 관측 자체가 저장·동기화 또는 세션 진행을 일으키지 않는 경우 파일을 복사한다. 정지 없이 쓰기가 겹치거나 수집이 중단 조건에 영향을 주는 경우, 사전 기준 상태를 별도로 보존하고 해당 경계의 파일 상태는 미실증으로 남긴다.|
|중단 후 재실행 전|예정한 중단이 발생했음을 확인한 뒤 앱을 열기 전에 복사한다. 중단 유형과 발생 시각, 마지막 관측 신호를 남긴다. 자동으로 앱이 재시작됐거나 파일 접근을 위해 앱을 먼저 열어야 하면 이 시점의 파일 상태는 미실증이다.|
|재실행 후|최초 복원·보류 결과와 지급·소비 상태를 기록한다. 관측 시점 이후의 새 승인이나 정상 저장이 파일을 바꾸기 전에 복사한다. 자동 정산이나 저장이 먼저 발생했다면 발생 순서와 관측된 세대를 함께 적는다.|

파일 상태는 `수집 성공`, `부재 확인`, `읽기 실패`, `미관측`으로 기록한다. `부재 확인`은 올바른 슬롯의 목록을 성공적으로 읽어서 역할 파일이 없음을 확인했거나, 접근 가능한 상위 경로에서 슬롯 디렉터리 자체의 부재를 확인한 경우에만 쓴다. 목록에는 있는데 복사에 실패했거나 권한·전송 오류로 목록을 읽지 못했다면 오류를 남긴다. 일부 바이트만 받은 사본이나 쓰기와 겹친 사본은 별도 표시하고 확정 상태 비교에서 제외한다. 사본을 슬롯으로 되돌려 쓰거나 원본을 삭제하지 않는다.

#### 파일 및 게시 기록 대조

|역할|파일명|시점별로 남길 값|
|---|---|---|
|현재본 C 및 정상 이전본 B|`progress.json`, `progress.last-good.json`|상태, 길이, SHA-256, 파일 버전, 계보·세대·부모 세대와 정산 상태|
|임시본 T·격리본 Q·회전 사본|`progress.<작업 GUID의 N 형식>.tmp`, `.quarantine`, `.rotation-copy`|공통 파일 지표와 이름의 작업 GUID. 읽을 수 있는 문서는 세대·정산 필드를 추가한다. 잘린 파일과 손상 파일은 바이트 및 해시와 함께 파싱 실패를 기록한다.|
|게시 근거|`publication-v1.<후보 버전>.<게시 직전 C 버전>.<게시 직전 B 버전>`|파일명 세 요소와 본문의 길이·해시·버전, 본문 후보의 세대와 영수증. `none`은 해당 역할의 부재를 뜻한다. 파일은 후보 저장 문서의 바이트 사본이다.|

길이는 `(Get-Item -LiteralPath $copy).Length`, 16진수 해시는 `(Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash`로 기록한다. 저장소 버전은 같은 32바이트 SHA-256의 Base64 값이다. 게시 근거 이름과 비교할 때는 Base64의 끝 `=`을 제거하고 `+`를 `-`, `/`를 `_`로 바꾼다. 근거 본문의 버전과 이름의 후보 버전을 대조하고, 이름의 직전 C/B 버전은 해당 작업의 사전 관측값과 대조한다. 작업 GUID는 게시 근거 파일명에 없다. `StorageOperation.OperationId` 또는 T/Q/회전 사본의 GUID를 기록하고 같은 슬롯·시점의 작업 기록에서 후보와 직전 C/B 버전이 일치할 때 연결한다. 사후 수집에서 연결 근거가 없거나 여러 작업이 일치하면 미확정으로 표시한다. `progress.lock` 및 미분류 이름은 목록에 남기되 저장 세대에 포함하지 않는다. [파일 이름과 버전](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.cs) · [게시 근거 이름과 내용](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.PublicationEvidence.cs) · [게시 요청의 버전 연결](../../../../../Assets/MorakMorak/Runtime/Contracts/StoragePublishRequest.cs)

사본이 해석되면 `payload.ledger`에서 `lineageId`, `generationSequence`, `generationId`, `parentGenerationId`를 기록한다. 영수증별로 `span.intervalOrdinal`, `span.from`·`span.to`, `generationId`, `gameplayRevision`과 `automationDeltas`의 생산 항목·완료 회차·정확 지급량을 수집한다. 소비 위치는 `payload.time`의 `lastCompletedReceipt`, `headConsumed`, `pending`의 첫 구간과 원장의 `intervals[].consumed`, 체크포인트의 `retiredThroughIntervalOrdinal`·`consumedOfflineSeconds`를 대응시킨다. 정확 수는 분자와 분모를 보존한다. 같은 구간과 범위의 영수증 및 실제 채택된 지급을 재실행 전후에 함께 비교한다. 게시 근거나 임시 후보에 기록된 영수증만으로 지급 채택을 판정하지 않는다. [정산 원장 필드](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveLedgerReader.cs) · [소비 위치 필드](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveTimeReader.cs)

- `powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-StaticProject.ps1` 종료 코드 0, 오류 0건이다. 결과 앵커와 `git diff --check`를 확인했다. 기존 `SavePolicyCases.json`을 읽어 파일 길이와 SHA-256의 16진수·Base64·게시 근거 이름 간 변환을 대조했다.
- 이 실행 단위는 수집 절차와 대조 기준을 정의하는 문서 작업이다. 별도 수동 작업과 Scene 설정은 없다. 수집 가능 여부와 실제 파일은 후속 기기 실증에서 확인한다. Step 10-3에는 중단 위치별로 수집 가능한 신호와 파일 상태를 연결하는 작업을 인계한다.

### Step 10-3 결과 (2026-12-24)

#### 기기에서 중단할 지점

Step 10-1의 격리 데이터에서 실행마다 중단 지점 하나를 지정한다. Step 16~17의 정산 사례는 정상 C/B를 갖는 슬롯에서, 미소비 구간과 지급이 실제로 발생할 자동화가 있는 기준 상태로 시작한다. 아래에서 A는 게시 직전 C, P는 게시 직전 B, N은 이번에 쓰는 후보다. 초기 C/B 버전, 후보 버전, 중단 후 파일과 재실행 결과를 Step 10-2 절차로 수집한다. [기존 게시·중단 판정](#step-2-7-결과-2026-12-21) · [파일 수집 절차](#step-10-2-결과-2026-12-24)

|중단 위치와 관측 신호|검증 빌드의 중단 방법|예상 파일 상태와 판정|
|---|---|---|
|W4 이전. T를 재읽어 후보를 검증한 직후, 게시 직전 소유·버전 재검사 진입 전.|스테이징 검증 완료와 해당 작업의 W5 미진입을 구분할 수 있는 지점에서 진행을 멈춘 후 테스트 앱 프로세스를 종료한다.|회전은 C=A/B=P이고, 신규 생성은 C/B가 부재하며, 수리는 기존 C/B를 유지한다. T는 N이며, 해당 작업의 회전 사본과 게시 근거는 아직 생성되지 않았다. Q가 준비된 손상 수리 사례는 원래 손상 C의 사본을 보존한다. W5 미진입과 기준 C/B 동일이 확인되면 파일 효과를 `NotApplied`로 판정한다. 재실행에서 T는 자동 승격하지 않고 N의 지급·소비도 채택하지 않는다.|
|W5 첫 이름 변경 성공 직후, 다음 디렉터리 동기화 전. 회전은 T를 C로 옮기는 호출, 신규·C 부재 수리는 덮어쓰지 않는 이름 변경 또는 링크 호출, 손상 C 수리는 교체 호출에 해당한다.|실제 변경 호출의 정상 반환 직후 다음 동기화나 이름 연산을 진행시키기 전에 멈추고 프로세스를 종료한다. 어떤 호출이 성공했는지와 어느 동기화가 아직 시작되지 않았는지를 기록한다.|회전은 C=N, B=P 또는 원래 부재, T 부재, A 바이트의 회전 사본과 요구된 게시 근거가 관측될 수 있다. 신규는 C=N, B 부재이고 링크 방식은 T가 함께 남는다. 수리는 B를 유지하며 손상 분기의 Q는 원래 손상 C의 바이트다. 이 상태는 프로세스 중단 사례의 기대 관측이며 전체 게시 결과는 `OutcomeUnknown`으로 취급한다.|
|W5 후반. 회전은 C 동기화와 재확인 뒤 B 이름 변경 또는 링크가 성공한 직후, 해당 변경의 동기화 전. 신규·C 부재 수리의 링크 경로는 T 이름 제거 직후, 최종 동기화 전.|대상 경계가 실제 실행 경로에 있을 때만 같은 방식으로 종료한다. 링크를 이용한 B 게시의 원본 사본 제거 전후는 다른 관측 지점으로 기록한다.|회전은 C=N/B=A가 관측될 수 있고 링크 경로라면 A의 회전 사본 이름도 남을 수 있다. 신규·부재 수리의 T 제거 직후에는 C=N, T 부재가 기대된다. 최종 동기화 및 W6 증거가 빠졌으면 파일 이름이 예상과 같아도 `OutcomeUnknown`으로 분류한다.|
|W6 전체 확인 뒤, 정산의 라이브 채택 전. `PublishOfflineWrite`가 `WriteConfirmed`와 `AwaitingAdoption`을 반환한 직후, `AdoptOfflineWrite` 호출 전.|확정 세대·버전, 아래의 보장과 정산 영수증을 기록한 후 채택 호출 전에 멈추고 프로세스를 종료한다. 이 경계에서 정산 알림도 아직 호출되지 않았다.|C=N/B=A, T·회전 사본 부재 및 요구된 게시 근거를 확인한다. 이전 요청은 파일 기준 `WriteConfirmed`이며, 재실행은 확정된 파일의 세대·영수증·소비 위치를 복원한다. 같은 구간·범위의 지급을 다시 실행하지 않는다.|

W5가 정상 반환한 직후부터 W6 전체 확인 전까지는 포트 반환과 파일 확정 사이의 별도 구간이다. 그 구간에서 관측이 끊기거나 W6 재읽기·계보·파일 집합 확인이 실패하면 결과는 미확정이다. W6 후 세션 채택 전 지점은 정산 경로에 적용하며, 일반 생성·저장·수리의 W6 확정 파일 판정은 Step 2-7 기준을 따른다. [게시 및 재검사 순서](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs) · [W6 읽기 검증](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Verification.cs) · [정산 확정과 채택](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.OfflinePublication.cs) · [세션 채택 및 알림](../../../../../Assets/MorakMorak/Runtime/Application/SessionSavePump.Offline.cs)

#### 모의 실패와 판정 기준

- W4의 기대 버전·lease 충돌과 W5 첫 변경 호출의 무변경 거절은 대역에서 해당 검사 또는 호출 결과를 제어한다. 외부 변경이 있으면 실제로 관측한 파일을 보존한다. 무변경이 입증된 작업의 `NotApplied`와 잔여 T/Q 등으로 인한 후속 쓰기 보류를 각각 기록한다.
- W5 이름 변경의 응답 소실은 대역이 지정한 이름 변경 하나를 실제로 반영한 뒤 호출자에게 성공 응답을 전달하지 않는 형태로 검증한다. 변경 후 동기화 실패도 해당 동기화 호출만 실패시킨다. W6 실패는 W5 성공을 유지한 채 재읽기 실패나 버전 불일치를 제공한다. `OutcomeUnknown`과 `StoragePublicationUnknown`, `StorageDirectorySyncFailed` 또는 재읽기에서 보고한 진단을 실제 발생 지점과 함께 기록한다. 종료로 반환값이 사라졌으면 반환값은 관측하지 못했다고 기록하고 복구 판정에서 미확정으로 다룬다.
- `GetCapabilities`는 해당 슬롯이 제공한 값으로 기록한다. 실제 W5 반환의 `ObservedGuarantees`는 별도로 남긴다. 필요한 보장은 신규·C 부재 수리의 `AtomicCreate`, 회전의 `AtomicReplaceWithBackup`, 손상 C 수리의 `AtomicRepairPreservingBackup`이며, 정상 Android 게시 결과에는 `DirectorySync`가 함께 보고된다. 이미 관측된 일부 보장이 있더라도 W6 확인이 완료돼야 파일 확정을 기록한다. [요청의 필수 보장](../../../../../Assets/MorakMorak/Runtime/Contracts/StoragePublishRequest.cs) · [Android 결과 반환](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs)
- 재실행에서 파일과 게시 근거로 결과를 재확인할 수 없으면 쓰기 및 재지급 보류를 확인한다. 재확인할 수 있으면 확인된 세대와 같은 영수증 범위·정확 지급량·소비 위치를 연결하고, 재실행 후 지급 증가가 새 구간에 해당하는지 대조한다. 알림 횟수는 지급 채택과 별도로 기록한다. [회전 중단·응답 소실 대역](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationVerificationTests.cs) · [신규 게시 대역](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveCreateRenameTests.cs) · [수리 중단 대역](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRepairReconciliationTests.cs) · [정산 채택·알림 소실 대역](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineSettlementInterruptionTests.cs)

Step 10-4의 관측 신호는 검증 빌드의 지정 슬롯·작업·지점에서 한 번만 발생하도록 연결한다. 신호에는 작업 GUID, 모드·하위 연산, 마지막 완료된 동기화 또는 검증, 후보 및 초기 C/B 버전, 확보된 결과·진단을 남긴다. 슬롯의 저장·동기화·수명 콜백을 추가 호출하지 않고 관측하며, 일반 종료 흐름의 저장이 끼어들지 않도록 한다. 관측 신호가 확인되고 지정 지점에서 진행을 멈출 수 있는 경우에만 기기 프로세스 중단 사례로 인정한다. 재부팅과 전원 중단은 각각 Step 21에서 별도 증거로 판정한다. 특정 장치에서 중단 위치를 제어할 수 없거나 사본을 확보할 수 없으면 그 범위는 미실증으로 기록한다.

- `powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-StaticProject.ps1` 종료 코드 0, 오류 0건이다. 결과 앵커 및 `git diff --check`를 확인했다. 게시·검증·채택 경계와 기존 대역을 소스로 대조했다.
- Step 10-3은 중단 지점·관측 신호·판정 기준의 문서 설계로 완료했다. 주입점 연결은 Step 10-4, 기기 실증은 Step 16~17과 21에 인계한다. 이번 실행 단위의 별도 수동 작업이나 Scene 설정은 없다.

### Step 10-4 결과 (2026-12-24)

#### 검증 경로

Android 플레이어에서 `DEVELOPMENT_BUILD`와 `MORAKMORAK_SAVE_VERIFICATION`이 모두 있을 때 검증 코드가 포함된다. 이 APK는 `game-0003 / slot-0002`를 사용한다. Android 실행 인텐트의 `morakmorak.saveVerification` 값으로 실행을 지정한다. `observe` 또는 값이 없는 시작은 중단 지점 없이 기본 흐름을 실행한다. 허용 목록 밖의 입력은 로그에 `selection=rejected`로 남긴다. [검증 입력과 1회 제한](../../../../../Assets/MorakMorak/Runtime/Contracts/AndroidSaveVerification.cs) · [Android 시작 경로](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs)

중단 입력 형식은 `작업:지점`이다. 작업은 `create`, `rotate`, `repair`, `settlement` 중 하나다. 정산 작업은 정산 티켓에서만 표시하므로 일반 회전이나 이력 정리가 `settlement`를 소비하지 않는다. 적용 조건을 모두 만족하는 첫 작업에서 GUID를 기록하고 프로세스당 한 번만 해당 호출을 정지한다. 별도 파일을 써서 증거를 남기거나 원래 저장 호출을 다시 실행하지 않는다. [정산 티켓 지정](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.OfflineStaging.cs)

|지점|관측 신호|
|---|---|
|`before-w4`|검증된 T를 준비한 뒤 W4 진입 전에 `verified=staged-candidate w5=not-entered`를 남긴다.|
|`after-current-name`, `after-backup-name`, `after-source-removal`|해당 이름 변경 또는 이름 제거가 실제로 성공한 직후 네이티브 연산·파일명·완료한 디렉터리 동기화 횟수를 남긴다. B 게시 지점은 회전에만 해당한다. 원본 이름 제거 지점은 링크 방식에서만 도달한다.|
|`before-w6`|정상 W5 반환의 상태·관측 보장을 기록하고 W6 재읽기 전 정지한다.|
|`after-w6`|정산 파일 확인 후 라이브 채택을 기다리는 상태에서만 정지한다. 파일 확정, 관측 보장, 해제 진단과 세대·영수증 구간을 기록한다.|

각 신호에는 작업 GUID·후보·직전 C/B 버전도 포함한다. W5 지점은 실제 슬롯을 수정한 호출 경로에서만 발생한다. 무변경 거절, 반환 소실, 동기화 실패, W6 읽기 불일치의 모의 결과는 Step 10-3에서 연결한 기존 대역으로 판정한다. [W4 호출 경계](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Prepublication.cs) · [W5 이름 연산](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs) · [W6 시작](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Verification.cs) · [파일 확정 후 세션 채택](../../../../../Assets/MorakMorak/Runtime/Application/SessionSavePump.Offline.cs)

#### Unity Editor와 기기에서 수행할 작업

1. Step 11에서 Unity Editor의 **File → Build Profiles**에서 검증용 Android 프로필을 사용한다. 해당 프로필에만 Scripting Defines로 `MORAKMORAK_SAVE_VERIFICATION`을 추가하고 **Development Build**를 켜서 검증 APK를 빌드한다. 일반 APK는 Development Build를 끈 배포 프로필에서 빌드한다. 두 APK는 Step 10-1에서 정한 서로 다른 전용 앱 데이터에 설치한다. 이 기능의 Scene 설정은 없다. [Unity 6.3 Build Profiles](https://docs.unity.com/en-us/engine/6000.3/manual/building-and-publishing/build-settings/build-profiles-reference)
2. 기기 재현 단계에서 검증 APK의 실행 Activity를 대상으로 시작한다. 명령 예시는 `adb -s <기기-시리얼> shell am start -n <검증-APK-실행-컴포넌트> --es morakmorak.saveVerification settlement:after-current-name`이다. 새 프로세스의 `[MorakMorak.SaveVerification]` 시작 로그에서 선택값·슬롯·실제 저장 루트·API·프로세스 아키텍처를 확인한다. [Android 실행 인텐트 인수](https://developer.android.com/tools/adb#IntentSpec)
3. 원하는 `checkpoint=` 로그가 남으면 대상 검증 APK의 프로세스를 종료한다. 기록한 지점에서 호출은 종료 전까지 멈춰 있으므로 일반 앱 종료 동작을 기다릴 필요가 없다. Step 10-2 절차로 재실행 전 파일을 먼저 복사한 뒤, 같은 명령의 값을 `observe`로 바꿔 **새 프로세스**에서 시작한다. 마커가 출력되지 않았거나 종료 전 지정 경계가 유지됐음을 확인할 수 없다면 그 시점은 미실증으로 남긴다.

#### 정적 검증

- `Test-CSharpAnalysis.ps1 -SaveVerificationProfile`에서 일반 Android, Development Build만 적용한 Android, 전용 기호만 적용한 일반 Android, 두 기호를 모두 적용한 검증 Android, 두 기호를 적용한 Editor를 비교했다. 5개 프로필 모두 오류 0건이며, 검증 APK 조건에서만 시작 입력과 저장 중단 코드가 활성화됨을 소스 8개에서 확인했다. 4개 Android 프로필에서 동일한 기존 테마 필드 초기화 경고 `CS0649` 2건이 나왔다. 기본 Editor 분석에는 오류와 경고가 없었다.
- `Test-StaticProject.ps1`, `Test-Architecture.ps1`, `Test-Phase02Contracts.ps1`은 각각 종료 코드 0, 오류 0건이다. Roadmap 03 Phase 3의 정적 집계는 `Roadmap3Phase3PlannedCases`에서 확인한다. 기존 `Phase3PlannedCases`의 307건은 Roadmap 01 집계다. 결과 앵커와 `git diff --check`를 확인했다.
- 실제 Unity 컴파일·APK 빌드와 기기 동작은 후속 단계에서 확인한다. 다음은 Step 10-5 절차 통합과 기기 검증 인계다.

### Step 10-5 결과 (2026-12-24)

#### Step 11에 넘길 증거

1. 사용자가 Unity Editor에서 프로젝트를 열고 컴파일 결과를 확인한다. Unity 버전, 검증한 소스 상태, 컴파일 성공 여부와 오류·경고 원문을 기록한다.
2. 사용자가 Unity Test Runner의 **Edit Mode**에서 전체 테스트를 실행하고 결과 XML을 전달한다. Step 11에서 AI가 XML의 발견·실행·성공·실패·건너뜀과 관련 테스트 이름을 매니페스트에 대조한다. 정적 기준선은 전체 예정 4,018건, Roadmap 03 Phase 3 예정 407건이다. 실제 발견·실행 수는 XML을 확보한 뒤 채운다. [정적 등록과 집계](../../../../../Tools/Validation/README.md)
3. 사용자가 [Step 10-4의 프로필 설정](#step-10-4-결과-2026-12-24)으로 Android APK를 빌드하고 산출 APK 또는 결과를 전달한다. 빌드 성공 여부, 사용한 프로필·기호·Development Build 값과 소스 상태를 남긴다. APK 지문은 확보한 파일의 SHA-256으로 기록한다. 일반 APK와 검증 APK를 사용하는 이후 사례는 실제 앱 ID·APK 지문·설치 환경을 각각 연결한다.

#### 기기 실행 순서

1. 사례마다 식별자를 부여하고 별도 전용 앱 데이터의 사전 상태를 확보한다. 일반 APK는 `game-0003 / slot-0001`, 검증 APK는 `game-0003 / slot-0002`를 쓴다. 새 슬롯, 정상 C/B 또는 별도 수리용 사본 중 표에서 요구한 상태를 선택하고 초기 파일 버전을 기록한다. 중앙 비교 기준은 `A=게시 직전 C`, `P=게시 직전 B`, `N=이번 후보`다. [격리 환경과 기준 상태](#step-10-1-결과-2026-12-24)
2. 중단 사례는 검증 APK를 새 프로세스로 시작해 표의 입력을 지정한다. 시작 로그에서 슬롯·저장 루트·API·프로세스 ABI를 확인하고 지정한 `checkpoint=`와 작업 GUID를 보존한다. 관측이 중단 조건을 바꾸지 않고 파일을 읽을 수 있을 때 중단 직전 사본을 확보한다. 지정 지점에서 프로세스 종료 또는 별도 실증용 재부팅·전원 중단을 시행한다. [입력과 실행 방법](#step-10-4-결과-2026-12-24)
3. 앱을 열기 전에 별도 디렉터리로 파일을 복사한다. 검증 APK는 `observe`로 새 프로세스를 시작하고, 첫 복원·보류·지급 결과와 재실행 후 사본을 보존한다. 각 시점에 파일 부재·읽기 실패·미관측을 기록한다. 수리처럼 중단이 없는 사례는 같은 방식으로 사용자 승인 직전과 직후, 그리고 재실행 후의 사본을 남긴다. [수집 시점과 파일 비교](#step-10-2-결과-2026-12-24)

|적용 Step과 사례|준비 및 입력|파일·진단 판정|
|---|---|---|
|12~13 정상 동작 기준|전용 환경에서 일반 APK로 빈 슬롯을 승인해 시작하고, 저장과 정상 재실행 뒤 백그라운드·복귀를 실증한다. 검증 APK에서 `observe`로 이후 중단 사례용 기준도 별도로 만든다.|첫 게시에서 C가 생성되고 정상 회전에서는 B가 직전 C와 일치한다. 복귀 전후 영수증·소비 위치·정확 지급량을 남긴다.|
|16 W4 전|검증 APK의 정상 C/B 및 미소비 구간에서 `settlement:before-w4`에 도달한 뒤 종료한다.|C/B는 A/P를 유지한다. T가 N으로 남아 있어도 자동 승격이나 후보 지급이 없어야 한다. W5 미진입과 무변경 근거가 확보되면 `NotApplied`로 판정한다. 잔여 T 때문에 보류되는 경우 해당 증거와 진단을 함께 기록한다.|
|17 W5 중·W6 전|같은 기준 상태에서 실행을 나누어 `settlement:after-current-name`, `settlement:after-backup-name` 또는 `settlement:before-w6`을 사용한다. 링크 경로가 확인된 경우 원본 이름 제거 지점은 `settlement:after-source-removal`로 따로 실행한다.|C가 N으로 보이더라도 B·사본·게시 근거·동기화와 W6 확인을 함께 판정한다. 근거가 부족하면 `OutcomeUnknown`으로 기록하고 재관측에서 쓰기 및 재지급 보류를 확인한다. 포트 반환 소실과 동기화·읽기 실패의 재현 근거는 기존 대역 결과에 연결한다.|
|17 W6 확인 후·채택 전|정상 C/B와 미소비 구간에서 `settlement:after-w6`을 사용한다.|확정 신호, C=N/B=A, 필요한 게시 근거, 영수증을 대조한다. `WriteConfirmed` 세대와 소비 위치를 복원하고 같은 구간의 재지급이 없는지 확인한다. W6 파일 확정, 라이브 지급, 사용자 알림을 각각 기록한다.|
|19 수리·보류|Step 18에서 확보한 별도 시험 사본을 사용한다. 손상 C와 유효 B, 계보·정책 지문 불명, 게시 근거 누락을 각각 `observe`로 실행한다. B 복원과 명시 수리 승인은 해당 안내가 나타난 적격 사례에서 각각 수행한다.|승인 전 원상, 수리 후 C/B/Q와 기대 버전, 재실행 결과를 대조한다. 손상 C의 바이트를 Q에서 확인하고 유효 B가 보존되는지 확인한다. 근거 부족 사례는 실제 보류 진단·필드와 보존한 파일 상태를 기록한다.|
|21 재부팅·전원 중단|같은 기준 상태에서 별도 실행을 배정한다. 각 실행의 중단 유형, 마지막 관측 경계 및 장치 제어 방식을 기록한다. OS 재부팅과 제어 가능한 전원 중단을 각각 시행하고 부팅 후 앱 실행 전에 수집한다.|C/B와 게시 근거, 복원 세대, 지급·소비 위치를 대조한다. 프로세스 종료, OS 재부팅, 전원 중단은 각 실행에서 확보한 범위로 판정한다. 전원 중단을 제어하거나 입증할 수 없으면 해당 내구성은 미실증으로 남긴다.|

Step 17에서 프로세스 종료로 반환 자체를 볼 수 없었다면 실제 반환값은 미관측이다. `OutcomeUnknown`은 수집 증거에 따른 판정으로 기록하고 포트 진단 원문과 구별한다. 마커나 재실행 전 사본이 빠져 중단 위치를 특정할 수 없으면 해당 범위와 이유를 기록한다. 동일 파일이 재실행에서 확인되거나 `DirectorySync`가 보고되더라도, 그 사실만으로 재부팅 또는 전원 중단 내구성을 판정할 수 없다. [중단 위치와 대역 판정](#step-10-3-결과-2026-12-24)

#### 실행별 기록 양식

|기록 항목|남길 값|
|---|---|
|사례와 환경|Step·사례 ID·시도 번호, 소스와 APK SHA-256, 앱 ID·기기/AVD·OS·실행 API·프로세스 ABI, 게임/슬롯·실제 절대 경로, 초기 C/B와 미소비 구간|
|주입과 중단|입력값, 작업 GUID·마커·시각, 마지막 완료된 이름 변경·동기화·W6, 실제 중단 종류와 발생 확인 근거|
|시점별 파일|중단 직전·재실행 전·재실행 후 각각의 복사본 위치, 파일 역할·이름·수집 상태·바이트 길이·SHA-256, C/B/T/Q·회전 사본의 세대와 게시 근거 이름의 후보·직전 C/B 버전|
|결과와 판정|슬롯 `GetCapabilities`, 관측 가능한 `ObservedGuarantees`, 파일 확정 또는 보류와 진단 코드·필드, 재실행의 복원 세대, 영수증 범위·소비 위치·정확 지급량과 횟수, 알림, 결과(통과·실패·미실증) 및 근거 위치|

- `Test-Phase02Contracts.ps1`은 종료 코드 0, 오류 0건이다. `Roadmap3Phase3PlannedCases=407`, `TotalPlannedCases=4018`을 확인했다. 실행 결과 칸은 XML과 기기 증거를 확보한 후 채운다.
- `Test-StaticProject.ps1`과 `Test-Architecture.ps1`은 각각 종료 코드 0, 오류 0건이다. 문서의 정산 중단 입력 6개를 구현의 허용 값과 대조하고 결과 앵커와 `git diff --check`를 확인했다.
- 통합 절차와 결과 양식을 인계하여 Step 10-5와 상위 Step 10을 완료했다. 이번 단계의 별도 수동 작업이나 Scene 설정은 없다. 사용자 Editor 컴파일·전체 Edit Mode 실행·Android APK 빌드는 Step 11에, 기기 실증은 Step 12~13·16~17·19·21에 인계한다.

## Step 11 실행 단위

최종 정적 검사는 사용자 Editor 실행에 앞서 수행할 수 있다. Editor 컴파일 결과, Edit Mode XML, APK는 서로 다른 증거다. 컴파일을 확인한 뒤 전체 Edit Mode 실행과 Android 검증 APK 빌드는 같은 소스 기준에서 독립적으로 진행할 수 있다. 각 결과가 들어오는 대로 대조하고 마지막에 Step 12로 인계한다. [Step 10의 증거 인계](#step-10-5-결과-2026-12-24)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|11-1 최종 정적 검사와 예정 사례 기준선|10|AI가 현재 소스·설정과 등록 매니페스트를 기준으로 C#·아키텍처·프로젝트·저장 관련 정적 검사, Android 준비와 검증 전용 코드의 기호별 포함 여부를 확인한다. 전체 및 Roadmap 03 Phase 3 예정 사례를 다시 집계한다.|검증에 사용한 소스 상태, 검사별 종료 코드, 기존 경고와 신규 지적, XML 대조에 쓸 전체·Phase 3 예정 수와 테스트별 분류를 남긴다. [검사 결과와 예정 사례](#step-11-1-결과-2026-12-24)|완료 (2026-12-24)|
|11-2 Unity Editor 컴파일 결과 확보|11-1|사용자가 기준 소스로 프로젝트를 열어 Unity Editor 컴파일을 확인한다. AI는 Editor 버전·검증한 소스 상태·성공 여부와 보고한 오류·경고를 대조한다.|컴파일 성공을 기록하고 오류가 있다면 수정·재확인한다. 테스트나 APK에 영향을 주는 수정이 들어가면 해당 정적 기준과 이후 실행 증거를 새 소스 기준으로 맞춘다. [컴파일과 임포트 확인](#step-11-2-결과-2026-12-24)|완료 (2026-12-24)|
|11-3 전체 Edit Mode 실행과 XML 대조|11-2|사용자가 Unity Test Runner에서 전체 Edit Mode를 실행해 XML을 전달한다. AI는 XML 지문·실행 환경과 전체 및 Phase 3 결과를 정적 매니페스트에 대조한다.|발견·실행·성공·실패·건너뜀을 각각 기록한다. 테스트명과 사례 수의 차이, 실패·건너뜀 원인을 확인하고 필요한 수정·재실행 결과를 반영한다. [최종 실행 및 XML 대조](#step-11-3-최종-실행-결과-2026-12-24)|완료 (2026-12-24)|
|11-4 Android 검증 APK 빌드 결과 대조|11-2|사용자가 Step 10-4의 검증 프로필로 Android APK를 빌드한다. AI는 산출 APK와 빌드 기록을 소스 상태, 앱 ID, Development Build 및 검증 기호 설정에 연결하고 APK의 SHA-256을 확인한다.|검증 APK가 실제로 생성됐으며 사용한 설정과 지문을 추적할 수 있어야 한다. 일반 APK의 확보 여부와 Step 12 준비 상태도 기록한다. 기기 설치·기동 증거는 후속 실증에서 수집한다. [검증 APK 결과](#step-11-4-결과-2026-12-24)|완료 (2026-12-24)|
|11-5 최종 검증 결과 대조와 Step 12 인계|11-3, 11-4|AI가 최종 소스 기준의 정적 검사, Editor 컴파일, XML, APK 기록을 한데 대조한다. Step 12에 사용할 일반 APK·격리 슬롯과 이후 중단 사례용 검증 APK를 연결해 기록한다.|수정으로 무효화된 증거나 필수 결과 누락을 확인한다. Step 11의 완료 여부와 Step 12에서 확인할 빈 슬롯·저장·정상 재실행 항목을 남긴다. [최종 결과와 Step 12 인계](#step-11-5-결과-2026-12-24)|완료 (2026-12-24)|

### Step 11-1 결과 (2026-12-24)

#### 검사 입력과 예정 사례

- 기준 커밋은 `94ead924c4696672e046047184e79e2451bf4505`다. 커밋 이후 작업 트리 변경과 미추적 C# 파일을 포함했다. `Assets/MorakMorak`, `Tools/Validation`, `AI/00_Project`, `Packages`의 C#·어셈블리 정의·PowerShell·JSON 입력(`PresentationPackages` 아래 제외)과 `ProjectSettings/ProjectVersion.txt`·`ProjectSettings/ProjectSettings.asset`을 합해 696개 파일을 대조했다. 파일별 SHA-256과 상대 경로를 정렬한 목록의 SHA-256은 `ff2e0e97a7cdf4c4d2b0f83546f682a3ae883e922c2e961d3431d413b05ac941`이다.
- `Test-Phase02Contracts.ps1`은 종료 코드 0, 오류 0건이다. 전체는 **1,491개 메서드·4,018개 예정 사례**, Roadmap 03 Phase 3은 **31개 테스트 파일·95개 메서드·407개 예정 사례**였다. XML 대조는 검사 출력의 `Methods`를 기준으로 전체 테스트 이름·파일·로드맵·Phase·Step·메서드별 예정 사례를 연결한다. 실제 발견·실행 수는 Step 11-3에서 XML로 확인한다. [등록 매니페스트](../../../../../Tools/Validation/Roadmap03Verification.json) · [집계 도구](../../../../../Tools/Validation/Test-Phase02Contracts.ps1)

|Roadmap 03 Phase 3 등록 Step|파일|메서드|예정 사례|
|---|---:|---:|---:|
|4|2|13|51|
|5|4|14|50|
|6|7|17|100|
|7|8|25|130|
|8|7|16|56|
|9|3|10|20|
|합계|31|95|407|

#### 확인한 정적 결과

- `Invoke-Validation.ps1` 원본 작업 트리 실행은 종료 코드 1(`Failed`)이다. 전체 27개 중 18개 검사가 종료 코드 0이었다. 작업 폴더의 임시 경로 쓰기 제한으로 중단된 8개 검사(`FeatureGraphTools`, `PrototypePolicyTools`, `PrototypeGame`, `PresentationTools`, `Roadmap02InventoryTools`, `AndroidPreparationTools`, `FeaturePreparationTools`, `ValidationTools`)는 비 Scene 입력 1,585개의 SHA-256을 원본과 대조한 격리 사본에서 각각 종료 코드 0·오류 0건으로 재확인했다. 마지막 1개는 아래 `ProjectBaseline` 지적이다. 검사 후 원본 입력 지문을 재대조해 바이트 변경 0건을 확인했다.
- 기본 `Test-CSharpAnalysis.ps1`은 8개 어셈블리·558개 소스에서 종료 코드 0, 오류·경고 0건이다. 같은 통합 실행의 `StaticProject`, `Architecture`, `SavePolicy`, `OfflinePolicy`, `AndroidPreparation`도 각각 종료 코드 0, 오류 0건이다. Android 설치 준비 검사에서 SDK/API와 AVD 이미지 설정을 확인했으며 기기 실행 호환성은 미검증이다.
- `Test-CSharpAnalysis.ps1 -SaveVerificationProfile`의 Android 4개 조합과 검증 기호를 포함한 Editor 조합은 각각 종료 코드 0, 오류 0건이다. 관련 소스 8개에서 Android 플레이어에 `DEVELOPMENT_BUILD`와 `MORAKMORAK_SAVE_VERIFICATION`이 모두 있는 경우에만 검증 입력과 중단 지점이 포함됐다. Android의 4개 조합은 `ThemeAssetCatalogV2.cs`의 기존 `CS0649` 경고 2건(`_descriptor`, `_validatedFingerprint`)으로 일치했고 Editor 조합은 경고 0건이다.
- 저장·오프라인 고정 입력은 `Test-SavePolicyCases.ps1 -JsonReport` 63건, `Test-OfflinePolicyCases.ps1 -JsonReport` 55건, `Test-SavePolicyCrossCases.ps1 -JsonReport` 56건, 같은 교차 검사에 `-OfflineLedger`를 추가한 원장 50건을 대조했다. 네 실행 모두 종료 코드 0, 오류 0건이다.
- `Test-ProjectBaseline.ps1`은 종료 코드 1이다. 미생성 `.meta` 41건은 현재 미추적 C# 소스 41개와 정확히 일치했다. 나머지 6건은 `Renderer2D.asset`에 대해 열려 있는 기존 GUID 지적과 메시지까지 일치했다. 사용자가 Step 11-2에서 Unity Editor로 프로젝트를 열어 임포트와 컴파일을 확인하면 AI가 메타데이터 검사를 다시 수행한다. 이 작업에 별도 Scene 수정이나 수동 `.meta` 작성은 필요하지 않다. [기존 GUID 지적](../../../../../Tools/Validation/KnownFindings.json)
- 정적 검사와 예정 사례 기준선을 기록해 Step 11-1을 완료했다. Step 11-2에서 사용자 Editor 임포트·컴파일 결과를 확인한다. Unity 빌드와 Test Runner는 이번 단계에서 실행하지 않았다.

### Step 11-2 결과 (2026-12-24)

- 사용자가 Unity 스크립트 컴파일 성공과 예상치 못한 오류·경고가 없었다고 보고했다. 프로젝트 지정 Editor는 6000.3.5f2이며 실행 버전 원문은 별도로 제공되지 않았다.
- 임포트 후 `Test-ProjectBaseline.ps1`에서 새 C# 파일의 미생성 `.meta`는 41건에서 0건으로 줄었다. 기존 `Renderer2D.asset` GUID 지적 6건이 남아 검사 종료 코드는 1이다. 사용자 컴파일 근거와 임포트 결과를 기록하여 Step 11-2를 완료했다.

### Step 11-3 초기 실행 결과 (2026-12-24)

사용자 실패 로그에 25건이 있었고 전체 결과 XML은 아직 없다. 7개 Edit Mode 테스트 파일을 보완했다.

|실패 사례|보완|
|---|---|
|Android 신규 생성 보장 검사 5건|신규 생성과 회전 보장이 없어도 손상 현재본의 교체 수리가 가능하면 `AtomicRepairPreservingBackup`과 `DirectorySync`가 남는 계약에 맞췄다. 실패한 생성 요청을 실제로 거절하는 검증은 유지했다.|
|게시 근거 생성·회전·보존 13건|로그에 찍힌 실패 경로가 270자였다. Windows에서 임시 테스트 디렉터리 이름을 줄여 게시 근거 파일명과 파일 형식을 그대로 검증한다.|
|Android 회전의 닫기 실패 4건|대역이 이름을 바꾸는 데 사용한 슬롯 핸들에서만 닫기 실패를 유발하도록 했다. 중간 경로 재검증이 열어 본 별도 핸들은 정상적으로 닫힌다.|
|수리 요청 입장 검사 3건|선택된 복원 후보를 기본 입력으로 사용하고 다른 세대 사례에서만 후보를 바꿨다. 새 작업 ID와 저장 보장 검사가 다른 원인으로 먼저 거절되지 않도록 했다.|

수정은 테스트와 대역에 한정했다. C# 정적 분석과 등록 검사를 다시 수행했다. 전체 4,018건·Roadmap 03 Phase 3 407건의 예정 수를 유지한다. 사용자가 수정 후 전체 Edit Mode를 다시 실행하고 XML을 전달하면 실제 결과를 대조한다. Step 11-3은 재실행 결과를 받을 때까지 완료 처리하지 않는다.

### Step 11-3 두 번째 실행 결과 (2026-12-24)

- 사용자가 Edit Mode 재실행에서 실패 6건을 보고했다. 전체 결과 XML은 아직 없다.
- W6 재읽기 실패 5건은 현재본 읽기 성공과 전체 게시 검증을 구분한다. B 부재·변경·바이트 불일치·예상 밖 B·B 읽기 응답 소실에서 현재본 관측은 보존하지만 `OutcomeUnknown`이며 `VerifiedCurrent`는 비어 있어야 한다. 해당 기대를 수정하고 기존 파일 관측과 새 쓰기 차단을 계속 검증한다. [W6 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSavePublicationVerificationTests.cs)
- 스테이징 중단 1건은 저장 포트의 `TimeoutException`이 `StorageTemporaryWriteFailed`로 분류됨을 확인한다. 예외 이름 보존, 임시본 쓰기 결과 불명, 원래 티켓, 남아 있는 1바이트와 게시 미진입을 단언한다. [스테이징 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/SessionProgressSaveTests.cs)
- 테스트 파일 2개를 수정했다. C# 정적 분석과 등록 검사 모두 종료 코드 0, 오류 0건이다. 전체 예정 4,018건과 Roadmap 03 Phase 3 예정 407건을 다시 확인했다. 다음 전체 Edit Mode 실행과 XML을 받은 뒤 실제 결과를 대조한다.

### Step 11-3 최종 실행 결과 (2026-12-24)

- 사용자가 Unity 스크립트 컴파일 성공과 Edit Mode 4,018건 성공을 보고했다. 두 실행 모두 예상치 못한 오류와 경고는 없었다고 확인했다.
- 이 프로젝트의 로컬 `TestResults.xml`은 2026-12-24 18:27:04~18:28:16 KST의 실행을 기록한다. 결과는 `Passed`이며 XML의 SHA-256은 `4011c716d3375eb39fb9a605b54370a4e96937fff22b470ed32aa3a5d83460b8`이다.

|범위|발견|실행|성공|실패|건너뜀|
|---|---:|---:|---:|---:|---:|
|전체 Edit Mode|4,018|4,018|4,018|0|0|
|Roadmap 03 Phase 3|407|407|407|0|0|

- XML의 클래스와 메서드 이름을 `Test-Phase02Contracts.ps1`의 현재 등록 집계와 대조했다. 1,491개 메서드의 사례 수 차이와 미등록 메서드는 각각 0건이다. 버전과 상세 컴파일 진단은 기존 사용자 보고 범위로 유지한다. Step 11-3을 완료했으며 다음은 Step 11-4 Android 검증 APK 빌드 결과 대조다.

### Step 11-4 사전 검사 (2026-12-24)

- `Test-AndroidPreparation.ps1` 종료 코드 0, 오류 0건이다. 프로젝트 입력은 Unity 6000.3.5f2, 앱 ID `com.morakmorak.prototype.game0003`, IL2CPP·ARM64, 최소 SDK 25·대상 SDK 36과 일치했다. `Test-CSharpAnalysis.ps1`의 `AndroidRelease`와 `AndroidVerification` 프로필은 각각 종료 코드 0, 오류 0건이다. 양쪽 모두 기존 테마 초기화 경고 2건이며 검증 경계 소스 8개를 대조했다.
- 작업 폴더에서 확인한 Android APK 두 개는 각각 2026-11-26과 2026-12-08의 이전 산출물이었다. 현재 소스로 빌드한 검증 APK와 Step 12용 일반 APK는 확보 대기다. 실제 APK의 설정·SHA-256은 산출물을 확보한 뒤 기록한다.
- 사용자는 Unity Editor의 검증용 Android Build Profile에서 `MORAKMORAK_SAVE_VERIFICATION`을 추가하고 **Development Build**를 켠 상태로 APK를 빌드한다. APK 파일 경로, 사용한 프로필 이름과 빌드 결과를 전달한다. 일반 APK도 만들 경우 배포 프로필에서 파일명을 구분한다. AI가 APK의 지문과 패키지 정보를 대조한다. 이 단계에 Scene 설정과 Test Runner 재실행은 필요하지 않다. [검증용 빌드 설정](#step-10-4-결과-2026-12-24)

### Step 11-4 결과 (2026-12-24)

- 사용자가 `Builds/Android/Roadmap03-Phase03-Step11-4/MorakMorak-SaveVerification.apk`의 빌드 완료를 보고했다. Unity Editor 6000.3.5f2 로그에서 해당 출력 경로와 18:55:10 KST의 `Succeeded`를 확인했다. 로그에는 `Android Save Verification` 프로필 임포트 기록이 있다. 같은 빌드 시간대의 Android 플레이어 컴파일 응답 파일에서 `UNITY_ANDROID`, `DEVELOPMENT_BUILD`, `MORAKMORAK_SAVE_VERIFICATION`을 확인했다.
- APK는 48,730,976바이트이며 SHA-256은 `ce34747057bd3be38749d8104e5223f460f6631013ffff69d29ed2203ff77807`이다. `aapt2`로 매니페스트의 앱 ID `com.morakmorak.prototype.game0003`, 버전 `1.0`(코드 1), 최소 SDK 25·대상 SDK 36, `debuggable=true` 및 시작 Activity `com.unity3d.player.UnityPlayerGameActivity`를 확인했다.
- APK에 `arm64-v8a`의 `libil2cpp.so`와 `libunity.so`가 포함됐다. IL2CPP 메타데이터에서 검증 타입, `morakmorak.saveVerification` 입력 키, 로그 마커, 중단 지점 문자열의 포함도 확인했다. 이 증거는 산출물의 정적 확인이며 실제 실행과 중단 지점 도달은 기기에서 검증한다.
- 기준 커밋은 `94ead924c4696672e046047184e79e2451bf4505`다. 작업 트리의 `Assets/MorakMorak`·`Packages` 아래 C#·어셈블리 정의·JSON과 `ProjectSettings`의 프로젝트 버전·Player 설정을 합한 616개 입력의 파일별 SHA-256과 상대 경로 목록 지문은 `89369353f6db4cd5909a9d0ccebadc770db1507c18511af24b037038be0bc928`이다. 이 범위에 APK 생성 이후 수정 시각을 가진 파일은 없었다.
- 검증 APK 확보와 정적 대조를 완료했다. Step 12의 정상 동작 기준에 필요한 현재 소스의 일반 APK는 확보 대기다. 다음은 Step 11-5 최종 결과 대조와 Step 12 인계다.

### Step 11-5 결과 (2026-12-24)

#### 최종 증거 대조

|증거|확인 결과|
|---|---|
|정적 검사와 임포트|현재 등록 집계는 전체 4,018건, Roadmap 03 Phase 3 407건이며 오류 0건이다. 새 스크립트의 `.meta` 누락은 임포트로 해소됐고 `Renderer2D.asset`의 등록된 GUID 지적 6건과 Android 정적 분석의 기존 테마 경고 2건을 인계한다.|
|Editor 컴파일과 Edit Mode|사용자가 컴파일 성공과 예상치 못한 오류·경고 없음, 전체 Edit Mode 성공을 보고했다. `TestResults.xml` 지문이 Step 11-3 기록과 일치했다. 전체 4,018건과 그중 Roadmap 03 Phase 3 407건이 모두 통과했고, 실패·건너뜀 및 1,491개 메서드의 예정 사례 수 불일치는 각각 0건이다.|
|Android 검증 APK|사용자 빌드 성공 로그와 APK를 대조한 Step 11-4의 SHA-256이 현재 파일과 일치했다. `com.morakmorak.prototype.game0003`, IL2CPP·ARM64, 최소 API 25·대상 API 36, Development Build와 검증 기호가 연결된 산출물이다.|

Step 11-4에 기록한 616개 입력의 목록 지문을 다시 계산해 일치함을 확인했다. Edit Mode 시작 후 수정 시각을 가진 파일은 이 목록에서 `ProjectSettings/ProjectSettings.asset` 하나였다. Step 11-1의 사본과 비교하면 `InputSystem_Actions.inputactions` 선로딩과 Android 기본 텍스처 압축 설정이 추가됐다. Edit Mode XML은 사용자 실행의 증거로 유지하며, Android 플레이어의 실제 시작·입력·저장 동작은 Step 12에서 확인한다. [Edit Mode 결과](#step-11-3-최종-실행-결과-2026-12-24) · [검증 APK 결과](#step-11-4-결과-2026-12-24)

#### Step 12 인계

- 정상 시작·저장·재실행에는 현재 소스의 일반 Android APK와 격리 환경의 `game-0003 / slot-0001`을 사용한다. 작업 폴더에 현재 소스의 일반 APK는 아직 없다. 기기 실증 전에 사용자가 Unity Editor의 일반 Android 프로필에서 **Development Build**를 끄고 전용 `MORAKMORAK_SAVE_VERIFICATION` 기호가 없는 설정으로 APK를 빌드해 경로를 전달한다. AI가 APK 지문과 패키지 설정을 확인한다.
- 일반 APK로 빈 슬롯 안내와 명시 승인 전 C/B 부재를 확인하고, 승인 뒤 첫 C 생성과 자동화 구매·진행분 저장을 확인한다. 정상 종료 후 같은 슬롯으로 재실행해 재화·구매·부분 주기·정산 기준과 C/B 대응을 대조한다. 기존 슬롯의 시작 화면도 기록한다. [정상 동작 기준 상태](#step-10-1-결과-2026-12-24) · [기기 수집 절차](#step-10-5-결과-2026-12-24)
- `MorakMorak-SaveVerification.apk`는 별도 전용 앱 데이터의 `game-0003 / slot-0002`에서 다음 중단 실증에 사용한다. 두 APK의 앱 ID가 같으므로 각 검증의 앱 데이터를 격리한다.
- Step 11-5와 상위 Step 11을 완료했다. 일반 APK 빌드는 Step 12의 기기 검증 준비에 남아 있다. 이번 대조에는 Unity 빌드, Test Runner 재실행, Scene 작업이 필요하지 않았다.

## Step 12 실행 단위

일반 APK 확보와 패키지 대조는 기기 실행과 별도로 끝낼 수 있다. 기기 검증은 빈 슬롯 안내, 명시 승인 후 첫 저장, 진행 후 저장 회전, 정상 종료와 재실행 순서로 진행한다. 명시 승인과 첫 저장 뒤에는 초기 상태가 바뀌므로 각 단계의 증거를 보존한 뒤 다음 단계로 넘어간다. [Step 11에서 넘긴 준비 사항](#step-12-인계) · [파일 수집 기준](#step-10-2-결과-2026-12-24)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|12-1 일반 Android APK 확보와 정적 대조|11|사용자가 현재 소스의 일반 Android 프로필에서 Development Build를 끄고 `MORAKMORAK_SAVE_VERIFICATION`이 빠진 설정으로 APK를 빌드한다. AI는 산출 파일과 빌드 기록을 대조한다.|같은 기준 소스의 빌드 결과, APK 경로·SHA-256, 앱 ID·SDK·ABI 및 일반 배포 설정을 기록한다. [일반 APK 결과](#step-12-1-결과-2026-12-24)|완료 (2026-12-24)|
|12-2 격리 환경 설치와 빈 슬롯 안내 확인|12-1|사용자가 새 전용 앱 데이터의 기기 또는 AVD에 일반 APK를 설치하고 `game-0003 / slot-0001`에서 시작 안내까지만 진행한다.|실제 설치·기동 결과, 기기와 앱·슬롯, 확인 가능한 실행 환경과 저장 루트를 기록한다. 새 게임 승인을 누르기 전 빈 슬롯 안내를 보존하고 확인 가능한 경로에서 C/B 부재를 대조한다. 파일을 읽을 수 없으면 그 범위를 기록한다. [재검증 결과](#step-12-2-재검증-결과-2026-12-24)|완료 (2026-12-24)|
|12-3 새 게임 명시 승인과 첫 저장 확인|12-2|사용자가 빈 슬롯 안내에서 **Start New Game**을 승인한다. 플레이 진행이나 추가 저장으로 상태를 바꾸기 전에 첫 저장과 초기 세션을 관측한다.|승인 뒤 세션 시작과 첫 현재본 C를 확인한다. 파일 증거를 확보할 수 있으면 C 세대 1과 정상 이전본 B 부재를 기록한다. [빈 슬롯과 첫 저장 기준](#step-10-1-결과-2026-12-24) · [기기 관측 결과](#step-12-3-기기-관측-결과-2026-12-24)|완료 (2026-12-24) · 첫 게시 시점·파일 증거 미관측|
|12-4 자동화 구매와 진행 저장·회전 확인|12-3|사용자가 자동화를 구매하고 진행을 바꾼 뒤 정상 저장을 확인한다. 재화·구매 상태·부분 주기·정산 기준과 저장 전후의 C/B 증거를 재실행 전 기준으로 남긴다.|확인한 회전에서 C는 새 세대, B는 해당 회전 직전 C와 일치해야 한다. 여러 번 저장됐다면 마지막으로 확인한 C/B 쌍과 그 직전 세대를 기록한다. [회전 검증 결과](#step-12-4-회전-검증-결과-2026-12-25)|완료 (2026-12-25)|
|12-5 정상 종료·재실행과 Step 13 인계|12-4|일반 종료 흐름을 거쳐 같은 APK와 슬롯을 다시 실행한다. 재실행 직후 상태와 기존 슬롯의 시작 화면을 기록하고 재실행 전 기준과 대조한다.|재화·구매·부분 주기·정산 기준이 복원됐는지 확인한다. 종료나 재실행 중 새 게시·정산이 있으면 발생 순서를 기록하고 해당 결과를 대조한다. 빈 슬롯 안내와 기존 슬롯 시작을 비교하고 Step 13에 정상 저장 기준과 미실증 항목을 넘긴다. [기기 관측과 후속 진단](#step-12-5-기기-관측과-후속-진단-2026-12-25) · [정상 재실행 결과와 인계](#step-12-5-정상-재실행-결과와-인계-2026-12-25)|완료 (2026-12-25)|

### Step 12-1 사전 검사 (2026-12-24)

- 현재 입력 616개의 목록 지문은 Step 11-4의 `89369353f6db4cd5909a9d0ccebadc770db1507c18511af24b037038be0bc928`과 일치했다. `Test-AndroidPreparation.ps1`과 `Test-CSharpAnalysis.ps1 -SaveVerificationProfile AndroidRelease`는 모두 종료 코드 0, 오류 0건이다. AndroidRelease 정적 분석은 관련 소스 8개에서 검증 전용 분기 제외를 확인했고 기존 테마 경고 2건을 보고했다.
- 현재 작업 폴더와 로컬 Editor 빌드 기록에서 확인한 최신 Android 산출물은 Step 11-4의 검증 APK다. 일반 APK 두 개는 이전 빌드다. 현재 소스로 생성한 일반 APK와 빌드 결과를 확보한 뒤 SHA-256, 매니페스트, 포함 ABI와 검증 전용 기호 제외 여부를 대조한다.
- 사용자는 Unity Editor의 일반 Android Build Profile을 활성화하고 **Development Build**, **Export Project**, **Build App Bundle (Google Play)**을 끈다. 일반 프로필에는 `MORAKMORAK_SAVE_VERIFICATION`을 추가하지 않는다. **Build**로 예를 들어 `Builds/Android/Roadmap03-Phase03-Step12/MorakMorak.apk`에 저장하고 APK 경로와 사용한 프로필 이름을 전달한다. Scene 설정과 Test Runner 재실행은 필요하지 않다. [일반 APK와 검증 APK 사용 범위](#step-11-5-결과-2026-12-24)

### Step 12-1 결과 (2026-12-24)

- 사용자가 `Builds/Android/Roadmap03-Phase03-Step12/MorakMorak.apk`의 빌드 성공을 보고했다. Unity Editor 6000.3.5f2 로그에서 같은 출력 경로와 19:37:02 KST의 `Succeeded`를 확인했다. APK는 39,234,765바이트이며 SHA-256은 `02568a47e220c1f6ab7a3b67429a9b0dc0ccfd02202335b977e745fe14d168d8`이다.
- 매니페스트와 패키지 내용을 대조했다. 앱 ID는 `com.morakmorak.prototype.game0003`, 버전은 `1.0`(코드 1), 최소 API 25·대상 API 36이며 시작 Activity는 `com.unity3d.player.UnityPlayerGameActivity`다. `arm64-v8a`의 `libunity.so`와 `libil2cpp.so`를 확인했다.
- 해당 시간대 Android 컴파일 응답 파일에는 `UNITY_ANDROID`가 있으며 `DEVELOPMENT_BUILD`와 `MORAKMORAK_SAVE_VERIFICATION`은 없다. APK는 디버그 가능으로 표시되지 않았고 IL2CPP 메타데이터에서 검증 타입·인텐트 키·로그 마커·중단 지점 문자열이 제외됐음을 확인했다.
- 현재 입력 616개의 목록 지문은 Step 11-4와 같고, 그 범위에 APK 생성 뒤 수정된 파일은 없다. Step 12-1을 완료했다. 다음 Step 12-2에서 사용자에게 이 APK를 전용 환경에 설치하고 `game-0003 / slot-0001`의 빈 슬롯 안내까지만 관측하도록 인계한다. 새 게임 승인은 Step 12-3에서 수행한다. [격리 환경과 초기 상태](#step-10-1-결과-2026-12-24)

### Step 12-2 사전 대조 (2026-12-24)

- 일반 APK `Builds/Android/Roadmap03-Phase03-Step12/MorakMorak.apk`의 SHA-256이 Step 12-1 기록과 일치했다. 일반 시작의 슬롯은 `slot-0001`이다. 빈 슬롯 판정과 `AtomicCreate` 사전 확인이 통과하면 `game-0003 / slot-0001`, `This save slot is empty.`, **Start New Game**이 표시된다. 새 게임을 만드는 호출은 승인 입력에서 시작한다. [시작 화면과 기본 슬롯](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [빈 슬롯 판정과 승인](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductController.Startup.cs)
- 저장소의 슬롯 디렉터리는 앱의 `Application.persistentDataPath` 아래 `saves/game-0003/slot-0001/`이다. 승인 전 파일 확인 대상은 C(`progress.json`)와 B(`progress.last-good.json`)다. APK의 ARM64 패키징과 준비 프로필의 AVD 설정은 이전에 확인했다. 실제 실행 API·프로세스 ABI·절대 저장 루트는 기기에서 확인 가능한 범위를 기록한다. [슬롯 저장 경로](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveFileStore.cs) · [Unity 저장 경로](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/application/persistentdatapath)

#### 사용자 기기 작업

1. 이 앱 ID의 기존 데이터가 없는 전용 AVD 또는 기기에서 일반 APK를 설치한다. AVD에서는 APK를 에뮬레이터 창에 끌어 놓을 수 있다. 실제 기기에서 ADB를 쓴다면 대상 시리얼을 지정하고 프로젝트 루트에서 `adb -s <기기-시리얼> install "Builds/Android/Roadmap03-Phase03-Step12/MorakMorak.apk"`를 실행한다. 검증 APK나 기존 플레이 데이터가 있는 환경과 앱 데이터를 공유하지 않는다. [에뮬레이터 설치](https://developer.android.com/studio/run/emulator-install-add-files) · [ADB 설치](https://developer.android.com/tools/adb#move)
2. 앱을 열고 빈 슬롯 화면까지 확인한다. **Start New Game은 누르지 않는다.** 화면 캡처 또는 표시 문구와 슬롯 ID를 남긴다. 빈 슬롯 안내 대신 오류 화면이 뜨면 표시된 진단 코드를 기록한다.
3. 해당 슬롯 경로를 읽을 수 있으면 승인 전 C/B의 목록 또는 부재 근거를 기록한다. 접근이 제한되면 `읽기 실패` 또는 `미관측`으로 남긴다. 기기 모델 또는 AVD 이름과 Android 버전·API, 설치 및 기동 결과, 화면 증거, 확인한 파일 상태를 전달한다. [파일 상태 기록 기준](#step-10-2-결과-2026-12-24)

이번 단계의 정적 대조를 마쳤다. 실제 설치·기동과 승인 전 화면 증거를 받을 때까지 Step 12-2를 대기 상태로 둔다. Unity 빌드, Test Runner 재실행, Scene 설정은 필요하지 않다.

### Step 12-2 AVD 보고와 UI 수정 (2026-12-24)

- 사용자는 일반 APK가 1080×2400, 420 dpi AVD에서 기동했고 자원·초당 생산·획득·자동화 UI의 크기는 적절하지만 중앙 안내 문구를 읽기 어렵다고 보고했다. 빈 슬롯 안내가 정상적으로 읽히는지는 수정 APK로 다시 확인한다.
- 중앙 안내는 `PrototypeGameBootstrap`이 `OnGUI`와 `GUILayout`으로 그리던 화면이었다. 새 게임·이전본 복원·시작 오류와 재시도·수리 승인과 결과를 `PlayerGameplay.uxml`과 `PlayerGameplay.uss`에 미리 배치했다. 기존 `PlayerGameplayHost`가 같은 `UIDocument`의 버튼·안내문에 연결하며 표시 중 게임 입력을 차단한다. Editor 미리보기에서만 사용하는 동적 UI 팩터리는 플레이어 컴파일 대상에서 제외했다. [작성된 화면](../../../../../Assets/MorakMorak/UI/PlayerGameplay.uxml) · [화면 연결](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PlayerSavePrompt.cs)
- 13개 UI 이름과 타입을 작성된 UXML과 대조했다. C# Editor·AndroidRelease 정적 분석, 프로젝트 구조, 테마 에셋 및 테스트 등록 검사를 수행했다. AndroidRelease에는 기존 테마 경고 2건이 남아 있다.
- 사용자 재검증은 Unity Editor가 변경된 UXML·USS와 새 스크립트를 임포트한 뒤 기존 일반 Android 프로필로 빌드한 APK를 사용한다. Scene 연결 변경은 없다. 수정 APK 경로와 같은 AVD의 중앙 안내 캡처를 남긴다. **Start New Game** 승인은 Step 12-3에서 진행한다. 기존 APK의 지문은 Step 12-1 당시 결과로 유지하고 재빌드한 APK의 지문을 별도로 확인한다. 이후 중단 실증에도 최신 UI를 포함한 검증 APK를 사용한다.

### Step 12-2 저장소 및 Editor 테마 오류 (2026-12-24)

- 사용자가 수정 APK에서 시작 오류 안내를 읽을 수 있음을 보고했다. AVD `emulator-5554`의 실제 API는 37이고 설치 패키지의 primary ABI는 `arm64-v8a`다. Logcat의 `StorageCapabilityUnavailable Field=storage`는 Android 어댑터 조립 뒤 빈 슬롯의 저장 보장을 확인하는 분기에 대응한다. 저장 경로 `/storage/emulated/0/Android/data/com.morakmorak.prototype.game0003/files/saves/game-0003/slot-0001/`의 읽기 전용 목록에는 `progress.lock`만 있고 C/B는 부재했다. 정확히 실패한 파일 연산은 기존 로그에서 확인하지 못했다.
- Android 플레이어가 신규 생성 보장을 얻지 못하면 `[AndroidSaveCapability]` 로그에 검사 단계, 지원 모드와 경로·이름 변경·덮어쓰기 없는 이름 변경·링크의 errno를 남기도록 했다. 저장 위치와 보장 조건은 유지한다. 업데이트한 일반 APK를 사용자 Editor에서 빌드·재설치하고 같은 화면을 띄운 뒤 해당 로그로 실패 지점을 확인한다.
- Editor Play의 `UnvalidatedUnityThemeCatalog`는 Warm/Cool v2 카탈로그의 검증 지문과 검증된 참조 목록이 비어 있는 것을 확인했다. Play를 중지한 뒤 `Assets/MorakMorak/Art/ThemeMediaV2`의 `warm-catalog-v2.asset`과 `cool-catalog-v2.asset`을 각각 Inspector에서 열고 **참조 해석 / 구조 검증 / 봉인**을 실행한다. Inspector는 미설정 상태인 두 기본 카탈로그에 대응 테마 JSON(Warm `theme-0001.json`, Cool `theme-0002.json`), 기본 Shader `Sprite-Unlit-Default`, 효과 Shader `ParticlesUnlit`을 채운다. 세 참조는 카탈로그별로 저장되며, 직접 변경한 값은 Inspector를 다시 열어도 유지된다. 봉인 성공 시 에셋을 저장하므로 두 카탈로그를 봉인한 뒤 Play로 확인한다. [카탈로그 Inspector](../../../../../Assets/MorakMorak/Editor/ThemeAssetCatalogV2Editor.cs) · [프로젝트 호스트 Shader](../../../../../Assets/MorakMorak/Editor/PrototypeThemeSupplyAuthoring.cs)
- AndroidRelease와 AndroidVerification 정적 C# 분석 및 프로젝트 정적 검사가 통과했다. 빈 슬롯 승인 안내를 확인할 때까지 Step 12-2는 대기이며 **Start New Game**은 Step 12-3에서 진행한다.

### Step 12-2 Android 저장 경로 수정 (2026-12-24)

- 같은 AVD에 진단 APK를 설치한 뒤 `required=AtomicCreate supported=RepairOccupied phase=PublicationOperations pathErrno=0 renameErrno=0 noReplaceErrno=2 linkErrno=13`을 확인했다. 이전 경로는 디렉터리 확인과 기존 파일 교체를 통과했으나 덮어쓰기 없는 신규 게시를 지원하는 이름 변경과 하드링크 검사에 실패했다.
- Android의 새 저장은 `Context.getFilesDir()`의 정규화한 앱 전용 내부 경로를 사용하도록 변경했다. 이전 경로에 저장본이나 복구 증거가 있으면 기존 경로를 유지한다. 이전 경로에 남은 빈 `progress.lock`은 저장 증거로 취급하지 않는다. 두 경로에 모두 증거가 있으면 `AndroidSaveRootsConflict`로 중단하고, 이전 경로를 읽을 수 없으면 부재로 판정하지 않는다. 파일을 이동하거나 삭제하지 않으며 Android 게시 보장 검사를 유지한다. [Android 저장 루트 선택](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs)
- 이후 기기 절차에서는 `[AndroidSaveRoot]` 로그의 절대 경로 아래 `saves/game-0003/<slotId>/`를 기준으로 기록한다. 일반 APK에서 앱 내부 파일을 읽을 수 없으면 해당 파일 증거를 미관측으로 남긴다. 검증 APK로 수집하는 후속 사례에서도 해당 APK의 실제 경로를 먼저 확인한다.
- 경로 선택 회귀 예정 사례 6건을 추가했다. 정적 C# Editor·AndroidRelease·AndroidVerification 분석과 프로젝트 검사 및 등록 집계는 오류 0건이다. 현재 예정 수는 전체 4,024건, Roadmap 03 Phase 3 413건이다.
- 사용자는 수정된 일반 APK를 빌드하고 기존 AVD에 업데이트 설치한 뒤 빈 슬롯 안내까지만 확인한다. 앱 데이터 삭제와 새 게임 승인은 이 단계에서 필요하지 않다. Android 내부 경로의 실제 보장과 시작 화면을 확인할 때까지 Step 12-2는 대기다.

### Step 12-2 Android 이름 변경 오류 번호 수집 수정 (2026-12-24)

- 수정 APK의 AVD 로그에서 선택 경로가 `/data/data/com.morakmorak.prototype.game0003/files`임을 확인했다. `PublicationOperations` 단계의 `pathErrno=0 renameErrno=0 noReplaceErrno=2 linkErrno=13`은 이전과 같았다. 앱 내부 디렉터리 검사와 일반 이름 변경은 통과했고, 하드링크는 접근 거부(`EACCES`)를 반환했다.
- 기존 APK의 IL2CPP 생성 코드에서 `renameat2` 델리게이트 래퍼가 호출 직후 `errno`를 보존하지 않는 것을 확인했다. 로그의 `noReplaceErrno=2`는 해당 호출의 실제 오류 번호로 확정할 수 없다. 심볼 확인을 유지하면서 `renameat2`를 `DllImport(SetLastError = true)`로 직접 호출한다. 기존 대상과의 충돌 및 빈 대상에 대한 신규 게시 검사는 그대로 적용한다. [Android 파일 연산](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSaveFileOperations.cs)
- 수정한 일반 APK를 사용자 Editor에서 빌드한 뒤 AVD에 업데이트 설치한다. 앱을 열어 빈 슬롯 안내와 저장소 검사 로그를 확인하면 Step 12-2의 완료 여부를 결정할 수 있다. **Start New Game** 승인은 Step 12-3에서 진행한다.

### Step 12-2 재검증 결과 (2026-12-24)

- 재설치 전에 `emulator-5554`의 프로젝트 패키지와 앱별 내부·외부 경로가 없음을 확인했다. 사용자가 23:10:57에 새로 설치하고 실행한 APK는 `Builds/Android/Roadmap03-Phase03-Step12/MorakMorak.apk`와 SHA-256 `a2f4b8ecba0278e4577a2e53204ff5545101985fcc5283cd40b6e408e367e558`이 일치한다.
- 실행 환경은 Android API 37, 앱 `com.morakmorak.prototype.game0003` 1.0 (versionCode 1), Release IL2CPP `arm64-v8a`다. 현재 실행 로그에서 `/data/data/com.morakmorak.prototype.game0003/files` 저장 루트를 확인했다. 해당 실행에는 `StorageCapabilityUnavailable`이 기록되지 않았다.
- 사용자가 승인 전 화면에 **This save slot is empty.**, **Start New Game**, `game-0003 / slot-0001`이 표시됐음을 보고했다. 이전 외부 슬롯 디렉터리가 없음을 확인했다. Release APK에서 `run-as`가 제한되어 현재 내부 슬롯의 C/B 실파일은 미관측으로 기록한다.
- Step 12-2를 완료했다. 같은 APK와 슬롯의 **Start New Game** 승인과 첫 저장 확인은 Step 12-3에서 수행한다.

### Step 12-3 사전 대조 (2026-12-24)

- `emulator-5554`에서 Step 12-2의 일반 APK와 SHA-256이 같은 패키지가 포그라운드에 있음을 확인했다. 사용자가 보고한 `game-0003 / slot-0001` 빈 슬롯 안내를 승인 전 상태로 기록한다.
- 정적 대조에서 **Start New Game** 버튼은 해당 슬롯의 승인으로 초기 저장 요청을 만들며 저장 펌프는 빈 슬롯에서 신규 게시 모드로 요청을 처리한다. 플레이 화면 진입과 첫 게시 성공은 별도로 관측한다. 일반 APK의 내부 슬롯은 ADB 셸 접근 및 `run-as`가 제한되어 C/B 파일을 직접 확인할 수 없다. [새 게임 승인](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductController.Startup.cs) · [저장 펌프](../../../../../Assets/MorakMorak/Runtime/Application/SessionSavePump.cs)
- 같은 화면에서 사용자가 **Start New Game**을 한 번 누르고, 초기 플레이 화면 또는 오류 안내를 관측한다. 다른 조작이나 앱 재실행 전에 표시 결과를 기록하고 AI가 실행 로그를 대조한다.

### Step 12-3 기기 관측 결과 (2026-12-24)

- 사용자가 `emulator-5554`에서 `game-0003 / slot-0001`의 **Start New Game**을 눌러 초기 플레이 화면에 진입했음을 보고했다. Step 12-2와 같은 앱 프로세스가 포그라운드에 있음을 확인했다.
- 해당 실행 로그에는 저장소 기능 검사 시 하드링크가 SELinux 정책으로 거부된 기록이 있다. 첫 저장 완료나 실패는 해당 로그에서 확인되지 않았다. 초기 화면 진입 뒤 별도로 처리되는 첫 저장의 성공 여부와 C의 세대 1 및 B 부재는 미관측이다. ADB 셸의 내부 슬롯 읽기가 거부됐고, Release 패키지는 `run-as`를 지원하지 않는다.
- 후속 단일 탭 뒤 AVD 화면에서 자원 1, 초당 생산 0, 자동화 1~3 보유 0을 직접 확인했다. 같은 실행에서 하드링크 검사 거부가 반복됐으며 저장 완료나 실패를 판정할 로그는 없었다. 현재본과 이전본은 앱 내부 경로의 읽기 제한으로 다시 확인하지 못했다. 자원 1은 재실행 전 화면 기준값으로 기록하며 최초 세대의 파일 증거는 미관측으로 유지한다.
- 사용자가 앱을 종료하고 다시 실행한 뒤 자원 1이 복원됐음을 보고했다. AVD 이벤트 로그에서 기존 프로세스 24933의 종료와 23:40:33의 새 프로세스 26258 시작을 확인했다. 새 프로세스 시작 로그에서 같은 앱 내부 저장 루트를 확인했다.
- 새 게임 승인, 초기 세션 진입, 새 프로세스의 진행 복원을 근거로 Step 12-3을 완료 처리했다. 승인 직후 최초 게시 시점, C의 최초 세대 번호, B 부재는 미관측으로 유지한다. 자동화 구매 후 회전 확인은 Step 12-4에서 진행한다.

### Step 12-4 사전 대조 (2026-12-24)

- `emulator-5554`에서 같은 일반 APK를 새 프로세스로 실행했다. `game-0003 / slot-0001`의 구매 전 화면은 자원 1, 초당 생산 0, 자동화 1~3 보유 0이다. 일반 APK는 `run-as`로 접근할 수 없어 구매 전 C/B와 파일 내부의 부분 주기·정산 기준은 미관측으로 둔다.
- 사용자 조작은 자원 10 확보 후 **자동화 1**을 한 번 구매하는 것이다. 보유 1과 초당 생산 1이 표시되면 앱을 전면에 둔 채 30초 이상 기다려 자동 저장 평가 주기를 넘긴다. 앱을 계속 실행한 상태에서 AI가 화면과 로그를 수집한다. 자동 저장 주기 경과만으로 파일 회전 성공을 판정하지 않는다. [자동화 가격과 생산](../../../../../Assets/MorakMorak/Policies/PrototypePolicy.json) · [자동 저장 정책](../../../../../Assets/MorakMorak/Resources/ProgressPolicies/SAVE_POLICY.json)

### Step 12-4 기기 관측 결과 (2026-12-25)

- 사용자가 자동화 1을 한 번 구매하고 앱을 전면에 둔 채 대기했다. 같은 APK와 슬롯에서 자원 65, 초당 생산 1, 자동화 1 보유 1과 다음 가격 12, 자동화 2·3 보유 0을 화면으로 확인했다. 자원 65는 화면을 확인한 시점의 값이며 자동 생산으로 이후에도 증가한다.
- 현재 프로세스 로그에서 앱 내부 저장 루트와 하드링크 검사 거부를 확인했다. 정상 회전 완료를 판정할 로그는 없었고 일반 APK의 내부 저장 파일도 읽을 수 없었다. C/B 세대 관계, 부분 주기와 정산 기준은 미관측이다. 구매·생산 확인을 기록하고 회전 완료는 대기로 둔다.
- 화면 하단에 `PresentationEffectCapacityExceeded theme.effect.output`이 표시됐다. 화면 효과의 동시 출력 한도 진단으로 기록한다. [효과 출력 한도](../../../../../Assets/MorakMorak/Runtime/Presentation/UnityAnchorThemeEffectOutput.cs)

### Step 12-4 회전 증거 수집 (2026-12-25)

- 일반 Android APK에서 실행 인수 `morakmorak.saveRotationEvidence=true`를 받은 경우에만 저장 결과를 출력하도록 연결했다. 정상 회전의 W6 읽기 검증을 통과하고 증거 상태가 정상인 결과에서 새 세대, 후보 및 현재 버전, 회전 전 C/B 버전, 회전 후 B 버전, 저장된 재화·자동화·부분 주기·정산 기준을 Logcat으로 확인한다. 저장 동작과 검증 자체는 기존 경로를 사용한다. [Android 회전 진단](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [백업 바이트 확인](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Verification.cs)
- 사용자가 기존 일반 Android 프로필과 같은 서명으로 APK를 다시 빌드한다. AI는 같은 AVD에 `adb install -r`로 업데이트 설치하고 데이터가 유지된 `game-0003 / slot-0001`을 아래 실행 인수로 연다. 자동화가 동작하는 동안 정상 저장을 관측한다. 새 `current`가 `candidate`와 같고 `backup`이 `priorCurrent`와 같은 정상 회전 결과를 기록한 뒤 Step 12-4를 판정한다.

```text
adb -s emulator-5554 shell am start -n com.morakmorak.prototype.game0003/com.unity3d.player.UnityPlayerGameActivity --ez morakmorak.saveRotationEvidence true
```

- AndroidRelease·AndroidVerification 정적 C# 분석 및 프로젝트 정적 검사를 통과했다. Android 정적 분석에 기존 카탈로그 필드 경고 두 건이 있다. 새 APK의 실행 결과는 대기 상태다.

### Step 12-4 회전 검증 결과 (2026-12-25)

- 동일 AVD `emulator-5554`에서 사용자가 기존 앱을 제거하고 수정 APK를 새로 설치했다. 설치 APK의 SHA-256은 프로젝트의 `Builds/Android/Roadmap03-Phase03-Step12/MorakMorak.apk`와 `ec6db8b34fd41464ec2bbfcc5d6d9dddd148405809622d03d8e0938e34a228cc`로 일치한다. 새 `game-0003 / slot-0001`에서 빈 슬롯 승인을 거쳐 자원 11을 획득하고 자동화 1을 구매했다.
- 앱을 먼저 백그라운드로 전환한 뒤 진단 인수를 전달해 새 프로세스 30265로 실행했다. 화면에서 자동화 1 보유 1과 초당 생산 1 복원을 확인했다. 앱은 기존과 동일한 내부 저장 루트를 선택했다.
- 01:07:21.763에 세대 5 정상 회전을 `WriteConfirmed`로 기록했다. 현재본 버전은 `ZNz+u54nEdTuq8eLT/xjQfEHDV9nas97T7+6IFelNtk=`이고, 관측한 백업본 버전은 직전 현재본 `OTFdYuezxAGiVX8bHyRUVSgF8lx74Ffsa5Bo3o/cYZ0=`과 일치했다. 이 저장의 자원은 72였다.
- 01:07:51.812에 세대 6 정상 회전을 `WriteConfirmed`로 기록했다. 현재본과 게시 후보가 모두 `ayGMNesOOnzZo2h/RLtLcMm2dgbWTAn6Qh1RJE3PuiA=`였다. 백업본과 게시 직전 현재본은 둘 다 위의 세대 5 버전이었고, 게시 직전 백업본은 세대 5 게시 때 남긴 백업본 버전과 일치했다. 앱의 파일 재읽기 및 바이트 일치 검증을 근거로 정상 회전을 확인했다.
- 세대 6의 저장 기준값은 자원 102, 자동화 1 보유 1·구매 인덱스 1, 자동화 2·3 보유 0, 부분 주기 `82671/100000`초, 관측 UTC 틱 `639337252715495470`, 다음 정산 구간 번호 2다. 이는 확인 시점의 마지막 저장 기준값이다. 앱 내부 파일은 직접 반출하지 않았다.
- Step 12-4를 완료했다. 정상 종료와 재실행을 대조하는 Step 12-5는 별도로 수행한다.

### Step 12-5 기기 관측과 후속 진단 (2026-12-25)

- 기존 일반 APK의 `game-0003 / slot-0001`에서 종료 전 마지막 관측 저장인 01:37:52.779 세대 66의 정상 회전을 확인했다. 현재본은 `HVd+wJTD3mNWn2CsCUn7ZjtgmFEEk7kyJJJJ/Hk+9ds=`, 백업본은 세대 65 `VPqNcch865QzRDKeUDg7Hr+0jI6VIH8KrBbdOlqP0OY=`였다. 자원 1901, 자동화 1 보유 1·구매 인덱스 1, 부분 주기 `3477719/5000000`초, 관측 UTC 틱 `639337270724140360`, 다음 정산 구간 번호 2였다.
- Android 최근 앱 목록에서 게임 카드를 밀어 닫았다. 01:38:07 Unity의 Pause·Stop·Destroy, 01:38:08 기존 프로세스 30265 종료와 작업 제거를 확인했다. 같은 APK를 진단 인수와 함께 새 프로세스 31760으로 시작했다. 빈 슬롯 안내 없이 기존 플레이 화면이 열렸고, 자원 1.9 K, 초당 생산 1, 자동화 1 보유 1 및 가격 12를 확인했다.
- 재실행 후 1분 이상 출력에 새 정상 회전이나 정산 완료 기록이 없었다. 기준값 확인 뒤 01:39:54에 입력 확인용 탭을 한 번 시도했으며 화면에 `OfflineSettlementRequired binding.input`이 표시됐다. 종료 경계 저장, 정확한 시작 시점의 C/B·부분 주기·정산 기준, 오프라인 정산 보류의 내부 원인은 설치 APK의 로그로 확인할 수 없었다. Step 12-5와 Step 13 인계는 대기 상태다.
- 기존 Android 진단 실행 인수로 복원 세대, 시작 시 읽은 C/B 버전, 저장된 재화·구매·부분 주기·정산 기준 및 `LastOfflineDiagnostic`을 출력하도록 보강했다. AndroidRelease·AndroidVerification 정적 C# 분석과 프로젝트 정적 검사를 통과했다. 사용자가 같은 일반 Android 프로필과 서명으로 APK를 빌드하면 AI가 기존 슬롯을 유지해 업데이트 설치하고 진단 모드로 확인한다. [복원 진단](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs)

### Step 12-5 정상 재실행 결과와 인계 (2026-12-25)

- 사용자가 기존 설치본을 제거하고 진단을 보강한 일반 APK를 새로 설치했다. AVD 설치 APK의 SHA-256은 일반 빌드 산출물과 `ea3006da1b76bcca18bd983d29abfb14782f53c52999a9d10f4d7ff5324bbf32`로 일치했다. 새 데이터의 `game-0003 / slot-0001`에서 사용자가 빈 슬롯을 승인하고 자동화를 구매했다. 첫 실행에서 정산 두 건이 완료됐다.
- 종료 전 화면에서 자동화 1·2·3 보유 2·4·2, 초당 생산 62를 확인했다. 최근 앱에서 카드를 밀어 닫은 뒤 02:30:37에 프로세스 2222 종료를 확인했다. 02:30:42에 같은 설치본과 슬롯을 진단 인수로 재실행했다. 새 프로세스 2999는 빈 슬롯 재승인 없이 기존 플레이 화면을 표시했다.
- 02:30:47의 복원 로그는 `ReadReady`, 쓰기 보류 없음, 세대 22, 자원 `61696/5`, 자동화 보유 및 구매 인덱스 2·4·2, 부분 주기 `18213/31250`, `2800373/2500000`, `10862193/10000000`초, UTC 틱 `639337302370722580`, 다음 정산 구간 번호 4를 기록했다. 현재본은 `ybtFligLxsajjJ4x/OVJ+Pthgxh4bn3ZR/D0bquKUSk=`, 백업본은 `p/3heeWaGB483rhUgqO74aKNmyfomyc5qpAn3VmZ78k=`이었다. 최초 실행에 진단 인수가 없어서 이 세대의 종료 직전/종료 중 게시 시점은 미관측이다.
- 02:30:49에 복원 후 정산 1건이 완료됐고 지급량은 자원 660이었다. 정산 완료 뒤 입력 확인용 탭에서 `OfflineSettlementRequired`는 표시되지 않았다. 화면에는 초당 생산 62와 자동화 보유 2·4·2가 유지됐다. 02:31:17의 자동 저장에서 세대 24가 `WriteConfirmed`였고 사용 직전 현재본이 백업본과 일치했다. 이 회전의 직전 백업본은 복원한 세대 22 현재본과 일치했다.
- 이 새 설치의 정상 종료·복원·정산·후속 자동 저장을 근거로 Step 12를 완료한다. Step 13에는 세대 22 복원, 지급 660, 세대 24 저장을 재시작 기준으로 넘긴다. 이전 설치의 지속적인 `OfflineSettlementRequired`는 이번 설치에서 재현되지 않았고 원인과 재발 조건은 미확인이다. 다시 나타나면 같은 슬롯을 보존하고 `[AndroidSaveRestore] offline=` 진단과 정산 완료 기록을 대조한다.

## Step 13 실행 단위

백그라운드 전환부터 재실행까지 연속으로 수행하면 다음 저장이나 정산이 직전 상태를 바꾼다. 첫 복귀, 두 번째 복귀, 프로세스 재실행을 각각 중단점으로 두고 다음 작업 전에 기준값을 확보한다. Android가 전달하는 중복 콜백의 순서와 횟수는 고정 시계 Unit Test에서 확인한다.

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|13-1 기기·슬롯 기준값과 관측 방법 확정|12|Step 12-5의 일반 APK와 `game-0003 / slot-0001`을 기준으로 실제 APK 지문·기기·슬롯·저장 루트를 확인한다. 최신 저장의 C/B 버전, 보유 수, 재화, 부분 주기, 기존 정산 증거와 다음 구간 번호를 수집한다.|기존 영수증 식별자·구간·소비 위치와 지급 로그를 어떤 경로로 대조할 수 있는지 확인한다. 일반 APK의 로그만으로 빠지는 항목은 별도로 기록하고 기존 검증 경로나 필요한 진단을 확인한다. Step 12-5의 세대 22·24는 비교 기록으로 두고, 현재 슬롯의 최신 확인값을 실험 시작 기준으로 쓴다. [기준값과 수집 경로](#step-13-1-기준값과-수집-경로-2026-12-25)|완료 (2026-12-25)|
|13-2 첫 백그라운드 전환과 복귀 정산 확인|13-1|앱 프로세스를 유지하면서 백그라운드로 보낸 뒤 오프라인 생산이 발생할 시간 동안 대기하고 포그라운드로 복귀한다.|부재 시작·종료, 승인 구간, 재화 변화, 정확 지급량, 영수증·소비 위치를 대조한다. 오프라인 지급과 복귀 이후 실시간 생산을 구분한다. 해당 구간의 정산·저장 결과를 확보한 뒤 다음 전환을 진행한다. [복귀 정산 결과](#step-13-2-복귀-정산-검증-결과-2026-12-25)|완료 (2026-12-25)|
|13-3 두 번째 전환에서 새 구간과 재지급 여부 확인|13-2|직전 정산의 증거를 확보한 상태에서 같은 프로세스로 한 번 더 백그라운드와 포그라운드를 전환한다.|새 부재 구간의 식별자와 승인 범위가 이전 구간과 구분되는지 확인한다. 이전 영수증의 지급 범위·소비 위치와 새 영수증을 대조해 같은 범위가 두 번 지급되지 않았는지 확인한다. 분할 처리된 지급은 구간별로 합산한다. [두 번째 복귀 결과](#step-13-3-두-번째-복귀-검증-결과-2026-12-25)|완료 (2026-12-25)|
|13-4 정산 후 새 프로세스에서 복원 확인|13-3|확정된 영수증·소비 위치·현재 저장 세대를 확보한 뒤 정상 종료하고 같은 APK·슬롯을 새 프로세스로 실행한다.|기존 영수증과 소비 위치를 복원하고 이미 지급된 범위가 다시 처리되지 않는지 확인한다. 종료 이후 새 부재 구간에서 지급이 발생하면 기존 구간의 지급과 구분해 기록한다. [재실행 검증 결과](#step-13-4-재실행-검증-결과-2026-12-25)|완료 (2026-12-25)|
|13-5 중복 수명 콜백 Unit Test 대조|13-1|고정 시계 기반의 기존 중복 일시정지·복귀·종료 및 정산 재시작 테스트를 대조한다. 빠진 경계가 있으면 해당 회귀만 추가·등록한다.|중복 호출이 동일 부재 경계를 유지하고 저장·지급을 반복하지 않는 단언을 확인한다. 정적 대조 결과와 실제 Unity Test Runner 실행 근거를 각각 기록한다. [테스트 대조 결과](#step-13-5-테스트-대조-결과-2026-12-25)|완료 (2026-12-25)|
|13-6 결과 판정과 후속 실증 인계|13-2~13-5|기기 결과와 Unit Test 근거를 대조하고, 확인한 정상 정산 기준을 후속 중단·시계 실증에 인계한다.|구간·영수증·소비 위치·지급량·세대의 근거를 기록한다. 보류 진단이나 관측이 빠진 항목은 근거를 보존하고 미실증 범위를 명시한다. Step 13의 완료 조건을 대조한 뒤 상태를 갱신한다. [완료 판정과 인계](#step-13-6-완료-판정과-인계-2026-12-25)|완료 (2026-12-25)|

- Step 12에서 관측한 지속적인 `OfflineSettlementRequired`가 다시 나타나면 같은 슬롯을 유지하고 `[AndroidSaveRestore] offline=` 진단, 구간 정보와 정산 완료 로그를 수집한다. `OperationBudgetExceeded gameplay`가 기기 검증 중 다시 나타나면 직전 입력과 저장·정산 상태를 함께 기록한다.

### Step 13-1 기준값과 수집 경로 (2026-12-25)

- `emulator-5554`는 Android API 37이다. 일반 APK `com.morakmorak.prototype.game0003` 1.0, `arm64-v8a`의 설치본 지문은 `Builds/Android/Roadmap03-Phase03-Step12/MorakMorak.apk`와 `ea3006da1b76bcca18bd983d29abfb14782f53c52999a9d10f4d7ff5324bbf32`로 일치한다. 이전 실행의 `[AndroidSaveRoot]`는 `/data/data/com.morakmorak.prototype.game0003/files`이며 대상은 `game-0003 / slot-0001`이다. 앱이 종료된 상태를 유지해 새 복원·정산이 현재 관측값을 바꾸지 않도록 했다.
- 마지막 `WriteConfirmed` 로그는 02:35:48.176의 세대 33이다. C는 `8sEFuY7YRKM7kcC+6lZl6yW1qlekAJoX7R4EQBi0KlA=`, B는 직전 세대 32의 `mZjz8HyAQIZQr+AUc3D98e/+F5nlDb7SuCw+PQdkP1Y=`였다. 자원은 `161131/5`, 자동화 보유 및 구매 인덱스는 2·4·2, 부분 주기는 `18201/2500000`·`1930767/1250000`·`35106837/10000000`초, 관측 UTC 틱은 `639337305479119960`, 다음 정산 구간 번호는 4다. 프로세스 2999가 02:37:45에 종료돼 이후 게시 여부는 미관측이다. 다음 시험 시작 직전에 복원 로그로 최신 세대를 다시 대조한다.
- 같은 설치의 정산 완료 로그 세 건에서 자원 950, 334, 660을 확인했다. 가장 최근 지급 660의 작업 ID는 `914656992ca044d9ab945c011c6c6a0e`다. 기존 로그는 저장 영수증의 세대 식별자, 구간 번호·범위와 해당 구간의 소비 위치를 출력하지 않는다. 일반 APK는 `run-as` 접근도 제한되어 기존 영수증의 세부 값을 직접 미리 읽을 수 없었다.
- 기존 진단 실행 인수에서 `[AndroidOfflineReceipt]`를 추가했다. 복원 때 최근 상세 영수증 16개까지와 원장 요약·생략 건수를 출력한다. 정산 채택 때에는 작업 ID와 확정 저장 버전·지급량을 해당 영수증에 연결한다. 비교 키는 영수증 세대 식별자, 원래 구간 번호, `from`·`to` 범위다. 승인 구간, 소비 위치, 자동화별 지급량과 시작·종료 UTC 틱을 함께 기록한다. 기본 저장 경로는 기존 파일 검증을 사용한다. [Android 정산 관측](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [정산 영수증 형식](../../../../../Assets/MorakMorak/Runtime/Contracts/ProgressSaveLedger.cs)
- AndroidRelease·AndroidVerification 정적 C# 분석과 프로젝트 검사에서 오류 0건을 확인했다. Android 분석에는 기존 테마 카탈로그 필드 경고 두 건이 있다. 기준값과 수집 방법을 확정해 Step 13-1을 완료한다. Step 13-2의 기기 실행에는 같은 일반 프로필과 서명으로 새로 빌드한 APK가 필요하다. 기존 앱에 업데이트 설치하고 같은 슬롯을 진단 모드로 열어 실제 영수증과 시작 기준을 대조한다.

### Step 13-2 APK 업데이트와 복원 보류 (2026-12-25)

- 사용자 빌드 `Builds/Android/Roadmap03-Phase03-Step13/MorakMorak.apk`를 `emulator-5554`에 업데이트 설치했다. 설치 APK의 SHA-256은 `0bef5f5010e2ba6e7952f511e58d7fbfddb714cacc086440f3e4d356ee22d532`로 로컬 산출물과 일치했다. 최초 설치 시각은 02:20:56으로 유지됐고 업데이트 시각은 10:58:36이었다.
- 프로세스 4968에서 기존 진단 인수 활성화와 동일 앱 내부 저장 루트를 확인했다. 10:58:57에 `CompatibilityReviewRequired Field=#/payload/ledger`가 기록됐고, 화면에서 저장 슬롯 복원 보류를 확인했다. 복원·영수증 출력 전에 중단돼 백그라운드 전환 실증은 보류한다. 기존 앱 데이터를 삭제하거나 초기화하지 않았다.
- 저장 이력 확인 경로에 상세 원인을 연결했다. 시작 시 이력 증거 부족, 게시 사본 버전·내용 불일치, 완료가 확인되지 않은 게시 후보, 계보 불일치 등의 구분값을 진단 모드의 `[AndroidSaveRestore] ledgerReview=`에 기록한다. 복원 판정 기준을 유지했으며 AndroidRelease·AndroidVerification 정적 C# 분석과 프로젝트 검사에서 오류 0건을 확인했다. 같은 프로필과 서명으로 재빌드하면 기존 슬롯에서 원인 구분값을 수집한다. [시작 이력 검증](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveStorageObserver.cs) · [기기 진단](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs)

### Step 13-2 저장 슬롯 재검증 (2026-12-25)

- 진단을 보강한 일반 APK를 `emulator-5554`에 업데이트 설치했다. SHA-256은 `b4f73c9e741738ee60477d99e82118bf991c20e6b092e07cbb77070c1cb755e0`이다. 11:07:56에 기존 슬롯에서 `CompatibilityReviewRequired Field=#/payload/ledger`와 `ledgerReview=StartupLedgerWitnessUnavailable`을 확인했다.
- 같은 서명과 패키지의 디버그 가능 검증 APK를 잠시 업데이트 설치해 실행 없이 `run-as`로 슬롯을 읽었다. 파일은 수정하지 않았고 확인 후 위 SHA-256의 일반 APK를 다시 업데이트 설치했다.
- 현재본 C는 세대 33, 정상 이전본 B는 세대 32이며 두 파일의 버전은 Step 13-1 기록과 같았다. 각각 일치하는 `publication-v1` 게시 증거와 세대 31의 게시 증거가 있었다. `progress.6c72c6ea93b744b88724da756bb4d37e.tmp`에는 C의 직계 후속인 세대 34와 정산 영수증 3건이 있었고, 그 임시본에 대응하는 게시 증거는 없었다.
- 시작 관측은 임시본을 복원 후보로 채택하지 않지만, 일반 시작 검증에서 임시본 역시 읽는다. 기존 정산 이력이 있는 임시본이 이력 증거 없이 검증되면 복원 검토가 필요하다는 진단을 내며 슬롯 전체가 보류된다. 세대 34의 게시 완료는 확인되지 않았다. 세대 33·32 파일과 임시본을 보존했고 Step 13-2의 백그라운드 전환 실증은 보류했다. [시작 저장 파일 관측](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveStorageObserver.cs) · [시작 원장 검증](../../../../../Assets/MorakMorak/Runtime/Core/ProgressSaveRestoreValidator.cs)

### Step 13-2 복원과 첫 복귀 (2026-12-25)

- 테스트 슬롯의 7개 파일을 `Builds/Android/Roadmap03-Phase03-Step13/SlotBackup-20261225-111235`에 복사하고 원본과 각 SHA-256을 대조했다. 미게시 세대 34 임시본만 슬롯 밖의 앱 내부 `files/step13-2-preserved-progress.6c72c6ea93b744b88724da756bb4d37e.tmp`에 옮겨 같은 바이트임을 확인했다. 이 AVD 정리에서는 원래 C/B와 게시 근거 파일을 편집하지 않았다.
- 일반 APK를 다시 설치해 11:13:00에 기존 `game-0003 / slot-0001`의 세대 33을 쓰기 보류 없이 복원했다. 정산 영수증 3건과 각 소비 위치를 다시 읽었다. 구간 1은 `483911/31250`초와 지급 950, 구간 2는 `7017479/1000000`초와 지급 334, 구간 3은 `5268089/500000`초와 지급 660을 확인했다. 복원 후 자동 저장은 새 세대 34를 `WriteConfirmed`로 확정했다. 새 세대 34의 현재본 버전은 `9kJ3qeuKZoe7ztfgK6ZohwZfI27CGI2gplbMS3goJfs=`로 별도 보존한 미게시 파일과 다르다.
- 프로세스 6349를 유지하면서 11:13:55.564에 백그라운드로 보내고 11:14:09.534에 복귀했다. 구간 4의 시작을 보존한 세대 35가 `WriteConfirmed`로 확인됐다. 당시 자원 `178271/5`, 다음 구간 번호 5, C 버전 `JOqujPlndF71LnRM1s9rvhP9atZVAi4ZEE8Unsro3pI=`, B는 위의 새 세대 34였다. 이후 `offline=OperationBudgetExceeded field=gameplay`를 확인했다. 파일 대조에서 C에는 실시간 생산 대기 구간 30개, 아직 종료되지 않은 구간 4, 기존 영수증 3건이 있었다. 새 지급은 확인되지 않았다.
- 복귀 정산 전에 남은 실시간 생산을 같은 요청에서 일괄 처리하던 경로를 기존 프레임 처리와 같이 한 번에 한 구간씩 처리하도록 바꿨다. 30개가 밀린 상태에서 순서대로 처리한 뒤 정산 1건과 입력 재개를 확인하는 회귀 사례를 기존 제품 복귀 테스트에 추가했다. Editor·AndroidRelease·AndroidVerification 정적 C# 분석, 프로젝트 검사와 예정 사례 집계를 통과했다. 전체 예정 사례는 4,025건이다. [복귀 처리](../../../../../Assets/MorakMorak/Runtime/Application/SessionSavePump.Offline.cs) · [회귀 사례](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductOfflineResumeTests.cs)
- 같은 프로필과 서명으로 APK를 다시 빌드한 뒤 기존 슬롯을 보존해 업데이트한다. 먼저 남은 구간 4의 복원·정산 결과를 확인하고, 같은 프로세스에서 새 부재 구간을 만들어 승인 범위·영수증·소비 위치·지급량을 채집한다. 수정 APK의 기기 실증이 남아 Step 13-2는 대기 상태다.
- 평상시 플레이에서도 이미 대기 중인 실시간 구간이 있으면 추가 관측 없이 프레임마다 한 구간을 먼저 반영하도록 제품 바인딩을 조정했다. 대기열 처리 중에는 마지막 시계 관측값을 유지하고, 대기열이 비면 그동안 흐른 시간을 한 구간으로 관측한다. 기존 저장 구간과 영수증 형식은 유지한다. 대기열 3개가 줄어들고 처리 중 흐른 4초가 다음 프레임에서 정확히 반영되는 회귀 사례를 추가했다. Editor·AndroidRelease·AndroidVerification 정적 C# 분석과 프로젝트 검사, 예정 사례 4,026건 집계가 통과했다. 기기 실행과 회귀 실행은 대기 상태다. [일반 프레임 처리](../../../../../Assets/MorakMorak/Runtime/Application/SessionLifecycleBinding.cs) · [대기열 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductOfflineResumeTests.cs)

### Step 13-2 복귀 정산 검증 결과 (2026-12-25)

- 같은 AVD에 `Builds/Android/Roadmap03-Phase03-Step13/MorakMorak.apk`를 업데이트 설치했다. 설치본 SHA-256은 `626bd26f96b674c699131e80510122c5e91b6350713d4075f2c5f91d9c508378`으로 빌드 산출물과 일치했다. 첫 실행에서 남아 있던 구간 4가 정산돼 자원 218,862가 지급됐다. 진단 모드 재실행에서 세대 38과 구간 1~4 영수증을 복원했고, 구간 4 소비 위치가 `70601861/20000`초임을 확인했다. 이 재실행에서 발생한 구간 5는 별도 영수증과 지급량 1,242로 정산됐다.
- 같은 프로세스 9796에서 12:14:28.427에 백그라운드로 보냈고 12:14:42.340에 포그라운드로 복귀했다. 구간 6의 시작·종료 UTC 틱은 각각 `639337652685932490`과 `639337652830618070`이었다. 승인 범위와 영수증 범위는 `0/1~7234279/500000`초이며, 소비 위치는 승인 끝과 같았다.
- 시작 저장 세대 40의 자동화별 부분 주기, 보유 수 2·4·2, 기간 1·2·5초와 기본 배율 1을 사용해 승인 범위를 대조했다. 자동화별 완료 주기 14·8·3회에 해당하는 자원 28·320·600이 기록됐고, 합계 948이 실제 지급됐다. 12:14:45에 세대 41과 영수증 세대 ID `523bf93ee2e747bc9792ef60620ef04c`, 정산 작업 `3871b420e8c84e25a1d76c1456e6fba5`를 확인했다.
- 12:14:57에 후속 세대 42가 `WriteConfirmed`로 저장됐다. C는 `vyVWo8G2ab7Mw/kUvfI/PFX9Mw30eUYKb2koAT6SRGs=`, B와 회전 직전 C는 모두 정산 세대 41의 `CIaKl1woRsGztHHZIYrhu3q1Xb0/nMSaKHQd+YwT1iA=`였다. 구간 시작 저장 자원 `1304811/5`에서 후속 저장 자원 `1312891/5`까지 증가한 1,616은 확인한 오프라인 지급 948과 그 밖의 전면 생산분 668로 구분했다. 이 관측에서 `OperationBudgetExceeded`가 재현되지 않았다.
- Step 13-2를 완료했다. Step 13-3에는 구간 6 영수증·소비 위치와 세대 42를 비교 기준으로 넘기며, 시작 직전의 최신 저장도 대조한다.

### Step 13-3 두 번째 복귀 검증 결과 (2026-12-25)

- Step 13-2와 같은 `emulator-5554`, 일반 APK, `game-0003 / slot-0001`, 프로세스 9796을 유지했다. 전환 전 마지막 자동 저장은 세대 62, C 버전 `QcAXQz2dyuYabdZfBkaW3I1kjlFtSkLRnI45b2SxeWo=`, 자원 `1498891/5`, 다음 구간 번호 7이었다. 기존 구간 6의 영수증 세대 ID는 `523bf93ee2e747bc9792ef60620ef04c`, 소비 위치는 `7234279/500000`초, 지급량은 948이었다.
- 12:25:11.759에 백그라운드로 보냈고 12:25:30.584에 같은 프로세스로 복귀했다. 구간 7의 UTC 틱은 `639337659119021800`에서 `639337659313262100`까지이며, 구간 6의 종료 `639337652830618070`보다 늦게 시작했다. 구간 7 승인 범위와 영수증 범위는 `0/1~1942403/100000`초이고 소비 위치는 승인 끝과 일치했다.
- 12:25:33에 새 영수증 `e42e0b2c799143edaaaf9be5f3ea8b27`이 세대 64에서 확정됐다. 정산 작업 `8a8f8d4a6f9e4f499ed5865e1b489d20`은 자동화별 자원 38·400·600, 합계 1,038을 지급했다. 같은 프로세스 로그에서 구간 6과 7의 지급 채택은 각각 한 번이었다. 정산 검증은 직전 원장의 영수증을 유지하고 대상 구간의 소비 위치만 진행시킨다. 이전 원장 보존은 이 검증과 지급 로그를 근거로 판정했으며 기기 파일은 반출하지 않았다. [정산 이력 검증](../../../../../Assets/MorakMorak/Runtime/Core/ProgressSaveHistoryWitness.cs)
- 세대 63의 구간 시작 저장 자원 `1503641/5`에서 세대 65의 `1515601/5`까지 증가한 2,392는 구간 7 지급 1,038과 전면 생산 1,354로 구분했다. 두 저장의 관측 시점과 시작 부분 주기로 계산한 전체 지급도 자동화별 72·720·1,600, 합계 2,392였다. 세대 65가 `WriteConfirmed`였고 그 백업본 `Q4Y+bdmc0w/kagOQzG5/YZAIBX3pV57POXE+XruUnWo=`은 정산 세대 64의 현재본과 일치했다.
- Step 13-3을 완료했다. 앱은 전면 실행 상태다. 새 프로세스 복원 검증은 Step 13-4에서 진행하며, 구간 6·7의 확정 영수증과 최신 저장 기준을 이어받는다.

### Step 13-4 재실행 검증 결과 (2026-12-25)

- `emulator-5554`의 이전과 같은 일반 APK(SHA-256 `626bd26f96b674c699131e80510122c5e91b6350713d4075f2c5f91d9c508378`)와 `game-0003 / slot-0001`을 사용했다. 종료 전에 프로세스 9796에서 구간 6·7의 지급 로그와 12:28:49.459 세대 71 자동 저장을 확인했다. 세대 71 현재본 버전은 `4csyHoH3L86ymdvL/JA/M1to/db0KwKsjc2UbCo/IqY=`였다.
- 홈 화면으로 전환한 뒤 최근 앱 카드에서 게임을 닫았다. Unity Pause·Stop·Destroy와 12:29:30의 기존 프로세스 종료를 확인했다. 새 프로세스 10984에서 세대 72를 `ReadReady`로 복원했고, 백업 버전은 세대 71의 현재본과 일치했다. 복원 시 현재본 버전은 `sATS8KV3Aep/I7KA9PGNoYbUS6vVCdVXFdWdGmCoiiI=`, 자원 `1579261/5`, 자동화 보유 2·4·2, 다음 정산 구간 번호 9였다.
- 상세 영수증 7건이 생략 없이 복원됐다. 구간 6의 영수증 ID `523bf93ee2e747bc9792ef60620ef04c` 및 소비 위치 `7234279/500000`초와, 구간 7의 ID `e42e0b2c799143edaaaf9be5f3ea8b27` 및 소비 위치 `1942403/100000`초가 재실행 전과 일치했다. 두 영수증의 승인 범위와 자동화별 지급도 일치했으며 새 프로세스에는 두 구간의 지급 채택이 없었다.
- 새 구간 8은 UTC 틱 `639337661536606380~639337661822201980`을 사용했다. 승인·영수증 범위는 `0/1~713989/25000`초였고, 소비 위치가 승인 끝과 일치했다. 자동화별 계산값 56·560·1,200, 합계 1,816이 한 번 지급됐다. 이 지급의 영수증 ID는 `af9ab946498b4cfa9eed18d61d920450`, 정산 세대는 73이다. 12:30:14 세대 74가 `WriteConfirmed`였고, 백업본이 세대 73 현재본 `ohu0xpCewLV2KxyXXHmbb0RNaCLMxR957hpeFxT4Xhc=`와 일치했다.
- Step 13-4를 완료했다. 새 프로세스의 결과는 런타임 로그의 영수증·세대·버전으로 대조했다. Step 13-5에서 중복 수명 콜백의 Unit Test 근거를 확인한다.

### Step 13-5 테스트 대조 결과 (2026-12-25)

고정 시계와 저장 포트 대역을 사용하는 기존 6개 사례에 필요한 단언이 모두 있다. 테스트 소스와 등록 목록은 그대로 사용한다.

|Edit Mode 테스트 메서드|확인한 단언|
|---|---|
|`DuplicateCallbacksLeaveTheSameBoundaryAndNewCounterStartsAtResume`|중복 일시정지·복귀에서 같은 부재 구간을 유지하고 시계를 다시 읽지 않는다. [SessionAbsenceTests](../../../../../Assets/MorakMorak/Tests/EditMode/SessionAbsenceTests.cs)|
|`DistinctUnallocatedIntervalsRemainInOrderAcrossRepeatedSuspendAndClose`|서로 다른 미배정 부재 구간의 순서가 보존되고, 종료 때 열린 경계가 유지된다. [SessionAbsenceTests](../../../../../Assets/MorakMorak/Tests/EditMode/SessionAbsenceTests.cs)|
|`DuplicatePauseResumeAndDispose_DoNotReadAgainOrInvokeLateCallbacks`|중복 일시정지에 시계 읽기와 입력 세대 증가가 없고, 중복 종료에 취소 통지는 한 번만 일어난다. 종료 이후 복귀·틱은 `SessionClosed`를 반환한다. [GameSessionLifecycleTests](../../../../../Assets/MorakMorak/Tests/EditMode/GameSessionLifecycleTests.cs)|
|`SuspendMergesTheInitialIntentAndDuplicatePauseOrCloseDoesNotWriteAgain`|초기 저장과 일시정지 저장 의도를 합치며, 일시정지·종료를 반복해도 저장은 한 번이다. [PrototypeProductLifecycleSaveTests](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductLifecycleSaveTests.cs)|
|`ResumeVerifiesTheFileAndPublishesRewardBeforeReopeningInput`|정산 전후 복귀를 반복해도 지급 통지 1회, 최초 저장과 정산 저장 각 1회, 지급량 4의 영수증 1건을 유지한다. [PrototypeProductOfflineResumeTests](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductOfflineResumeTests.cs)|
|`IndependentlyConfirmedSettlementRestoresWithoutAnotherPaymentOnRepeatedResume`|재실행 후 영수증과 소비 위치를 복원하고, 복귀·틱을 반복해도 추가 지급 0회, 같은 자원량과 현재본·백업본 바이트를 유지한다. [PrototypeProductRestartTests](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductRestartTests.cs)|

- `Test-CSharpAnalysis.ps1`, `Test-Architecture.ps1`, `Test-StaticProject.ps1`, `Test-Phase02Contracts.ps1`은 종료 코드 0, 오류 0건이다. 등록 사례는 전체 4,026건이며 Roadmap 03 Phase 3은 413건이다.
- 2026-12-25 12:09:30~12:09:31 KST의 `TestResults.xml`에서 `ForegroundTicksDrainPendingSegmentsBeforeObservingMoreTime`과 `ResumeDrainsPendingForegroundSegmentsBeforeSettlingOffline` 2건의 통과를 확인했다. XML SHA-256은 `4fa4eb4c2f741cdb5d81a4ad90fb58090a03f964bfe9fab81e616ab57a783a4e`이다.
- 사용자가 Unity Editor의 Test Runner에서 위 표의 Edit Mode 테스트 6건을 실행해 모두 통과했다고 확인했다.
- 2026-12-25 19:29:25~19:29:28 KST의 최신 `TestResults.xml`은 `PrototypeProductRestartTests` 12건 통과, 실패·건너뜀 0건을 기록했다. 대상 6건 중 `IndependentlyConfirmedSettlementRestoresWithoutAnotherPaymentOnRepeatedResume`의 통과는 XML에서 직접 확인했고, 나머지 5건은 사용자 실행 보고를 근거로 기록했다. XML SHA-256은 `ad2e73142d773917cd1ccf1168b1db66da799e7043c260a62e77d2e6b321d93b`이다.
- 정적 대조와 사용자 실행 결과를 바탕으로 Step 13-5를 완료했다.

### Step 13-6 완료 판정과 인계 (2026-12-25)

정상 복귀·재실행의 기준은 `emulator-5554`의 일반 APK와 `game-0003 / slot-0001`이다. 로컬 APK의 SHA-256을 기기 관측 기록의 `626bd26f96b674c699131e80510122c5e91b6350713d4075f2c5f91d9c508378`과 다시 대조했다.

|부재 구간|영수증 세대 ID|승인 범위와 소비 위치(초)|지급량·채택 횟수|정산 → 후속 저장 세대|
|---|---|---|---|---|
|6 · 같은 프로세스 첫 복귀|`523bf93ee2e747bc9792ef60620ef04c`|`0/1~7234279/500000` · `7234279/500000`|948 · 1회|41 → 42|
|7 · 같은 프로세스 두 번째 복귀|`e42e0b2c799143edaaaf9be5f3ea8b27`|`0/1~1942403/100000` · `1942403/100000`|1,038 · 1회|64 → 65|
|8 · 새 프로세스 재실행|`af9ab946498b4cfa9eed18d61d920450`|`0/1~713989/25000` · `713989/25000`|1,816 · 1회|73 → 74|

- 구간 6·7·8의 UTC 틱 순서와 비중첩, 틱 차이를 초로 바꾼 값과 승인 길이의 일치, 자동화별 지급 합계를 정적으로 대조했다. 구간 6·7의 저장 사이 재화 증가분은 각각 오프라인 948과 전면 생산 668, 오프라인 1,038과 전면 생산 1,354로 일치했다. 각 후속 저장의 B 버전은 해당 정산 세대의 C 버전과 일치했다. [첫 복귀](#step-13-2-복귀-정산-검증-결과-2026-12-25) · [두 번째 복귀](#step-13-3-두-번째-복귀-검증-결과-2026-12-25)
- 새 프로세스는 세대 72에서 구간 6·7의 기존 영수증과 소비 위치를 복원했다. 두 구간의 재지급은 0회였고 새 구간 8만 지급됐다. 마지막으로 기록한 정상 게시 기준은 세대 74의 `WriteConfirmed`와 세대 73의 C를 가리키는 B다. [재실행](#step-13-4-재실행-검증-결과-2026-12-25)
- 중복 일시정지·복귀·종료에서 같은 부재 경계를 유지하고 저장·지급을 반복하지 않는 단언은 Edit Mode 6건으로 확인했다. 이 중 재실행 회귀 1건은 XML에서 직접 대조했고 5건은 사용자 실행 결과를 기록했다. 기기의 정상 전환·재실행과 고정 시계 테스트 결과로 Step 13의 완료 조건을 충족했다. [테스트 대조](#step-13-5-테스트-대조-결과-2026-12-25)
- Step 16·17은 Step 10의 격리 슬롯과 검증 APK 절차를 이어받는다. 중단 직전 실제 C/B와 게시 근거, 미소비 구간을 새로 확보하고, 게시 전에는 원본 C/B와 미지급을, W5/W6에서는 확인된 저장 세대·영수증·소비 위치와 재지급 여부를 대조한다. 미게시 세대 34 임시본과 `CompatibilityReviewRequired` / `StartupLedgerWitnessUnavailable` 기록은 잔여 파일 진단의 비교 근거로 보존한다. [검증 절차](#step-10-5-결과-2026-12-24) · [임시본 재검증](#step-13-2-저장-슬롯-재검증-2026-12-25)
- Step 20은 이 기록의 양의 UTC 경과, 승인 범위와 소비 위치의 일치를 정상 시계 기준으로 사용한다. UTC 동일·역행·미측정과 상한 직전·일치·초과는 후속 검증 범위다. 게시 지점별 강제 종료, 재부팅·전원 중단 내구성도 후속 범위로 남긴다.
- 이전 설치의 지속적인 `OfflineSettlementRequired`는 원인과 재발 조건이 미확인이다. 이전 APK에서 관측한 `OperationBudgetExceeded field=gameplay`는 수정 APK의 이번 정상 복귀에서 재현되지 않았고, 관련 대기 구간 회귀 2건은 통과했다. 보류 진단이 재발하면 해당 슬롯과 구간을 보존하고 당시 입력·저장·정산 기록을 대조한다. [복귀 중 보류 관측](#step-13-2-복원과-첫-복귀-2026-12-25)
- Step 13-6과 상위 Step 13을 완료했다. 이 단계의 판정에 필요한 추가 수동 작업은 없다.

## Step 14 실행 단위

차단 경로 확인, 격리 구성과 저장 기준 마련, 기기 복귀, 결과 판정을 각각 수행한다. 기존 저장에 다른 구성을 적용하면 호환 검토에서 먼저 막힐 수 있다. 복귀 전에 자동 생산이 실제 차단 원인이고 로컬 저장이 가용하며 시험 슬롯이 정상 입장 상태인지 확인한다. 자동화 보유 0이나 부재 경과 0으로 인한 지급 0과 구별할 수 있도록 시험 조건도 함께 기록한다.

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|14-1 자동 생산 차단 계약과 관측 경로 대조|12|자동 생산(`feature-0007`)이 Off인 구성에서 오프라인 생산 요청을 유지하는 입력과 현재 기능 평가·복귀 정산 경로를 추적한다. 기존 회귀 단언과 진단·원장 관측 경로를 대조한다.|오프라인 생산이 요청됐으나 자동 생산 의존성에서 차단되는 판정, 지급과 소비 위치의 기대값 및 수집 항목을 기록한다. 로컬 저장 차단과 구성 호환 보류의 구분값을 확인한다. [정적 대조 결과](#step-14-1-정적-대조-결과-2026-12-25)|완료 (2026-12-25)|
|14-2 격리 구성과 기기 실행 기준 준비|14-1|자동 생산만 Off인 시험 구성과 정상 입장 가능한 전용 슬롯의 준비 경로를 확정한다. 유효한 자동화 보유량과 구간·영수증·소비 위치를 관측할 시작 상태를 정하고, 필요한 기기 증거를 기존 진단과 저장 사본에서 확보할 수 있는지 확인한다.|구성 차이와 슬롯 격리를 확인한다. 기준 상태를 확보할 수 있는 호환 경로, 사용 APK와 필요한 경우의 사용자 빌드·설치 절차, 복귀 전후 수집 시점을 기록한다. [격리 실행 준비 결과](#step-14-2-격리-실행-준비-결과-2026-12-25)|완료 (2026-12-25)|
|14-3 기기에서 차단 구성의 백그라운드·복귀 실증|14-2|격리한 Android 환경에서 정상 입장과 자동 생산 차단을 확인하고, 같은 프로세스에서 충분한 양의 부재 경과를 만든 뒤 복귀한다. 복귀 전후의 구간, 차단 진단, 지급 이벤트와 원장 상태를 수집한다.|APK·구성·슬롯 식별과 앱 복귀, 자동 생산 의존 차단을 입증한다. 구간 식별자, 경과, 영수증과 소비 위치를 대조할 수 있는 기록을 확보한다. 입장 보류나 관측 누락은 그 시점의 진단과 함께 기록한다. [기기 확인 기록](#step-14-3-기기-확인-기록-2026-12-25)|완료 (2026-12-25)|
|14-4 지급·승인 소비 판정과 완료 기록|14-3|같은 부재 구간의 복귀 전후 원장과 지급 기록을 대조하고, 구간 추가나 통상 저장 회전과 정산 소비 진행을 구분한다.|정산 지급 0, 새 지급 영수증 없음, 승인 소비 위치 증가 0을 각각 판정한다. 선행 미충족 또는 미관측 항목은 보류 근거를 남긴다. 모든 완료 조건을 확인한 뒤 Step 14를 완료 처리한다. [완료 판정](#step-14-4-완료-판정-2026-12-25)|완료 (2026-12-25)|

### Step 14-1 정적 대조 결과 (2026-12-25)

- 시험 입력은 `PrototypeGame.json`의 `feature-0007` 요청만 `false`로 바꾸는 격리 구성이다. 오프라인 생산(`feature-0003`), 자원(`feature-0005`), 로컬 저장(`feature-0030`)의 요청은 `true`를 유지한다. 제품 등록과 의존 그래프에서 오프라인 생산은 자동 생산을 부모로, 로컬 저장을 추가 의존성으로 사용한다. 적용된 기능 평가의 기대값은 오프라인 요청 `true`, 실제 가용 `false`, `RequestedOff`의 원인 `feature-0007`과 경로 `feature-0003 → feature-0007`, 생산 허용 항목 없음이다. [제품 구성](../../../../../Assets/MorakMorak/Configuration/PrototypeGame.json) · [의존 그래프](../../../../../Assets/MorakMorak/Configuration/FeatureDependencies.json) · [제품 지원 목록](../../../../../Assets/MorakMorak/Runtime/Core/ImplementedFeatureRegistry.cs) · [가용성 평가](../../../../../Assets/MorakMorak/Runtime/Application/GameSession.OfflineProduction.cs)
- 부재 시작과 복귀에 같은 차단 구성을 적용하고 검증된 시작 근거를 확보하면, 과거 가용성 평가에서 `Excluded`와 `OfflineHistoricalFeatureBlocked`가 나온다. 양의 UTC 경과가 `Excluded / HistoricalPolicyBlocked`로 분류되고 승인량과 새 구간의 소비 위치는 `0/1`이다. 복귀 처리는 `CloseWithoutAward`에서 소비 위치를 유지한 채 구간을 닫는 저장을 게시할 수 있다. 지급 채택 0회, 새 지급 영수증 0건을 기대하며 통상 저장 세대는 증가할 수 있다. 과거에 승인된 범위가 현재 실행 시점에 차단되면 `OfflineCurrentFeatureBlocked` 보류 분기로 처리한다. [구간 적격성](../../../../../Assets/MorakMorak/Runtime/Application/OfflineIntervalEligibility.cs) · [구간 할당](../../../../../Assets/MorakMorak/Runtime/Application/OfflineIntervalAllocation.Preparation.cs) · [복귀 처리](../../../../../Assets/MorakMorak/Runtime/Application/SessionSavePump.Offline.cs) · [구간 저장](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.OfflineQueue.cs)
- 로컬 저장 차단은 `restore.localSave`에서 `FeatureUnavailable` 등으로 복원 자체를 막으므로 Step 15에서 검증한다. 기존 정상 구성의 저장을 차단 구성에 그대로 사용하면 구성 식별자와 리비전 차이로 `ConfigurationRevisionConflict` 또는 `CompatibilityReviewRequired`가 먼저 발생할 수 있다. Step 14-2에서 정상 입장 가능한 격리 슬롯과 유효한 보유 자동화 확보 경로를 확인한다. [복원 호환 판정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveCompatibility.cs)
- 기존 `DependencyBlocksRetainTheirPathsAndAvoidStorageProbes`는 자동 생산 Off 사례에서 오프라인 요청 유지, 차단 원인과 의존 경로, 생산 허용 항목 없음 및 오프라인 경로의 저장 capability 조회 생략을 단언한다. `VerifiedPastOffOrUnsupportedIsExcluded`는 과거 가용성 차단의 제외 판정을 검증하고, `ExplicitOfflineOffClosesTheBoundaryWithoutAReceiptAndReopensInput`은 오프라인 자체 Off로 같은 무지급 종료 경로를 검증한다. 이 세 테스트의 단언을 소스에서 대조했다. [가용성 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/SessionOfflineProductionAvailabilityTests.cs) · [과거 적격성 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineIntervalEligibilityTests.cs) · [제품 복귀 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductOfflineResumeTests.cs)
- 기기에서 적용 구성과 저장 입장 상태, 복귀 전후의 C/B 버전·세대, 자동화 보유량, 부재 구간 번호·시작/종료 UTC와 `rawDuration`을 기록한다. 동일 구간의 `intervals[].spans`, `intervals[].consumed` 및 그 구간을 참조하는 `receipts`를 대조하고 지급 채택 기록을 확인한다. 기존 `morakmorak.saveRotationEvidence` 진단은 복원·회전 상태와 채택 영수증을 보조 증거로 제공한다. 제외 분기는 성공적으로 닫힐 때 별도 보류 경고를 남기지 않으며, 영수증 없는 구간의 소비 위치는 해당 로그에서 직접 확인할 수 없다. Step 14-2에 격리 슬롯의 저장 사본이나 동등한 직접 원장 관측 경로를 인계한다. [Android 진단](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [원장 필드](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveLedgerReader.cs)
- C# 분석, 아키텍처 검사와 계약 등록 검사에서 오류 0건을 확인했다. 등록 예정은 전체 4,026건, Roadmap 03 Phase 3은 413건이다. Step 14-1의 정적 대조를 완료했다. 이 단계의 추가 사용자 작업은 없다.

### Step 14-2 격리 실행 준비 결과 (2026-12-25)

- 검증용 구성은 `feature-0007.requested`만 `false`로 바꾼다. 자동화 구매(`feature-0008`)의 부모가 자동 생산이므로 차단 APK에서 구매로 기준 보유량을 만들 수 없다. 검증용 정책에서 `automation-0001.initialCount`만 `"1"`로 두었다. 같은 두 애셋으로 빈 슬롯을 시작하면 보유량 1·0·0, 첫 자동화 구매 인덱스 0, 주기 진행 `0/1`, 초기 자원 `0/1`이 저장된다. 초기 보유량은 게임 상태 생성과 구매 사실 검증이 지원하는 입력이다. [검증 구성](../../../../../Assets/MorakMorak/Policies/Step14BlockedProductionGame.json) · [검증 정책](../../../../../Assets/MorakMorak/Policies/Step14OwnedAutomationPolicy.json) · [초기 상태 생성](../../../../../Assets/MorakMorak/Runtime/Core/GameplayStateValidator.cs)
- 두 애셋의 내용이 각 제품 원본에서 지정 필드 한 곳씩만 다른 것을 대조했고, `Test-PrototypeGame.ps1`에 두 경로를 함께 지정해 게임 ID·콘텐츠·정책 결합을 오류 0건으로 검증했다. 빈 슬롯에서 시험 구성의 출처로 첫 저장을 만들면 정상 구성 저장의 호환 검토 문제를 피할 수 있다.
- Unity에서 `Assets/Scenes/SampleScene.unity`의 `PrototypeGameBootstrap` 컴포넌트를 선택한다. 기존 할당을 기록하고 **Configuration**을 `Step14BlockedProductionGame.json`, **Policy**를 `Step14OwnedAutomationPolicy.json`으로 바꾼 뒤 Scene을 저장한다. **Android Save Verification** 프로필의 **Development Build**와 `MORAKMORAK_SAVE_VERIFICATION`을 확인하고 `Builds/Android/Roadmap03-Phase03-Step14/MorakMorak-BlockedProductionVerification.apk`로 빌드한다. 빌드 후 두 항목을 기존 `PrototypeGame.json`과 `PrototypePolicy.json`으로 되돌리고 Scene을 저장한다. [검증 APK 입력과 슬롯](#step-10-4-결과-2026-12-24)
- Step 14-3은 별도의 전용 AVD에서 이 APK를 사용한다. 검증 APK는 같은 앱 ID를 사용하므로 Step 13의 AVD 앱 데이터와 분리한다. `observe`로 시작하여 `game-0003 / slot-0002`의 빈 슬롯 안내를 확인한 뒤 **Start New Game**으로 시작한다. 기존 저장이 표시되면 그 상태를 가동 기준으로 사용하지 않는다. 새 APK 지문, AVD·슬롯, 첫 저장과 보유량 1을 확인한 뒤 사용자 입력 없이 복귀 실증을 진행한다.
- 원장 증거는 검증 APK의 `run-as` 읽기 경로에서 `files/saves/game-0003/slot-0002/`의 `progress.json`과 `progress.last-good.json`을 확보하는 방식을 사용한다. 첫 게시 후, 백그라운드 저장 후, 같은 프로세스로 복귀해 구간 닫기 저장이 끝난 후 각각 사본을 확보한다. 파일이 생기기 전의 부재도 기록한다. 같은 구간의 시작·종료 UTC, 양의 경과, 제외 사유, 소비 위치와 영수증 유무를 대조한다. 일반 APK와 달리 검증 APK의 디버그 가능 패키지에서 파일 접근에 성공한 이전 기록이 있으며, 새 APK의 접근과 실제 저장은 Step 14-3에서 확인한다. [파일 수집 기준](#step-10-2-결과-2026-12-24) · [기존 검증 APK 접근](#step-13-2-저장-슬롯-재검증-2026-12-25)
- Step 14-2의 준비를 완료했다. 사용자가 시험용 APK의 빌드와 `PrototypeGameBootstrap`의 **Configuration**·**Policy** 원래 할당 복구를 보고했다. Unity Editor 로그에서 2026-12-25 20:44:52 KST에 지정 경로로 빌드가 성공한 것을 확인했다.
- APK는 48,736,388바이트이며 SHA-256은 `6ab0228300d4684a38dbf321d3ad01710cf45a8c03210660ee85e871b1d2ccad`이다. 매니페스트에서 앱 ID `com.morakmorak.prototype.game0003`, 버전 1.0(코드 1), 최소 SDK 25·대상 SDK 36, `debuggable`, ABI `arm64-v8a`를 확인했다. Step 14-3에서 이 지문을 기준으로 설치본, 차단 구성 적용, 슬롯 입장과 복귀 증거를 대조한다.

### Step 14-3 기기 확인 기록 (2026-12-25)

- 시험 APK의 SHA-256이 Step 14-2 기록과 일치했다. ADB에 연결된 기기가 없고 로컬 정의에는 기존 `Medium_Phone_API_37.0`만 확인돼, 전용 AVD의 설치·입장·복귀 증거는 아직 확보하지 못했다.
- 사용자는 Android Studio Device Manager에서 Step 14 전용 AVD를 만들고 실행한다. 새 AVD에 `MorakMorak-BlockedProductionVerification.apk`를 설치하고 앱을 열어 `game-0003 / slot-0002`의 빈 슬롯 안내를 확인한 뒤 **Start New Game**을 선택한다. 전면에 둔 상태에서 AVD 이름과 시작 결과를 알려주면 첫 게시와 보유량의 기준을 대조한다. 이때 백그라운드 전환은 기준 저장 확인 후 진행한다.
- 사용자 보고에 따라 Medium Phone에서 빈 `game-0003 / slot-0002`를 시작하고 1회 탭했다. `emulator-5554`의 API 37, 전면 앱 프로세스 4705, 설치 APK의 Step 14-2 지문 일치 및 `run-as` 원장 읽기를 확인했다.
- 복귀 전 기준 C는 세대 2, SHA-256 `18270f7642f862656f6724780cd024fc06a14c42bdd1c3e189a5f405622832e0`, B는 첫 게시 세대 1, SHA-256 `67e4f36f38b4ced6a1977f284e2f52433fbbac4ae90e6eef1dfa703d6af37853`이다. C의 자원은 `1/1`, 탭 획득 `1/1`, 생산 획득 `0/1`, 자동화 보유 1·0·0, 첫 자동화의 구매 인덱스와 부분 주기는 0이다. C/B 모두 구간과 영수증이 없고 다음 구간은 1이다. 저장 출처는 `feature-0007` Off, `feature-0003`·`feature-0030` On과 `product-policy:Step14OwnedAutomationPolicy`를 기록한다.
- 사용자의 Home 전환 후 Android 런처가 전면이고 기존 프로세스 4705가 살아 있는 것을 확인했다. 일시정지 C는 세대 20, SHA-256 `dfcf3a0921ddfbef9edad3ad1e6952a06b5ae6dded23312798bfb45e892bae9b`이다. B는 세대 19, SHA-256 `9435b43290b48ed7fffee0fff2419af82da182281cf62690a1d3d42b6f6353af`이다. 두 파일의 자원은 `1/1`, 영수증은 0건이다.
- 세대 20에서 구간 1이 시작 경계 ID `536a721030d34cb6b1fd0c9edc31c566`, 역할 `Suspend`, UTC 틱 `639338001787479420`으로 열린 것을 확인했다. 종료와 범위는 아직 없고 소비 위치는 `0/1`이다. 사용자가 최근 앱에서 같은 게임으로 복귀하면 프로세스와 닫힌 구간을 대조한다.
- 사용자가 최근 앱에서 복귀한 뒤 같은 프로세스 4705의 게임 Activity가 전면에 있는 것을 확인했다. C 세대 21의 ID는 `ad0ec11d4c214294a9c255ca11162d30`, SHA-256은 `7620ec3d6c544c30215b86d617b9b8e96a94b96646fb1a420af16dda6a50181e`이다. B는 백그라운드에서 확보한 세대 20의 SHA-256과 일치했다.
- C의 구간 1은 같은 시작 경계를 유지하고 종료 경계 ID `ddd50ee6d8ce4bd9a03326d92c3e3bb3`, 역할 `Resume`, UTC 틱 `639338002478921530`으로 닫혔다. UTC 틱 차이가 원장의 경과 `69144211/1000000`초와 일치했다. 유일한 범위는 전체 경과에 대한 `Excluded / HistoricalPolicyBlocked`이며 생산 대상 목록은 비어 있다. C와 B의 구간 소비 및 체크포인트 소비는 모두 `0/1`, 영수증은 0건이다. 자원 `1/1`, 탭 획득 `1/1`, 생산 획득 `0/1`, 첫 자동화 보유 1, 주기 진행 `0/1`을 함께 확보했다.
- 제외 사유와 지급 근거는 저장 원장에서 직접 확보했다. 별도 라이브 지급 이벤트 로그는 수집하지 않았다. 동일 프로세스 복귀와 비교 가능한 원장 증거를 확보해 Step 14-3을 완료했다. Step 14-4에는 세대 20·21의 구간과 생산 사실을 인계한다.

### Step 14-4 완료 판정 (2026-12-25)

Medium Phone의 `game-0003 / slot-0002`에서 일시정지 세대 20과 같은 프로세스로 복귀한 세대 21을 대조했다. 오프라인 생산과 로컬 저장 요청은 On, 자동 생산 요청은 Off였고 자동화 1을 한 개 보유했다. 구간 1의 양의 경과 `69144211/1000000`초 전체가 `Excluded / HistoricalPolicyBlocked`로 기록됐다. [기기 확인 기록](#step-14-3-기기-확인-기록-2026-12-25) · [차단 경로 대조](#step-14-1-정적-대조-결과-2026-12-25)

|판정 항목|세대 20 → 21의 근거|결과|
|---|---|---|
|오프라인 지급|자원 `1/1 → 1/1`, 생산 획득 `0/1 → 0/1`, 탭 획득 `1/1 → 1/1`|0|
|새 지급 영수증|두 원장 모두 0건|0건|
|승인 소비 위치 증가|구간 1의 소비 위치 `0/1 → 0/1`, 체크포인트 소비 `0/1 → 0/1`, 승인 범위 없음|0초|

- 복귀 저장의 B는 일시정지 세대 20의 C와 같은 바이트였다. 구간 종료가 세대 21의 저장 회전으로 기록되는 동안 지급과 소비 위치는 유지됐다. 후속 세대 28을 읽기 전용으로 다시 확인해 동일한 시작·종료 경계, 제외 사유와 구간 소비 0, 영수증 0건, 생산 획득 0이 보존된 것을 확인했다. 이때 C의 SHA-256은 `4bea8d9e01470a73477e47688b0aa29fc05e929bccd3193f1334fcf616b8a408`이었다.
- 지급과 소비 판정은 실제 기기 저장 파일의 원장과 생산 획득 기록에 근거한다. 라이브 지급 이벤트 로그는 별도로 수집하지 않았다.
- Step 14-4와 상위 Step 14를 완료했다. 이 단계에 필요한 추가 수동 작업은 없다. 다음 Step 15에서 로컬 저장 차단 시 제품 시작 동작을 검증한다.

## Step 15 실행 단위

기능 차단 경로 확인, 격리 빌드 준비, 기기 시작 실증, 결과 판정을 나눠 수행한다. 이 시나리오는 시작 단계에서 로컬 저장 가용성을 확인하므로, Step 14의 복귀 정산과 관측 시점이 다르다. 새 슬롯의 실행 전 상태와 시작 차단 원인을 확보해야 파일·지급 부재를 해당 차단의 결과로 판정할 수 있다.

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|15-1 시작 차단 경로와 기존 회귀 대조|12|로컬 저장(`feature-0030`)만 Off로 두고 자동 생산(`feature-0007`)과 오프라인 생산(`feature-0003`) 요청을 유지하는 입력에서 제품 시작, 복원 입장, 오프라인 의존성 평가를 추적한다. Step 14의 자동 생산 차단과 함께 기존 Unit Test 단언을 대조한다.|예상 진단 코드·필드, 시작 선택 및 세션 공개 여부, 저장 포트 접근 경계를 확인한다. 로컬 저장 Off와 저장 서비스 부재·저장소 오류·호환 보류를 구분할 관측 항목을 정한다. [정적 대조 결과](#step-15-1-정적-대조-결과-2026-12-25)|완료 (2026-12-25)|
|15-2 격리 구성·검증 APK 준비|15-1|제품 원본과 로컬 저장 요청만 다른 시험 구성을 준비한다. 일반 플레이와 Step 14의 저장을 보존할 별도 앱 데이터와 비어 있는 검증 슬롯을 정하고, 진단·파일 기준을 읽을 경로를 확인한다.|정적 구성 차이와 APK·슬롯 격리 방법을 확인한다. 필요한 Scene 연결·복구와 Unity Editor 빌드 절차, 시작 직전 파일 상태와 실행 후 증거의 수집 방법을 기록한다. [격리 실행 준비 결과](#step-15-2-격리-실행-준비-결과-2026-12-25)|완료 (2026-12-25)|
|15-3 Android 시작 차단과 저장 상태 실증|15-2|격리 환경에서 시험 APK와 빈 슬롯의 시작 전 상태를 식별한다. 앱을 시작해 진단 코드·필드, 화면과 세션 입장 상태를 관측하고, 실행 후 같은 슬롯의 파일 상태 및 지급 증거를 수집한다.|설치본과 슬롯이 기준과 일치하고 시작이 `restore.localSave`에서 차단됨을 입증한다. 시작 전후 저장본·게시 근거와 지급 여부를 대조할 기록을 확보한다. 관측이 빠진 항목은 확인 범위를 남긴다. [기기 확인 기록](#step-15-3-기기-확인-기록-2026-12-25)|완료 (2026-12-25)|
|15-4 저장본·지급 부재 판정과 완료 기록|15-3|기기 시작 결과와 가용성·저장 포트 관련 Unit Test 근거를 대조한다. 실행 전 빈 상태와 실행 후 파일·지급 관측을 비교한다.|시작 차단, 새 진행 저장본·지급 부재, 두 의존성의 차단 계약을 항목별로 판정한다. 필요한 증거가 모두 확보되면 Step 15를 완료 처리한다. [완료 판정](#step-15-4-완료-판정-2026-12-26)|완료 (2026-12-26)|

### Step 15-1 정적 대조 결과 (2026-12-25)

- 시험 입력은 정상 `PrototypeGame.json`의 로컬 저장(`feature-0030`) 요청만 `false`로 바꾼 구성이다. 오프라인 생산(`feature-0003`), 자원(`feature-0005`), 자동 생산(`feature-0007`)은 On을 유지한다. 오프라인 생산은 자동 생산을 부모로, 로컬 저장을 추가 의존성으로 사용한다. 로컬 저장 Off의 기대값은 오프라인 요청 On과 실제 가용 Off, `RequestedOff` 원인 `feature-0030`, 경로 `feature-0003 → feature-0030`, 허용 생산 대상 0개다. 가용성 평가가 의존성에서 막히면 오프라인 경로에서 저장 capability를 조회하지 않는다. [의존 그래프](../../../../../Assets/MorakMorak/Configuration/FeatureDependencies.json) · [가용성 평가](../../../../../Assets/MorakMorak/Runtime/Application/GameSession.OfflineProduction.cs)
- 실제 제품 시작은 `PrototypeProductController.InspectStartup`으로 후보를 준비한 뒤 `SessionProgressRestore.Begin`을 호출한다. `RequestRestore`의 입장 검사에서 `CheckLocalSave`가 `FeatureUnavailable`, 필드 `restore.localSave`, 대상 ID `feature-0030`을 반환한다. 복원 티켓 발급과 `ReadProductStartup`에 앞서 중단되므로 슬롯 임대·저장 파일 관측·읽기와 첫 저장 게시에 진입하지 않는다. `PendingStartup`이나 플레이 세션이 공개되지 않고 후보는 정리된다. Android 저장 루트 선택과 포트 조립은 부트스트랩에서 그보다 먼저 일어날 수 있다. [제품 시작](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductController.Startup.cs) · [복원 요청](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressRestore.cs) · [입장 조건](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveAdmission.cs) · [저장 포트 조립](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs)
- 기대 화면은 슬롯을 열 수 없다는 안내와 `FeatureUnavailable`이다. 화면에는 코드만 표시되며 시작 진단에는 `[PrototypeGameBootstrap] FeatureUnavailable Field=restore.localSave`가 기록된다. 같은 필드의 `MissingFeatureHandler`는 저장 기능이 가용하지만 연결된 서비스가 없을 때의 판정이다. 포트 자체가 없거나 조립에 실패하면 `ProductStorageUnavailable`, 지원되지 않는 Android 저장 경로나 보장은 `StorageCapabilityUnavailable` 등으로 먼저 드러날 수 있다. `CompatibilityReviewRequired`나 `ConfigurationRevisionConflict`는 저장 출처·이력 대조에서 발생하므로 해당 코드와 필드를 별도로 기록한다. [시작 안내](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PlayerSavePrompt.cs) · [복원 호환 판정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveCompatibility.cs)
- `DependencyBlocksRetainTheirPathsAndAvoidStorageProbes`와 `ProductDependencyBlockIsCurrentAndLeavesTapAvailable`의 자동 생산 Off·로컬 저장 Off 사례는 오프라인 요청 유지, 해당 의존 경로의 차단, 허용 생산 대상 없음과 포트 접근 생략을 확인한다. 후자는 이미 조립된 테스트 세션의 가용성 검사다. `Evaluate_LocalSaveOffOrServiceMissing_BlocksWithoutAnApplicableCandidate`는 코드·필드와 복원 후보 부재를 대조한다. `HeldSlotNeverOffersNewGameOrPublishes`는 시작 보류 시 선택과 세션이 공개되지 않는 공통 경계를 검증한다. 기존 테스트 소스의 단언을 대조했고 제품 시작에서 로컬 저장 Off인 경우의 정확한 진단과 슬롯 상태는 Step 15-3에서 기기로 확인한다. [가용성 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/SessionOfflineProductionAvailabilityTests.cs) · [제품 의존성 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductProgressTests.cs) · [복원 호환 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveCompatibilityTests.cs) · [제품 시작 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductStartupTests.cs)
- Step 15-2에는 정상·Step 14 시험 저장과 격리된 앱 데이터, 빈 슬롯의 실행 전후 파일 목록, 설치 APK 지문과 시험 구성 차이, 오류 코드·필드, 시작 선택·플레이 화면 부재, 진행 저장·게시 근거 및 지급 부재의 관측 방법을 인계한다. 슬롯 디렉터리 부재와 파일 접근 거부는 구분한다. C# 분석, 아키텍처 검사, 계약 등록 검사에서 오류 0건을 확인했다. 정적 예정 사례는 전체 4,026건, Roadmap 03 Phase 3은 413건이다. 이 단계의 추가 수동 작업은 없다.

### Step 15-2 격리 실행 준비 결과 (2026-12-25)

- `Step15BlockedLocalSaveGame.json`은 제품 원본에서 `feature-0030.requested`만 `true`에서 `false`로 바꿨다. 자동 생산·오프라인 생산 요청은 On이고 제품 정책 `PrototypePolicy.json`을 사용한다. 원본과 변경 범위를 대조했고 `Test-PrototypeGame.ps1`로 시험 구성·제품 정책·등록 게임의 결합을 오류 0건으로 검증했다. [시험 구성](../../../../../Assets/MorakMorak/Policies/Step15BlockedLocalSaveGame.json) · [제품 정책](../../../../../Assets/MorakMorak/Policies/PrototypePolicy.json)
- Unity Editor에서 `SampleScene`의 `PrototypeGameBootstrap` 컴포넌트 **Configuration**에 `Step15BlockedLocalSaveGame.json`을 연결하고 저장한다. **Policy**에는 `PrototypePolicy.json`을 사용한다. **Android Save Verification** 프로필에서 **Development Build**와 `MORAKMORAK_SAVE_VERIFICATION`을 확인하고 `Builds/Android/Roadmap03-Phase03-Step15/MorakMorak-BlockedLocalSaveVerification.apk`로 빌드한다. 빌드 후 **Configuration**을 `PrototypeGame.json`으로 되돌리고 Scene을 저장한다. [검증 APK 입력과 슬롯](#step-10-4-결과-2026-12-24)
- Step 15-3에서는 일반 플레이 및 Step 14와 앱 데이터가 분리된 전용 AVD에 설치한다. 앱 ID는 `com.morakmorak.prototype.game0003`으로 동일하고 검증 프로필 슬롯은 `game-0003 / slot-0002`다. 설치 후 앱을 처음 열기 전에 APK 지문, `run-as` 접근 가능 여부와 슬롯 초기 상태를 확인한다. 보통 앱 아이콘으로 시작하면 실패 주입 없는 `observe`와 같은 경로를 사용한다. 이 사례의 빈 슬롯은 저장 파일 기준으로 확인한다. 예상 시작 화면은 새 게임 선택 대신 차단 안내다.
- 실행 전과 후에 같은 앱의 내부 저장 경로 `files/saves/game-0003/slot-0002/`를 읽기 전용으로 비교한다. 루트 선택이 달라지면 보고된 실제 루트 기준으로 확인한다. 디렉터리 부재, 빈 디렉터리, 읽기 거부를 구분하고 C/B·임시·격리 파일과 게시 근거가 생겼는지 기록한다. 설치본의 디버그 가능 여부와 기기 파일 읽기는 Step 15-3에서 실제 확인한다. [파일 수집 기준](#step-10-2-결과-2026-12-24) · [Step 14 읽기 경로 실증](#step-14-3-기기-확인-기록-2026-12-25)
- 화면의 `FeatureUnavailable`, `[PrototypeGameBootstrap] FeatureUnavailable Field=restore.localSave` 시작 진단이나 동등한 증거, 새 게임 선택·플레이 진입 여부를 대조한다. 앱 시작 실패 시 영수증과 소비 위치를 직접 읽을 원장 자체가 없을 수 있으므로, 원장·지급 증거의 관측 범위를 구분해 기록한다.
- 사용자가 Unity Editor 작업과 지정 경로의 APK 빌드 완료를 보고했다. Unity Editor 로그에서 2026-12-25 22:42:54 KST에 `MorakMorak-BlockedLocalSaveVerification.apk` 빌드 성공을 확인했다. APK는 48,736,468바이트이며 SHA-256은 `43077184a77d710892d0020befb98ef9c6849a1245e9398247d3e2f1cd1da154`이다. 매니페스트에서 앱 ID `com.morakmorak.prototype.game0003`, 버전 1.0(코드 1), 최소 SDK 25·대상 SDK 36, `debuggable`, ABI `arm64-v8a`를 확인했다. Step 15-3에서 이 지문을 기준으로 설치본과 처음 실행 전 슬롯 상태를 대조한다.

### Step 15-3 기기 확인 기록 (2026-12-25)

- 새 AVD `Medium_Phone_Step_15`를 `emulator-5554`의 AVD 속성으로 확인했다. Android API 37이며 설치 APK의 SHA-256은 Step 15-2의 `43077184a77d710892d0020befb98ef9c6849a1245e9398247d3e2f1cd1da154`와 일치했다.
- 23:10:32 KST에 패키지 상태 `stopped=true`, `notLaunched=true`와 앱 프로세스 부재를 확인했다. `run-as`로 앱 내부 데이터 디렉터리를 읽었고 `files`와 `files/saves/game-0003/slot-0002`가 없었다. 외부 레거시 경로는 읽기 권한이 없어 미관측으로 기록한다. 사용자가 앱을 처음 열면 시작 진단과 실제 저장 경로, 실행 이후의 슬롯 상태를 대조한다.
- 첫 실행 프로세스 6251에서 검증 슬롯 `slot-0002`, API 37, Arm64, `selection=observe`를 확인했다. 선택된 저장 루트는 `/data/data/com.morakmorak.prototype.game0003/files`이고 23:13:05.567의 시작 진단은 `FeatureUnavailable Field=restore.localSave`였다. 사용자의 화면 보고와 ADB 화면에서 저장 열기 실패 안내, **Retry**, `FeatureUnavailable`을 확인했다.
- 실행 후 `run-as`에서 실제 선택된 `files` 루트는 비어 있었고 `saves/game-0003/slot-0002`는 생성되지 않았다. 해당 프로세스의 수집 범위에서 저장 회전·정산 영수증 신호는 확인되지 않았다. Step 15-3의 기기 증거를 확보했고 Step 15-4에서 시작 차단·새 저장본·지급 부재를 최종 판정한다.
- 이 APK의 화면 하단에는 Unity Development Console과 Development Build 워터마크가 표시됐다. 후속 UI 수정에서는 두 개발용 표시를 플레이어 초기화 시 비활성화하고, 기존 사전 제작 시작 안내에서 오류 코드와 필드를 함께 표시한다. 편집기 미리보기 카드도 UXML 템플릿으로 전환했다. 변경 후 화면은 사용자 재빌드로 확인한다. [플레이어 초기화](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [사전 제작 시작 안내](../../../../../Assets/MorakMorak/UI/PlayerGameplay.uxml) · [미리보기 템플릿](../../../../../Assets/MorakMorak/UI/PresentationPreviewView.uxml)

#### 2026-12-26 UI 수정 APK 업데이트 확인

- Unity Editor 로그에서 00:11:31 KST의 재빌드 성공을 확인했다. `Medium_Phone_Step_15`의 설치본은 로컬 APK SHA-256 `689e08e240671d8cbfd72fcf442e853d99f9fadf0b391107c41cc140a0d39f8a`와 일치했다. 최초 설치 시각은 12월 25일 23:09:32로 유지됐고 업데이트 시각은 12월 26일 00:24:19였다.
- 사용자가 중앙 안내에 `FeatureUnavailable`과 `restore.localSave`가 함께 표시됐고 이전에 화면 하단에 보이던 글자가 사라졌다고 확인했다. 새 프로세스 7954의 00:28:17.673 시작 로그에서도 같은 진단을 확인했다. 선택된 내부 `files` 루트는 비어 있었다. 하단 표시는 사용자 화면 확인을 근거로 기록했다.

### Step 15-4 완료 판정 (2026-12-26)

전용 AVD `Medium_Phone_Step_15`의 `game-0003 / slot-0002`에서 첫 실행과 화면 수정 APK 업데이트 후 실행을 대조했다. [기기 확인 기록](#step-15-3-기기-확인-기록-2026-12-25) · [업데이트 확인](#2026-12-26-ui-수정-apk-업데이트-확인)

|판정 항목|근거|결과|
|---|---|---|
|로컬 저장 차단|두 실행의 진단은 `FeatureUnavailable Field=restore.localSave`였다. 화면에서 슬롯 열기 실패와 **Retry**를 확인했다. 코드상 복원 요청은 시작 선택과 플레이 세션 공개 전에 거절된다.|시작 차단 확인|
|새 진행 저장본|첫 실행 전에 내부 `files`와 슬롯 경로가 없었다. 실행 이후 선택된 내부 `files` 루트는 비어 있었고, 업데이트 후와 최종 조회에서도 슬롯 경로가 없었다. 조사한 루트에서 C/B·임시·격리 파일과 게시 근거가 생성되지 않았다.|새 저장본 없음|
|오프라인 지급|입장 실패로 플레이 세션 및 정산 실행 경로가 열리지 않았다. 두 프로세스의 수집 로그에서 복원 성공·확정 회전·정산 채택 신호가 없었고 진행 원장도 생성되지 않았다.|지급 없음|
|자동 생산·로컬 저장 의존성|기존 테스트 단언에서 각각의 Off 사례가 오프라인 요청을 유지한 채 해당 의존성으로 차단되고, 허용 생산 대상과 오프라인 경로의 저장 포트 접근이 없음을 확인했다. Step 14의 구간 제외와 Step 15의 시작 거절은 해당 제품 경로와 일치했다. [기존 테스트 대조](#step-15-1-정적-대조-결과-2026-12-25)|두 의존성 계약 확인|

- 지급 부재는 기기 시작 진단·선택된 저장 루트·코드 경로를 함께 대조한 결과다. 비교할 진행 원장이 없었으며, 외부 레거시 경로는 미관측이다. Unit Test 근거는 기존 소스 단언의 정적 대조다.
- Step 15-4와 상위 Step 15를 완료했다. 이 단계에 필요한 수동 작업은 없다. 다음은 테스트 슬롯에서 게시 전 중단을 검증하는 Step 16이다.

## Step 16 실행 단위

중단 후 앱을 다시 열면 복원 또는 새 저장이 일어나 중단 직후의 파일 상태를 바꿀 수 있다. 기준 슬롯 준비, 지정 지점의 중단, 재실행 전 파일 대조, 새 프로세스 관측, 최종 판정을 나눈다. W4 진입 전 지점은 `settlement:before-w4`를 사용한다. 비교 기준은 중단 대상 작업이 기록한 직전 현재본 A, 직전 백업본 P, 임시 후보 N이다. [중단 위치와 신호](#step-10-4-결과-2026-12-24) · [기기 검증 절차](#step-10-5-결과-2026-12-24)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|16-1 격리 환경과 정상 저장 기준 확보|13|자동 생산과 로컬 저장이 가용한 검증 APK와 전용 AVD의 `game-0003 / slot-0002`를 정한다. 정상 회전으로 유효한 C/B, 자동화 보유와 지급 가능한 미소비 부재를 준비할 경로를 확정하고 최초 기준을 확보한다.|APK 지문·슬롯·저장 루트, C/B 바이트 지문·세대, 기존 영수증과 소비 위치를 기록한다. `settlement:before-w4`를 새 프로세스에 지정할 시점과 후보 정산을 유도할 순서를 확인한다. [정상 저장 기준 준비](#step-16-1-정상-저장-기준-준비-2026-12-26)|완료 (2026-12-26)|
|16-2 W4 진입 전 정산 정지와 프로세스 중단|16-1|검증 APK를 지정 인수로 실행해 정산을 유도한다. `checkpoint=before-w4`에서 작업 GUID·PID·C/B/T 버전과 정지 신호를 확보한 뒤, 해당 프로세스를 종료하고 종료를 확인한다.|같은 작업에서 `settlement=True`, `verified=staged-candidate w5=not-entered`를 확인한다. 중단 직전 C/B 바이트와 게시 근거를 읽을 수 있으면 확보한다. 마커가 없거나 다른 경계에서 종료된 실행은 게시 전 중단의 근거로 쓰지 않는다. [정지와 종료 확인](#step-16-2-정지-지점-실행-전-확인-2026-12-26)|완료 (2026-12-26)|
|16-3 앱 재실행 전 파일 상태 대조|16-2|프로세스가 종료된 상태에서 C/B/T/Q와 게시 근거를 읽기 전용으로 수집한다. C/B를 실제 중단 작업의 직전 기준과 대조하고, T가 남으면 해당 작업 GUID·후보 세대와 일치하는지 확인한다.|C/B 유지, 임시 후보의 잔존 또는 부재, 후보의 게시 근거 유무를 각각 기록한다. 파일 부재·읽기 실패·미관측을 구분하고, 이 시점의 증거를 확보한 뒤 재실행한다. [재실행 전 파일 대조](#step-16-3-재실행-전-파일-대조-2026-12-26)|완료 (2026-12-26)|
|16-4 새 프로세스의 복원 또는 보류 확인|16-3|동일 슬롯을 `observe`로 새 프로세스에서 열고 첫 복원 또는 보류 진단과 지급 채택 여부를 기록한다. 이후 파일 세대·영수증·소비 위치를 중단 직후 사본과 대조한다.|기존 세대 복원 또는 잔여 T에 따른 보류를 구분한다. 미게시 N의 자동 승격과 지급 채택 여부를 확인하고, 별도 정상 정산이 발생하면 작업·구간·영수증을 기록해 중단 후보와 구분한다. [새 프로세스 관측 결과](#step-16-4-새-프로세스-관측-결과-2026-12-26)|완료 (2026-12-26)|
|16-5 게시 전 중단 판정과 Step 17 인계|16-4|중단 마커, 종료 전후 C/B 및 T·게시 근거, 재실행 결과를 대조해 후보의 게시·지급 여부를 판정한다.|W5 미진입과 C/B 무변경이 입증될 때 `NotApplied`로 판정한다. 근거 누락이나 복원 보류의 범위를 기록하고, 완료 조건을 충족하면 Step 16을 완료해 Step 17의 W5·W6 중단 실증에 인계한다. [완료 판정과 인계](#step-16-5-완료-판정과-인계-2026-12-26)|완료 (2026-12-26)|

### Step 16-1 정상 저장 기준 준비 (2026-12-26)

- 정상 제품 `PrototypeGame.json`은 오프라인 생산(`feature-0003`), 자동 생산(`feature-0007`), 로컬 저장(`feature-0030`)을 모두 요청한다. `PrototypePolicy.json`의 자동화 1은 초기 보유 0, 첫 구매 가격 10, 생산 주기 1초다. 시험은 이 구성과 정책을 사용한다. **Android Save Verification** 프로필에는 **Development Build**와 `MORAKMORAK_SAVE_VERIFICATION`이 설정돼 있고 검증 슬롯은 `game-0003 / slot-0002`다. [정상 구성](../../../../../Assets/MorakMorak/Configuration/PrototypeGame.json) · [제품 정책](../../../../../Assets/MorakMorak/Policies/PrototypePolicy.json) · [검증 프로필](#step-10-4-결과-2026-12-24)
- Step 11-4의 정상 검증 APK(SHA-256 `ce34747057bd3be38749d8104e5223f460f6631013ffff69d29ed2203ff77807`)는 Step 13의 복귀 처리와 이력 진단 수정 전 산출물이다. Step 13 APK는 일반 빌드이고 Step 14·15 검증 APK에는 기능 차단 구성이 들어 있다. 현재 소스의 정상 구성으로 `Builds/Android/Roadmap03-Phase03-Step16/MorakMorak-SaveVerification.apk`를 별도로 빌드한다. 확인 시 ADB에는 Step 15 전용 AVD가 연결돼 있었다.
- 사용자는 Unity Editor에서 `PrototypeGameBootstrap`의 **Configuration**과 **Policy**에 각각 원래 `PrototypeGame.json`과 `PrototypePolicy.json`이 할당된 상태로 위 프로필에서 빌드한다. 두 참조가 원래 값이면 별도 Scene 연결은 필요 없다. 기존 시험 데이터와 분리된 Step 16 전용 AVD에서 APK를 실행해 빈 슬롯 `game-0003 / slot-0002`를 확인하고 **Start New Game**을 누른다. 앱 아이콘을 통한 첫 실행은 `observe`와 동일하게 중단점을 선택하지 않는다. 자원 10 이상을 모아 자동화 1을 한 번 구매하고, 초당 생산 1이 표시되면 전면에서 30초 이상 기다린 뒤 AVD 이름과 구매 결과를 알린다.
- 전면 상태에서 실제 설치 APK 지문과 저장 루트를 확인하고 `run-as`로 정상 C/B·게시 근거를 읽는다. C/B 바이트 지문, 세대·부모 관계, 자동화 보유량, 기존 영수증·소비 위치를 채집한다. 정상 기준을 확인한 후 Home 전환에서 열린 부재의 시작 경계와 일시정지 저장을 확보한다. 미소비 구간이 있는 상태로 준비 프로세스를 닫고, Step 16-2에서 `settlement:before-w4` 인수를 지정해 새 프로세스를 시작한다. `RestartFromAnUnconsumedSuspendUsesItsRecordedBoundary`가 이 재실행 경로를 소스에서 검증한다. 중단 직전 비교에는 실제 정산 마커가 지정한 C/B 버전을 사용한다. [재실행 정산 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductOfflineResumeTests.cs)
- 제품 구성 결합 검사, AndroidVerification 정적 C# 분석, 프로젝트 정적 검사에서 오류 0건을 확인했다.
- 사용자가 `Medium Phone_Step_16`에 Step 16 검증 APK를 설치하고, 빈 `game-0003 / slot-0002`를 시작해 10회 탭과 자동화 1 구매를 수행했다. `emulator-5554`의 AVD 속성 `Medium_Phone_Step_16`, API 37, 설치 APK SHA-256 `a92daf487f74162b52d68ca68ec009e6bfbf4ff77584670a97b5b8d9bc83ae7a`의 로컬 파일 일치를 확인했다. 프로세스 7309는 Arm64, `selection=observe`로 시작했고 저장 루트는 `/data/data/com.morakmorak.prototype.game0003/files`였다.
- 읽기 전후 SHA-256이 일치한 전면 기준의 C는 세대 3, ID `98085ffb4215497482f2b395b42aa171`, SHA-256 `84c723426f9e97a24dfc67c60d6777237a9816aed97ea711d7f40dc1d78e5a47`이다. B는 세대 2, ID `f3af2f218a31414da15cd1236ab84596`, SHA-256 `2b0d1f09b0fa4bb0e6f0b4527690b7194111911ed83b12fdc6eb112488478fdd`이며 C의 부모다. 두 파일에 자동화 1 보유 1·구매 인덱스 1·탭 10회 및 정상 구성의 세 요청 On이 기록됐다. 자원은 C `52/1`, B `22/1`이었다. 부재 구간과 영수증은 0건, 체크포인트 소비는 `0/1`, 다음 구간은 1이다.
- 사용자가 Home으로 전환했다. Android 런처가 전면이고 준비 프로세스 7309가 유지된 것을 확인했다. 일시정지 C는 세대 13, ID `1171f7d829f04ce19ab7c6080206da70`, SHA-256 `347c527b9f2ef24456798294923f26cfc36a5fca899cf4cc9dd5eb8d035d0d40`이다. B는 세대 12, ID `e91696db6eb84285a1df92b78e575305`, SHA-256 `e9d886aa85af4f56cac583cc0fab67652e891186d840b1fbe2af691ead93ad15`이며 C의 부모다. 두 파일 모두 읽기 전후 지문이 일치하고 영수증 0건, 체크포인트 소비 `0/1`이다. C의 자동화 1 보유량은 1이고, 복귀 경로에서 먼저 처리할 전면 생산 대기 구간이 1개 있다.
- C의 구간 1 시작 경계 ID는 `d7109cbefd5c48beaeeb5e7d36e84b92`, 역할은 `Suspend`, UTC 틱은 `639338138835341010`이다. 종료·할당은 아직 없고 소비 위치는 `0/1`이다. 채집 시 기기 시각이 시작 시각보다 25초 이상 지났으며, 실제 승인·지급 후보는 다음 시작에서 확인한다. Step 16-1을 완료했다. 앱은 백그라운드에 두고 Step 16-2에서 준비 프로세스를 종료한 뒤 `settlement:before-w4`로 새 프로세스를 시작한다. 중단 시험의 A/P는 정산 마커에서 다시 확인한다.

### Step 16-2 정지 지점 실행 전 확인 (2026-12-26)

- `emulator-5554`가 전용 AVD `Medium_Phone_Step_16`이고 설치 APK의 SHA-256이 Step 16-1의 지문과 일치함을 확인했다. Android 런처가 전면이며 준비 프로세스 7309가 백그라운드에 있다. 현재본 세대 13과 백업본 세대 12의 바이트 지문은 일시정지 기준과 일치했다. APK 매니페스트에서 실행 Activity와 디버그 가능 여부를 확인했다.
- 기기 실행은 이 계획의 사용자 작업이다. 사용자는 전용 AVD의 준비 프로세스를 종료하고 아래 명령으로 새 프로세스를 연다. 첫 종료는 준비 프로세스 교체에 해당한다. 새 프로세스는 마커와 C/B/T를 채집할 때까지 열린 상태로 둔다.

```powershell
$adb = Join-Path $env:LOCALAPPDATA 'Android/Sdk/platform-tools/adb.exe'
& $adb -s emulator-5554 shell am force-stop com.morakmorak.prototype.game0003
& $adb -s emulator-5554 shell am start -n com.morakmorak.prototype.game0003/com.unity3d.player.UnityPlayerGameActivity --es morakmorak.saveVerification settlement:before-w4
```

- 사용자가 지정 인수로 새로 실행한 프로세스 8305에서 01:55:51.896 KST에 `checkpoint=before-w4`, `settlement=True`, `verified=staged-candidate w5=not-entered`가 기록됐다. 사용자가 보고한 화면 정지는 이 지점에서의 검증 대기와 일치했다. 작업 GUID는 `07e2e0decb6b42ae947ace026e407815`다.
- 마커의 A 버전은 `NHxSe58u8kRWeYKUkj8mz8NqX8qJnPTMndXrjQNdDUA=`, P는 `6diGqoWvT1bKxYPMD6tnZS6JEYbYQLH74q9pHq2TrRU=`, N은 `XxPwlJjcTiuNqdgqrEVc+T0FCN1Hg2A5HeVhEQe1mUg=`다. 현재본과 백업본의 SHA-256은 각각 일시정지 세대 13과 12의 값에 일치했다. 슬롯 목록에는 C/B, 잠금 파일, 해당 작업의 T가 있었고 별도 게시 근거 파일은 확인되지 않았다.
- `progress.07e2e0decb6b42ae947ace026e407815.tmp`의 SHA-256은 `5f13f09498dc4e2b8da9d82aac455cf93d0508dd478360391de5611107b59948`이다. T는 ID `28291acd4bbf439a926e49c0301fcb73`인 세대 14 후보이며, 구간 1의 `664817197/1000000`초에 대해 자원 665의 영수증 후보를 담는다. 파일 읽기 후에도 PID 8305가 유지됐다. 후보 확인을 마쳤으므로 사용자가 시험 프로세스를 종료하고, 앱을 다시 열기 전에 종료 상태를 확인한다.
- 사용자가 `am force-stop`을 수행한 후 01:59:37 KST에 `pidof` 결과가 비어 있고 패키지 상태가 `stopped=true`이며 Android 런처가 전면인 것을 확인했다. 종료 직후 C/B/T의 SHA-256은 모두 정지 시점 값과 일치했다. 지정 마커와 프로세스 종료를 확인해 Step 16-2를 완료했다. Step 16-3의 파일 수집과 판정을 위해 앱을 종료 상태로 유지한다.

### Step 16-3 재실행 전 파일 대조 (2026-12-26)

- 02:08:03 KST에 `Medium_Phone_Step_16`의 게임 프로세스가 종료된 상태에서 `game-0003 / slot-0002`의 파일을 `run-as`로 읽어 작업공간의 `Builds/Android/Roadmap03-Phase03-Step16/SlotBeforeRestart-07e2e0decb6b42ae947ace026e407815`에 바이트 그대로 보관했다. 복사본의 SHA-256을 각 원본과 대조하고 Base64 저장 버전이 Step 16-2의 A/P/N 마커와 일치함을 확인했다.

|파일 역할|바이트|세대|재실행 전 확인값|
|---|---:|---:|---|
|C · 현재본|10,897|13|중단 직전 A와 동일. 구간 1은 열려 있고 소비 위치 `0/1`, 영수증 0건이다.|
|B · 정상 백업본|9,654|12|중단 직전 P와 동일. 세대 13의 직계 부모이며 부재 구간과 영수증이 없다.|
|T · `progress.07e2e0decb6b42ae947ace026e407815.tmp`|11,583|14|작업 GUID와 후보 N의 버전이 일치한다. 세대 13의 직계 후속이며 구간 1의 소비 후보 `664817197/1000000`초와 자원 665의 영수증 후보 1건을 담는다.|
|잠금 파일|0|해당 없음|`progress.lock`을 목록과 사본에 포함했다.|

- 숨김 항목을 포함해 슬롯 목록을 확인했다. Q·회전 사본·`publication-v1.*` 파일은 부재했고 관측한 파일의 읽기 실패는 없었다. 세대 14의 소비와 지급량은 T에 기록된 후보 값이다. 이 상태의 파일 증거를 확보해 Step 16-3을 완료했다. 첫 재실행에서의 복원·보류·지급 판정은 Step 16-4에서 진행한다. [파일 역할과 비교 기준](#step-10-2-결과-2026-12-24)

### Step 16-4 새 프로세스 관측 결과 (2026-12-26)

- `emulator-5554`의 AVD 이름 `Medium_Phone_Step_16`, 설치 APK 지문과 프로세스 부재를 재확인했다. 슬롯의 C 세대 13, B 세대 12, T 세대 14의 SHA-256은 Step 16-3에서 보관한 사본과 일치했다. 슬롯의 기존 파일을 유지한 채 새 프로세스에서 복원 판정을 관측한다.
- 사용자는 프로젝트의 기기 실행 절차에 따라 아래 명령으로 앱을 한 번 시작하고 첫 화면을 알린다. `observe`는 중단 지점 없이 시작하며 `morakmorak.saveRotationEvidence`는 복원·정산과 이력 검토 로그를 활성화한다. 첫 화면과 파일을 수집할 때까지 앱을 전면에 두고 **Retry**, 새 게임, 복원 승인 등의 버튼을 누르지 않는다. [시작 및 관측 인수](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs)

```powershell
$adb = Join-Path $env:LOCALAPPDATA 'Android/Sdk/platform-tools/adb.exe'
& $adb -s emulator-5554 shell am start -n com.morakmorak.prototype.game0003/com.unity3d.player.UnityPlayerGameActivity --es morakmorak.saveVerification observe --ez morakmorak.saveRotationEvidence true
```

- 새 프로세스 9753의 로그에서 02:27:15.994 KST에 `selection=observe`와 `game-0003 / slot-0002`를 확인했다. 02:27:16.450에 `CompatibilityReviewRequired Field=#/payload/ledger`, 이어 `ledgerReview=StartupLedgerWitnessUnavailable`이 기록됐다. 사용자는 시작 화면에서 같은 코드·필드와 **Retry**를 확인했다. 확인된 상태는 복원 보류다. 잔여 T에는 정산 영수증과 소비 기록이 있지만 그 버전의 게시 근거가 없어서 시작 원장 검증에서 보류되는 경로와 일치한다. [시작 원장 검증](../../../../../Assets/MorakMorak/Runtime/Core/ProgressSaveRestoreValidator.cs) · [시작 저장 근거 조회](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveStorageObserver.cs)
- 같은 내부 저장 루트의 C/B/T 및 잠금 파일은 재실행 전 사본과 SHA-256이 모두 일치했고, 새 게시 근거·회전 사본·격리 파일은 없었다. C 세대 13의 구간 1은 미소비 상태이며 C/B 영수증은 0건이다. 세대 14와 자원 665의 영수증은 T에 남아 있다. 수집한 프로세스 로그에 복원 성공, 저장 회전, 정산 채택 신호가 없었다. 미게시 후보의 자동 승격이나 지급 없이 시작이 보류된 결과를 확인해 Step 16-4를 완료했다.

### Step 16-5 완료 판정과 인계 (2026-12-26)

작업 `07e2e0decb6b42ae947ace026e407815`의 게시 효과는 **`NotApplied`**로 판정했다. 프로세스 8305의 `checkpoint=before-w4`와 `verified=staged-candidate w5=not-entered`로 중단 지점을 확인했다. 마커의 A(세대 13)·P(세대 12)와 강제 종료 전후 및 재실행 후 C/B의 SHA-256이 각각 일치했다. 프로세스 종료로 포트 반환값은 관측되지 않았으며, 판정은 마커와 파일 대조에 근거한다. [정지와 종료 확인](#step-16-2-정지-지점-실행-전-확인-2026-12-26) · [재실행 전 파일 대조](#step-16-3-재실행-전-파일-대조-2026-12-26)

- N(세대 14)은 재실행 후에도 같은 바이트의 T로 남았다. 게시 근거·회전 사본·격리 파일은 없었고 C의 구간 1은 소비 `0/1`, C/B는 영수증 0건이었다. T의 자원 665와 소비 후보 `664817197/1000000`초는 현재본에 반영되지 않았다. 재실행 프로세스에서 복원 성공·확정 회전·정산 채택 신호도 관측되지 않았다.
- 새 프로세스 9753은 임시본의 정산 이력을 검증할 근거가 없어 `CompatibilityReviewRequired`(`#/payload/ledger`, 상세 `StartupLedgerWitnessUnavailable`)로 시작을 보류했다. 최종 읽기 전용 확인에서도 동일 진단과 C/B/T 지문이 유지됐다. 이 실행에서 확인한 복원 결과는 보류까지다. 임시본을 보존했고 해제·수리나 그 이후 정산은 이 시나리오에서 시행하지 않았다. [새 프로세스 관측 결과](#step-16-4-새-프로세스-관측-결과-2026-12-26)
- Step 17에는 중단 전후 C/B/T와 게시 근거, 재실행 후 상태를 연결하는 비교 절차를 인계한다. Step 16 슬롯과 재실행 전 사본을 보존하고 다음 실증은 별도로 격리한 정상 C/B와 미소비 부재에서 시작한다. W5 변경 중·응답 소실은 이름 변경과 게시 근거를 기준으로 결과 불명 여부를 판정한다. W6 파일 확정 후 라이브 반영 전 중단은 확정 영수증과 소비 위치의 복원, 중복 지급 여부를 대조한다. [후속 중단 판정 기준](#step-10-5-결과-2026-12-24)
- Step 16-5와 상위 Step 16을 완료했다. 이 단계에 필요한 추가 수동 작업은 없다.

## Step 17 실행 단위

W5 중단은 파일 교체나 게시 근거가 어디까지 남았는지를 확인하고, W6 확인 후 중단은 확정된 정산이 재실행에서 한 번만 반영되는지를 확인한다. 두 시나리오는 각각 정상 C/B와 미소비 부재에서 시작한다. 프로세스를 종료하면 반환값을 관측할 수 없으므로 응답 소실·동기화 실패의 반환과 후속 제어는 기존 Unit Test 대역에서 별도로 확인한다. [중단 검증 절차](#step-10-5-결과-2026-12-24) · [Step 16 인계](#step-16-5-완료-판정과-인계-2026-12-26)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|17-1 W5 검증 환경과 시나리오 기준 확보|16|Step 16의 슬롯과 사본을 보존한다. 정상 기능이 켜진 검증 APK, 격리한 앱 데이터, 정상 C/B와 지급 가능한 미소비 부재를 준비한다. 선택할 W5 지점과 읽기·종료·재실행 순서를 정한다.|APK 지문·슬롯·기기·저장 루트, 직전 C/B 바이트·세대·원장과 기존 게시 근거를 기록한다. 기기에서 관측할 지점과 대역에서 판정할 응답·실패 분기를 명시한다. [W5 검증 기준 준비](#step-17-1-w5-검증-기준-준비-2026-12-26)|완료 (2026-12-26)|
|17-2 W5 지정 지점 중단과 재실행 전 채집|17-1|`settlement:after-current-name`을 기본 지점으로 실행한다. 해당 마커의 작업 GUID·PID·A/P/N과 실제 이름 변경·동기화 정보를 확보한 뒤 대상 프로세스를 종료한다. 재실행 전에 C/B/T/Q·회전 사본·게시 근거를 보관한다.|마커와 종료 시점을 대조한다. `after-backup-name`, `before-w6`이나 링크의 `after-source-removal`을 선택·추가하는 경우 정상 기준에서 실행을 분리하고 각 마커가 뜻하는 완료 범위를 기록한다. `before-w6`는 W5 반환 뒤 지점이며, 파일 확정 여부는 별도로 확인한다. [W5 정지와 종료 후 파일](#step-17-2-w5-실행-전-확인-2026-12-26) · [파일 채집 기준](#step-10-2-결과-2026-12-24)|완료 (2026-12-26)|
|17-3 W5 중단 뒤 복원·쓰기·지급 판정|17-2|중단 직후 사본을 확보한 슬롯을 `observe`로 열고 복원·보류 진단, 파일 버전·영수증·소비 위치와 지급 채택을 대조한다.|C가 N인 경우에도 B와 게시 근거를 함께 확인한다. 확정 근거가 부족하면 `OutcomeUnknown` 범위와 쓰기·재지급 보류를 기록한다. 파일·영수증이 확인된 경우에는 그 근거와 재실행 결과를 연결한다. [새 프로세스 관측 결과](#step-17-3-새-프로세스-관측-결과-2026-12-26)|완료 (2026-12-26)|
|17-4 W5 응답 소실과 관측 제한 분기 대조|17-2, 17-3|기존 대역에서 이름 변경 응답 소실, 필수 동기화 실패, W6 재읽기 실패와 결과 재확인 사례를 대조한다. 필요한 경우 관련 사례의 사용자 실행 결과를 확보한다.|반환 결과, 파일 보존, 쓰기·재지급 보류 또는 확인된 결과의 재확인 단언을 연결한다. 기기 실증 결과와 대역 근거, 미관측 분기를 각각 기록한다. [응답 소실과 재확인 대조](#step-17-4-응답-소실과-재확인-대조-2026-12-26)|완료 (2026-12-26)|
|17-5 W6 확인 후 중단용 기준 확보|17-1|W5 중단 슬롯의 상태를 보존하고 별도로 격리한 앱 데이터의 `game-0003 / slot-0002`에서 정상 C/B와 미소비 부재를 확보한다. 사용할 APK와 `settlement:after-w6` 입력을 대조한다.|새 실행의 초기 C/B, 기존 영수증 ID·소비 위치, 구간과 지급량을 비교할 기준을 기록한다. [W6 기준 준비](#step-17-5-w6-기준-준비-2026-12-26)|완료 (2026-12-26)|
|17-6 W6 파일 확정 후 라이브 채택 전 중단과 채집|17-5|`settlement:after-w6`에서 `verified=write-confirmed` 마커와 세대·영수증 범위·관측 보장을 확보한 뒤 대상 프로세스를 종료한다. 재실행 전에 C/B와 게시 근거를 수집한다.|파일 확정, 라이브 채택, 사용자 알림의 관측 범위를 기록한다. C=N, B=A, 필요한 게시 근거와 저장 영수증의 정확 지급량·소비 위치를 대조한다. [W6 정지와 종료 후 파일](#step-17-6-w6-실행-전-확인-2026-12-26) · [정산 확정과 채택 경계](../../../../../Assets/MorakMorak/Runtime/Application/SessionSavePump.Offline.cs)|완료 (2026-12-26)|
|17-7 W6 확정 세대 복원과 중복 지급 검증|17-6|같은 슬롯을 `observe`로 열고 새 프로세스의 복원 세대와 영수증·소비 위치를 중단 직후 사본과 대조한다.|확정된 범위의 지급이 한 번 반영되고 재실행에서 같은 범위를 다시 지급하지 않음을 확인한다. 새 부재가 정산되면 별도 구간·영수증으로 구분한다. [새 프로세스 관측 결과](#step-17-7-새-프로세스-관측-결과-2026-12-26) · [정산 중단 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineSettlementInterruptionTests.cs)|완료 (2026-12-26)|
|17-8 중단 결과 최종 판정과 인계|17-3, 17-4, 17-7|W5·W6 결과를 종합하고 각 실행의 지문·마커·파일·복원·지급 근거와 미실증 범위를 기록한다.|결과 불명 시 보류와 확정 세대의 복원·중복 지급 방지 조건을 대조한다. 완료 조건이 충족되면 Step 17을 완료하고 후속 재부팅 검증에 기준을 인계한다. [완료 판정과 인계](#step-17-8-완료-판정과-인계-2026-12-26)|완료 (2026-12-26)|

### Step 17-1 W5 검증 기준 준비 (2026-12-26)

- Step 16에서 정상 구성과 정산 중단 인수를 확인한 `Builds/Android/Roadmap03-Phase03-Step16/MorakMorak-SaveVerification.apk`를 재사용한다. 로컬 SHA-256 `a92daf487f74162b52d68ca68ec009e6bfbf4ff77584670a97b5b8d9bc83ae7a`, 앱 ID `com.morakmorak.prototype.game0003`, 실행 Activity `com.unity3d.player.UnityPlayerGameActivity`, 디버그 가능 여부와 `arm64-v8a`를 확인했다. Step 16의 재실행 전 C/B/T·잠금 사본 지문도 채집 기록과 일치했다. Step 16의 AVD와 사본은 보존하며 새 앱 데이터에 이 APK를 설치한다. 확인 시 ADB에 연결된 기기는 없었다. [Step 16 기준 기록](#step-16-1-정상-저장-기준-준비-2026-12-26) · [보존 사본](#step-16-3-재실행-전-파일-대조-2026-12-26)
- 기기 W5 지점은 `settlement:after-current-name`으로 정했다. 정상 회전은 직전 C의 사본을 준비하고 C의 이름 변경을 적용한 다음 B를 게시한다. 마커는 C 이름 변경 성공 직후 `result=0`, 관측한 `completedDirectorySyncs`, `nextSync=not-entered`를 출력한다. A/P/N·작업 GUID·PID와 C/B/T·회전 사본·게시 근거를 정지 중에 읽고, 프로세스 종료 후 재실행 전에 다시 채집한다. 재실행은 별도 단계에서 `observe`로 진행한다. [Android 회전 순서](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs) · [이름 변경 마커](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs)
- 실제 기기 중단에서는 정지 위치와 남은 파일을 확인한다. W5 이름 변경 응답 소실, 변경 뒤 동기화 실패 및 W6 재읽기 실패에서 호출자에게 전달되는 결과와 재관측 계약은 Step 17-4의 기존 대역과 연결한다. [이름 변경·동기화 대역](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationVerificationTests.cs) · [정산 응답 소실 대역](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineWriteReconciliationTests.cs)
- 사용자가 `Medium Phone_Step_17`에 Step 16 검증 APK를 설치하고 빈 `game-0003 / slot-0002`에서 게임을 시작했다. 자동화 1 구매와 초당 생산 1을 보고했다. `emulator-5554`의 AVD 속성은 `Medium_Phone_Step_17`, API는 37이다. 설치본 지문은 로컬 APK와 일치하며 전면 프로세스 4132는 Arm64, `selection=observe`로 시작했다. 저장 루트는 `/data/data/com.morakmorak.prototype.game0003/files`다.
- 전면에서 읽기 전후 SHA-256이 일치한 C는 세대 3, ID `b00e7a1c257e4b18acb6c723ee8dfda4`, SHA-256 `60022834fa071c0a9d9747b84b8d4eb65649e9a88a5dc22e8194ecc91e786f5a`다. B는 세대 2, ID `bcd636602bfd4165a5b1e9db75ce7fb0`, SHA-256 `a5182b24c7fef121a477b508eaa77341cb28c72df372948d994beab78ebe28d6`이며 C의 부모다. 두 파일에 탭 10회, 자동화 1 보유 1·구매 인덱스 1, 오프라인 생산·자동 생산·로컬 저장 요청 On이 기록됐다. 자원은 C `50/1`, B `20/1`이다. 부재와 영수증 0건, 체크포인트 소비 `0/1`, 다음 구간 1이며 슬롯에는 C/B·잠금 파일만 있었다.
- 사용자가 Home으로 전환했다. Android 런처가 전면이고 준비 프로세스 4132가 유지됐다. 읽기 전후 지문이 일치한 일시정지 C는 세대 8, ID `cf4fba9bd3bf44ebbeacce909675258e`, SHA-256 `0b236f6be26f5db220f63fdcf45caba5759718e2d72cbbcbc572694609c89aad`다. B는 세대 7, ID `6353888911db487488491a666eb869c7`, SHA-256 `c948956c9f9ce66b6be509f334c898eaff4e66f51f20c205a6ea5b2c6dd6b5a2`이며 C의 부모다. C/B 자원은 각각 `176/1`과 `170/1`이며 자동화 1 보유량은 각각 1이다. 영수증·체크포인트 소비는 모두 0이고 슬롯에는 C/B와 잠금 파일만 있었다.
- C의 구간 1은 시작 경계 ID `afd36e88c59b473aba58768468403b85`, 역할 `Suspend`, 시작 UTC 틱 `639338579017192300`으로 열려 있다. 종료·할당은 아직 없고 소비 위치는 `0/1`이다. 채집 시 기기 시각은 시작 시각보다 26초 이상 지났다. C에는 전면 처리 대기 항목 1개가 있다. W5 시험의 정상 저장과 미소비 부재 기준을 확인해 Step 17-1을 완료했다. 앱은 백그라운드에 둔 상태로 Step 17-2에 인계하며, 실제 A/P/N은 새 프로세스의 `settlement:after-current-name` 마커에서 대조한다.

### Step 17-2 W5 실행 전 확인 (2026-12-26)

- `emulator-5554`가 전용 AVD `Medium_Phone_Step_17`이며 설치 APK 지문이 Step 17-1과 일치했다. 런처가 전면이고 준비 프로세스 4132가 백그라운드에 유지됐다. 슬롯 목록에는 C·B·잠금 파일만 있었다. 일시정지 C 세대 8(10,267바이트)과 B 세대 7(9,032바이트)을 읽기 전용으로 복사해 `Builds/Android/Roadmap03-Phase03-Step17/SlotBeforeW5`에 보관했다. 사본의 SHA-256은 Step 17-1의 기준 지문과 각각 일치했다.
- 사용자는 기기 실행 절차에 따라 준비 프로세스를 종료하고 아래 명령으로 새 프로세스를 시작한다. 화면이 멈추면 상태를 유지하고 결과를 알린다. 종료 전에 `checkpoint=after-current-name`과 `settlement=True`, 이름 변경 결과, 동기화 횟수, 실제 A/P/N 및 슬롯 목록을 채집한다. 마커가 확인된 뒤에 시험 프로세스를 종료하고 첫 재실행 전의 파일을 보관한다.

```powershell
$adb = Join-Path $env:LOCALAPPDATA 'Android/Sdk/platform-tools/adb.exe'
& $adb -s emulator-5554 shell am force-stop com.morakmorak.prototype.game0003
& $adb -s emulator-5554 shell am start -n com.morakmorak.prototype.game0003/com.unity3d.player.UnityPlayerGameActivity --es morakmorak.saveVerification settlement:after-current-name
```

- 사용자가 지정 인수로 실행한 새 프로세스 7257에서 14:08:58.103 KST에 `checkpoint=after-current-name settlement=True native=Rename name=progress.json result=0 completedDirectorySyncs=2 nextSync=not-entered`가 기록됐다. 화면 정지는 정지 지점의 동작과 일치했다. 작업 GUID는 `cf642062da5144ae97b6d62b4301aea4`다. 마커 A는 `CyNva+JvXbIg9j/c9FyrpXWXGOLXLLvLxXJpRgnImq0=`, P는 `yUiVbJ+c5mtr5QnzNMiY6v9OZvUfIMIFpupbLG3WtaI=`, N은 `0DWoTZ61NKj7N2ZwGJRf0H9pdDww7uTNmenDkQBtyD4=`다.
- 정지 중 현재본은 N 세대 9, ID `599042ad9c7848999ef1b9f0f34e6661`로 바뀌었다. N의 구간 1에는 자원 634의 영수증 후보와 소비 위치 `126893917/200000`초가 기록됐다. B는 P 세대 7과 같았고 작업의 회전 사본은 A 세대 8의 바이트와 같았다. `publication-v1.*`의 이름은 N/A/P와 대응하고 본문은 N과 같았다. T·Q는 없었고 잠금 파일은 있었다. `WriteConfirmed`·지급 채택은 이 지점에서 관측되지 않았다.
- 마커 버전과 바이트를 대조한 5개 파일을 `Builds/Android/Roadmap03-Phase03-Step17/SlotAtW5-cf642062da5144ae97b6d62b4301aea4`에 보관했다. 채집 후 PID 7257이 유지됨을 확인했다. 이제 사용자가 프로세스를 종료하고, 앱을 다시 열기 전에 종료 후 파일을 수집한다.
- 사용자가 시험 프로세스를 강제 종료했다. 14:14:06 KST에 프로세스 부재와 패키지의 `stopped=true`를 확인하고, 앱이 종료된 동안 슬롯의 5개 파일을 `Builds/Android/Roadmap03-Phase03-Step17/SlotBeforeRestart-cf642062da5144ae97b6d62b4301aea4`에 복사했다. 목록과 각 SHA-256이 정지 시점 사본과 일치했다. C와 게시 근거의 본문은 동일한 N(세대 9, `d035a84d9eb534a8fb37667018945fd07f69743c30eee4cd99e9c391006dc83e`), B는 P(세대 7), 회전 사본은 A(세대 8)였다. T와 Q는 부재했다. 이 경계의 강제 종료와 재실행 전 증거를 확보해 Step 17-2를 완료했다. Step 17-3에서만 새 프로세스를 시작해 복원·쓰기·지급을 판정한다.

### Step 17-3 새 프로세스 관측 결과 (2026-12-26)

- `emulator-5554`의 전용 AVD `Medium_Phone_Step_17`, 설치 APK의 Step 17-1 지문과 프로세스 부재를 확인했다. 현재본 N 세대 9, 백업본 P 세대 7, 회전 사본 A 세대 8, 게시 근거, 잠금 파일의 목록과 각 SHA-256은 Step 17-2의 재실행 전 사본과 일치했다. T/Q는 없었다. [W5 정지와 종료 후 파일](#step-17-2-w5-실행-전-확인-2026-12-26)
- 코드에서 잔여 회전 사본을 시작 관측의 `StorageRecoveryEvidenceHeld`(`storage.directory`)로 처리하는 경로를 확인했다. 실제 첫 진단과 파일 상태는 재실행에서 확인한다. C의 세대 9와 게시 근거 본문이 같아도 B는 여전히 세대 7이며 W6 완료 마커는 없다. [저장 디렉터리 관측](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveStorageObserver.cs)
- 사용자는 기기 실행 절차에 따라 아래 명령으로 중단점 없이 앱을 한 번 시작한다. 첫 화면을 알리고, 진단과 파일을 채집할 때까지 **Retry**, 복원 승인 또는 새 게임 버튼을 누르지 않는다. 새 PID의 복원·보류 및 저장·지급 기록을 사본과 대조한 뒤 완료 여부를 판정한다.

```powershell
$adb = Join-Path $env:LOCALAPPDATA 'Android/Sdk/platform-tools/adb.exe'
& $adb -s emulator-5554 shell am start -n com.morakmorak.prototype.game0003/com.unity3d.player.UnityPlayerGameActivity --es morakmorak.saveVerification observe --ez morakmorak.saveRotationEvidence true
```

- 사용자 실행 후 새 프로세스 7920에서 14:20:15.139 KST에 `selection=observe`, API 37·Arm64 및 검증 슬롯 `slot-0002`를 확인했다. 14:20:15.486 시작 로그와 전면 화면 모두 `StorageRecoveryEvidenceHeld`(`storage.directory`)였다. 회전 사본이 남은 디렉터리에 대한 시작 보류 경로와 일치했다. 화면에는 슬롯 열기 실패 안내와 **Retry**가 표시됐다.
- 내부 슬롯 파일 5개의 목록과 각 SHA-256은 재실행 전 사본과 일치했다. C는 N 세대 9, B는 P 세대 7, 회전 사본은 A 세대 8이다. 게시 근거 본문과 C에 같은 영수증 ID `599042ad9c7848999ef1b9f0f34e6661`, 구간 1의 소비 후보 `126893917/200000`초, 자원 634가 남아 있다. 새 게시 근거나 저장 세대는 생기지 않았고 복원 성공·정산 채택 신호도 관측되지 않았다.
- C 이름 변경은 확인됐으나 B 게시와 W6 확인을 입증할 수 없어 작업의 확정 여부는 `OutcomeUnknown`으로 판정했다. 강제 종료된 호출의 반환값은 미관측이다. 이 재실행에서는 복원·추가 쓰기·후보 지급이 보류됐다. 파일을 보존하고 Step 17-3을 완료했다. Step 17-4에서는 반환 소실과 관련 분기를 기존 대역과 대조한다.

### Step 17-4 응답 소실과 재확인 대조 (2026-12-26)

- 기기 Step 17-2에서는 C 이름 변경의 성공 마커 뒤 프로세스를 종료했다. C=N, B=P, 회전 사본=A이며 게시 근거가 남았다. Step 17-3에서 파일 무변경, `StorageRecoveryEvidenceHeld`와 복원·쓰기·정산 채택 보류를 확인했다. 중단 호출의 반환값, 실제 응답 소실과 동기화·재읽기 실패는 기기 실행의 관측 범위 밖이다. [기기 중단](#step-17-2-w5-실행-전-확인-2026-12-26) · [기기 재실행](#step-17-3-새-프로세스-관측-결과-2026-12-26)

|대역 분기|기존 테스트와 대조한 단언|
|---|---|
|W5 이름 변경 응답 소실|`Publish_ExistingBackupUsesCopyAndStopsOnAnyUncertainResult`의 `rename-response-lost`는 백업 이름 변경 뒤 `OutcomeUnknown / StoragePublicationUnknown`을 확인한다. `Reobserve_InterruptedRotationPreservesEvidenceAndRequiresTheOriginalSyncedFilePair`의 `current-response`와 `backup-response`는 변경 위치별 C/B와 회전 사본을 대조하고, 동기화·파일 쌍을 입증할 수 없으면 복원과 후속 쓰기를 보류한다. [Android 포트 대역](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationBackupTests.cs) · [회전 재관측 대역](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationVerificationTests.cs)|
|W5 필수 디렉터리 동기화 실패|같은 회전 재관측 테스트의 `copy-sync`는 이름 변경 0건, `NotApplied`와 잔여 증거 보류를 확인한다. `current-sync`·`backup-sync`는 이름 변경 후 `OutcomeUnknown / StorageDirectorySyncFailed`에 해당하고, 남은 파일을 보존하며 자동 재게시·정리를 하지 않는 단언이 있다. [회전 재관측 대역](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationVerificationTests.cs)|
|W6 재읽기 실패 또는 불일치|`Verify_RotationChangesDuringReadback_HoldsTheOutcome`은 W5가 반환된 뒤 C/B의 바이트·버전·부재, 잔여 파일과 임대 불일치가 W6에서 `OutcomeUnknown`과 후속 쓰기 보류로 이어지는지 확인한다. `PublishedCandidateRecoversTheOriginalTicketForOneLiveAdoption`의 `current-read`·`backup-read`는 읽기 실패 후 지급 채택이 거절되는지 단언한다. [W6 회전 확인](../../../../../Assets/MorakMorak/Tests/EditMode/AndroidSaveRotationVerificationTests.cs) · [정산 재확인 대역](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineWriteReconciliationTests.cs)|
|정산 재확인과 지급 제어|`PublishedCandidateRecoversTheOriginalTicketForOneLiveAdoption`은 C/B와 게시 근거가 확인될 때 원래 작업·영수증을 `WriteConfirmed`로 연결해 한 번만 반영하고, 재채택을 거절하며 알림 1회를 단언한다. `ReobservationRequiresExactPublicationHistory`와 `InconsistentOrUnstableFilesRemainHeld`는 근거 누락·바이트 불일치·불안정 상태에서 쓰기와 지급을 보류하며 원본을 보존한다. `OldFileSetOnlyReopensAdmissionAfterResidualEvidenceIsResolved`는 원래 파일 쌍과 잔여 증거 해소가 확인된 뒤 `NotApplied`로 돌아가고 기존 후보를 지급하지 않는 경계다. [정산 재확인 대역](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineWriteReconciliationTests.cs)|

- 위 대역은 Step 11-3의 전체 Edit Mode 4,018건 통과 기준에 등록돼 있다. 현재 로컬 XML은 2026-12-25의 다른 선택 실행 12건을 담고 있어 이 사례들의 새 실행 근거로 사용하지 않았다. 이번 단계의 목적은 기존 반환·보존·보류·재확인 단언과 기기 증거를 연결하는 것이다. 기존 실행 기록과 현재 테스트 소스의 정적 대조로 이를 충족했고 추가 수동 작업 없이 Step 17-4를 완료했다. [전체 Edit Mode 결과](#step-11-3-최종-실행-결과-2026-12-24)

### Step 17-5 W6 기준 준비 (2026-12-26)

- `Medium_Phone_Step_17`의 W5 시험 슬롯에는 현재본·백업본·회전 사본·게시 근거·잠금 파일이 남아 있으며, 다섯 파일의 SHA-256이 Step 17-2의 재실행 전 사본과 일치했다. W6 시험은 별도 앱 데이터의 빈 `game-0003 / slot-0002`에서 시작한다. `Medium Phone_Step_17_W6`처럼 구별되는 이름을 사용하는 전용 AVD를 준비한다. [W5 파일 수집 결과](#step-17-2-w5-실행-전-확인-2026-12-26)
- Step 16 검증 APK `Builds/Android/Roadmap03-Phase03-Step16/MorakMorak-SaveVerification.apk`를 재사용한다. SHA-256은 `a92daf487f74162b52d68ca68ec009e6bfbf4ff77584670a97b5b8d9bc83ae7a`로 정상 저장·W5 시험에 사용한 APK와 같다. `settlement:after-w6`의 마커는 W6의 파일·영수증 확인 후와 `AdoptOfflineWrite` 호출 사이에서 `verified=write-confirmed`, 관측 보장, 세대 및 영수증 범위를 출력한다. 정상 슬롯 기준을 확보한 뒤 Step 17-6에서 이 인수를 사용한다. [검증 인수](../../../../../Assets/MorakMorak/Runtime/Contracts/AndroidSaveVerification.cs) · [파일 확정과 채택 경계](../../../../../Assets/MorakMorak/Runtime/Application/SessionSavePump.Offline.cs)
- 사용자는 W6 전용 AVD에 해당 APK를 설치하고 앱 아이콘으로 실행한다. 빈 슬롯에서 **Start New Game**을 누르고, 자원 10으로 **자동화 1**을 한 번 구매한다. 초당 생산 1을 확인한 뒤 전면에서 30초 이상 기다리고 AVD 이름과 구매 결과를 알린다. 설치 APK 지문과 C/B 바이트·세대·부모 관계, 보유량·부분 주기, 기존 영수증과 소비 위치, 기존 게시 근거를 읽기 전용으로 대조한다.
- 사용자가 `Medium Phone_Step_17_5`에서 빈 `game-0003 / slot-0002`를 시작해 자원 10으로 자동화 1을 구매하고 초당 생산 1을 확인했다. ADB에서 별도 AVD `Medium_Phone_Step_17_5`(`emulator-5554`, API 37), 설치 APK 지문 일치, 전면 프로세스 6541의 Arm64·`selection=observe`와 내부 저장 루트 `/data/data/com.morakmorak.prototype.game0003/files`를 확인했다.
- 읽기 전후 지문이 일치한 C는 세대 13, ID `8268032ba778432684ef3af82f738713`, SHA-256 `af463896ab5f0682e745d4c7b31782cd1a6769dc3d6435941b41a10f30cfe90d`다. B는 세대 12, ID `17b47f31a5b64c55b2034b9b89af01f3`, SHA-256 `55b518aaddd0bf6ea9bc718943c778fca9e543d8e98d7159ecc1dfc8ab930048`이며 C의 부모다. 두 파일에 탭 10회, 자동화 1 보유 1·구매 인덱스 1과 정상 구성의 세 요청 On이 기록됐다. 자원은 C `353/1`, B `323/1`이고 자동화 부분 진행은 각각 `9296287/10000000`초와 `1124823/1250000`초다. 두 파일 모두 부재·영수증 0건, 체크포인트 소비 `0/1`, 다음 구간 1이며 슬롯에는 C/B와 잠금 파일만 있었다.
- 사용자의 Home 전환 뒤 Android 런처가 전면이고 준비 프로세스 6541이 유지된 것을 확인했다. 읽기 전후 지문이 일치한 일시정지 C는 세대 18, ID `5139c97de9e643e1a426f1b01a76b489`, SHA-256 `2c4a82e2ef6207164703e1f1b0b9d7c52fec42da67ea5a79b100e20ca1e65d02`다. B는 세대 17, ID `7c0eb31394474121b23f6d67344ddc9a`, SHA-256 `d19add520f1980e194ecdfaa549c7bcdab076bbeb15cce4ba5f649b3c6668685`이며 C의 부모다. 두 파일의 영수증은 0건, 체크포인트 소비는 `0/1`이다. 슬롯에는 C/B와 잠금 파일만 있었다.
- C의 구간 1은 시작 경계 ID `5ca660e1e7c24f8993e022a6994b572e`, 역할 `Suspend`, UTC 틱 `639338609048424110`으로 열린 상태다. 종료와 할당은 없고 소비 위치는 `0/1`이다. 채집 시 기기 UTC는 시작보다 26초 이상 지났다. C의 자원은 `477/1`, 자동화 1 보유량은 1, 부분 진행은 `2337773/2500000`초다. 전면 생산 대기 구간 1개(`224459/5000000`초)와 대기 구간 소비 `0/1`을 확인했다. 실제 정산 지급량은 Step 17-6에서 확보하는 승인 범위와 대조한다.
- W6 전용 AVD의 정상 C/B와 열린 미소비 부재를 확인해 Step 17-5를 완료했다. 앱은 백그라운드에 둔다. Step 17-6에서 준비 프로세스를 종료한 뒤 `settlement:after-w6`로 새 프로세스를 시작한다.

### Step 17-6 W6 실행 전 확인 (2026-12-26)

- `emulator-5554`가 전용 AVD `Medium_Phone_Step_17_5`이며 설치본의 SHA-256이 Step 17-5의 APK와 일치했다. Android 런처가 전면이고 준비 프로세스 6541은 백그라운드에 유지됐다. 슬롯에는 현재본·백업본·잠금 파일만 있었다. 일시정지 C 세대 18(11,515바이트)과 B 세대 17(10,275바이트)을 읽기 전용으로 `Builds/Android/Roadmap03-Phase03-Step17/SlotBeforeW6`에 복사했고 SHA-256이 Step 17-5의 기준 지문과 일치했다.
- `settlement:after-w6`는 `PublishOfflineWrite`가 채택 대기 상태를 반환한 후, `AdoptOfflineWrite`를 호출하기 전에 정지한다. `verified=write-confirmed` 마커에서 관측 보장·해제 진단, 작업 GUID·실제 A/P/N, 지급 영수증의 세대·범위·소비 위치를 채집한다. 마커와 파일을 확인한 뒤 시험 프로세스를 종료하고, 재실행 전에 C/B와 게시 근거를 보관한다. [정산 확정과 채택 경계](../../../../../Assets/MorakMorak/Runtime/Application/SessionSavePump.Offline.cs)
- 사용자는 전용 AVD에서 준비 프로세스를 종료하고 지정 인수로 새 프로세스를 시작한다. 화면이 멈추면 앱을 그대로 두고 결과를 알려준다. 시험 프로세스 종료는 마커와 파일 확인 이후에 진행한다.

```powershell
$adb = Join-Path $env:LOCALAPPDATA 'Android/Sdk/platform-tools/adb.exe'
& $adb -s emulator-5554 shell am force-stop com.morakmorak.prototype.game0003
& $adb -s emulator-5554 shell am start -n com.morakmorak.prototype.game0003/com.unity3d.player.UnityPlayerGameActivity --es morakmorak.saveVerification settlement:after-w6 --ez morakmorak.saveRotationEvidence true
```

- 사용자 실행 후 새 프로세스 7500에서 14:53:43.442 KST에 `checkpoint=after-w6 settlement=True verified=write-confirmed`, 관측 보장 `DirectorySync, AtomicReplaceWithBackup`, `release=none`이 기록됐다. 작업 GUID는 `3124d47931c24644a6688a35d4839e65`다. 마커 A는 `LEqC4u9iBxZHA+HxsLnXxS/sQtpn6lp5sQDiDKHmXQI=`, P는 `0ZrdUg8ZgOGU7N+qVJx7zasHa76xXM5LpfZJs8ZmhoU=`, N은 `A5q3NUJbZivY/i56OaU1R5fQXp4Ardp2eNvwKSUHWKs=`다. 이 마커에서 파일은 확정됐고 라이브 채택과 사용자 지급 알림은 실행 경계상 아직 도달하지 않았다.
- C=N 세대 19의 ID는 `c37d90c10df9462ba9aa6ddd700b2596`, SHA-256은 `039ab735425b662bd8fe2e7a39a5354797d05e9e00adda7678dbf029250758ab`이다. B는 일시정지 C(A, 세대 18)와 바이트가 일치한다. `publication-v1.*` 이름의 N/A/P는 마커와 대응하고 본문은 C=N과 같다. T·Q·회전 사본은 없었다.
- 구간 1은 기존 시작 경계를 보존하고 종료 역할 `Restart`, 승인 및 영수증 범위 `0/1~158252751/500000`초, 소비 위치 `158252751/500000`초를 담았다. 자동화 1의 시작 부분 진행 `2337773/2500000`초와 대기 전면 경과 `224459/5000000`초에 승인 경과를 더하면 1초 주기 317회와 나머지 `485503/1000000`초다. 영수증의 지급량은 317이며 C의 자원 `794/1`은 A의 `477/1`에 317을 더한 값이다.
- 정지 시점의 4개 파일을 `Builds/Android/Roadmap03-Phase03-Step17/SlotAtW6-3124d47931c24644a6688a35d4839e65`에 보관하고 마커 버전과 사본 지문을 대조했다. 채집 후 PID 7500은 유지됐다. 사용자가 이 프로세스를 종료하면 재실행 전에 종료 직후 파일을 채집한다.
- 사용자가 시험 프로세스를 강제 종료했다. 14:59:31 KST에 프로세스 부재와 `stopped=true`를 확인하고 종료 상태에서 슬롯 파일 4개를 `Builds/Android/Roadmap03-Phase03-Step17/SlotBeforeRestart-3124d47931c24644a6688a35d4839e65`에 복사했다. 목록과 각 SHA-256이 정지 시점 사본과 일치했다. C와 게시 근거 본문은 동일한 N 세대 19(12,192바이트), B는 A 세대 18(11,515바이트)이며 잠금 파일은 0바이트다. T·Q·회전 사본은 부재했다. 확정된 자원 317의 영수증과 구간 1의 소비 위치를 담은 종료 후 근거를 확보해 Step 17-6을 완료했다. 새 프로세스에서의 복원·중복 지급 판정은 Step 17-7에서 진행한다.

### Step 17-7 새 프로세스 관측 결과 (2026-12-26)

- `emulator-5554`의 전용 AVD `Medium_Phone_Step_17_5`, 기존 검증 APK 지문과 프로세스 부재를 확인했다. 슬롯의 C 세대 19, B 세대 18, 게시 근거, 잠금 파일의 목록과 각 SHA-256은 Step 17-6의 종료 후 사본과 일치했다.
- 재실행 비교 기준은 C의 자원 `794/1`과 구간 1의 영수증 `c37d90c10df9462ba9aa6ddd700b2596`이다. 구간 1의 승인 범위는 `0/1~158252751/500000`초, 소비 위치는 `158252751/500000`초, 지급량은 317이다. 새 프로세스에서 복원·채택 로그와 최신 원장을 비교해 이 범위의 재지급 여부를 판정한다. 새 부재 구간의 지급이나 전면 생산은 구간·영수증 및 생산 사실로 구분한다. [파일 확정과 종료 후 사본](#step-17-6-w6-실행-전-확인-2026-12-26)
- 사용자는 기기 실행 절차에 따라 아래 명령으로 중단 지점 없이 앱을 한 번 열고 첫 화면을 알린다. 앱을 전면에 두고 관측 전에는 탭·구매·재시도 버튼을 누르지 않는다. 최초 복원 이후의 증거는 사용자 실행 대기 상태다.

```powershell
$adb = Join-Path $env:LOCALAPPDATA 'Android/Sdk/platform-tools/adb.exe'
& $adb -s emulator-5554 shell am start -n com.morakmorak.prototype.game0003/com.unity3d.player.UnityPlayerGameActivity --es morakmorak.saveVerification observe --ez morakmorak.saveRotationEvidence true
```

- 사용자 실행 후 새 프로세스 8281의 15:07:51.716 KST 시작에서 `selection=observe`를 확인했다. 15:07:52.162에 `ReadReady`, 쓰기 보류 없음, C 세대 19와 B 세대 18 및 자원 `794/1`을 복원했다. 구간 1의 영수증 ID `c37d90c10df9462ba9aa6ddd700b2596`, 승인 범위, 소비 위치와 지급 317은 재실행 전 기록과 일치했고 복원 영수증은 1건, 생략 0건이다.
- 후속 자동 저장은 15:08:22.485 세대 20·자원 `824/1`, 15:08:52.396 세대 21·자원 `854/1`로 각각 `WriteConfirmed`였다. 세대 21의 SHA-256 `eea96ef235f9ec4138eca8aeaf7ee056bc625eabd8c9cbc5717c6ada22e86770`를 읽기 전후 대조했다. 구간과 영수증은 각각 1건이며 구간 1의 영수증 내용 및 소비 위치 `158252751/500000`초는 그대로였다. 탭 횟수는 10으로 유지됐고, 새 프로세스의 지급 채택 로그는 0건이었다. 관측 구간의 자원 증가 60은 약 60초간의 전면 자동 생산과 일치했으며 새 부재 정산은 관측되지 않았다.
- 사용자가 시작 후 화면이 멈춘 것으로 보고했다. 채집 시에는 게임이 전면이었고 화면에 자원 883과 초당 생산 1이 표시됐다. 복원 로그 이후의 정상 저장 기록으로 지속 정지 상태는 관측되지 않았다. 최초에 멈춘 것처럼 보인 원인은 미확인이다.
- 확정 세대 복원과 구간 1의 중복 지급 부재를 확인해 Step 17-7을 완료했다. Step 17-8에서 W5·W6 결과와 대역의 근거를 종합한다.

### Step 17-8 완료 판정과 인계 (2026-12-26)

두 Android API 37 AVD의 독립 앱 데이터에서 동일 검증 APK(SHA-256 `a92daf487f74162b52d68ca68ec009e6bfbf4ff77584670a97b5b8d9bc83ae7a`)와 `game-0003 / slot-0002`를 사용했다. 정지 시점과 종료 후 재실행 전 사본에서 W5 파일 5개와 W6 파일 4개의 목록 및 SHA-256이 실행별로 일치했다.

|실증|중단 지점과 파일 기준|재실행 판정|
|---|---|---|
|W5 · `Medium_Phone_Step_17`|작업 `cf642062da5144ae97b6d62b4301aea4`의 `after-current-name`에서 C 이름 변경 성공과 다음 동기화 미진입을 확인했다. 종료 후 C=N 세대 9, B=P 세대 7, 회전 사본=A 세대 8, 게시 근거 본문=N이었다.|복원 진단 `StorageRecoveryEvidenceHeld`(`storage.directory`)와 파일 무변경을 확인했다. 게시 완료는 `OutcomeUnknown`으로 판정했다. 후보의 자원 634는 세대 9 파일에 남았고 플레이 세션의 복원·추가 쓰기·지급 채택은 보류됐다. [W5 종료 파일](#step-17-2-w5-실행-전-확인-2026-12-26) · [W5 재실행](#step-17-3-새-프로세스-관측-결과-2026-12-26)|
|W6 · `Medium_Phone_Step_17_5`|작업 `3124d47931c24644a6688a35d4839e65`의 `after-w6`에서 라이브 채택 전 `verified=write-confirmed`와 `DirectorySync, AtomicReplaceWithBackup`을 확인했다. 종료 후 C=N 세대 19, B=A 세대 18, 게시 근거 본문=N이었다.|세대 19와 자원 `794/1`을 `ReadReady`로 복원했다. 영수증 `c37d90c10df9462ba9aa6ddd700b2596`의 구간 1 지급 317과 소비 위치 `158252751/500000`초가 유지됐다. 후속 저장 세대 21까지 구간과 영수증은 각각 1건이고 같은 범위의 재지급은 없었다. [W6 종료 파일](#step-17-6-w6-실행-전-확인-2026-12-26) · [W6 재실행](#step-17-7-새-프로세스-관측-결과-2026-12-26)|

- 기기에서 W5·W6의 실제 정지와 강제 종료를 확인했다. W5 호출의 반환값은 프로세스 종료로 미관측이다. 이름 변경 응답 소실, 필수 동기화 실패 및 W6 재읽기 실패는 기존 Unit Test 단언과 과거 실행 근거에 연결했다. 추가 정지 지점, 재부팅·전원 중단 내구성은 이 단계의 기기 결과에 포함하지 않는다. [대역과 실기기 범위](#step-17-4-응답-소실과-재확인-대조-2026-12-26)
- Step 21에는 W6 확정 세대와 영수증을 정상 보존의 비교 기준으로, W5의 C=N/B=P·회전 사본·게시 근거를 부분 변경의 비교 기준으로 인계한다. 재부팅 직전 실제 C/B와 게시 근거의 파일·지문·세대·영수증을 다시 채집한다. 부팅 후 앱을 열기 전 사본과 첫 복원 결과를 대조한다. 프로세스 강제 종료·OS 재부팅·전원 중단은 각각의 증거로 판정한다. [후속 재부팅 절차](#step-10-5-결과-2026-12-24)
- Step 17-8과 상위 Step 17을 완료했다. 추가 수동 작업은 없다.

## Step 18 실행 단위

세 시작 상태는 파일 조합과 기대 결과가 각각 다르다. 특히 빈 슬롯에서 새 게임을 승인하면 최초 저장이 생겨 실행 전 상태가 바뀐다. 각 사례의 기준 파일을 독립적으로 확보하고 첫 시작 직후 관측을 마친 뒤 다음 조작을 한다. C는 현재본, B는 정상 백업본, T는 임시본, Q는 격리본이다. [파일 수집과 비교 기준](#step-10-2-결과-2026-12-24)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|18-1 격리 환경과 시작 상태 준비|12|정상 기능이 켜진 검증 APK와 앱 데이터가 분리된 테스트 슬롯을 정한다. 전체 부재, C/B 없이 부분 T만 존재, 정상 C와 같은 슬롯의 부분 T 잔존에 필요한 기준을 확보한다. 정상 C의 세대가 2 이상이면 그 직계 부모 B와 필요한 게시 근거를 함께 준비한다.|APK 지문·기기·슬롯·저장 루트와 파일 역할별 존재·바이트·버전·세대를 기록한다. 테스트 사본의 부분 T는 복원 가능한 완성 저장과 구별한다. 시작 전·승인 전후·실행 후의 채집 시점을 정하고 원본을 보존한다. [시작 상태 준비 기록](#step-18-1-시작-상태-준비-기록-2026-12-26)|완료 (2026-12-26)|
|18-2 전체 부재에서 명시 새 게임 확인|18-1|C/B/T/Q·회전 사본·게시 근거가 없는 슬롯을 연다. 승인 전 화면과 파일 상태를 확보한 뒤 **Start New Game**을 명시 선택하고 최초 게시를 확인한다.|`NoData`와 새 게임 선택, 승인 전 진행 저장 부재, 승인 후 세대 1의 C와 B 부재를 각각 확인한다. 자동 시작 여부와 잠금 파일의 존재를 구분해 기록한다. [승인 전후 검증](#step-18-2-새-게임-승인-전후-확인-2026-12-26)|완료 (2026-12-26)|
|18-3 부분 T만 남은 상태의 시작 보류 확인|18-1|C/B 없는 별도 테스트 사본에 불완전한 T를 둔 상태에서 앱을 시작한다. 첫 진단·화면, 실행 전후 T의 바이트와 C/B 존재 여부를 대조한다.|입장 보류가 관측되고 새 게임 선택·플레이 세션 공개가 없음을 확인한다. T의 자동 승격·삭제·변경과 새 C/B 게시가 없어야 한다. [부분 T 검증 결과](#step-18-3-부분-t-검증-결과-2026-12-26) · [저장 증거 분류](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveRecoveryTests.cs)|완료 (2026-12-26)|
|18-4 정상 C와 잔여 T에서 복원·쓰기 보류 확인|18-1|정상 C와 해당 기준에 필요한 B·게시 근거를 보존한 별도 사본에 부분 T를 남긴다. 새 프로세스의 복원 세대와 `StorageMaintenanceRequired`를 관측하고, 통상 저장 기회가 지난 뒤 파일을 대조한다.|정상 C가 `ReadReady`로 복원되며 쓰기가 보류됨을 확인한다. 새 세대 게시·T 승격·원본 삭제 없이 C/B/T와 게시 근거가 보존돼야 한다. 복원 자체가 보류되면 진단과 원인을 기록한다. [정상 C와 부분 T 검증 결과](#step-18-4-정상-c와-부분-t-검증-결과-2026-12-26) · [부분 T와 시작 복원 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductStartupTests.cs)|완료 (2026-12-26)|
|18-5 판정과 Step 19 인계|18-2, 18-3, 18-4|첫 화면·진단·원본과 사본의 지문·파일 변화를 사례별로 대조한다. 기존 시작·복원 테스트 단언과 관측 범위를 연결한다.|명시 새 게임, 입장 보류, 검증된 C 복원 후 쓰기 보류를 구분한다. 누락된 증거가 있으면 범위를 기록한다. 완료 조건을 충족하면 손상 C·유효 B·명시 수리를 다루는 Step 19에 보존 기준을 인계한다. [완료 판정과 인계](#step-18-5-완료-판정과-인계-2026-12-26)|완료 (2026-12-26)|

### Step 18-1 시작 상태 준비 기록 (2026-12-26)

- Step 16 정상 검증 APK `Builds/Android/Roadmap03-Phase03-Step16/MorakMorak-SaveVerification.apk`를 재사용한다. SHA-256 `a92daf487f74162b52d68ca68ec009e6bfbf4ff77584670a97b5b8d9bc83ae7a`, 앱 ID `com.morakmorak.prototype.game0003`, 실행 Activity `com.unity3d.player.UnityPlayerGameActivity`, `debuggable`, `arm64-v8a`를 확인했다. 검증 슬롯은 `game-0003 / slot-0002`이며, 예상 내부 슬롯은 앱의 `files/saves/game-0003/slot-0002/`다. 시작 전에는 `run-as`와 파일 목록으로, 시작 후에는 선택된 저장 루트 로그로 확인한다. [검증 슬롯 지정](#step-10-4-결과-2026-12-24)

작업공간의 `Builds/Android/Roadmap03-Phase03-Step18/StartupFixtures` 아래에 세 가지 입력을 준비했다. 각 사례는 독립된 앱 데이터에서 실행하며, 시험 사본을 반입할 경우 해당 슬롯이 비어 있고 앱 프로세스가 중지된 상태임을 확인한다. 작업공간의 원본 사본은 읽기 전용 기준으로 사용한다.

|사례와 사본|시작 파일|관측 기준|
|---|---|---|
|18-2 · `Empty`|0개. 초기 파일을 반입하지 않는다.|첫 실행 전 슬롯 부재를 확인한다. 빈 슬롯 안내 이후 승인 전 진행 저장 없음과 **Start New Game** 승인 직후 최초 C 세대 1·B 부재를 확인한다.|
|18-3 · `PartialTemporary`|`progress.ef40a800c1fb4485ac6ceb0cd24f3ad8.tmp`만 있다. 내용은 JSON 시작 문자 `{` 1바이트이며 SHA-256은 `021fb596db81e6d02bf3d2586ee3981fe519f275c0ac9ca76bbcf2ebb4097d96`이다. C/B 및 게시 근거는 부재한다.|첫 시작 진단과 화면을 확인하고 실행 전후 T 바이트 및 새 C/B 부재를 대조한다.|
|18-4 · `CurrentWithResidual`|동일한 부분 T, W6 확정 C 세대 19, 직계 부모 B 세대 18, C에 대응하는 게시 근거의 총 4개 파일이다.|첫 복원 세대와 `StorageMaintenanceRequired`를 관측한다. 변경된 진행을 만들고 정상 자동 저장 평가 주기를 넘긴 뒤 C/B/T·게시 근거의 무변경을 대조한다.|

- 18-4의 C와 게시 근거 본문은 각각 12,192바이트, SHA-256 `039ab735425b662bd8fe2e7a39a5354797d05e9e00adda7678dbf029250758ab`이고 B는 11,515바이트, SHA-256 `2c4a82e2ef6207164703e1f1b0b9d7c52fec42da67ea5a79b100e20ca1e65d02`다. C의 부모와 게시 근거 이름의 버전 관계는 Step 17의 W6 사본을 유지했다. 같은 C/B와 게시 근거는 Step 17-7에서 `ReadReady`를 확인한 기준이다. 회전 사본·Q·잠금 파일은 입력에 넣지 않았다. [보존한 원본과 W6 확정](#step-17-6-w6-실행-전-확인-2026-12-26) · [W6 복원](#step-17-7-새-프로세스-관측-결과-2026-12-26)
- 사용자가 전용 AVD `Medium Phone_Step_18_1`에 기존 APK를 설치했다. ADB의 `emulator-5554`에서 AVD 속성 `Medium_Phone_Step_18_1`, Android API 37, 설치본 SHA-256이 정상 검증 APK와 일치함을 확인했다. 21:26:48 KST에 앱 프로세스 부재와 `stopped=true`, `notLaunched=true`를 확인했다. `run-as`로 앱 내부 데이터 디렉터리 `/data/user/0/com.morakmorak.prototype.game0003`를 읽었고, `files`와 `files/saves/game-0003/slot-0002`가 없었다. 실제 앱의 저장 루트 선택과 시작 화면은 첫 실행 후 Step 18-2에서 확인한다.
- 세 가지 시험 사본과 첫 AVD의 설치·비실행 기준을 확보해 Step 18-1을 완료했다. 앱은 종료 상태로 Step 18-2에 인계한다. 18-3과 18-4는 각 실행 단위에서 별도로 격리한 환경에 사본을 준비한다.

### Step 18-2 새 게임 승인 전후 확인 (2026-12-26)

- 21:27:57 KST에 `emulator-5554`의 전용 AVD `Medium_Phone_Step_18_1`과 정상 검증 APK 지문을 다시 확인했다. 앱 프로세스가 없고 패키지 상태는 `stopped=true`, `notLaunched=true`였다. `run-as`로 읽은 내부 앱 데이터에는 캐시 디렉터리만 있었고 `files`와 `files/saves/game-0003/slot-0002`는 없었다.
- 사용자는 앱 아이콘으로 첫 실행하고, 빈 슬롯 안내가 나오면 **Start New Game**을 누르기 전에 화면 결과를 알린다. 먼저 슬롯·선택된 저장 루트·진행 저장 부재와 잠금 파일을 확인한다. 이후 사용자 승인 직후 플레이 화면과 최초 현재본·백업본 상태를 대조한다.
- 첫 실행 프로세스 5084는 21:29:19.358 KST에 `selection=observe`, API 37·Arm64, `slot-0002`로 시작했다. 선택된 저장 루트는 `/data/data/com.morakmorak.prototype.game0003/files`다. 사용자가 **This save slot is empty.**, **Start New Game**, `game-0003 / slot-0002`를 확인했다. 화면은 제품 시작 경로의 `NoData`에 대응하는 새 게임 선택이다. 21:29:44에 전면 앱의 슬롯 목록을 확인하니 0바이트 `progress.lock`만 있었고 C/B/T/Q·회전 사본·게시 근거는 부재했다. 승인 전 진행 저장 부재를 확보했으며 사용자 승인 이후의 최초 게시를 대기한다.
- 사용자가 **Start New Game**을 누른 뒤 플레이 화면이 열린 것을 확인했다. 21:35:19 KST에 같은 프로세스 5084가 전면이었고 슬롯 목록은 `progress.json`과 기존 0바이트 잠금 파일이었다. 최초 C는 7,882바이트, 세대 1, ID `e560a0bdf5874bb8ab8b9ee66dbc853b`, 부모 없음이며 읽기 전후 SHA-256은 `f3fd84eaa39cab979a1e7deb157154278cdad060db69f7598dd0f304075a9275`로 일치했다. 저장 소유자는 `game-0003 / slot-0002`이며 자원·탭·자동화 보유는 모두 0, 부재 구간과 영수증은 0건이었다. B·T·Q·회전 사본·게시 근거는 없었다. 명시 승인 전 진행 저장 부재와 승인 후 최초 게시를 대조해 Step 18-2를 완료했다. 다음 부분 T 시험은 별도의 격리 환경을 사용한다.

### Step 18-3 부분 T 검증 결과 (2026-12-26)

- `StartupFixtures/PartialTemporary`의 입력은 `progress.ef40a800c1fb4485ac6ceb0cd24f3ad8.tmp` 하나다. 원시 바이트가 `7B` 1바이트이며 SHA-256 `021fb596db81e6d02bf3d2586ee3981fe519f275c0ac9ca76bbcf2ebb4097d96`이 Step 18-1 기록과 일치했다. 기존 Step 16 검증 APK 지문도 일치했다. C/B와 완료된 게시 기록 없이 부분 T만 있으면 기존 복구 대역과 코드에서 `StorageRecoveryEvidenceHeld`(`storage.temporary`)로 시작을 보류한다. [복구 판정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveRecovery.cs) · [부분 T 단언](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveRecoveryTests.cs)
- 연결된 `Medium_Phone_Step_18_1`은 Step 18-2의 세대 1 저장을 보존한다. 사용자는 별도의 빈 AVD에 같은 검증 APK를 설치하고, 첫 실행 전에 AVD 이름을 알린다. 설치 지문·프로세스 부재·빈 슬롯을 확인한 뒤 그 AVD에만 부분 T를 반입하고 파일명·바이트·지문을 다시 확인한다. 반입 후 첫 화면과 시작 진단, C/B 생성 여부와 T 무변경을 확인한다. 재빌드나 Scene 작업은 필요 없다.
- 사용자가 새 AVD `Medium Phone_Step_18_3`에 정상 검증 APK를 설치했다. ADB에서 `emulator-5554`의 속성 `Medium_Phone_Step_18_3`, API 37과 APK 지문 일치, 프로세스 부재 및 `stopped=true notLaunched=true`를 확인했다. 처음에는 내부 `files`와 슬롯 경로가 없었다. 21:40:17 KST 기준 `run-as`로 `files/saves/game-0003/slot-0002/`에 부분 T 1바이트만 생성했고 기기 SHA-256이 작업공간 사본과 일치했다. C/B/Q·회전 사본·게시 근거·잠금은 부재했다. 사용자 첫 실행과 초기 화면 확인을 대기한다.
- 사용자 첫 실행의 프로세스 3956은 21:46:10.464 KST에 `selection=observe`, API 37·Arm64, 검증 슬롯 `slot-0002`로 시작했다. 내부 `files` 루트가 선택됐고 21:46:10.769 시작 로그에 `StorageRecoveryEvidenceHeld Field=storage.temporary`가 기록됐다. 사용자가 슬롯 열기 실패 안내, **Retry**, 동일 코드·필드를 확인했다. 새 게임 선택과 플레이 세션 공개 전에 입장이 보류되는 코드 경로와 일치했다.
- 21:47:17에 슬롯에는 기존 1바이트 T와 첫 실행에서 생성된 0바이트 잠금 파일만 있었다. T의 SHA-256은 배치 직후의 `021fb596db81e6d02bf3d2586ee3981fe519f275c0ac9ca76bbcf2ebb4097d96`과 일치했다. C/B/Q·회전 사본·게시 근거는 없었고 복원·정산 채택 신호도 수집 로그에 없었다. T의 자동 승격·삭제·변경 없이 시작이 보류됨을 확인해 Step 18-3을 완료했다. Step 18-4는 정상 C와 부분 T가 함께 있는 별도 환경을 사용한다.

### Step 18-4 정상 C와 부분 T 검증 결과 (2026-12-26)

- `StartupFixtures/CurrentWithResidual`의 파일 4개를 다시 확인했다. C 세대 19, 직계 부모 B 세대 18, C와 동일한 게시 근거 본문은 Step 17-6의 W6 종료 후 사본과 SHA-256이 각각 일치했다. C에는 구간 1의 자원 317 영수증 `c37d90c10df9462ba9aa6ddd700b2596`과 소비 위치 `158252751/500000`초가 있다. 부분 T의 1바이트와 지문은 Step 18-1의 시험 입력과 일치했다. [시험 입력](#step-18-1-시작-상태-준비-기록-2026-12-26) · [W6 종료 후 사본](#step-17-6-w6-실행-전-확인-2026-12-26)
- 기대 결과는 C 세대 19의 `ReadReady`, 쓰기 보류 `StorageMaintenanceRequired`다. 새 프로세스의 복원 진단과 화면을 확보한 뒤 통상 자동 저장 평가 주기(30초)를 넘겨 진행이 변하더라도 C/B/T·게시 근거의 지문이 유지되는지 대조한다. [쓰기 보류 경로](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveRecovery.cs) · [부분 T 복원 단언](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductStartupTests.cs)
- 연결된 `Medium_Phone_Step_18_3`의 부분 T와 잠금 파일이 그대로 남아 있고 T의 지문이 Step 18-3과 일치했다. 사용자는 별도의 빈 AVD에 Step 16 정상 검증 APK를 설치한 뒤 첫 실행 전에 AVD 이름을 알린다. 해당 기기의 비실행 상태와 빈 검증 슬롯을 확인한 뒤에만 네 파일을 배치하고 읽기 전용으로 지문을 대조한다. 첫 실행은 배치 후 `observe`와 저장 관측 인수로 진행한다. 재빌드와 Scene 작업은 필요 없다.
- 사용자가 별도 AVD `Medium Phone_Step_18_4`에 APK를 설치했다. `emulator-5554`의 AVD 속성 `Medium_Phone_Step_18_4`, API 37, 설치본 지문 일치, 앱 프로세스 부재 및 `stopped=true notLaunched=true`를 확인했다. 슬롯 경로 부재를 확인한 뒤 21:58:17 KST 기준 정상 C/B, 게시 근거, 부분 T를 새 슬롯 `files/saves/game-0003/slot-0002/`에 반입했다. 목록은 네 파일뿐이며 각각의 바이트와 SHA-256이 작업공간 사본과 일치했다.
- 사용자는 아래 명령으로 앱을 한 번 시작하고 첫 화면 결과를 알린다. 화면과 복원·쓰기 보류 로그를 채집하기 전에 탭·구매·재시도는 하지 않는다.

```powershell
$adb = Join-Path $env:LOCALAPPDATA 'Android/Sdk/platform-tools/adb.exe'
& $adb -s emulator-5554 shell am start -n com.morakmorak.prototype.game0003/com.unity3d.player.UnityPlayerGameActivity --es morakmorak.saveVerification observe --ez morakmorak.saveRotationEvidence true
```

- 사용자 실행의 프로세스 4192는 22:09:11.576 KST에 `selection=observe`, API 37·Arm64, 검증 슬롯 `slot-0002`로 시작했다. 22:09:11.962 시작 로그는 `ReadReady`, 세대 19, `writeBlock=StorageMaintenanceRequired`, 자원 `794/1`, 자동화 1 보유량 1·구매 인덱스 1이었다. 구간 1의 기존 영수증 ID, 지급량 317 및 소비 위치 `158252751/500000`초도 사본과 일치했다. 사용자가 자동화 구매 상태의 플레이 화면을 확인했다.
- 기기 화면에서 자원 852와 초당 생산 1을 확인했다. 정상 자동 저장 평가 주기 30초를 넘긴 22:10:21 KST에도 C 세대 19, B 세대 18, 1바이트 T와 게시 근거의 SHA-256이 모두 실행 전 사본과 일치했다. 새로 생긴 파일은 0바이트 잠금뿐이었다. 새 세대 게시·정산 채택 신호가 없었고 T의 승격·삭제·변경도 없었다.
- 정상 C의 복원, 자동 생산 진행 및 쓰기 보류를 대조해 Step 18-4를 완료했다. 세 시작 상태의 최종 판정은 Step 18-5에 인계한다.

### Step 18-5 완료 판정과 인계 (2026-12-26)

동일 검증 APK를 사용한 세 격리 AVD의 `game-0003 / slot-0002`에서 시작 상태와 실행 후 파일을 대조했다. 작업공간 기준 입력의 목록은 각각 0개·1개·4개였고, 부분 T와 정상 C/B·게시 근거의 SHA-256을 다시 확인했다. [시험 입력 기준](#step-18-1-시작-상태-준비-기록-2026-12-26)

|시작 상태|기기 관측과 판정|
|---|---|
|전체 부재 · `Medium_Phone_Step_18_1`|빈 슬롯 안내가 `NoData`에 대응했다. 승인 전에는 0바이트 잠금 파일만 있었다. **Start New Game** 승인 뒤에만 플레이 화면과 C 세대 1이 생겼고 B는 부재했다. [승인 전후 파일](#step-18-2-새-게임-승인-전후-확인-2026-12-26)|
|부분 T만 존재 · `Medium_Phone_Step_18_3`|`StorageRecoveryEvidenceHeld`(`storage.temporary`)로 슬롯 입장이 보류됐다. 새 게임·플레이 화면이 열리지 않았고 C/B는 생성되지 않았다. 1바이트 T는 실행 전후 SHA-256이 일치했다. [부분 T 검증](#step-18-3-부분-t-검증-결과-2026-12-26)|
|정상 C와 부분 T · `Medium_Phone_Step_18_4`|C 세대 19는 `ReadReady`로 복원됐고 `StorageMaintenanceRequired`로 쓰기가 보류됐다. 전면 자동 생산이 진행되고 자동 저장 주기 30초를 지난 뒤에도 C/B/T·게시 근거의 SHA-256이 모두 같았다. T 승격, 원본 삭제, 새 저장 세대는 관측되지 않았다. [정상 C와 부분 T 검증](#step-18-4-정상-c와-부분-t-검증-결과-2026-12-26)|

- 기존 `EmptySlotWaitsForItsOwnOneTimeApproval`에서 빈 슬롯의 명시 승인 경계를, `EvidenceOrDamageWithoutAValidCurrentOrBackupIsNotAnEmptySlot`에서 부분 T만 있는 경우의 입장 보류를 확인했다. `PartialTemporaryAllowsOnlyVerifiedCurrentAndRetainsAllEvidence`에서 정상 C의 복원, 쓰기 보류, C/B/T 보존과 게시·정리 호출 0회를 확인했다. 기기에서 관측한 세 결과와 기존 테스트의 단언을 연결했으며, 이번 Unit Test 근거는 소스 정적 대조다. [제품 시작 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductStartupTests.cs) · [파일 역할 판정 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveRecoveryTests.cs)
- Step 19에는 독립 사본에서 현재본과 정상 백업본을 비롯한 원본 파일, 계보·기대 버전·게시 근거를 승인 전에 보존하고 첫 진단과 승인 후 변경을 각각 대조하는 절차를 인계한다. 손상 C와 유효 B, 불명 계보·정책 지문, 게시 근거 누락, 명시 수리 전후의 B/Q는 Step 19에서 별도로 판정한다. [수리 파일 수집 기준](#step-10-2-결과-2026-12-24)
- Step 18-5와 상위 Step 18을 완료했다. 추가 수동 작업은 없다.

## Step 19 실행 단위

B 복원 승인, 현재본 수리 승인, 수리 후 재실행은 서로 다른 시점의 파일 증거가 필요하다. 두 승인 사이와 수리 후 재실행 전에 파일을 확보한다. 계보 불명·정책 지문 불명·게시 근거 누락은 각각 하나의 조건을 바꾼 독립 사본에서 실행한다. [Step 18 보존 기준](#step-18-5-완료-판정과-인계-2026-12-26) · [수리·보류 검증 절차](#step-10-5-결과-2026-12-24)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|19-1 격리 환경과 사례별 기준 준비|18|검증 APK와 앱 데이터가 분리된 슬롯을 정한다. 적격 수리용 손상 C·유효 B와 계보 불명·정책 지문 불명·게시 근거 누락 사본의 출처와 준비 방법을 정한다.|APK·슬롯·저장 루트, 원본과 시험 사본의 지문, 세대·계보·정책 출처·게시 근거를 기록한다. 수리용 B를 독립 검증할 수 있어야 하며 손상 C의 정확한 바이트와 기대 버전을 보존한다. [준비 결과](#step-19-1-시험-사본-준비-결과-2026-12-27)|완료 (2026-12-27)|
|19-2 손상 C와 유효 B의 복원 제안 확인|19-1|적격 수리 사본을 `observe`로 열어 백업 복원 안내를 관측하고, 승인 전에 C/B와 잔여 증거를 읽는다.|백업 제안, 대상 슬롯과 B 버전을 확인한다. 승인 전 세션 공개·자동 복원·새 게임·파일 변경 여부를 대조한다. [승인 전 결과](#step-19-2-첫-실행과-복원-승인-전-확인)|완료 (2026-12-27)|
|19-3 명시 B 복원과 수리 승인 전 상태 확보|19-2|**Restore Previous Save**를 선택하고 복원 세대, 쓰기 보류와 별도 수리 안내를 관측한다. 수리 버튼을 누르기 전에 파일을 다시 확인한다.|검증된 B가 세션에 복원되고 기대 버전과 손상 C·B·기존 게시 근거가 유지됨을 확인한다. 수리 게시 여부는 별도로 기록한다. [복원 및 수리 승인 전 결과](#step-19-3-복원-및-수리-승인-전-결과) · [복원·수리 승인 계약](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductRepairTests.cs)|완료 (2026-12-27)|
|19-4 명시 수리 실행과 재실행 전 파일 채집|19-3|**Repair Current Save**를 한 번 승인해 수리 결과·작업·기대 버전과 파일을 기록한다. 재실행 전에 C/B/Q 및 게시 근거를 보관한다.|수리 확정 또는 보류 진단을 구분한다. 확정 시 C가 기대한 B 바이트와 일치하고 B가 유지되며 Q가 수리 전 손상 C의 바이트와 일치하는지 대조한다. 해제·정리 진단은 별도로 기록한다. [수리 결과와 파일 채집](#step-19-4-수리-결과와-파일-채집)|완료 (2026-12-27)|
|19-5 수리 후 새 프로세스의 복원·보류 판정|19-4|채집한 슬롯을 새 프로세스로 열고 첫 진단, 복원·쓰기 여부와 파일 상태를 대조한다.|Q·게시 근거와 C/B 관계를 포함해 복원 또는 보류의 근거를 확인한다. 파일 수리 확정과 이후 시작·쓰기 허용을 구분하고 자동 수리나 근거 삭제 여부를 기록한다. [재실행 결과](#step-19-5-재실행-결과) · [수리 후 재실행 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductPublicationHistoryRestartTests.cs)|완료 (2026-12-27)|
|19-6 계보 불명 사본의 보류 확인|19-1|파일은 개별 검증이 가능하되 C/B의 관계 등 필요한 계보를 입증할 수 없는 사본으로 시작한다.|실제 코드·필드와 시작 선택·복원·수리 제안 여부를 기록한다. 입장이 보류되는 동안 파일·증거가 보존되는지 대조한다. [기기 검증 결과](#step-19-6-계보-불일치-검증-결과) · [시작 계보 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductStartupTests.cs)|완료 (2026-12-27)|
|19-7 정책 지문 불명 사본의 보류 확인|19-1|정책 출처나 지문을 검증할 수 없는 별도 사본으로 시작하고, 사용한 구성과 기대·관측 지문을 기록한다.|호환 진단의 코드·필드와 복원·수리 보류를 확인하고 저장 파일·출처가 보존되는지 대조한다. [기기 검증 결과](#step-19-7-정책-지문-불일치-검증-결과) · [정책 호환 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveCompatibilityTests.cs)|완료 (2026-12-27)|
|19-8 게시 근거 누락 사본의 보류 확인|19-1|게시 근거가 필요한 원장을 가진 사본에서 해당 근거만 빠진 상태로 시작한다. 원래 근거의 파일명·지문과 누락 범위를 보관한다.|이력 확인 실패의 코드·필드와 복원·수리 여부를 대조한다. 입력 파일과 남은 근거의 보존 및 미확정 정산 채택 여부를 확인한다. [기기 검증 결과](#step-19-8-게시-근거-누락-검증-결과)|완료 (2026-12-27)|
|19-9 결과 판정과 후속 검증 인계|19-5, 19-6, 19-7, 19-8|적격 수리와 세 가지 보류 결과를 종합하고 파일·진단·승인 증거를 기존 테스트 단언과 대조한다.|B 복원과 명시 수리의 경계, 손상 C의 Q 보존, 근거 부족 시 보류 및 실행 범위를 기록한다. [완료 판정과 인계](#step-19-9-완료-판정과-인계-2026-12-27)|완료 (2026-12-27)|

### Step 19-1 시험 사본 준비 결과 (2026-12-27)

- Step 16의 `Builds/Android/Roadmap03-Phase03-Step16/MorakMorak-SaveVerification.apk`를 재사용한다. 실제 APK의 SHA-256 `a92daf487f74162b52d68ca68ec009e6bfbf4ff77584670a97b5b8d9bc83ae7a`가 이전 기기 검증과 일치했다. 앱 ID는 `com.morakmorak.prototype.game0003`, 검증 슬롯은 `game-0003 / slot-0002`, 예상 내부 슬롯은 `files/saves/game-0003/slot-0002/`다. 사례별로 별도 AVD의 앱 데이터를 사용한다. [검증 APK와 저장 루트](#step-18-1-시작-상태-준비-기록-2026-12-26)
- `Builds/Android/Roadmap03-Phase03-Step19/Fixtures/index.json`에 원본과 사본의 파일명·바이트 길이·SHA-256·저장소 버전(동일 해시의 Base64), 세대·부모·계보·영수증 수·정책 출처를 기록했다. 원본의 해시는 사본 작성 전후에 일치했다. 시험 입력에 T·Q·회전 사본·잠금 파일을 넣지 않았다.

|시험 사본과 첫 실행 단계|격리 AVD|입력과 확인 기준|
|---|---|---|
|`Repair` · 19-2|`Medium Phone_Step_19_2`|C는 `{` 1바이트(16진수 `7B`), SHA-256 `021fb596db81e6d02bf3d2586ee3981fe519f275c0ac9ca76bbcf2ebb4097d96`, 기대 버전 `Ah+1ltuB5tAr89JYbuOYH+UZ8nXArJyna7zy67QJfZY=`이다. B와 게시 근거 본문은 Step 17-7에서 `ReadReady`로 복원한 W6 세대 19 원본과 동일하다. 각각 12,192바이트, SHA-256 `039ab735425b662bd8fe2e7a39a5354797d05e9e00adda7678dbf029250758ab`, 기대 버전 `A5q3NUJbZivY/i56OaU1R5fQXp4Ardp2eNvwKSUHWKs=`이다. 같은 바이트의 영수증 1건과 원래 게시 파일명을 보존했다. [W6 원본 복원](#step-17-7-새-프로세스-관측-결과-2026-12-26) · [손상 C와 정상 B의 수리 단언](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductPublicationHistoryRestartTests.cs)|
|`UnknownLineage` · 19-6|`Medium Phone_Step_19_Lineage`|W5 직전 C 세대 8을 유지하고, B만 W6 직전의 다른 계보 세대 17 원본으로 바꿨다. 같은 슬롯과 정책을 사용하며 두 파일은 각각 원본 바이트를 유지한다. 계보 및 부모 ID가 불일치하고 영수증은 각각 0건이다.|
|`UnknownPolicy` · 19-7|`Medium Phone_Step_19_Policy`|W5 직전의 C/B 세대 8/7에서 C의 `policySourceVersion`만 변경했다. 원래 `jca9gCTfkvDquThjOewQhOxIDOkRvxvdOt5pZNza/4k=` 대신 32개 영 바이트의 Base64를 넣었다. 복원 판정에서 원본 정책 확인이 보류되는지 관측한다.|
|`MissingPublication` · 19-8|`Medium Phone_Step_19_Publication`|W6 확정 C 세대 19와 직계 부모 B 세대 18을 바이트 그대로 복사했다. 영수증 1건이 있는 C에 대응하는 `publication-v1.*`만 시험 사본에서 제외했다. 제외한 근거의 전체 파일명과 지문은 인덱스의 원본 목록에 있다.|

- 사본, 기준 버전과 격리 환경 지정을 마쳐 Step 19-1을 완료했다. AVD 설치와 실제 슬롯 대조는 각 사례의 첫 실행 단계에서 이어간다. Step 19-2에 앞서 사용자가 `Medium Phone_Step_19_2`를 만들고 위 APK를 설치한 뒤 첫 실행 전 상태로 둔다. 기기에서 설치 APK 지문·프로세스 부재·빈 슬롯을 확인한 뒤 `Repair` 사본을 반입하고, 반입 직후와 복원·수리 승인 전후에 파일을 채집한다.

### Step 19-2 첫 실행과 복원 승인 전 확인

- 사용자가 `Medium Phone_Step_19_2`를 사용할 것으로 확정했다. 이 AVD(`emulator-5554`, API 37)에 설치된 검증 APK 지문이 일치하고, 패키지 상태 `stopped=true notLaunched=true`, 앱 프로세스와 슬롯 경로의 부재를 확인했다.
- `Repair` 사본의 손상 C·유효 B·게시 근거 3개 파일을 전용 슬롯에 반입했다. 반입 직후 파일 목록과 각 SHA-256은 인덱스와 일치했다.
- 사용자가 첫 실행에서 `Restore previous save?`, `Restoring the previous save may lose recent progress.`, **Restore Previous Save**, `game-0003 / slot-0002`를 확인했다. 전면 앱 PID 4323에서 승인 전 안내가 표시됐다. 이 화면은 소스의 백업 선택 대기 분기와 일치한다. 관측 시 플레이 화면과 새 게임 선택은 표시되지 않았다. [시작 선택 분기](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductController.Startup.cs)
- 승인 전 기기의 손상 C 1바이트, B 세대 19 및 게시 근거의 SHA-256이 반입 직후와 일치했다. B의 저장 버전은 `A5q3NUJbZivY/i56OaU1R5fQXp4Ardp2eNvwKSUHWKs=`다. 추가 파일은 0바이트 `progress.lock` 하나였다. 자동 복원에 따른 현재본 교체나 신규 저장은 관측되지 않았다. Step 19-2를 완료했으며 **Restore Previous Save** 승인은 Step 19-3에서 수행한다.

### Step 19-3 복원 및 수리 승인 전 결과

- `Medium_Phone_Step_19_2`에서 Step 19-2의 앱 PID 4323이 전면인 것을 확인했다. 슬롯에는 손상 C, 세대 19 B, 게시 근거와 0바이트 잠금 파일이 있고 세 증거 파일의 SHA-256은 첫 실행 전 사본과 일치했다. 승인 후 동일 슬롯의 파일과 B의 기대 버전을 다시 대조한다.
- 사용자가 **Restore Previous Save**를 승인한 뒤 `Repair the current save file?`, `The restored backup will be used for the repair.`, **Repair Current Save**, **Keep Playing**, `game-0003 / slot-0002`를 확인했다. 성공적으로 적용된 백업에서만 별도 수리 선택이 생성되는 제품 분기와 일치한다. 복원 세대 19와 기대 버전 `A5q3NUJbZivY/i56OaU1R5fQXp4Ardp2eNvwKSUHWKs=`는 해당 슬롯의 유일한 백업 기준에서 확인했다. 쓰기 보류 코드 `StorageExplicitRecoveryRequired`는 소스 계약에서 확인했다. [백업 적용과 수리 선택](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductController.Startup.cs) · [쓰기 보류 계약](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductRepairTests.cs)
- 복원 승인 후 같은 PID 4323의 전면 상태에서 슬롯을 읽었다. C 1바이트, B 및 게시 근거의 SHA-256이 복원 승인 전과 각각 일치했고, 0바이트 잠금 외에 Q·T·회전 사본이나 새 게시 근거가 없었다. 별도 수리 승인 전 파일 보존을 확인해 Step 19-3을 완료했다. 표시된 수리 안내는 Step 19-4의 시작 화면으로 유지한다.

### Step 19-4 수리 결과와 파일 채집

- `Medium_Phone_Step_19_2`에서 복원을 완료한 PID 4323이 전면으로 유지됐다. C·B·게시 근거의 SHA-256과 파일 목록이 Step 19-3의 수리 승인 전 상태와 일치했다. 손상 C의 기대 버전은 `Ah+1ltuB5tAr89JYbuOYH+UZ8nXArJyna7zy67QJfZY=`, 세대 19 B의 기대 버전은 `A5q3NUJbZivY/i56OaU1R5fQXp4Ardp2eNvwKSUHWKs=`다. Q·T·회전 사본은 없다.
- 사용자가 **Repair Current Save**를 누른 뒤 `Save file repaired. Saving remains on hold.`와 **Dismiss**를 확인했다. 이 문구는 수리 결과 `WriteConfirmed`이고 해제 진단이 비어 있을 때의 분기와 일치한다. 저장 쓰기 보류는 유지된다. [수리 결과 표시](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs)
- 같은 전면 프로세스 4323에서 새 C와 기존 B 및 게시 근거 본문은 각각 12,192바이트였으며 수리 전 B의 SHA-256 `039ab735425b662bd8fe2e7a39a5354797d05e9e00adda7678dbf029250758ab` 및 기대 버전 `A5q3NUJbZivY/i56OaU1R5fQXp4Ardp2eNvwKSUHWKs=`와 일치했다. C는 세대 19, ID `c37d90c10df9462ba9aa6ddd700b2596`이며 영수증 1건을 보존했다.
- Q 파일명 `progress.30add863332b492ba68b3096698405d7.quarantine`에서 수리 작업 ID를 확인했다. Q는 수리 전 손상 C와 동일한 `7B` 1바이트로, SHA-256 `021fb596db81e6d02bf3d2586ee3981fe519f275c0ac9ca76bbcf2ebb4097d96` 및 기대 버전 `Ah+1ltuB5tAr89JYbuOYH+UZ8nXArJyna7zy67QJfZY=`와 일치했다. T·회전 사본은 없었다.
- 재실행 전 C/B/Q·게시 근거·0바이트 잠금 파일을 `Builds/Android/Roadmap03-Phase03-Step19/SlotAfterRepair-30add863332b492ba68b3096698405d7`에 복사했다. 채집 전후 기기 지문과 작업공간 사본의 지문이 모두 일치했다. 수리 확정과 증거 보존을 확인해 Step 19-4를 완료했다. 새 프로세스에서의 입장 판정은 Step 19-5에서 확인한다.

### Step 19-5 재실행 결과

- `Medium_Phone_Step_19_2`(`emulator-5554`)에서 기존 앱 PID 4323과 Step 16 검증 APK 지문을 확인했다. C와 B는 수리된 동일 세대 19 파일이다. Q는 손상 원본 1바이트이고 기존 게시 근거는 유지됐다. 잠금 파일을 포함한 5개 파일의 목록 및 SHA-256이 Step 19-4의 재실행 전 채집본과 일치했다.
- 사용자의 재실행 후 같은 AVD의 새 전면 프로세스 PID 7263을 확인했다. 첫 화면에는 슬롯 열기 실패 안내, **Retry**, `StorageRecoveryEvidenceHeld` 및 `storage.quarantine`가 표시됐다. 격리본이 남아 있어 플레이 세션을 복원하기 전에 입장을 보류하는 분기와 일치했다. [격리본 보류 분기](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveRecovery.cs)
- 재실행 후 다섯 파일의 목록과 SHA-256은 채집본과 모두 일치했다. C와 B는 동일한 세대 19이고 Q는 수리 전 손상 C의 1바이트를 보존했다. 게시 근거가 유지됐고 추가 게시 또는 자동 수리로 인한 파일 변경은 관측되지 않았다. 수리 확정 후에도 다음 시작에서 입장과 쓰기가 보류되는 결과를 확인해 Step 19-5를 완료했다.

### Step 19-6 계보 불일치 검증 결과

- `UnknownLineage` 사본의 C는 W5 직전 세대 8, B는 W6 직전의 다른 계보 세대 17이다. 두 파일은 원본과 바이트 및 SHA-256이 일치하고 같은 `game-0003 / slot-0002` 및 정책 출처 버전을 사용한다. C의 부모 ID `6353888911db487488491a666eb869c7`와 B의 세대 ID `7c0eb31394474121b23f6d67344ddc9a`가 다르다. 두 파일의 계보 ID도 다르며 각 영수증은 0건이다. 시작 사본에는 C와 B만 있다.
- 사용자가 마련한 별도 AVD `Medium Phone_Step_19_6`을 사용했다. ADB의 `emulator-5554`에서 `Medium_Phone_Step_19_6`(API 37), 설치 APK 지문 일치, `stopped=true notLaunched=true` 및 프로세스·슬롯 경로 부재를 확인했다. `UnknownLineage`의 C/B 두 파일을 반입해 SHA-256과 목록을 대조했다. 반입 후에도 앱 프로세스는 없었다.
- 사용자 첫 실행 후 전면 PID 3824를 확인했다. 화면에 슬롯 열기 실패 안내, **Retry**, `InconsistentSaveHistory` 및 `storage.previousNormal`이 표시됐다. 플레이 화면, 새 게임, 복원 및 수리 선택은 표시되지 않았다. [관계 오류 처리](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveRecovery.cs)
- 첫 실행 후 C의 SHA-256 `0b236f6be26f5db220f63fdcf45caba5759718e2d72cbbcbc572694609c89aad`과 B의 SHA-256 `d19add520f1980e194ecdfaa549c7bcdab076bbeb15cce4ba5f649b3c6668685`가 반입 직후와 일치했다. 추가 파일은 0바이트 잠금 파일 하나였다. 계보 불일치에 따른 입장 보류와 두 저장 파일 보존을 확인해 Step 19-6을 완료했다.

### Step 19-7 정책 지문 불일치 검증 결과

- `UnknownPolicy`의 C 세대 8은 W5 직전 원본에서 `payload.provenance.policySourceVersion` 값만 바꿨다. 정책 출처 키는 `product-policy:PrototypePolicy`이며 기대 지문은 `jca9gCTfkvDquThjOewQhOxIDOkRvxvdOt5pZNza/4k=`, 시험 입력의 지문은 `AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=`다. W5 직전 B 세대 7은 원본과 바이트가 일치한다. 두 파일은 같은 소유 슬롯과 계보를 사용하고 C의 부모 ID가 B의 세대 ID와 일치한다. APK와 사본 두 파일의 SHA-256을 인덱스와 대조했다.
- 사용자가 마련한 별도 AVD `Medium Phone_Step_19_7`을 사용했다. ADB의 `emulator-5554`에서 `Medium_Phone_Step_19_7`(API 37), 설치 APK 지문 일치, `stopped=true notLaunched=true` 및 프로세스·슬롯 경로 부재를 확인했다. `UnknownPolicy`의 C/B만 반입하고 두 파일의 SHA-256 및 슬롯 목록을 대조했다. 반입 후 앱 프로세스는 없었다.
- 사용자 첫 실행 후 전면 PID 5180을 확인했다. 슬롯 열기 실패 안내, **Retry**, `CompatibilityReviewRequired` 및 `#/payload/provenance`가 표시됐다. 첫 화면에서 새 게임·복원·수리 선택 및 플레이 화면은 관측되지 않았다. [기존 정책 출처 판정](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveStorageObserver.cs)
- 첫 실행 후 C의 SHA-256 `5d69725a43aab3ab644ffe0e32d70043ba9f1bc387fa71c0fb43c3a9b97de56f`와 B의 SHA-256 `c948956c9f9ce66b6be509f334c898eaff4e66f51f20c205a6ea5b2c6dd6b5a2`가 반입 직후와 일치했다. 두 파일의 정책 출처 필드도 그대로 보존됐으며 추가 파일은 0바이트 잠금 파일 하나였다. 정책 지문 불일치에 따른 입장 보류와 파일 보존을 확인해 Step 19-7을 완료했다.

### Step 19-8 게시 근거 누락 검증 결과

- `MissingPublication`의 C 세대 19(12,192바이트, 영수증 1건)와 직계 부모 B 세대 18(11,515바이트, 영수증 0건)은 Step 17의 W6 종료 후 원본과 바이트가 일치한다. C·B와 설치에 사용할 Step 16 검증 APK의 SHA-256을 인덱스와 대조했다. 비교 기준 원본에서 Q·T·회전 사본은 없었고, 빈 잠금 파일은 시험 입력에 넣지 않았다.
- 원장 검증에 필요한 `publication-v1.A5q3NUJbZivY_i56OaU1R5fQXp4Ardp2eNvwKSUHWKs.LEqC4u9iBxZHA-HxsLnXxS_sQtpn6lp5sQDiDKHmXQI.0ZrdUg8ZgOGU7N-qVJx7zasHa76xXM5LpfZJs8ZmhoU`가 시험 사본에 없다. 원본 근거의 SHA-256은 C와 동일한 `039ab735425b662bd8fe2e7a39a5354797d05e9e00adda7678dbf029250758ab`이며 파일명에 기록된 후보·직전 현재본 버전은 C/B와 일치했다. [W6 원본 기준](#step-17-6-w6-실행-전-확인-2026-12-26)
- 첫 화면의 예상 진단은 `CompatibilityReviewRequired`(`#/payload/ledger`)다. 소스에서 기존 영수증이 있는 원장의 검증 근거가 없을 때 사용하는 세부 사유는 `StartupLedgerWitnessUnavailable`이다. 실제 화면, 세션 복원·새 게임·수리 선택 여부, C/B와 증거 파일의 변화를 관측한다. [원장 검증 근거 요구](../../../../../Assets/MorakMorak/Runtime/Core/ProgressSaveRestoreValidator.cs)
- 사용자 보고의 Step 19-8 전용 AVD는 ADB에서 `Medium_Phone_Step_19-8`(`emulator-5554`, API 37)로 식별됐다. Step 16 설치 APK의 SHA-256 일치, `stopped=true notLaunched=true`, 앱 프로세스와 슬롯 경로의 부재를 확인했다. `MissingPublication`의 C/B를 반입한 뒤 두 파일의 SHA-256 일치와 게시 근거 부재를 확인했다. 반입 후에도 앱 프로세스는 없었다.
- 사용자 첫 실행 후 전면 PID 4677을 확인했다. 화면에는 슬롯 열기 실패 안내, **Retry**, `CompatibilityReviewRequired` 및 `#/payload/ledger`가 표시됐다. 플레이 화면, 새 게임, 복원 및 수리 선택은 관측되지 않았다. 게시 근거가 없는 원장이 세션 복원에 채택되기 전에 입장이 보류되는 분기와 일치했다.
- 첫 실행 후 C의 SHA-256 `039ab735425b662bd8fe2e7a39a5354797d05e9e00adda7678dbf029250758ab`과 B의 SHA-256 `2c4a82e2ef6207164703e1f1b0b9d7c52fec42da67ea5a79b100e20ca1e65d02`가 반입 직후와 일치했다. 추가 파일은 0바이트 잠금 파일 하나였고 게시 근거는 생성되지 않았다. 입장 보류와 입력 파일 보존을 확인해 Step 19-8을 완료했다.

### Step 19-9 완료 판정과 인계 (2026-12-27)

Android API 37의 네 전용 AVD에서 같은 Step 16 검증 APK와 `game-0003 / slot-0002`를 사용했다. 원본과 시험 사본 4종의 파일을 인덱스와 다시 대조했고, 수리 후 채집한 5개 파일을 수리 전 기대 바이트와 비교했다. APK 지문과 원본·사본의 파일별 지문은 Step 19-1에 기록했다. [시험 사본과 비교 기준](#step-19-1-시험-사본-준비-결과-2026-12-27)

|사례|기기 결과와 보존 증거|기존 단언과 대조|
|---|---|---|
|손상 C와 유효 B|**Restore Previous Save**로 B 세대 19를 세션에 적용했다. 별도 **Repair Current Save** 승인 전 C/B와 게시 근거는 그대로였다. 수리는 `WriteConfirmed`였고 C와 B 및 게시 근거가 수리 전 B의 12,192바이트·기대 버전과 일치했다. 작업 `30add863332b492ba68b3096698405d7`의 Q는 손상된 C의 `7B` 1바이트를 보존했다. 화면상 해제 진단 없이 쓰기 보류가 유지됐다. 재실행에서는 `StorageRecoveryEvidenceHeld`(`storage.quarantine`)가 표시됐으며 다섯 파일이 보존됐다. [복원 승인](#step-19-3-복원-및-수리-승인-전-결과) · [수리](#step-19-4-수리-결과와-파일-채집) · [재실행](#step-19-5-재실행-결과)|`ConfirmRepair_UsesANewWriteTicketAfterRestoreAndKeepsTheSessionWriteBlock`의 별도 수리와 쓰기 보류, `RepairPreservesThePaidBackupEvidenceAndRestartHoldsTheUnresolvedLineage`의 손상 C 사례와 일치했다. [수리 계약](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductRepairTests.cs) · [재실행 단언](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductPublicationHistoryRestartTests.cs)|
|계보 불일치|세대 8 C와 다른 계보의 세대 17 B에서 `InconsistentSaveHistory`(`storage.previousNormal`)가 표시됐다. 두 파일의 SHA-256이 유지됐다. [기기 결과](#step-19-6-계보-불일치-검증-결과)|`IndividuallyValidFilesFromDifferentBranchesNeverOpenAStartupChoice`의 보류와 파일 보존 단언에 대응한다. [계보 단언](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductStartupTests.cs)|
|정책 지문 불일치|C의 정책 출처 지문만 바꾼 입력에서 `CompatibilityReviewRequired`(`#/payload/provenance`)가 표시됐다. C/B 및 정책 출처 필드가 유지됐다. [기기 결과](#step-19-7-정책-지문-불일치-검증-결과)|`Evaluate_OriginalSourceUnavailable_DoesNotInferItFromMatchingTarget`의 원본 출처 요구와 제품 시작 경로의 지문 대조에 대응한다. [정책 호환 단언](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveCompatibilityTests.cs) · [기기 시작 경로](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveStorageObserver.cs)|
|게시 근거 누락|영수증 1건이 있는 세대 19 C와 직계 부모 B에서 `CompatibilityReviewRequired`(`#/payload/ledger`)가 표시됐다. 기존 원장은 세션에 채택되지 않았고 C/B가 보존됐다. 게시 근거도 새로 생성되지 않았다. [기기 결과](#step-19-8-게시-근거-누락-검증-결과)|`ValidateRestore_HoldsHistoryWithoutIndependentEvidence`의 독립 원장 근거 요구와 일치했다. [원장 검증 단언](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveRestoreValidationTests.cs)|

- 세 보류 사례에서 첫 화면에는 새 게임·복원·수리 선택이 표시되지 않았고 슬롯에는 0바이트 잠금 파일만 추가됐다. 검증 범위는 Step 16 검증 APK의 명시 승인 및 재실행 결과다. 쓰기 보류의 내부 코드와 각 테스트 단언은 소스에서 대조했다. Test Runner를 다시 실행할 필요 없이 기록된 기기 결과로 이 단계의 완료 조건을 충족했다. CSharpAnalysis, Architecture, StaticProject 오류는 각각 0건이었다.
- Step 22의 저장 데이터·스키마·이전·정책 출처 확인표에는 B의 세션 복원과 C의 명시 수리, Q 원본 보존, 게시 근거·정책 출처를 검증할 수 없을 때의 입장 보류를 인계한다. 수리 후 5개 파일 사본과 시험 입력 인덱스는 후속 비교 기준으로 사용한다. Step 21의 재부팅·전원 중단 내구성은 별도 검증에서 판정한다.
- Step 19-9와 상위 Step 19를 완료했다. 추가 수동 작업은 없다.

## Step 20 실행 단위

UTC 경계 판정은 정산에 사용할 경과를 결정한다. 상한 배분은 그 경과 중 승인할 구간을 정하고, 생산 계산은 승인된 구간으로 완료 회차·나머지·지급량을 산출한다. 각 판단을 고정 입력으로 확인할 수 있도록 나눴다. Android에서는 실제 수명 전환과 UTC 경계가 연결되는지 확인한다. [Step 13 정상 시계 기준](#step-13-6-완료-판정과-인계-2026-12-25)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|20-1 검증 입력과 기존 근거 대조|13|정상 시계·수명 관측 기록, 시간·오프라인 정책 fixture, 고정 시계 테스트와 등록 결과를 연결한다. 실제 제품의 상한·배율과 검증 입력의 값을 기록한다.|UTC 네 상태, 상한 세 경계, 승인 순서·생산 회차·나머지·배율의 기대값과 근거를 정리한다. 빠진 단언과 실행 근거가 필요한 사례를 확인한다. [입력과 기존 근거](#step-20-1-검증-입력과-기존-근거-2026-12-27)|완료 (2026-12-27)|
|20-2 UTC 경계 네 가지 판정|20-1|고정 시계로 정상 진행, 동일, 역행, 미측정의 시작·종료 관측을 비교한다. 기존 단언이 빠진 경계만 보완한다.|각 사례의 원시 경과, 종료 경계·진단 및 정산 진입 여부를 대조한다. 역행·미측정에서 측정되지 않은 경과가 지급이나 소비로 이어지지 않는지 확인한다. [재실행 경계 검증 기록](#step-20-2-utc-재실행-경계-검증) · [복원 검증](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveRestoreValidationTests.cs)|완료 (2026-12-27)|
|20-3 상한 직전·일치·초과 승인 검증|20-1, 20-2|측정 가능한 양의 경과와 정책 상한을 고정한다. 정확한 시간 단위로 직전·일치·초과 입력을 비교하고, 적격·제외 구간이 섞인 입력의 승인 순서를 대조한다.|경계별 승인·제외 구간과 길이, 상한 초과 사유 및 소비 한계를 확인한다. [상한 검증 기록](#step-20-3-상한과-승인-순서-검증)|완료 (2026-12-27)|
|20-4 승인 구간의 생산·지급 계산 대조|20-3|승인 구간, 생산 주기, 기존 부분 진행, 보유량과 배율이 고정된 입력에서 회차·나머지·정확 지급량을 비교한다.|상한에서 제외된 구간이 생산·지급에 들어가지 않는지 확인하고, 소비 위치와 영수증으로 지급 범위를 대조한다. [생산·지급 검증 기록](#step-20-4-승인-구간의-생산과-지급-검증)|완료 (2026-12-27)|
|20-5 Android 실제 시계와 수명 연결 확인|20-1|Step 13의 실제 일시정지·복귀·재실행 기록에서 UTC 시작·종료와 정산 증거를 대조한다. 기존 기록으로 부족한 항목은 격리 슬롯에서 사용자 기기 실행으로 확인한다.|실제 수명 전환, 양의 UTC 경과, 승인 범위·소비 위치·영수증을 연결한다. 동일·역행·미측정과 정확한 상한 경계는 기기에서 실제로 관측한 입력만 기록하고 나머지는 미실증으로 남긴다. [Android 관측 대조](#step-20-5-android-utc와-수명-전환-대조)|완료 (2026-12-27)|
|20-6 완료 판정과 후속 검증 인계|20-2, 20-3, 20-4, 20-5|고정 입력의 기대값·실행 근거와 Android 관측 결과를 대조한다. 새로 필요한 Unity Test Runner 실행이 있으면 사용자 실행 결과를 기록한다.|UTC 네 상태, 상한 세 경계, 승인 순서와 정확 생산 결과를 각각 확인하고 기기 미실증 범위를 기록했다. Step 22에 시간 경계와 정산 비교 기준을 인계했다. [완료 판정과 인계](#step-20-6-완료-판정과-인계-2026-12-27)|완료 (2026-12-27)|

### Step 20-1 검증 입력과 기존 근거 (2026-12-27)

- 제품이 로드하는 `Resources/ProgressPolicies/OFFLINE_POLICY.json`은 정책 원본과 SHA-256이 일치했다. 배율은 `1/1`이며 완료 회차의 자원 지급량에 적용한다. 유한 상한은 최초 부재 구간당 `86400/1`초이고 적격 구간을 시간순으로 승인한다. UTC는 초당 10,000,000틱이다. [제품 정책](../../../../../Assets/MorakMorak/Resources/ProgressPolicies/OFFLINE_POLICY.json) · [시간 fixture](../../../../../Tools/Validation/Fixtures/TimePolicyCases.json) · [오프라인 fixture](../../../../../Tools/Validation/Fixtures/OfflinePolicyCases.json)

|후속 검증|고정 입력과 기대값|기존 제품 테스트 소스|
|---|---|---|
|20-2 UTC 정상·동일·역행·미측정|시간 fixture의 `utc-one-tick`, `utc-equal`, `utc-rollback`과 오프라인 fixture의 `O08-tick`, `O08-equal`, `O08-rollback`, `O08-unmeasured`를 사용한다. 1틱 진행은 `1/10000000`초, 동일은 진단 없이 `0/1`, 역행은 `ClockRollback`과 `0/1`, 미측정은 fixture에서 `UtcUnavailable`과 원시 경과 `null`이다. 동일·역행·미측정에는 승인할 양의 경과가 없다. 제품 경계별 미측정 진단은 테스트에서 별도로 확인한다.|측정 테스트가 네 상태를 다룬다. 재실행 경계 닫기 단언은 정상·동일·미측정에 있고, 역행의 0초 종료와 시뮬레이션 불변은 복원 검증에 있다. 재실행 경계 생성에서 역행을 직접 넣는 사례는 해당 매개변수 테스트에 없어 20-2에서 보완 필요성을 판단한다. [UTC 측정](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineUtcIntervalTests.cs) · [경계 닫기](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineBoundaryLedgerCandidateTests.cs) · [역행 복원](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveRestoreValidationTests.cs)|
|20-3 상한과 승인 순서|`O09-cap-minus-one`, `O09-cap-equal`, `O09-cap-plus-one`의 입력은 86,399·86,400·86,401초이며 승인/제외 길이는 각각 86,399/0, 86,400/0, 86,400/1초다. 마지막 1초의 사유는 `CapExceeded`다. `O10-split-and-retry`의 시험용 상한 10초에서는 원시 범위 0~6초와 9~13초를 승인하고 6~9초는 일시정지, 13~16초는 상한 초과로 제외한다. 승인 소비 7초는 원시 위치 10초와 대응한다.|상한 세 사례, 제외 구간이 상한을 소모하지 않는 조건, 앞선 보류 구간과 승인 순서가 있다. 기존 상한 세 사례의 간격은 1초이고, 1틱 경계 입력은 20-3에서 별도로 대조한다. [상한 배분](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineIntervalAllocationTests.cs)|
|20-4 회차·나머지·배율과 지급|`O13-rate-0~3`은 승인 4초에서 완료 2회와 나머지 0초를 공통으로 두고 배율 0·1/2·1·2에 따라 0·1·2·4를 지급한다. 제품 계산 테스트의 분수 사례는 승인 1초·주기 `5/3`초·보유 3개·회당 자원 `1/2`에서 완료 1회(개체 합산 3회), 나머지 `1/6`초, 지급은 배율 1에서 `3/2`, 배율 `2/3`에서 `1/1`이다.|정확 계산과 분할 동치, 상한 밖 정산 요청 거절 및 복구 커서의 남은 범위만 영수증에 기록하는 단언이 있다. [생산 계산](../../../../../Assets/MorakMorak/Tests/EditMode/SessionOfflineProductionCalculationTests.cs) · [승인 소비](../../../../../Assets/MorakMorak/Tests/EditMode/SessionOfflineQueueTests.cs) · [정산 재개](../../../../../Assets/MorakMorak/Tests/EditMode/OfflinePolicyRecoveryTests.cs)|

- Step 13 일반 APK의 SHA-256은 당시 기기 기록과 일치한다. 같은 프로세스의 복귀 구간 6·7과 새 프로세스의 구간 8에서 양의 UTC 틱 차이를 각각 `7234279/500000`, `1942403/100000`, `713989/25000`초로 다시 계산했다. 승인 길이와 소비 위치가 각각 일치하고 지급량 948·1,038·1,816은 각 1회 채택됐다. 이 기록을 20-5의 정상 기기 기준으로 사용한다. 동일·역행·미측정과 상한 세 경계는 이 기기 기록의 관측 범위 밖이다. [Step 13 기기 근거](#step-13-6-완료-판정과-인계-2026-12-25)
- PowerShell 호스트에서 시간 fixture 89건과 오프라인 fixture 55건이 통과했고 정책 검사 오류는 0건이었다. 등록 검사 오류는 0건이며 현재 전체 예정 4,026건 중 Roadmap 03 Phase 3 예정은 413건이다. 이 수는 현재 소스의 예정 수다. 과거 Step 11-3의 Unity 실행 근거는 4,018건(그중 해당 Phase 407건) 통과 기록이며, Step 13-5는 관련 수명 회귀 6건의 실행 근거다. 이번 단계에는 새 Unity 실행 근거를 추가하지 않았다. [등록 검사](../../../../../Tools/Validation/Test-Phase02Contracts.ps1) · [기존 전체 실행](#step-11-3-최종-실행-결과-2026-12-24) · [기존 수명 회귀](#step-13-5-테스트-대조-결과-2026-12-25)
- 입력, 기대값, 기존 실행 범위와 후속 대조 지점을 확보해 Step 20-1을 완료했다. 이 단계에 필요한 수동 작업은 없다.

### Step 20-2 UTC 재실행 경계 검증

기존 UTC 측정과 복원 테스트는 역행을 `0/1`초와 `ClockRollback`으로 판정한다. 기존 재실행 경계 테스트에 역행 사례를 추가해 네 상태의 종료 경계를 같은 방식으로 대조한다. 시험용 저장의 관측 UTC와 열린 구간의 시작 UTC가 일치하도록 fixture에 시작 틱 입력을 추가했다. [UTC 측정](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineUtcIntervalTests.cs) · [재실행 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineBoundaryLedgerCandidateTests.cs)

|재실행 입력|기대 종료 UTC와 원시 경과|기대 진단과 배분|
|---|---|---|
|정상 진행|30,000,000틱, `3/1`초|진단 없음, 배분 필요|
|동일|0틱, `0/1`초|진단 없음, 배분 없음|
|역행|시작 1틱·종료 0틱, `0/1`초| `ClockRollback`, 배분 없음|
|미측정|종료 UTC와 원시 경과 모두 `null`| `RestartUtcUnavailable`, 배분 없음|

- 네 입력에서 기존 시작 경계와 정책 출처, 원본 저장 바이트와 라이브 상태의 보존을 단언한다. 닫기 후보의 소비는 0이며 정산 배분을 시작하지 않는 세 입력에서 다시 읽은 원장의 영수증이 비어 있음을 확인하도록 보완했다.
- CSharpAnalysis 오류·경고 0건, 시간 fixture 89건과 오프라인 fixture 55건 오류 0건이다. 등록 검사 오류는 0건이며 대상 메서드의 예정 사례는 4건이다. 전체 4,027건 중 Roadmap 03 Phase 2 예정은 1,119건, Phase 3 예정은 413건이다. 추가 사례는 기존 Phase 2 suite의 매개변수로 등록된다.
- 사용자는 Edit Mode에서 대상 메서드 3건 성공을 보고했다. 프로젝트의 `TestResults.xml`(2026-12-27 17:02:10 KST, SHA-256 `60e1ecf32cd2adcc299fea2145fd5e1429271e9105f1856f8d4c71222ce5d70f`)의 메서드별 항목을 대조해 `forward`·`equal`·`rollback`·`unmeasured` 네 사례가 모두 `Passed`임을 확인했다. 추가한 역행 사례의 통과도 확인돼 Step 20-2를 완료했다. 추가 수동 작업은 없다.

### Step 20-3 상한과 승인 순서 검증

제품 상한 86,400초에서 1틱은 `1/10000000`초다. 기존 1초 간격의 검증을 유지하고, 저장된 원본 정책으로 UTC를 측정해 구간을 배분하는 테스트에 1틱 직전·정확 일치·1틱 초과 입력을 추가했다. 승인 범위와 남은 승인량, 최초 소비량 0, 초과 구간의 사유와 생산 대상 부재를 단언한다. [제품 배분 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineIntervalAllocationTests.cs) · [원장 fixture](../../../../../Tools/Validation/Fixtures/OfflinePolicyCases.json)

|원시 UTC 경과(틱)|승인 길이(초)|제외 길이(초)|
|---|---|---|
|`863999999999`|`863999999999/10000000`|0|
|`864000000000`|86,400|0|
|`864000000001`|86,400|`1/10000000` (`CapExceeded`)|

- PowerShell 원장 검증 52건이 오류 없이 통과했다. 새 1틱 경계 두 건, 기존 상한 일치와 1초 경계, `O10-split-and-retry`·`O10-cap-reset`·`O12-unapproved-consumption`을 포함한다. 시험용 상한 10초에서 원시 0~6초와 9~13초를 순서대로 승인했고, 일시정지 6~9초는 상한을 소모하지 않았다. 원시 13~16초는 상한 초과로 제외됐고 승인 소비 7초는 원시 위치 10초와 일치했다. 상한을 다시 적용해 더 승인하거나 승인량보다 많이 소비한 증거는 거절됐다. [원장 검사](../../../../../Tools/Validation/Test-SavePolicyCrossCases.ps1)
- CSharpAnalysis와 등록 검사에서 오류가 없었다. 대상 메서드는 기존 1초 초과를 포함해 예정 4건이다. 전체 예정 4,030건 중 Roadmap 03 Phase 2가 1,122건이며 Phase 3은 413건이다.
- 사용자가 Unity Editor Edit Mode에서 `OfflineIntervalAllocationTests.VerifiedIntervalUsesItsOriginalPolicyAndActualEligibleItems` 네 사례의 성공을 보고했다. 프로젝트 `TestResults.xml`(2026-12-27 17:09:16 KST, SHA-256 `44abef8471e3cde1af37cf3acae1e6c2ecb1511d130024f21960ea81f7c1c410`)에서 1틱 직전·정확 일치·1틱 초과·1초 초과가 모두 `Passed`임을 대조했다. 원장 검증의 승인 순서와 소비 한계 결과까지 확인해 Step 20-3을 완료했다. 추가 수동 작업은 없다.

### Step 20-4 승인 구간의 생산과 지급 검증

- PowerShell 원장 검증 52건이 통과했다. `O13-rate-0~3`에서 완료 2회와 나머지 0초를 유지한 채 배율 0·1/2·1·2에 따른 지급 0·1·2·4를 대조했다. `O13-shared-progress`의 분할 소비는 소비 위치 3초, 완료 1회와 부분 진행 1초를 보존했다. 과다 지급·잘못된 회차·완료 누락과 승인 밖 소비의 거절 사례도 포함한다. [원장 fixture](../../../../../Tools/Validation/Fixtures/OfflinePolicyCases.json) · [원장 검사](../../../../../Tools/Validation/Test-SavePolicyCrossCases.ps1)
- 기존 제품 테스트는 분수 회차 계산과 분할 동치, 상한 밖 요청 거절 및 복구 영수증 범위를 나눠 단언한다. `CappedSettlementRecordsOnlyApprovedProductionAndConsumption`을 추가해 하나의 상한 적용 입력에서 생산 계산과 저장 후보 영수증을 대조한다. 원시 경과 4초와 시험 상한 1초에서 나머지 3초는 제외하고, 원시 경과 전체를 요청하면 `InvalidDuration`을 기대한다. [생산·정산 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/SessionOfflineProductionCalculationTests.cs) · [복구 영수증 대조](../../../../../Assets/MorakMorak/Tests/EditMode/OfflinePolicyRecoveryTests.cs)
- 승인 1초, 기존 부분 진행 `5/6`초, 생산 주기 `5/3`초에서 완료 회차는 1회, 부분 진행은 `1/6`초다. 보유량 3개, 회당 자원 `1/2`, 배율 `2/3`이므로 개체 합산 회차는 3회이고 지급량은 `1/1`이다. 저장 후보의 영수증은 해당 부재 구간의 0~1초와 지급량 1을 기록하며, 원장의 소비 위치는 1초다. 후보 준비 전후에 라이브 상태와 기존 저장 파일이 그대로임도 단언한다.
- CSharpAnalysis와 등록 검사의 오류는 0건이다. 추가 회귀 1건으로 전체 예정은 4,031건이고 Roadmap 03 Phase 2는 1,123건, Phase 3은 413건이다.
- 사용자 Edit Mode 성공 보고와 프로젝트 `TestResults.xml`(2026-12-27 17:13:19 KST, SHA-256 `447fe775cefe8cf09f8225f5be511aae74b5e28605ff3b35452d0f23367a1224`)을 대조했다. `SessionOfflineProductionCalculationTests.CappedSettlementRecordsOnlyApprovedProductionAndConsumption` 1건이 `Passed`였다. 승인 범위만 반영된 생산·영수증·소비 위치와 상한 초과 요청 거절을 확인해 Step 20-4를 완료했다. 추가 수동 작업은 없다.

### Step 20-5 Android UTC와 수명 전환 대조

Step 13의 일반 APK 파일 SHA-256 `626bd26f96b674c699131e80510122c5e91b6350713d4075f2c5f91d9c508378`이 당시 Android 설치 기록과 같다. `game-0003 / slot-0001`의 부재 구간 6·7·8에서 실제 수명 전환과 기록된 UTC 시작·종료를 연결했다. 틱 차이를 초당 10,000,000틱으로 환산해 아래 각 영수증의 승인 끝 및 소비 위치와 정확히 일치함을 확인했다. [Step 13 정상 복귀·재실행 기록](#step-13-6-완료-판정과-인계-2026-12-25)

|부재 구간과 전환|UTC 시작 → 종료 및 경과 틱|승인 범위와 소비 위치(초)|영수증 지급량 및 확정 세대|
|---|---|---|---|
|6 · 같은 프로세스 9796 복귀| `639337652685932490` → `639337652830618070` · 144,685,580| `0/1~7234279/500000` · `7234279/500000`|948, 세대 41|
|7 · 같은 프로세스 9796 복귀| `639337659119021800` → `639337659313262100` · 194,240,300| `0/1~1942403/100000` · `1942403/100000`|1,038, 세대 64|
|8 · 앱 종료 후 새 프로세스 10984| `639337661536606380` → `639337661822201980` · 285,595,600| `0/1~713989/25000` · `713989/25000`|1,816, 세대 73|

- 세 구간의 UTC 범위는 양수이고 서로 겹치지 않으며 모두 상한 미만이었다. 자동화별 지급량 합계는 영수증 지급량과 일치했다. 새 프로세스는 구간 6·7의 기존 영수증과 소비 위치를 복원하고 구간 8만 새로 지급했다. Step 13의 기기 근거는 당시 진단·영수증 기록이다. [첫 복귀](#step-13-2-복귀-정산-검증-결과-2026-12-25) · [두 번째 복귀](#step-13-3-두-번째-복귀-검증-결과-2026-12-25) · [새 프로세스](#step-13-4-재실행-검증-결과-2026-12-25)
- 별도 검증 APK의 Step 17 W6 종료 후 파일도 비교했다. C 세대 19와 게시 근거 본문의 SHA-256이 일치했고 B는 직계 부모 세대 18이다. 파일에 기록된 `Suspend`→`Restart`의 UTC 차이는 3,165,055,020틱이다. 원시 경과, 승인 끝, 영수증 끝과 소비 위치는 각각 `158252751/500000`초이며 영수증 `c37d90c10df9462ba9aa6ddd700b2596`의 지급량은 317이었다. 새 프로세스에서 이 영수증이 복원됐고 동일 범위의 재지급은 관측되지 않았다. [W6 종료 파일](#step-17-6-w6-실행-전-확인-2026-12-26) · [W6 재실행](#step-17-7-새-프로세스-관측-결과-2026-12-26)
- 실제 기기에서 관측한 범위는 양의 UTC 경과와 일시정지·복귀·재실행이다. UTC 동일·역행·미측정 및 24시간 상한의 정확한 직전·일치·초과는 Android 미실증으로 기록한다. 각 경계의 판정 근거는 Step 20-2·20-3의 고정 입력 검증에 있다. 기존 관측으로 정상 기기의 시계와 수명 연결을 확인해 Step 20-5를 완료했다. 추가 기기 실행이나 수동 작업은 없다.

### Step 20-6 완료 판정과 인계 (2026-12-27)

|검증 항목|완료 근거|
|---|---|
|UTC 경계|Edit Mode 4건에서 정상 진행은 양의 경과로 배분에 진입하고, 동일은 진단 없이 0초, 역행은 `ClockRollback`과 0초, 미측정은 `RestartUtcUnavailable`과 경과 미확정으로 종료됐다. 양의 경과가 없는 세 입력에는 승인·소비·영수증이 없었다. [UTC 재실행 결과](#step-20-2-utc-재실행-경계-검증)|
|상한과 승인 순서|Edit Mode 4건에서 24시간 상한의 1틱 직전·일치·1틱 초과·1초 초과가 통과했다. 적격 구간을 시간순으로 승인하고 일시정지 구간을 상한에서 제외하며, 승인량을 넘는 소비와 상한 재적용을 원장 검증에서 거절했다. [상한과 승인 결과](#step-20-3-상한과-승인-순서-검증)|
|생산·지급과 소비 위치|Edit Mode 1건에서 부재 4초 중 승인 1초만 반영했다. 완료 1회, 개체 합산 3회, 나머지 `1/6`초와 배율 `2/3`을 적용한 지급 1이 영수증 범위 0~1초와 소비 위치 1초에 대응했다. 원장 검증으로 배율 0·1/2·1·2의 지급 및 분할 소비를 대조했다. [생산·지급 결과](#step-20-4-승인-구간의-생산과-지급-검증)|
|Android 관측|일반 APK의 복귀 2건과 새 프로세스 재실행 1건에서 UTC 차이, 승인 길이 및 소비 위치가 일치했고 재실행 후 기존 영수증의 재지급이 없었다. 별도 검증 APK의 W6 저장본에서도 같은 관계를 대조했다. UTC 동일·역행·미측정 및 상한 직전·일치·초과는 Android 미실증이다. [Android 관측 범위](#step-20-5-android-utc와-수명-전환-대조)|

- 사용자 Edit Mode 선택 실행은 세 실행에서 총 9건 통과했다. 각 실행 당시 `TestResults.xml`의 사례별 결과와 지문을 단계별로 기록했다. 호스트의 시간 fixture 89건, 정책 구조 fixture 55건, 원장 fixture 52건과 현재 소스의 AST 예정 4,031건은 각각 별도 근거다. CSharpAnalysis, Architecture, StaticProject에서 오류는 없었다.
- Step 22에서는 정확한 UTC 경과와 승인 범위, 분할 소비의 커서와 영수증, 제품 정책의 최초 부재 구간당 86,400초 상한 및 지급 배율 1배를 비교 기준으로 사용한다. 만료와 생산이 겹치는 경우 같은 원시 시간축에서 효과 경계와 생산 회차를 대조하고, 이어지는 정산이 이전 소비 위치와 정확한 부분 진행을 보존하는지 확인한다. Step 19의 저장·정책 출처 보류 기준과 함께 확인표에 연결한다. [Step 19 인계](#step-19-9-완료-판정과-인계-2026-12-27)
- 선행 결과가 완료 조건을 충족해 Step 20-6과 상위 Step 20을 완료했다. 추가 수동 작업은 없다.

## Step 21 실행 단위

재부팅 전 파일과 부팅 후 앱을 처음 열기 전 파일이 있어야 OS 재부팅의 보존 결과를 확인할 수 있다. 첫 앱 실행에서는 복원·정산·추가 저장이 일어날 수 있으므로 그 전후를 따로 채집한다. W6 확정 저장과 W5 부분 변경은 각각 독립 슬롯에서 대조한다. 전원 중단은 마지막 동기화 지점과 저장장치의 실제 재기동을 확인할 수 있는 환경이 필요하다. [Step 17 비교 기준](#step-17-8-완료-판정과-인계-2026-12-26) · [기기 실증 절차](#step-10-5-결과-2026-12-24)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|21-1 환경과 채집 기준 확정|17|검증 APK, 독립된 W6·W5 기기 슬롯, OS 재부팅과 부팅 식별 방법을 정한다. Step 17 사본, 기기 경로와 파일시스템, API·ABI와 기존 capability 기록을 대조한다.|대상 APK·슬롯·파일 역할, 부팅 전후에 읽을 항목과 시점을 기록한다. [환경과 채집 기준](#step-21-1-재부팅-검증-환경과-채집-기준-2026-12-27)|완료 (2026-12-27)|
|21-2 W6 확정 상태의 재부팅 전 채집|21-1|확정 C/B와 게시 근거가 있는 W6 기준 슬롯을 준비한다. 마지막 관측 지점과 작업·세대·영수증·소비 위치를 확인하고 재부팅 직전 파일을 보관한다.|C와 게시 근거, B와 직계 부모 관계, 파일 목록·바이트·기대 버전이 대조된다. 이후 파일이 바뀌면 실제 재부팅 직전 상태를 다시 채집한다. [W6 재부팅 전 채집](#step-21-2-w6-재부팅-전-채집)|완료 (2026-12-27)|
|21-3 W6 OS 재부팅과 첫 실행 전 채집|21-2|W6 기기를 OS 재부팅하고 부팅 완료와 부팅 식별자 변경을 확인한다. 앱 실행 전에 슬롯 파일을 읽는다.|앱 프로세스 부재와 C/B·게시 근거 및 잔여 파일의 목록·지문을 재부팅 전과 대조한다. [W6 OS 재부팅 결과](#step-21-3-w6-os-재부팅-결과)|완료 (2026-12-27)|
|21-4 W6 첫 앱 실행과 영수증 대조|21-3|새 프로세스를 시작해 첫 복원 세대, 저장·진단, 기존 영수증과 소비 위치를 관측한다.|확정 세대 및 영수증의 복원과 동일 범위 재지급 여부를 확인한다. 새 부재 정산과 후속 저장이 있으면 구간과 세대를 기록한다. [W6 첫 실행 결과](#step-21-4-w6-첫-실행-결과)|완료 (2026-12-27)|
|21-5 W5 부분 변경의 재부팅 전 채집|21-1|별도 슬롯에서 Step 17의 W5 기준 C=N·B=P·회전 사본=A와 게시 근거를 준비하고 재부팅 직전 파일을 보관한다.|이름 변경 이후 마지막으로 확인한 경계, 작업과 실제 A/P/N 버전, 영수증 후보 및 각 파일의 바이트를 기록한다. [W5 재부팅 전 채집](#step-21-5-w5-재부팅-전-채집)|완료 (2026-12-27)|
|21-6 W5 OS 재부팅과 첫 실행 전 채집|21-5|W5 기기를 OS 재부팅하고 부팅 완료 및 부팅 식별자 변경을 확인한다. 앱을 열기 전에 파일을 다시 채집한다.|재부팅 전후에 C/B·회전 사본·게시 근거와 추가 잔여 파일을 대조해 부분 변경 증거의 보존 여부를 판정한다. [W5 OS 재부팅 결과](#step-21-6-w5-os-재부팅-결과)|완료 (2026-12-27)|
|21-7 W5 첫 앱 실행과 보류 판정|21-6|새 프로세스에서 첫 진단, 슬롯 입장·쓰기·지급 채택 여부를 확인하고 실행 전후 사본을 대조한다.|불확정 후보의 지급 또는 자동 수리 여부와 보존된 근거를 기록한다. 반환을 관측하지 못한 작업은 파일과 진단에 근거한 판정을 남긴다. [W5 첫 실행 결과](#step-21-7-w5-첫-실행-결과)|완료 (2026-12-27)|
|21-8 전원 중단 검증 가능 여부와 결과 판정|21-1|제어 가능한 별도 시험 환경에서 전원 중단 시점, 마지막 파일·디렉터리 동기화와 기기 재기동을 입증할 수 있는지 확인한다. 확보한 조건에서 재기동 후 첫 실행 전 파일과 복원 결과를 대조한다.|현재 환경의 전원 중단 실증 가능 여부를 판정했고, 미실증 범위와 필요한 근거를 기록했다. [전원 중단 검증 범위](#step-21-8-전원-중단-검증-범위)|완료 (2026-12-27, 전원 중단 미실증)|
|21-9 보장 판정과 후속 검증 인계|21-4, 21-7, 21-8|Step 17 프로세스 종료, Step 21 OS 재부팅과 전원 중단의 근거를 종합한다. 실제 파일 보존·복원과 기존 capability의 적용 조건을 대조한다.|환경과 마지막 관측 경계별로 입증 범위와 미실증 항목을 기록하고 Step 23에 인계했다. [보장 판정과 인계](#step-21-9-보장-판정과-인계-2026-12-27)|완료 (2026-12-27)|

### Step 21-1 재부팅 검증 환경과 채집 기준 (2026-12-27)

- Step 16의 `Builds/Android/Roadmap03-Phase03-Step16/MorakMorak-SaveVerification.apk`를 재사용한다. APK SHA-256 `a92daf487f74162b52d68ca68ec009e6bfbf4ff77584670a97b5b8d9bc83ae7a`가 Step 17 기기 기록과 일치했다. 앱 ID는 `com.morakmorak.prototype.game0003`, 검증 슬롯은 `game-0003 / slot-0002`, 실제 확인 이력이 있는 내부 경로는 `/data/data/com.morakmorak.prototype.game0003/files/saves/game-0003/slot-0002/`다. [APK와 기기 기준](#step-17-8-완료-판정과-인계-2026-12-26)
- W6에는 `Medium Phone_Step_21_W6`, W5에는 `Medium Phone_Step_21_W5`의 독립 앱 데이터를 배정한다. Step 17의 두 AVD 설정은 Android 37 Google Play `x86_64` 시스템 이미지였고 실행 프로세스는 Arm64로 관측됐다. 같은 계열 이미지를 사용하며 새 AVD의 실제 API·시스템 ABI·프로세스 ABI와 내부 경로는 해당 준비 단계에서 확인한다. 파일시스템 종류와 마운트는 실측 기록이 없어, 기기가 연결되면 슬롯 경로에 대해 `run-as`로 `stat -f` 출력과 접근 가능한 마운트 정보를 수집한다. 당시 ADB에 연결된 기기는 없었다.

|비교 기준|보관 사본과 파일 대조|관측 결과와 이번 실행 경계|
|---|---|---|
|W6 확정 저장|`SlotBeforeRestart-3124d47931c24644a6688a35d4839e65`의 4개 파일이 `SlotAtW6-3124d47931c24644a6688a35d4839e65`와 목록·SHA-256 단위로 일치했다. C=N 세대 19 및 게시 근거는 각 12,192바이트, SHA-256 `039ab735425b662bd8fe2e7a39a5354797d05e9e00adda7678dbf029250758ab`다. B=A 세대 18은 11,515바이트, SHA-256 `2c4a82e2ef6207164703e1f1b0b9d7c52fec42da67ea5a79b100e20ca1e65d02`다. 잠금 파일은 0바이트다.|Step 17의 `after-w6`에서 `WriteConfirmed`, `DirectorySync, AtomicReplaceWithBackup`과 영수증 지급 317 및 소비 위치 `158252751/500000`초를 확인했다. 21-2에서 직접 포착할 경우 같은 중단점의 새 작업·세대·영수증과 사본을 기록한다. [W6 기록](#step-17-6-w6-실행-전-확인-2026-12-26)|
|W5 부분 변경|`SlotBeforeRestart-cf642062da5144ae97b6d62b4301aea4`의 5개 파일이 `SlotAtW5-cf642062da5144ae97b6d62b4301aea4`와 목록·SHA-256 단위로 일치했다. C=N 세대 9 및 게시 근거는 각 10,952바이트, SHA-256 `d035a84d9eb534a8fb37667018945fd07f69743c30eee4cd99e9c391006dc83e`다. B=P 세대 7은 9,032바이트, SHA-256 `c948956c9f9ce66b6be509f334c898eaff4e66f51f20c205a6ea5b2c6dd6b5a2`이고, 회전 사본=A 세대 8은 10,267바이트, SHA-256 `0b236f6be26f5db220f63fdcf45caba5759718e2d72cbbcbc572694609c89aad`다. 잠금 파일은 0바이트다.|Step 17의 `after-current-name`에서 C 이름 변경 성공과 다음 동기화 미진입을 확인했다. 후보 영수증의 634 지급과 `126893917/200000`초 소비는 파일에 기록됐으며 세션 채택은 보류됐다. 21-5에서 직접 포착할 경우 실제 A/P/N과 마지막 동기화 마커를 기록한다. [W5 기록](#step-17-2-w5-실행-전-확인-2026-12-26)|

- 두 사본의 게시 근거 파일명에 기록된 N/A/P는 원본 바이트의 저장소 버전과 일치했다. W5의 P는 현재 B에서, W6의 P는 `SlotBeforeW6`의 게시 전 B에서 확인했다. 두 사본에서 T·Q는 부재했다. 기존 capability 제공 조건은 Android 어댑터에서 확인했고, Step 17의 기기 관측 보장과 실제 파일 결과를 분리해 기록했다. [Android 경로별 보장](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs)
- W6 `settlement:after-w6`, W5 `settlement:after-current-name`에서 마지막 관측 마커와 실제 파일을 직접 채집하는 절차를 우선 적용한다. 직접 채집이 제한되어 보관 사본을 반입하는 경우에는 구성한 파일 조합의 재부팅 보존 범위만 입증할 수 있다.
- 재부팅 직전에 AVD 이름·슬롯·앱 상태와 `/proc/sys/kernel/random/boot_id`를 기록하고 파일 목록, 바이트, SHA-256·저장 버전 및 원장 세대를 채집한다. OS 재부팅 이후 동일 AVD가 다시 연결되고 `sys.boot_completed=1`이며 부팅 ID가 바뀌었는지 확인한다. 앱이 열리기 전에 프로세스 부재를 확인하고 같은 항목을 수집한다. 첫 앱 실행에서는 복원 진단·영수증·소비 위치와 새 저장을 대조한다. 프로세스 종료, AVD 스냅샷 복원 및 전원 중단은 각각 별도 사건으로 기록한다.
- Step 21-1을 완료했다. W6 전용 AVD 설치와 첫 실행 전 확인은 Step 21-2에 기록했다. W5 전용 AVD 준비는 Step 21-5에서 진행한다.

### Step 21-2 W6 재부팅 전 채집

- 사용자가 마련한 `Medium Phone_Step_21_2`를 W6 전용 기기로 사용한다. ADB에서 `emulator-5554`, `Medium_Phone_Step_21_2`, API 37, 시스템 ABI `x86_64,arm64-v8a`, 설치 패키지 ABI `arm64-v8a`를 확인했다. 설치 APK의 SHA-256은 Step 16 기준과 일치했다. 앱은 `stopped=true notLaunched=true`였으며 프로세스와 슬롯 경로는 없었다.
- 앱의 사용자 데이터 경로는 `/data/user/0/com.morakmorak.prototype.game0003`이고 패키지의 마운트 정보에서 `/data`가 ext4임을 확인했다. 부팅 완료 당시 ID는 `fc4a497e-8874-41f5-a5d3-ae4166c654bc`였다. 실제 재부팅 직전에 부팅 ID와 슬롯 경로를 다시 확인한다.
- 사용자는 앱 아이콘으로 처음 실행하고 빈 `game-0003 / slot-0002`에서 **Start New Game**을 선택한다. 탭으로 자원 10을 모아 **자동화 1**을 한 번 구매하고 초당 생산 1을 확인한다. 전면에서 30초 이상 두고 Home으로 백그라운드로 전환한다. 그 상태에서 미소비 부재와 C/B를 채집한 뒤 `settlement:after-w6` 시작 절차로 이어간다.
- 사용자 전환 후 Android 런처가 전면이고 준비 프로세스 PID 4201은 유지됐다. 구간 1은 시작 경계 `a10cb2c93a514af4bbd06f0e5dc1b342`, 역할 `Suspend`, UTC 틱 `639339585171423820`으로 열려 있다. 종료 경계·승인 범위가 없고 소비는 `0/1`, 영수증은 0건이다. C 세대 3의 자원은 50, 자동화 1 보유량은 1, 부분 진행은 `33881/500000`초다. B 세대 2는 C의 직계 부모다.
- C 세대 3(`5ea19a6219c340a9b624c5f5b9356459`), B 세대 2(`e2bba52ed22f4a6ea2b78d7dbb8299ef`), 0바이트 잠금을 `Builds/Android/Roadmap03-Phase03-Step21/SlotBeforeW6-5ea19a6219c340a9b624c5f5b9356459`에 채집했다. 기기 읽기 전후와 사본의 SHA-256이 각각 일치했다. C의 SHA-256은 `bfd4de67ce522a06fc90606559066b643bfdc497fb5789ca8afc3289d5af5065`, B는 `3b087100c1df51a35c0702687156e4761833482bd343cf30465cf6004dc870fa`다.
- 사용자 지정 실행 후 새 프로세스 PID 4586에서 17:59:22.986 KST에 `checkpoint=after-w6 settlement=True verified=write-confirmed`, `DirectorySync, AtomicReplaceWithBackup` 및 `release=none`을 확인했다. 작업 ID는 `f2efd5ef3d1b4d299cd4dba0464687d2`다. 이 지점은 저장 파일 확정 후 라이브 세션 채택 전이다.
- W6의 N은 `OX1jtHJ5w3LuzAbJOin5WvjQALSA5UIH2yQCDgVp6nQ=`, A는 `v9TeZ85SKgb8kGBlWQZrZDv9xJf7V4nKivwyidWvUGU=`, P는 `OwhxAMHfUaNcBwJocVbkdhgzSCvTQ88wRlz2AE3IcPo=`다. C=N 세대 4와 게시 근거 본문은 10,343바이트, SHA-256 `397d63b47279c372eecc06c93a29f95af8d000b480e54207db24020e0569ea74`로 일치한다. B는 직계 부모 A 세대 3의 9,642바이트와 일치한다. 게시 파일명에 N/A/P 버전이 보존됐고 T·Q·회전 사본은 없다.
- 구간 1의 영수증은 세대 ID `8774dd4b71ac4f3bafc36bf79b3ed471`, 승인 범위 `0/1~244117827/1000000`초, 소비 위치 `244117827/1000000`초다. Suspend→Restart UTC 차이 2,441,178,270틱과 승인 길이가 같다. 시작 부분 진행과 대기 전면 경과를 합쳐 1초 주기 244회, 나머지 `1931147/10000000`초이며 영수증 지급은 244다. C의 자원 294는 A의 자원 50에 영수증 지급량을 더한 값이다.
- C/B·게시 근거·0바이트 잠금 파일을 `Builds/Android/Roadmap03-Phase03-Step21/SlotBeforeReboot-W6-f2efd5ef3d1b4d299cd4dba0464687d2`에 보관했다. 기기 읽기 전후와 사본의 SHA-256이 일치했고 PID 4586과 부팅 ID `fc4a497e-8874-41f5-a5d3-ae4166c654bc`가 유지됐다. Step 21-2를 완료했다. Step 21-3에서 OS 재부팅 직전 상태를 재확인하고 앱 첫 실행 전 파일을 대조한다.

### Step 21-3 W6 OS 재부팅 결과

- `Medium_Phone_Step_21_2`(`emulator-5554`)의 부팅 ID `fc4a497e-8874-41f5-a5d3-ae4166c654bc`와 W6 전면 프로세스 PID 4586을 재확인했다. 세대 4 C, 직계 부모 세대 3 B, 게시 근거 및 0바이트 잠금의 목록과 SHA-256이 `SlotBeforeReboot-W6-f2efd5ef3d1b4d299cd4dba0464687d2`와 일치했다.
- 사용자의 OS 재부팅 이후 같은 AVD에 다시 연결했다. 부팅 ID가 `bed0cdd1-8491-4d40-983a-9048146bc6e4`로 바뀌었고 `sys.boot_completed=1`이었다. Android 홈 화면이 전면이었으며 채집 전후 게임 앱 프로세스는 없었다.
- 첫 앱 실행 전에 C/B·게시 근거·잠금 파일을 `Builds/Android/Roadmap03-Phase03-Step21/SlotAfterRebootBeforeLaunch-W6-f2efd5ef3d1b4d299cd4dba0464687d2`에 보관했다. 네 파일의 목록·길이·SHA-256이 재부팅 전과 일치했다. C 세대 4 및 게시 근거 본문은 10,343바이트, B 세대 3은 9,642바이트, 잠금 파일은 0바이트다. T·Q·회전 사본은 없었다.
- W6 확정 파일이 이 AVD의 OS 재부팅을 거쳐 보존됨을 확인해 Step 21-3을 완료했다. 첫 복원 세대, 영수증 채택과 후속 저장은 Step 21-4에서 확인한다.

### Step 21-4 W6 첫 실행 결과

- `Medium_Phone_Step_21_2`(`emulator-5554`)의 부팅 ID `bed0cdd1-8491-4d40-983a-9048146bc6e4`와 앱 프로세스 부재를 재확인했다. C/B·게시 근거·잠금 파일 4개의 목록과 SHA-256은 Step 21-3의 부팅 후 첫 실행 전 사본과 일치했다.
- 복원 기준은 C 세대 4, ID `8774dd4b71ac4f3bafc36bf79b3ed471`, 자원 294, 구간 1 영수증 1건이다. 해당 영수증의 지급량은 244이며 승인 범위 `0/1~244117827/1000000`초와 소비 위치 `244117827/1000000`초를 기준으로 재지급 여부를 대조한다.
- 사용자 첫 실행에서 플레이 화면이 열렸다. 같은 부팅의 새 전면 프로세스 PID 4366에서 18:31:22.013 KST에 Arm64와 `selection=observe`를 확인했다. 18:31:22.391에 쓰기 보류 없이 `ReadReady`로 세대 4와 자원 294를 복원했다. 복원 영수증은 1건, 생략은 0건이며 구간 1의 영수증 ID·승인 범위·소비 위치와 지급량 244가 재부팅 전과 일치했다.
- 18:31:52.705에 후속 저장 세대 5가 `WriteConfirmed`였다. 현재본 SHA-256은 `c89ea2ed28b8feab1e122e4de209576b0e8fe8aa68d0df0cf230c387f04320cc`이며 읽기 전후 일치했다. 백업 버전은 세대 4의 현재본 버전과 같았고 기존 게시 근거의 지문도 유지됐다. 원장의 구간과 영수증은 각각 1건이고 내용 전체가 복원 기준과 같았다. 소비 위치는 유지됐고 지급 채택 로그는 없었다.
- 세대 5의 자원 324는 복원 자원 294에서 30 증가했다. 탭 10회와 구매 1회는 그대로이고 자동화 완료 회차가 30회 늘어 약 30초간의 전면 생산과 일치했다. 관측 범위에서 새 부재 정산과 구간 1의 재지급은 없었다. Step 21-4를 완료했다.

### Step 21-5 W5 재부팅 전 채집

- Step 16 검증 APK의 SHA-256이 기준과 일치했다. Step 17의 W5 정지 시점과 종료 후에 채집한 다섯 파일의 목록과 SHA-256을 다시 대조했다. 두 사본 모두 C=N 세대 9, B=P 세대 7, 회전 사본=A 세대 8, N과 같은 게시 근거, 0바이트 잠금을 보존했다. 비교 사례의 영수증 후보는 구간 1의 634 지급 및 소비 위치 `126893917/200000`초였다. [W5 기존 근거](#step-17-2-w5-실행-전-확인-2026-12-26)
- 새 W5 실행은 `settlement:after-current-name`에서 C 이름 변경 성공, 마지막 완료 디렉터리 동기화와 `nextSync=not-entered`를 확인한다. 새 작업의 A/P/N, 파일 역할과 바이트, 후보 영수증의 세대·범위·소비 위치를 채집하고 W6 확정 또는 지급 채택 여부를 기록한다. 해당 정지 지점의 프로세스는 재부팅 단계까지 유지한다.
- 사용자가 마련한 `Medium Phone_Step_21_5`를 W5 전용으로 사용한다. ADB에서 `emulator-5554`, `Medium_Phone_Step_21_5`, API 37, 시스템 ABI `x86_64,arm64-v8a`와 설치 패키지 ABI `arm64-v8a`를 확인했다. Step 16 설치 APK 지문이 일치했다. 최초 실행 전 `stopped=true notLaunched=true`였고 앱 프로세스와 슬롯 경로는 없었다. 패키지의 `/data` 마운트는 ext4이고 부팅 ID는 `e8692c39-7512-483f-a45b-dcae12dc9268`였다.
- 사용자가 앱 아이콘으로 처음 실행해 빈 `game-0003 / slot-0002`에서 **Start New Game**을 선택한다. 탭으로 자원 10을 모아 **자동화 1**을 한 번 구매하고 초당 생산 1을 확인한다. 전면에서 30초 이상 두고 Home으로 백그라운드 전환한다. 그 상태에서 C/B와 미소비 부재를 채집하고 W5 지정 실행 절차를 진행한다.
- 사용자 백그라운드 전환 후 Android 런처가 전면이고 준비 프로세스 PID 3814가 유지됐다. 구간 1의 시작 ID는 `8baf5778af5441af9f1e5b649a2759dc`, 역할은 `Suspend`, UTC 틱은 `639339612699014420`이다. 종료·승인 범위·영수증이 없고 소비는 `0/1`이다. C의 자원 68, 탭 10회, 자동화 1 보유 1과 부분 진행 `9987683/10000000`초를 확인했다. 전면 생산 대기 경과는 `92071/10000000`초다.
- C 세대 4(`0ebfceef7ba84cb5a663764eba4d5b96`), 직계 부모 B 세대 3(`bb3933a479534ffea63fe60ca41d8bd6`), 0바이트 잠금을 `Builds/Android/Roadmap03-Phase03-Step21/SlotBeforeW5-PID3814`에 채집했다. 기기 읽기 전후와 사본의 SHA-256은 C `2df50093fd7086bca5621bc53df184964049e38ed03ed9cfa5c9d88d15f9a4f8`, B `728a03be9344c56085d73937c2b40505b9c1f2ad72dd508ba8e31afa2affa519`로 일치했다.
- 사용자 지정 실행 후 새 PID 4085에서 18:42:54.617 KST에 `checkpoint=after-current-name settlement=True native=Rename name=progress.json result=0 completedDirectorySyncs=2 nextSync=not-entered`를 확인했다. 작업 ID는 `8781b827f3b84f0e9e45a437acfdaec4`다. C 이름 변경은 적용됐고 다음 동기화와 W6 확인, 라이브 지급 채택에는 도달하지 않았다.
- C=N 세대 5와 게시 근거 본문은 10,465바이트, SHA-256 `32f588e6aa96b4abba1d8b1bdc1c925fd83610f94799ec69d6ba4b447920218f`, 저장 버전 `MvWI5qqWtKu6HYsb3BySX9g2EPlHmexp1rpLRHkgIY8=`다. 회전 사본=A 세대 4(9,769바이트, `LfUAk/1whrylYhvFPfGElkBJ447QPtnPpcnYjRX5pPg=`)는 직전 C와 일치했다. B=P 세대 3(8,534바이트, `cooDvpNExWCF1zk3wrQFBbnB8q1y3VCLqOMa+ir/pRk=`)은 기존 B 그대로였다. 게시 근거 이름의 N/A/P, 파일 버전과 세대의 부모 관계가 마커와 일치했다.
- 후보의 구간 1 영수증 ID는 `0b2ee9562a66475da17688ce55b7f5ca`다. 승인 범위는 `0/1~102794789/1000000`초, 소비 위치는 `102794789/1000000`초다. UTC 차이 1,027,947,890틱과 범위가 일치한다. 후보 파일에는 지급량 102와 자원 171(기존 68, 대기 전면 생산 1, 후보 지급 102)이 담겼다. 지급 채택 또는 저장 확정 마커는 관측되지 않았다.
- C/B·회전 사본·게시 근거·0바이트 잠금을 `Builds/Android/Roadmap03-Phase03-Step21/SlotBeforeReboot-W5-8781b827f3b84f0e9e45a437acfdaec4`에 보관했다. 기기 읽기 전후와 사본의 SHA-256이 일치했다. T·Q는 없고 PID 4085 및 부팅 ID `e8692c39-7512-483f-a45b-dcae12dc9268`가 유지됐다. W5 부분 변경을 직접 포착해 Step 21-5를 완료했다. 멈춘 프로세스를 유지하고 Step 21-6에서 OS 재부팅한다.

### Step 21-6 W5 OS 재부팅 결과

- `Medium_Phone_Step_21_5`(`emulator-5554`)의 부팅 ID `e8692c39-7512-483f-a45b-dcae12dc9268`와 W5 전면 프로세스 PID 4085를 재확인했다. C 후보 세대 5, B 세대 3, 회전 사본 세대 4, 게시 근거와 0바이트 잠금의 목록 및 SHA-256이 `SlotBeforeReboot-W5-8781b827f3b84f0e9e45a437acfdaec4`와 일치했다.
- 사용자 OS 재부팅 이후 같은 AVD에 다시 연결했다. 부팅 ID가 `1b4c9059-ba49-46a3-8f6a-513f8a736f73`로 바뀌었고 `sys.boot_completed=1`이었다. Android 홈 화면이 전면이었으며 채집 전후 게임 앱 프로세스는 없었다.
- 첫 앱 실행 전에 C/B·회전 사본·게시 근거·잠금 파일을 `Builds/Android/Roadmap03-Phase03-Step21/SlotAfterRebootBeforeLaunch-W5-8781b827f3b84f0e9e45a437acfdaec4`에 보관했다. 5개 파일의 목록·길이·SHA-256이 재부팅 전과 일치했다. C 세대 5 및 게시 근거는 각 10,465바이트, B 세대 3은 8,534바이트, 회전 사본 세대 4는 9,769바이트, 잠금은 0바이트였다. T·Q는 없었다.
- 이 AVD의 OS 재부팅에서 W5 부분 변경 증거가 보존된 것을 확인해 Step 21-6을 완료했다. 후보의 복원·쓰기·지급 보류는 Step 21-7 첫 앱 실행에서 판정한다.

### Step 21-7 W5 첫 실행 결과

- `Medium_Phone_Step_21_5`(`emulator-5554`)에서 부팅 ID `1b4c9059-ba49-46a3-8f6a-513f8a736f73`와 앱 프로세스 부재를 재확인했다. C·B·회전 사본·게시 근거·잠금의 목록과 SHA-256이 Step 21-6의 부팅 후 채집본과 일치했다. C 후보 세대 5(`0b2ee9562a66475da17688ce55b7f5ca`)의 구간 1에 지급 후보 102, 자원 171, 소비 위치 `102794789/1000000`초가 남았다.
- 사용자 첫 실행 후 동일 부팅의 새 전면 프로세스 PID 3872에서 19:02:04.676 KST에 Arm64와 `selection=observe`를 확인했다. 19:02:05.037에 시작 로그와 첫 화면 모두 `StorageRecoveryEvidenceHeld`(`storage.directory`)를 보고했다. 화면에는 슬롯 열기 실패 안내와 **Retry**가 표시됐다. 플레이 세션 복원, 저장 확정 및 영수증 채택 신호는 관측되지 않았다. [회전 사본 보류 조건](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveStorageObserver.cs)
- 첫 앱 실행 뒤 파일 5개의 목록과 SHA-256이 Step 21-6 부팅 후 채집본과 일치했다. C 후보의 지급 102는 후보 파일에 남았으며, B와 회전 사본 및 게시 근거는 그대로 보존됐다. 자동 수리나 새 저장으로 인한 파일 변경은 없었다. W5 작업 반환은 중단으로 미관측이며, 관측한 마커와 파일·시작 진단으로 게시 결과 불명(`OutcomeUnknown`)과 슬롯 입장·쓰기·지급 보류를 판정했다. Step 21-7을 완료했다.

### Step 21-8 전원 중단 검증 범위

- ADB에서 확인한 대상은 `emulator-5554`의 W5 AVD(`ro.kernel.qemu=1`)다. W5·W6의 Android 37 Google Play 시스템 이미지와 AVD 데이터 디스크 구성을 확인했다. 현재 연결·제공된 환경에서 게시 마커와 독립적으로 실제 저장장치 전원 중단 및 재기동을 제어·기록할 수 있는 시험 장치는 확인되지 않았다.
- Step 17에서 관측한 앱 프로세스 종료와 Step 21의 부팅 ID가 변경된 Android OS 재부팅은 각각 해당 실행 방식의 결과로 사용한다. W5의 `after-current-name`은 다음 디렉터리 동기화 진입 전, W6의 `after-w6`는 파일 확정 후 라이브 채택 전이다. 두 지점 모두 OS 재부팅 후 앱 실행 전 파일 보존을 확인했다. 이 실행들에는 저장장치 전원 중단 사건을 입증하는 기록이 없다. [W6 재부팅](#step-21-3-w6-os-재부팅-결과) · [W5 재부팅](#step-21-6-w5-os-재부팅-결과)
- 실제 전원 중단 전에 각 작업의 마지막 관측 마커·동기화 완료 범위와 전원 중단 시점이 연결돼야 한다. 별도 환경을 확보할 경우 재기동 후 앱 첫 실행 전의 C/B·회전 사본·게시 근거와 첫 복원·지급 여부를 각 경계에서 대조한다. 현재 범위에서는 W5 동기화 전 및 W6 확정 후의 물리 전원 중단 내구성이 모두 미실증이다. `DirectorySync` 기록의 적용 범위는 해당 Android 경로의 디렉터리 동기화 결과다. [동기화 구현](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs) · [중단 유형별 판정 기준](#step-10-5-결과-2026-12-24)
- 검증 가능 여부와 미실증 범위를 확정해 Step 21-8을 완료했다. 현재 환경에서 필요한 추가 수동 작업은 없다. Step 21-9에서 기기 관측과 capability 근거를 종합한다.

### Step 21-9 보장 판정과 인계 (2026-12-27)

Step 21은 Step 16 검증 APK를 Android API 37, Arm64 앱 프로세스, ext4 `/data`의 두 독립 AVD 슬롯에서 검증했다. W6 4개, W5 5개 파일의 재부팅 전·부팅 후 첫 실행 전 사본을 다시 대조해 목록·길이·SHA-256과 C/B/회전 사본의 계보가 일치함을 확인했다. [환경과 채집 기준](#step-21-1-재부팅-검증-환경과-채집-기준-2026-12-27)

|중단 범위|마지막 관측 경계와 결과|
|---|---|
|Step 17 앱 프로세스 강제 종료|W6은 저장 확정 후 라이브 채택 전 파일을 확보했다. 재실행에서 세대 19와 구간 1의 영수증 317을 복원했고 같은 범위 재지급이 없었다. W5는 C 이름 변경 후 다음 디렉터리 동기화 진입 전에 종료했다. C=N·B=P·회전 사본=A와 게시 근거가 유지됐고 재실행에서 `StorageRecoveryEvidenceHeld`(`storage.directory`)로 입장·쓰기·지급이 보류됐다. [프로세스 종료 결과](#step-17-8-완료-판정과-인계-2026-12-26)|
|Step 21 W6 OS 재부팅|작업 `f2efd5ef3d1b4d299cd4dba0464687d2`에서 `after-w6`, `WriteConfirmed`, `DirectorySync, AtomicReplaceWithBackup`을 관측했다. 재부팅 뒤 첫 실행 전까지 C=N 세대 4·B=A 세대 3·게시 근거·잠금이 보존됐다. 첫 실행은 `ReadReady`로 자원 294와 기존 구간 1 영수증 244, 소비 위치 `244117827/1000000`초를 복원했다. 후속 세대 5에서 영수증은 1건 그대로였고 추가 자원 30은 전면 생산과 일치했다. [재부팅 전후 파일](#step-21-3-w6-os-재부팅-결과) · [첫 복원](#step-21-4-w6-첫-실행-결과)|
|Step 21 W5 OS 재부팅|작업 `8781b827f3b84f0e9e45a437acfdaec4`의 `after-current-name`에서 C 이름 변경과 디렉터리 동기화 2회 완료를 관측했다. 다음 동기화에는 진입하지 않았다. 재부팅 뒤 C=N 세대 5·B=P 세대 3·회전 사본=A 세대 4·게시 근거·잠금이 보존됐다. 첫 실행에서 `StorageRecoveryEvidenceHeld`(`storage.directory`)로 입장·쓰기·지급이 보류됐고 파일 5개가 그대로였다. 구간 1의 후보 지급 102와 소비 위치 `102794789/1000000`초는 후보 파일에만 남았다. W5 호출 반환은 미관측이며 게시 결과 불명으로 판정했다. [재부팅 전후 파일](#step-21-6-w5-os-재부팅-결과) · [첫 실행 보류](#step-21-7-w5-첫-실행-결과)|
|물리 전원 중단|전원 중단 시점과 저장장치 재기동을 제어·기록할 환경이 확인되지 않았다. W5 다음 동기화 전 및 W6 확정 후의 물리 전원 중단 내구성은 미실증이다. [전원 중단 검증 범위](#step-21-8-전원-중단-검증-범위)|

- Android 어댑터는 대상 경로에서 지원을 확인한 경우 `DirectorySync`와 모드별 capability를 제공한다. W6 회전에서 실제 관측한 보장은 `DirectorySync, AtomicReplaceWithBackup`이며, W5 마커는 그 시점까지 완료한 동기화와 이름 변경을 나타낸다. 이번 OS 재부팅 관측은 해당 AVD·경로·중단 지점의 파일 보존과 첫 실행을 입증한다. capability 정의나 제공 조건을 변경할 추가 근거는 확인되지 않았다. [Android 경로별 보장](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs) · [실행 중 동기화와 결과](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs)
- Step 23에는 W6 복원·중복 지급 방지, W5 회전 사본 보존 및 시작·쓰기·지급 보류, 물리 전원 중단 미실증을 인계한다. 최종 APK와 포트 보장을 대조할 때 이번 검증 APK의 지문·환경, W5/W6 마커, 재부팅 전후 파일과 첫 진단을 비교 기준으로 사용한다. CSharpAnalysis, Architecture, StaticProject에서 오류가 없었다.
- Step 21-9 및 상위 Step 21을 완료했다. 추가 수동 작업은 없다.

## Step 22 실행 단위

저장 스키마와 이전은 어떤 데이터를 읽고 보존할 수 있는지 확인하는 작업이다. 정책 출처 검증은 저장된 정산의 근거를 확인하고, 기간제 효과 검증은 승인된 시간축에서 만료·생산·부분 소비의 결과를 대조한다. 각 작업에는 서로 다른 입력과 완료 기준이 필요하므로 나눠 수행하고 마지막에 하나의 확인표로 정리한다. [Step 19 저장 복원·보류 인계](#step-19-9-완료-판정과-인계-2026-12-27) · [Step 20 시간·정산 인계](#step-20-6-완료-판정과-인계-2026-12-27)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|22-1 확인표 범위와 기준 자료 확정|19, 20|제품 저장 형식, 마이그레이션 계약, 과거 정책, 기간제 효과 및 정산의 기존 테스트·fixture를 조사한다. Step 19의 파일 보존·시작 보류와 Step 20의 시간·정산 기준을 연결한다.|확인표에 사용할 입력·기대 결과·원본 보존·검증 근거·후속 확인 조건을 정했다. [확인표 기준 자료](#step-22-1-확인표-범위와-기준-자료-2026-12-27)|완료 (2026-12-27)|
|22-2 저장 스키마와 무손실 이전 대조|22-1|저장 버전, 소유 키, 콘텐츠·시간·수치 호환, 이전 승인 및 원장·대기 구간 보존 조건을 검토한다.|지원되는 이전의 후보 검증, 미지원·실패 시 보존 조건과 백업 복원·수리 승인 경계를 기록했다. [저장 스키마와 이전 확인표](#step-22-2-저장-스키마와-무손실-이전-대조)|완료 (2026-12-27)|
|22-3 원본 정책 출처와 게시 근거 대조|22-2|저장에 기록된 정책 식별자·지문과 정산에 사용하는 과거 정책의 확인 경로를 대조한다. 정책 불일치·게시 근거 누락 시 진단과 입장·쓰기 판정을 검토한다.|기대 정책 출처, 원장 근거, 진단 코드·필드 및 원본 보존을 기록했다. [정책 출처와 게시 근거 확인표](#step-22-3-원본-정책-출처와-게시-근거-대조)|완료 (2026-12-27)|
|22-4 기간제 효과의 만료·생산 동시 경계 대조|22-1|승인 시간축에서 효과의 만료 직전·동시·직후와 같은 시점에 새 효과가 시작되는 경우를 검토한다.|이벤트 처리 순서와 회차·배율·지급·효과 잔여를 기존 테스트 단언과 호스트 fixture에 연결했다. [만료·생산 경계 확인표](#step-22-4-기간제-효과-만료와-생산-경계-대조)|완료 (2026-12-27)|
|22-5 분할 소비와 정확 나머지 보존 대조|22-3, 22-4|같은 승인 시간을 한 번 또는 여러 번 소비할 때와 부분 소비 후 저장·복원할 때의 생산 진행·효과 잔여·소비 위치·영수증을 비교한다.|일괄·분할의 지급과 나머지, 저장·복원의 소비 위치 보존 및 효과 저장의 후속 확인 범위를 기록했다. [분할 소비 확인표](#step-22-5-분할-소비와-정확-나머지-보존-대조)|완료 (2026-12-27)|
|22-6 미지원 효과의 보존과 제품 노출 범위 확인|22-3, 22-4|효과 종류·지원 상태·정의 및 정책 출처를 검증할 수 없는 경우의 보류를 대조한다. 현재 제품이 노출하는 효과와 fixture로만 입력할 수 있는 효과를 확인한다.|진단과 보존 근거, 제품 미실증 범위 및 후속 기기 확인 조건을 기록했다. [미지원 효과 확인표](#step-22-6-미지원-효과의-보존과-제품-노출-범위)|완료 (2026-12-27)|
|22-7 확인표 완료 판정과 Step 23 인계|22-2~22-6|스키마·이전·정책 출처·정산 및 기간제 효과 확인표를 종합하고 각 결과를 테스트 또는 fixture와 대조한다.|기대값, 확인된 실행 범위, 제품 미실증 항목과 후속 확인 조건을 기록해 Step 23에 인계했다. [최종 확인표와 인계](#step-22-7-확인표-완료-판정과-step-23-인계-2026-12-27)|완료 (2026-12-27)|

### Step 22-1 확인표 범위와 기준 자료 (2026-12-27)

- 제품의 저장 봉투는 `saveSchema=1`, `numericSchema=1`, `timeSchema=1`을 지원한다. 확인표의 입력 식별에는 게임·슬롯, 콘텐츠 리비전, 읽기 버전, 출처 키·지문을 함께 기록한다. Step 21의 재부팅 직후 W6 확정본과 W5 후보 파일을 읽어 동일한 스키마, 콘텐츠 리비전 3과 `game-0003 / slot-0002`를 확인했다. W6 세대 4는 정상 복원 기준이며, W5 세대 5는 게시 미확정 상태의 파일 기준이다. 두 파일의 payload는 출처·상태·사실·시간·관측·수명·캡처·원장으로 구성됐다. [저장 봉투 계약](../../../../../Assets/MorakMorak/Runtime/Contracts/ProgressSaveEnvelopeHeader.cs) · [저장 payload 계약](../../../../../Assets/MorakMorak/Runtime/Contracts/ProgressSavePayload.cs) · [W6 복원](#step-21-4-w6-첫-실행-결과) · [W5 보류](#step-21-7-w5-첫-실행-결과)
- 제품 Resources와 프로젝트 원본의 SAVE·OFFLINE 정책은 바이트 단위로 일치했다. TIME·NUMERIC 정책은 줄바꿈을 정규화하면 동일하며 파일 SHA-256은 서로 다르다. 실제 저장에서 확인한 제품 정책 출처 버전은 `jca9gCTfkvDquThjOewQhOxIDOkRvxvdOt5pZNza/4k=`, 부재 구간의 오프라인 정책 버전은 `0K/R5YnbGb+0//dtdMMNs6AUKp6AAAvSa+tsAiF5CIY=`다. 의미가 같은 JSON이라도 기록된 출처 버전 대조에는 해당 원본 바이트를 사용한다. [출처 호환 단언](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveCompatibilityTests.cs)
- 확인표에서 **입력과 출처**, **기대 결과 및 진단 코드·필드**, **파일·세션·원장 보존**, **근거와 실행 범위**, **후속 확인 조건**을 사례마다 기록한다. 실행 근거는 Android 관측, 사용자 Unity 실행 기록, 호스트 fixture 실행, 현재 테스트·구성의 정적 대조를 구분한다. 미실증 항목에는 재현에 필요한 제품 입력이나 연결 조건을 기록한다.

|확인표 항목|기준 입력과 기대 결과|보존·검증 근거와 후속 확인 범위|
|---|---|---|
|22-2 저장 스키마와 이전|현행 v1 저장과 명시 승인된 콘텐츠 ID 이전 입력을 대조한다. ID 매핑 후 상태·사실·정확 수치·대기 구간·원장 의미가 유지되고 대상 후보 읽기 검증을 통과하는 조건을 기록한다.|제품의 `ConvertRename` 호출 경로는 확인되지 않았고 이전의 기대값은 테스트에 있다. Step 19의 백업 복원 후 별도 파일 수리와 손상 C의 Q 보존은 Android 관측 기준으로 사용한다. 이전 실패 시 원본과 기존 세션 보존을 별도로 대조한다. [저장 fixture](../../../../../Tools/Validation/Fixtures/SavePolicyCases.json) · [이전 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveMigrationTests.cs) · [Step 19 인계](#step-19-9-완료-판정과-인계-2026-12-27)|
|22-3 원본 정책 출처와 게시 근거|현재 제품 출처, 기록된 과거 정책 지문 및 게시 근거를 대조한다. 원래 상한·배율을 확인할 수 있을 때의 정산 조건과, 불일치·누락 시 보류를 기록한다.|Step 19는 `CompatibilityReviewRequired`의 `#/payload/provenance`, `#/payload/ledger` 경로와 C/B 보존 근거다. 과거 정책을 사용한 복구 승인과 소비 범위는 기존 테스트·오프라인 fixture와 대조한다. [호환 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveCompatibilityTests.cs) · [과거 정산 정책 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/OfflinePolicyRecoveryTests.cs)|
|22-4 만료·생산 동시 경계|효과 적용 상태와 승인 시간축을 고정해 만료 직전·동시·직후, 새 효과 시작이 만료와 겹치는 경우의 회차·배율·잔여 시간·정확 지급을 대조한다.|현재 제품 정산 경로는 `effects: null`을 사용한다. 만료와 생산의 동시 경계는 효과 모델 테스트 및 `O14-expiry-tie` 등 호스트 fixture가 근거다. [제품 정산 연결](../../../../../Assets/MorakMorak/Runtime/Application/GameSession.OfflineSettlement.cs) · [기간제 효과 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineProductionEffectTests.cs) · [오프라인 fixture](../../../../../Tools/Validation/Fixtures/OfflinePolicyCases.json)|
|22-5 분할 소비와 정확 나머지|동일 승인 시간을 일괄·분할 소비하고 부분 소비 후 저장·복원하는 입력에서 완료 회차, 정확 나머지, 소비 위치, 중복 지급 방지를 대조한다.|Step 20의 승인 범위와 영수증을 기준으로, 기존 생산 계산·부분 소비 복원 단언을 연결한다. 효과 잔여 시간까지 포함한 저장·복원은 저장 형식과 제품 연결이 마련된 뒤 별도 확인한다. [정확 계산 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/SessionOfflineProductionCalculationTests.cs) · [부분 소비 복원 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/SessionOfflineTimeRestoreTests.cs) · [Step 20 인계](#step-20-6-완료-판정과-인계-2026-12-27)|
|22-6 미지원 효과와 제품 노출 범위|미지원 효과, 지원·출처가 다른 효과와 알 수 없는 `payload.effects` 입력에 대해 정산이나 복원을 보류하고 원본을 유지하는지 대조한다.|효과 테스트의 생산 증폭 기능 `feature-0017`은 현재 제품 지원 등록에서 확인되지 않았고 현행 저장 payload에 효과 필드가 없다. 테스트의 `UnknownField`(`#/payload/effects`) 및 `UnsupportedOfflineEffect` 단언을 연결한다. 향후 효과가 제품에 노출되면 지원 등록, 검증된 출처, 저장·복원 경로가 연결된 상태에서 기기 정산을 확인한다. [제품 지원 등록](../../../../../Assets/MorakMorak/Runtime/Core/ImplementedFeatureRegistry.cs) · [효과 보류 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineProductionEffectTests.cs)|

- Step 22-1의 확인표 범위와 비교 자료를 확정했다. 현재 단계에서 추가 Unity 실행 또는 수동 작업이 필요한 항목은 없다.

### Step 22-2 저장 스키마와 무손실 이전 대조

|입력과 출처|기대 결과 및 진단|보존·근거|
|---|---|---|
|현행 저장 v1과 소유 키|봉투의 `gameId / slotId`를 대조하고 저장·수치·시간 스키마가 각각 1인지 확인한다. 다른 소유자는 `SaveOwnerMismatch`, 미지원 스키마는 `UnsupportedSaveSchema`·`UnsupportedNumericSchema`·`UnsupportedTimeSchema`로 해당 필드에서 거절된다.|원본을 새 형식으로 덮어쓰지 않고 검토할 수 있도록 유지한다. 호스트 저장 fixture의 `S05-unsupported`, `S06-numeric`, `S06-time`, `S07-slot-owner`와 저장 호환 테스트에 연결했다. [봉투 읽기](../../../../../Assets/MorakMorak/Runtime/Contracts/ProgressSaveEnvelopeHeader.cs) · [저장 fixture](../../../../../Tools/Validation/Fixtures/SavePolicyCases.json) · [호환 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveCompatibilityTests.cs)|
|승인된 콘텐츠 ID 이전 `ProgressSaveContentRename` v1|승인에 대상과 원본 정의, 리비전, 소유 키, 원본 SHA-256 및 읽기 버전을 고정한다. 원본 출처에서 먼저 검증하고, 정책 의미가 유지되는 ID 매핑을 적용한 뒤 역매핑의 정규 직렬화 일치와 대상 출처에서의 복원 검증·직렬화를 확인한다. 대상 리비전과 출처는 후보에 반영된다.|자원 잔액, 보유량·구매 인덱스, 정확한 부분 진행, 사실, 대기 구간 길이·순서 및 소비 위치를 유지한다. 원장 계보·세대, 상세 영수증의 범위·지급량과 요약 원장을 유지하면서 콘텐츠 참조를 매핑한다. 이전 테스트는 원본 바이트와 라이브 세션 보존, 동일 입력의 결정적 후보 및 대기 구간 보류 진단을 단언한다. [이전 구현](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveMigration.cs) · [이전 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveMigrationTests.cs)|
|승인 누락, 달라진 원본, 비호환 입력과 후보 검증 실패|승인 누락은 `CompatibilityReviewRequired`(`migration.plan`), 읽기 버전·원본 해시 불일치는 `CompatibilityReviewRequired`(`migration.source`), 다른 슬롯은 `MigrationOwnerMismatch`(`#/slotId`)다. 등록되지 않은 변환기·정책 의미 변경은 `MigrationUnsupported`로 거절한다. 미확인 원장, 알 수 없는 필드, 역매핑 검증이나 대상 직렬화 실패도 후보를 반환하지 않는다.|변환기는 저장소와 라이브 세션에서 분리된 후보를 만든다. 실패 시 원본 바이트가 보존되고 적용 후보는 없다. 제품에 이전을 연결할 때 커밋 전 원본 읽기 버전과 대상 정의를 다시 확인하고 거절 후 파일·세션을 대조한다. [후보 검증 및 보존 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveMigrationTests.cs)|
|손상 현재본과 유효 백업|Step 19에서 **Restore Previous Save**로 백업을 세션에 적용하고 별도 **Repair Current Save** 승인으로 현재 파일을 수리했다.|백업·게시 근거와 손상 원본의 격리본이 보존됐다. 이는 Android의 복원·수리 근거다. 콘텐츠 ID 이전은 위의 분리된 후보 생성 계약과 테스트에 연결한다. [복원 승인](#step-19-3-복원-및-수리-승인-전-결과) · [파일 수리](#step-19-4-수리-결과와-파일-채집)|

- 호스트 저장 구조 63건과 저장 교차 검증 56건이 통과했다. AST 등록에서 기존 `ProgressSaveMigrationTests` 22건을 확인했고, 이전 단언은 해당 테스트 및 Phase 2의 기존 실행 기준에 연결했다. 현재 단계에서 Unity 테스트를 새로 실행하지 않았다. 제품 경로에 콘텐츠 ID 이전 호출이 확인되지 않아 Android 이전 적용·파일 게시의 관측 근거는 후속 연결 시 확보한다. [호스트 저장 구조 검사](../../../../../Tools/Validation/Test-SavePolicyCases.ps1) · [호스트 교차 검사](../../../../../Tools/Validation/Test-SavePolicyCrossCases.ps1) · [Phase 2 실행 근거](../Phase02/Completion.md)
- Step 22-2를 완료했다. 추가 수동 작업은 없다.

### Step 22-3 원본 정책 출처와 게시 근거 대조

`PrototypePolicy.json`과 제품 Resources의 `OFFLINE_POLICY.json` 원본 바이트에서 SHA-256을 계산하고 Base64로 인코딩해 Step 17 W6 저장의 버전과 대조했다. 출처 키는 `product-policy:PrototypePolicy`, 제품 정책 버전은 `jca9gCTfkvDquThjOewQhOxIDOkRvxvdOt5pZNza/4k=`, 구간 1의 오프라인 정책 버전은 `0K/R5YnbGb+0//dtdMMNs6AUKp6AAAvSa+tsAiF5CIY=`였다. 게시 근거 본문은 C 세대 19와 바이트가 일치했고, B 세대 18은 직계 부모다.

|입력과 확인 경로|기대 결과 및 진단|보존·실행 근거|
|---|---|---|
|제품 시작에서 원본 정책 출처 대조|일반 시작은 구성·그래프·지원·정책 출처를 저장 provenance와 대조한다. Step 19-7에서 C의 `policySourceVersion`만 바꾼 입력은 원본을 확인할 수 없어 `CompatibilityReviewRequired`(`#/payload/provenance`)로 보류됐다. 소스의 세부 사유는 `OriginalSourceUnavailable`이다.|Android에서 입장이 보류됐고 C/B 바이트와 provenance가 유지됐다. 원본을 검증기에 명시 공급했지만 지문이 다른 경우의 `InconsistentSaveProvenance`(`#/payload/provenance/policySourceVersion`)는 별도 호환 테스트 경로다. [Step 19-7](#step-19-7-정책-지문-불일치-검증-결과) · [시작 관측](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveStorageObserver.cs) · [호환 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveCompatibilityTests.cs)|
|게시 근거와 원장 검증|대응 `publication-v1.*`의 후보 버전 및 본문을 C/B와 대조한다. 영수증이 있는 W6 C/B를 그대로 두고 그 근거만 제외한 Step 19-8에서는 `CompatibilityReviewRequired`(`#/payload/ledger`)가 표시됐다. 소스의 일반 시작 세부 사유는 `StartupLedgerWitnessUnavailable`이다.|Android에서 복원·쓰기·정산 채택이 보류됐고 C/B가 보존됐다. 게시 근거는 새로 생성되지 않았다. 게시 근거 읽기와 원장 검증 조건은 재실행 테스트에 연결했다. [Step 19-8](#step-19-8-게시-근거-누락-검증-결과) · [원장 검증](../../../../../Assets/MorakMorak/Runtime/Core/ProgressSaveRestoreValidator.cs) · [재실행 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductPublicationHistoryRestartTests.cs)|
|기록된 과거 정책으로 남은 정산 복구|원장에 기록된 오프라인 정책 버전으로 현재 정책 또는 보관본을 조회한 뒤 정의·지원 식별자, 정책 스키마와 지문을 확인한다. 과거 상한 2초·배율 `2/3`인 테스트는 경과 4초 중 승인 2초와 소비 1초를 유지하고 남은 승인 1초만 영수증 1~2초에 반영한다.|호스트 fixture `O07-archived-source`와 사용자 실행 기준에 등록된 정산 복구 테스트의 경로다. 제품 부트스트랩은 `ProgressPolicies/History`에서 보관 정책을 읽는 경로를 제공한다. 현재 제품 리소스에는 해당 보관본이 확인되지 않아 다른 과거 정책으로 복구하는 Android 실행은 미실증이다. [제품 정책 조회](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductPolicies.cs) · [과거 정책 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/OfflinePolicyRecoveryTests.cs)|
|과거 정책 누락 또는 다른 바이트|복구 정산은 `OfflinePolicySourceUnavailable` 또는 `OfflinePolicySourceMismatch`로 보류하며, 진단 필드는 조회 실패 분기에 따라 `offline.interval` 또는 `offline.interval.policySource`다. 호스트 fixture의 해당 판정은 `CompatibilityReviewRequired`(`#/payload/ledger/intervals/0/policySource/offlinePolicyVersion`)다.|기존 미소비 범위·원본 바이트·세션을 유지한다. 동일 스키마의 다른 바이트도 원장에 기록된 지문을 충족하지 않는다. 기기 검증에는 승인된 과거 정책 원본, 해당 버전으로 기록된 부분 소비 원장, 게시 근거 및 제품 보관본 연결이 필요하다. [정산 복구 경로](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressSave.OfflinePolicyRecovery.cs) · [오프라인 fixture](../../../../../Tools/Validation/Fixtures/OfflinePolicyCases.json)|

- Step 19의 두 시험 사본을 인덱스와 다시 대조했다. 게시 근거 누락 사본의 C/B는 W6 원본과 일치했다. 호스트 저장 교차 검증 56건과 오프라인 원장 검증 52건이 통과했다. 기존 Android 관측과 테스트 단언을 확인표에 연결해 Step 22-3을 완료했다. 추가 수동 작업은 없다.

### Step 22-4 기간제 효과 만료와 생산 경계 대조

정책에 정의된 이벤트 순서는 만료 → 생산 → 입력이다. 효과 구간은 시작 시각을 포함하고 만료 시각을 제외한다. 생산 회차가 효과 경계에서 완료되면 그 시각에 유효한 배율로 지급한다. 같은 시각에 기존 효과가 만료되고 새 효과가 시작되면 새 효과의 배율을 사용한다. 지급은 완료 회차 × 해당 보유량 × 회당 생산량 × 효과 배율 × 정산 배율로 계산한다. 효과 시간은 승인 구간이 진행시킨 시뮬레이션 시간으로 대조한다. [오프라인 정책](../../../../../Assets/MorakMorak/Resources/ProgressPolicies/OFFLINE_POLICY.json) · [효과 경계와 지급 구현](../../../../../Assets/MorakMorak/Runtime/Core/OfflineEffectProduction.cs)

|기존 테스트의 입력|완료 회차와 적용 배율|정확 지급·생산 나머지·효과 잔여|
|---|---|---|
|만료 직전 · 승인 `19/10`초|완료 1회, 효과 2배|지급 2, 나머지 `9/10`초, 효과 활성·잔여 `1/10`초|
|만료와 생산 동시 · 승인 2초|완료 2회, 앞선 회차 2배·만료 시점 회차 1배|지급 3, 나머지 0초, 효과 만료·잔여 0초|
|만료 직후 · 승인 `21/10`초|완료 2회, 앞선 회차 2배·만료 시점 회차 1배|지급 3, 나머지 `1/10`초, 효과 만료·잔여 0초|
|기존 효과 만료와 새 효과 시작이 시뮬레이션 11초에 동시 발생 · 승인 2초|완료 2회, 시뮬레이션 11초의 회차는 새 효과 3배, 새 효과도 만료하는 12초의 회차는 1배. 정산 배율은 `1/2`|지급 `3/2 + 1/2 = 2`, 완료 경계에서 나머지 0초, 끝 시점에 두 효과 모두 만료|

- 위 테스트의 시뮬레이션은 10초에서 시작하며 자동화 1개, 1초 주기, 기본 생산량 1이다. 첫 세 행은 효과 2배가 시뮬레이션 12초에 만료되는 동일 입력에 승인 길이만 바꾼 경우다. 이 세 행의 지급·회차·나머지·효과 상태와 잔여는 `CompletionAtExpiryUsesTheNewRate`의 단언이다. 네 번째 행의 회차·총 지급·두 효과 만료는 `ANewEffectAtTheSameBoundarySuppliesTheCompletionPayout`에서 확인하며, 회차별 지급과 나머지는 경계 구현과 입력으로 대조했다. `FutureStartAndZeroPayoutUseOnlyApprovedSimulation`에는 승인 소비 0일 때의 시간·효과 상태 유지와 지급률 0에서의 회차·만료 진행 단언이 있다. [기간제 효과 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineProductionEffectTests.cs)
- 호스트 오프라인 원장 52건이 통과했다. `O14-expiry-tie`는 승인 4초, 2초 주기의 별도 입력에서 두 영수증의 지급 2와 1, 총 지급 3을 확인한다. `O14-expired-boost-reused`는 만료 시점에 기존 배율로 지급한 영수증을 `InvalidOfflineAllocation`(`#/payload/ledger/receipts/1/automationDeltas/0/produced`)으로 거절한다. 지급률 0에서의 만료와 승인 소비 전 미래 효과 잔여도 fixture로 확인했다. [오프라인 fixture](../../../../../Tools/Validation/Fixtures/OfflinePolicyCases.json) · [호스트 원장 검사](../../../../../Tools/Validation/Test-SavePolicyCrossCases.ps1)
- 제품 정산은 현재 `effects: null`을 전달한다. 이번 확인 범위는 기존 Edit Mode 테스트 단언의 소스 대조와 호스트 실행이다. 효과가 제품 정산에 연결되면 검증된 효과 입력으로 만료와 생산이 겹치는 기기 실행을 대조한다. Step 22-4를 완료했다. 추가 수동 작업은 없다. [제품 정산 연결](../../../../../Assets/MorakMorak/Runtime/Application/GameSession.OfflineSettlement.cs)

### Step 22-5 분할 소비와 정확 나머지 보존 대조

|입력과 근거|기대 결과와 확인 범위|
|---|---|
|일괄 5초와 분할 `1/3 + 4/3 + 10/3`초 · 기존 생산 계산 테스트|주기 `5/3`초, 기존 부분 진행 `5/6`초, 보유 3개, 회당 자원 `1/2`를 적용하면 완료 회차 3회, 개체 합산 9회, 정확 나머지 `5/6`초다. 지급률 0·1·`2/3`에서 지급은 각각 0·`9/2`·3이다. 테스트는 일괄과 분할의 회차·합산 회차·지급량·나머지 일치를 단언한다. [생산 계산 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/SessionOfflineProductionCalculationTests.cs)|
|원시 시간과 승인 소비 · `O10-split-and-retry`, `O13-shared-progress`|일시정지 구간이 든 사례는 승인 소비 7초가 원시 위치 10초에 대응하며 남은 승인량은 3초다. 연속 구간을 1초와 2초로 나눠 소비한 사례는 원시 위치 3초·완료 1회·나머지 1초·지급 1과 남은 승인량 1초를 유지한다. [오프라인 원장 fixture](../../../../../Tools/Validation/Fixtures/OfflinePolicyCases.json)|
|만료 경계가 포함된 승인 4초 · `O14-expiry-tie-single-receipt`와 `O14-expiry-tie`|같은 효과 입력을 0~4초 영수증 1건, 또는 0~2초와 2~4초 영수증 2건으로 검증했다. 일괄 지급 3과 분할 지급 2+1이 일치했다. 두 입력에서 완료 2회, 생산 나머지 0초, 효과 잔여 0초, 승인 소비와 원시 소비 위치 각 4초를 단언한다. 일괄 fixture를 추가하고 기존 분할 fixture의 나머지와 원시 커서 단언을 보강했다. [만료 원장 fixture](../../../../../Tools/Validation/Fixtures/OfflinePolicyCases.json)|
|부분 소비 후 저장·복원 · 기존 세션 테스트|승인 대기 범위 1~4초의 선두 소비 1초, 영수증 번호 1, 대기 길이 3초를 저장 회전과 복원 뒤에도 유지한다. 새로운 전면 대기 구간은 기존 오프라인 구간 뒤에 남고, B는 회전 전 원본과 같다. 복원 커서가 가리키는 기존 영수증을 다시 대기열에 넣지 않는 단언을 연결했다. [부분 소비 저장·복원 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/SessionOfflineTimeRestoreTests.cs) · [승인 대기열 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/SessionOfflineQueueTests.cs)|

- 호스트 원장 검증 53건이 모두 통과했다. 기간제 효과가 들어간 두 검증 입력은 독립 호스트 원장 검증 근거다. 제품 v1 정산은 효과 입력을 연결하지 않고 저장 후보에 효과 타이머가 있는 경우 `UnsupportedOfflineEffect`(`#/payload/effects`)를 반환한다. 효과와 함께 부분 소비한 제품 저장의 복원은 미실증이다. 효과 저장 형식과 제품 연결을 확보하면 만료 직전의 정확한 부분 진행·효과 잔여·소비 위치를 저장하고, 재실행에서 이어지는 지급과 영수증이 일괄 기준과 일치하는지 확인한다. [호스트 원장 검사](../../../../../Tools/Validation/Test-SavePolicyCrossCases.ps1) · [제품 저장 후보 계약](../../../../../Assets/MorakMorak/Runtime/Application/GameSession.OfflineSettlement.cs)
- Step 22-5를 완료했다. 추가 수동 작업은 없다.

### Step 22-6 미지원 효과의 보존과 제품 노출 범위

|입력|기대 진단·경계|보존과 검증 근거|
|---|---|---|
|알 수 없는 효과 종류, 원본 또는 현재 정의에서 지원되지 않는 생산 부스트|`UnsupportedOfflineEffect`(`offline.effects`)|기존 모델 테스트에서 계산 후보를 반환하지 않고 기존 생산 진행과 취득량을 유지한다. 효과 검증에는 원본과 현재 양쪽에서 이용 가능한 `ProductionBoost`가 필요하다.|
|효과 원본 지문·정의·시뮬레이션 커서 불일치 또는 같은 자동화의 효과 시간 겹침|출처·정의·커서 불일치는 `OfflineEffectEvidenceMismatch`, 겹침은 `UnsupportedOfflineEffectOverlap`이며 모델 필드는 `offline.effects`다.|효과 모델의 전체 계산을 보류한다. 출처·정의·겹침 사례에서 후보 부재와 기존 생산 상태 보존을 단언한다. 독립 원장 fixture의 검증되지 않은 효과는 `CompatibilityReviewRequired`(`#/evidence/offline/intervals/0/opening/0/effect/verified`)로 거절되며 저장 및 증거 파일을 수정하지 않는다.|
|미소비 구간이 있는 v1 저장에 알 수 없는 `payload.effects`가 포함됨|`UnknownField`(`#/payload/effects`)로 읽기에서 보류한다. 제품 시작 관측은 이 진단을 검토 필요로 분류한다.|기존 복원 테스트는 C 원본 바이트와 기존 세션의 보존을 단언한다. 추가 호스트 fixture `S09-unknown-effect-block`은 대기 구간과 효과 필드가 함께 있는 파일의 입력·출력 SHA-256 일치 및 진단을 확인한다. 원본에 담긴 대기 구간도 함께 보존되며 복원이 보류돼 새 정산은 진행되지 않는다.|
|v1 정산 후보에 효과 타이머가 포함됨|저장 봉투 준비에서 `UnsupportedOfflineEffect`(`#/payload/effects`)를 반환한다.|제품 소스의 후보 생성 조건이다. 정산 후보를 만들지 못하므로 이 경로에서 지급 영수증이나 소비 위치를 게시하지 않는다.|

현재 제품 지원 등록에는 `feature-0017` 기간제 생산 부스트가 없고, 앱의 정산 호출은 효과 인수로 `null`을 전달한다. 현행 v1 저장에는 효과 상태를 담는 필드도 없다. 효과를 사용하는 만료·분할 사례는 모델 테스트와 호스트 원장 fixture의 범위이며, 효과가 포함된 Android 정산·저장·복원은 미실증이다. 향후 제품 검증에서는 지원 기능의 활성화 경로, 검증 가능한 효과 출처, 효과 상태와 부분 소비 위치의 저장·복원 계약이 갖춰진 슬롯을 사용한다. 만료 경계의 지급과 미지원 또는 출처 불명 효과가 들어온 경우의 원본·미소비 구간 보존을 각각 대조한다. [제품 지원 등록](../../../../../Assets/MorakMorak/Runtime/Core/ImplementedFeatureRegistry.cs) · [효과 출처 검증](../../../../../Assets/MorakMorak/Runtime/Core/VerifiedOfflineEffects.cs) · [제품 정산과 저장 후보](../../../../../Assets/MorakMorak/Runtime/Application/GameSession.OfflineSettlement.cs) · [기존 효과 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineProductionEffectTests.cs)

- 호스트 저장 구조 64건과 효과 관련 선택 원장 fixture 3건이 통과했다. [저장 구조 fixture](../../../../../Tools/Validation/Fixtures/SavePolicyCases.json) · [효과 원장 fixture](../../../../../Tools/Validation/Fixtures/OfflinePolicyCases.json)
- Step 22-6을 완료했다. 추가 수동 작업은 없다.

### Step 22-7 확인표 완료 판정과 Step 23 인계 (2026-12-27)

|확인 항목|확인한 결과와 근거|Step 23 대조 기준 및 후속 조건|
|---|---|---|
|저장 스키마·소유·이전|저장·수치·시간 스키마 v1 및 슬롯 소유를 대조했다. 승인된 콘텐츠 ID 이전의 정확 수치·원장 보존과 변환 실패 시 원본 보존은 기존 테스트에 연결했다. Android에서 백업 복원과 현재본 수리의 별도 승인 및 손상 원본의 격리 보존이 확인됐다. [스키마·이전 확인표](#step-22-2-저장-스키마와-무손실-이전-대조)|최종 소스의 저장 버전·소유·복원·수리 경계를 기존 APK 결과와 대조한다. Android 콘텐츠 ID 이전 적용 및 파일 게시가 미실증이다. 제품에 이전 경로가 연결되면 승인에 고정한 소유자·원본 지문·읽기 버전과 대상 후보 검증을 적용 전후에 확인한다.|
|정책 출처·게시 근거|W6의 제품 및 오프라인 정책 지문과 게시 근거 본문을 원본에 대조했다. Android에서 정책 지문 불일치 및 게시 근거 누락은 각각 `#/payload/provenance`와 `#/payload/ledger`에서 `CompatibilityReviewRequired`를 표시했고 C/B를 보존했다. [정책·게시 근거 확인표](#step-22-3-원본-정책-출처와-게시-근거-대조)|최종 APK의 정책 리소스와 원본 바이트 지문, 게시 근거 및 보류 진단을 비교한다. 현재와 다른 과거 정책의 Android 정산 복구는 미실증이다. 해당 정책 원본을 제품 보관본에 연결할 때 부분 소비 원장과 게시 근거를 갖춘 입력으로 남은 승인 범위를 확인한다.|
|만료와 생산의 동시 경계|기존 모델 테스트와 호스트 fixture에서 만료 시점의 완료 회차는 그 시각에 유효한 배율로 지급됐다. 새 효과가 동시에 시작하면 새 배율을 적용한다. [만료·생산 확인표](#step-22-4-기간제-효과-만료와-생산-경계-대조)|최종 소스와 구성에서 효과 입력 연결 여부를 확인한다. 제품에 연결되면 검증된 효과 입력으로 실제 만료 직전·동시·직후의 회차·지급·효과 잔여를 대조한다.|
|분할 소비·정확 나머지·영수증|효과가 만료되는 승인 4초에서 일괄·분할 모두 완료 2회, 지급 3, 생산·효과 나머지 0초, 소비 위치 4초였다. 부분 소비 저장·복원의 대기 순서·소비 위치 보존은 기존 세션 테스트에 연결했다. [분할 소비 확인표](#step-22-5-분할-소비와-정확-나머지-보존-대조)|효과 상태의 저장 형식과 제품 경로가 연결되면 만료 전에 부분 소비 상태를 저장하고, 재실행 후 잔여·소비 위치·영수증이 일괄 정산 기준과 일치하는지 확인한다.|
|미지원 효과의 보존|효과 종류·출처·지원 불일치는 모델 계산을 보류했다. 알 수 없는 `payload.effects`를 포함한 v1 입력은 `UnknownField`로 보류됐고 원본 SHA-256이 유지됐다. [미지원 효과 확인표](#step-22-6-미지원-효과의-보존과-제품-노출-범위)|현재 제품에는 기간제 생산 부스트 지원 등록과 효과 저장 필드가 없다. 효과가 포함된 Android 정산·저장·복원은 미실증이다. 제품에 효과가 연결되면 미지원·출처 불명 입력의 보류 진단 및 원본·미소비 구간 보존도 대조한다.|

- 호스트 저장 구조 64건, 저장 교차 검증 56건, 오프라인 원장 53건을 확인했다. 기존 Unity 테스트는 확인표의 단언 근거에 연결했다. Android 관측은 기존 검증 APK와 해당 슬롯의 실행 범위로 기록했다.
- Step 23에서 현재 소스·구성과 최종 APK를 비교할 때 위 확인표를 사용한다. 이관 관련 테스트와 효과 fixture의 결과는 제품 기기 관측과 구분한다. 기존 Android 복원·수리·입장 보류의 비교 파일은 Step 19에, 시간·정산 비교 기준은 Step 20에 기록돼 있다.
- Step 22-7과 상위 Step 22를 완료했다. 추가 수동 작업은 없다.

## Step 23 실행 단위

기존 Android 관측은 시나리오별 APK·구성·저장 환경에 연결돼 있다. 최종 소스와 대조할 기준을 먼저 고정하고, 변경의 영향을 받은 시나리오를 식별한다. 시작·의존성, 저장 게시·복원, 시간·정산은 각각 결과를 판정한 뒤 수정과 재검증 범위를 정한다. [최종 정적·Editor·APK 기준](#step-11-5-결과-2026-12-24) · [재부팅과 포트 보장](#step-21-9-보장-판정과-인계-2026-12-27) · [저장·효과 확인표](#step-22-7-확인표-완료-판정과-step-23-인계-2026-12-27)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|23-1 최종 소스·구성과 기존 근거의 변경 범위 확정|11, 14, 15, 17, 19, 20, 21, 22|현재 소스·정책·제품 지원 구성과 기존 APK·기기 관측·테스트 실행 기준을 연결한다. 기존 기준 이후 저장·시작·수명·정산·표시 동작에 영향을 줄 변경을 추적한다.|시나리오별 비교 입력, 출처, 변경 영향 및 확보된 증거를 기록한다. 기반이 같은 기존 결과와 추가 대조가 필요한 결과를 식별한다.|완료|
|23-2 정적 검사와 Unity 실행 기록 대조|23-1|정적 검사, 테스트 등록, 관련 호스트 fixture를 실행한다. 등록된 예정 사례와 기존 사용자 컴파일·Edit Mode 결과를 대조한다.|최종 소스의 정적 지적과 실행 기록의 범위를 기록한다. 기존 지적과 새 실패를 구분하고, 사용자 실행이 필요한 테스트를 특정한다.|완료|
|23-3 일반·검증 APK와 시나리오 구성 대조|23-1|일반 APK, 중단점 검증 APK 및 기능 차단용 APK의 지문과 보관된 빌드 설정을 대조한다. 앱 ID·슬롯, 프로필·검증 기호, 정책 리소스 및 기기 환경을 연결한다.|각 관측의 APK·구성을 특정하고, 현재 소스의 실행 근거로 재사용할 수 있는 범위를 판정한다. APK 갱신이 필요하면 사용자 빌드에 필요한 프로필과 산출물을 기록한다.|완료|
|23-4 시작·기능 차단 시나리오 대조|23-1, 23-3|빈 슬롯·임시본 잔존, 자동 생산 차단 복귀와 로컬 저장 차단 시작을 해당 제품 경로·테스트·기기 관측에 연결한다.|새 게임 명시 승인, 시작 또는 쓰기 보류, 차단 시 지급·소비·파일 생성 결과를 시나리오별로 판정한다. [자동 생산 차단](#step-14-4-완료-판정-2026-12-25) · [로컬 저장 차단](#step-15-4-완료-판정-2026-12-26)|완료|
|23-5 게시·복원·수리 및 포트 보장 대조|23-1, 23-3|저장 게시 전 중단, W5/W6, 손상 C와 B 복원·수리, 계보·출처·게시 근거 부족 및 OS 재부팅을 최종 저장 경로와 대조한다.|파일·세대·진단, 보류·확정 여부와 경로별 포트 보장의 영향을 판정한다. 프로세스 종료, OS 재부팅과 물리 전원 중단의 근거 범위를 기록한다. [W5/W6](#step-17-8-완료-판정과-인계-2026-12-26) · [복원·수리](#step-19-9-완료-판정과-인계-2026-12-27) · [재부팅](#step-21-9-보장-판정과-인계-2026-12-27)|완료|
|23-6 수명·시간·정산 및 후속 데이터 범위 대조|23-1, 23-3|정상 복귀·재실행, UTC 경계·상한, 승인 구간의 생산·지급·소비와 Step 22의 이전·기간제 효과 확인표를 대조한다.|영수증 복원과 중복 지급 방지, 고정 입력의 경계와 정확 계산을 판정한다. 기기 미실증과 제품에 노출되지 않은 확장 항목, 확인 가능한 테스트 근거를 기록한다. [시간·정산](#step-20-6-완료-판정과-인계-2026-12-27) · [후속 데이터·효과](#step-22-7-확인표-완료-판정과-step-23-인계-2026-12-27)|완료|
|23-7 확인된 실패 수정과 영향 범위 확정|23-2, 23-4~23-6|재현된 실패를 원인별로 다루고 영향받는 코드·구성·시나리오를 확인한다. 확인된 실패가 없으면 수정 없이 재검증 범위만 확정한다.|수정한 경우 영향 경로의 정적 검증을 다시 수행한다. 이후 필요한 사용자 컴파일·Edit Mode·APK 빌드·기기 실행과 완료 조건을 구체화한다.|완료|
|23-8 필요한 재실행과 변경 후 결과 확인|23-7|정적으로 확인할 수 있는 항목을 먼저 검증한다. 필요한 경우 사용자 Unity 실행 결과와 재빌드 APK 지문, 해당 Android 시나리오 결과를 확보한다.|변경과 증거를 연결하고 영향을 받은 요구사항을 다시 판정한다. 환경이 필요한 항목은 실제 미확보 근거와 재개 조건을 기록한다.|완료|
|23-9 필수 시나리오 판정과 Step 24 인계|23-8|최종 소스·구성, 해당 APK와 테스트·기기 결과를 종합한다.|필수 시나리오 충족 여부, 부족한 포트 보장의 영향, 실행한 검증과 미실증·보류 조건을 기록해 Step 24에 인계한다. [종합 판정](#step-23-9-필수-시나리오-판정과-step-24-인계-2026-12-28)|완료|

### Step 23-1 최종 소스와 기존 검증 기준 (2026-12-27)

#### 현재 비교 입력

- 기준 커밋은 `94ead924c4696672e046047184e79e2451bf4505`이며 비교 대상은 미커밋·미추적 입력을 포함한 현재 작업 트리다. Step 11과 같은 범주의 C#·asmdef·JSON(`Assets/MorakMorak`, `Packages`) 및 Player 설정·Editor 버전 635개를 채집했다. 이번 목록 지문은 `6db506c9fc19b2714c2fd06fa9a255ea761d3f8e3d9fc3e5ed1b0af44de006da`다. 구성·정책·제품 정책 Resources·UI·ThemeMediaV2·Build Profiles 디렉터리의 JSON·UXML·USS·asset 25개 목록 지문은 `549fc6ca8ecb68e66d15804e6112c6b9dc8c0100f65bbddb80b5d4c7c4729b35`다. 두 목록 모두 `상대/경로 소문자SHA-256`을 서수 정렬하고 마지막 줄바꿈 없이 LF로 연결한 UTF-8의 SHA-256이다. 범위는 대조 입력이며 APK의 전체 빌드 매니페스트는 확보되지 않았다. [Step 11 기준](#step-11-5-결과-2026-12-24)
- Unity는 `6000.3.5f2`, Android 설정은 `com.morakmorak.prototype.game0003`, IL2CPP·ARM64, 최소 SDK 25·대상 SDK 36이다. 전역 스크립팅 기호는 비어 있고 **Android Save Verification** 프로필에는 Development Build와 `MORAKMORAK_SAVE_VERIFICATION`이 있다. 일반 시작은 `slot-0001`, 검증 시작은 `slot-0002`다. 세 요청(오프라인 생산·자동 생산·로컬 저장)은 정상 구성에서 모두 On이다. Step 14는 자동 생산만 Off이고 보유 자동화 입력을 사용했으며 Step 15는 로컬 저장만 Off다. [Player 설정](../../../../../ProjectSettings/ProjectSettings.asset) · [시작과 저장 루트](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [정상 구성 및 정책](#step-16-1-정상-저장-기준-준비-2026-12-26) · [Step 14 구성](#step-14-2-격리-실행-준비-결과-2026-12-25) · [Step 15 구성](#step-15-2-격리-실행-준비-결과-2026-12-25)
- 현재 제품 정책 및 오프라인 정책의 원본 바이트 지문(Base64)은 각각 `jca9gCTfkvDquThjOewQhOxIDOkRvxvdOt5pZNza/4k=`와 `0K/R5YnbGb+0//dtdMMNs6AUKp6AAAvSa+tsAiF5CIY=`로 Step 17 W6 출처와 일치한다. SAVE·OFFLINE Resources는 정책 원본과 바이트가 같고 TIME·NUMERIC은 LF 정규화 후 같다. 정책 출처 대조에는 실제 리소스 바이트를 사용한다. 기간제 효과와 콘텐츠 ID 이전의 제품 기기 범위는 Step 22 확인표를 따른다. [정책 및 게시 근거](#step-22-3-원본-정책-출처와-게시-근거-대조) · [Step 22 확인표](#step-22-7-확인표-완료-판정과-step-23-인계-2026-12-27)

#### APK 및 기기 관측 기준

로컬 APK 6개의 SHA-256을 기존 기록과 대조했다. 경로는 모두 `Builds/Android` 아래에 있다. 관측에 사용한 교체 전 APK의 지문은 당시 기록을 따른다.

|산출물과 SHA-256|보존할 관측 및 최종 대조 범위|
|---|---|
|Step11-4 `MorakMorak-SaveVerification.apk` · `ce34747057bd3be38749d8104e5223f460f6631013ffff69d29ed2203ff77807`|Step 11의 정적 APK·컴파일 기준이다. 이후 Android 내부 저장 경로와 신규 게시 오류 확인, 시작 이력 및 복귀 처리, 시작 UI가 변경됐다. 기기 중단 기준에는 Step 16 APK를 사용한다. [빌드 기준](#step-11-4-결과-2026-12-24) · [저장 경로 변경](#step-12-2-android-저장-경로-수정-2026-12-24)|
|Step12 `MorakMorak.apk` · `ea3006da1b76bcca18bd983d29abfb14782f53c52999a9d10f4d7ff5324bbf32`|일반 슬롯의 빈 슬롯 승인, 저장, 정상 회전 및 재실행은 각 실행 당시 APK와 연결돼 있다. 빈 슬롯 확인과 회전 실증에는 같은 경로의 이전 지문도 사용했다. 현재 로컬 파일은 Step 12 최종 재실행과 Step 13의 최초 비교 기준이다. [빈 슬롯 확인](#step-12-2-재검증-결과-2026-12-24) · [회전](#step-12-4-회전-검증-결과-2026-12-25) · [재실행](#step-12-5-정상-재실행-결과와-인계-2026-12-25)|
|Step13 `MorakMorak.apk` · `626bd26f96b674c699131e80510122c5e91b6350713d4075f2c5f91d9c508378`|API 37 일반 슬롯의 복귀·새 프로세스 복원에서 영수증과 소비 위치를 대조한 기준이다. Step 13의 시작 이력 판단과 실시간 생산 대기 구간 처리 변경을 반영한다. 이후 시작 안내에 오류 필드를 추가하고 개발용 화면 표시를 비활성화했으므로 최종 일반 APK의 시작 화면과 설정은 추가 대조 대상이다. 기존 영수증·수명 관측은 비교에 사용한다. [슬롯 검토](#step-13-2-저장-슬롯-재검증-2026-12-25) · [복귀 및 재실행](#step-13-6-완료-판정과-인계-2026-12-25) · [UTC 대조](#step-20-5-android-utc와-수명-전환-대조)|
|Step14 `MorakMorak-BlockedProductionVerification.apk` · `6ab0228300d4684a38dbf321d3ad01710cf45a8c03210660ee85e871b1d2ccad`|자동 생산 차단에서 지급·영수증·승인 소비 0의 비교 기준이다. Step 15 UI 변경 전 산출물이므로 화면은 별도로 대조한다. 저장 원장 비교에는 세대 20·21 및 후속 세대 28을 사용한다. [차단 기기 결과](#step-14-4-완료-판정-2026-12-25)|
|Step15 `MorakMorak-BlockedLocalSaveVerification.apk` · `689e08e240671d8cbfd72fcf442e853d99f9fadf0b391107c41cc140a0d39f8a`|UI 수정 후의 로컬 저장 차단 기준이다. 이전 APK와 수정 APK에서 같은 시작 차단이 관측됐다. 수정본에서 `restore.localSave` 표기와 하단 표시 제거를 확인했다. 내부 저장 루트의 슬롯·새 진행 파일 부재를 비교에 사용한다. [차단 및 화면 결과](#step-15-4-완료-판정-2026-12-26)|
|Step16 `MorakMorak-SaveVerification.apk` · `a92daf487f74162b52d68ca68ec009e6bfbf4ff77584670a97b5b8d9bc83ae7a`|정상 검증 구성·API 37·Arm64의 기존 기기 근거다. 게시 전 중단, W5/W6 프로세스 종료, 빈 슬롯과 부분 임시본, 복원·수리와 보류, W5/W6 OS 재부팅에 같은 APK를 사용했다. 검증 슬롯의 파일·게시 근거·진단과 경로별 보장을 비교한다. 물리 전원 중단은 미실증이다. [게시 전 중단](#step-16-5-완료-판정과-인계-2026-12-26) · [W5/W6](#step-17-8-완료-판정과-인계-2026-12-26) · [슬롯 상태](#step-18-5-완료-판정과-인계-2026-12-26) · [복원·수리](#step-19-9-완료-판정과-인계-2026-12-27) · [재부팅](#step-21-9-보장-판정과-인계-2026-12-27)|

#### 변경 영향과 후속 대조

- Step 13·14 APK 이후 수정 시각이 확인된 런타임 C#은 `PrototypeGameBootstrap.cs`와 `PlayerSavePrompt.cs`다. Step 15에서 확인한 개발 표시 비활성화와 사전 제작 안내 변경에 해당한다. Step 15·16 APK 이후 위 635개 범위에서 수정 시각이 더 늦은 입력은 Step 20의 원장·시간·생산 테스트 C# 4개와 `ProjectSettings.asset`이다. 런타임 C#과 제품 정책에는 해당하는 수정 시각이 없었다. Player 설정 차이는 Step 23-3에서 해당 APK의 빌드 기록과 대조한다. 파일 시각은 변경 위치를 좁히는 보조 자료이며 APK와 작업 트리의 전체 입력 일치 여부는 보류한다. [UI 수정 기록](#step-15-3-기기-확인-기록-2026-12-25) · [Step 20 변경과 실행](#step-20-6-완료-판정과-인계-2026-12-27)
- Step 11의 전체 Edit Mode 4,018건(그중 Phase 3 407건)은 당시 컴파일과 XML 기록으로 유지한다. Step 13의 복귀·수명 선택 실행, Step 20의 UTC·상한·생산 선택 실행 9건, Step 22의 확인표와 호스트 fixture는 각각의 범위에 연결했다. 현재 로컬 XML은 Step 20-4의 지문 `447fe775cefe8cf09f8225f5be511aae74b5e28605ff3b35452d0f23367a1224`와 일치하며 통과 1건을 담고 있다. 4,031건은 Step 20에서 확인한 예정 등록 수다. Step 23-2에서 최종 등록과 실행 범위를 다시 대조한다. [전체 실행](#step-11-3-최종-실행-결과-2026-12-24) · [복귀 회귀](#step-13-5-테스트-대조-결과-2026-12-25) · [Step 20 실행](#step-20-6-완료-판정과-인계-2026-12-27) · [Step 22 확인표](#step-22-7-확인표-완료-판정과-step-23-인계-2026-12-27)
- 위 지문과 시나리오별 기록을 Step 23-2~23-6의 비교 기준으로 인계한다. 최종 프로필·Player 설정·일반 APK의 최신 표시, 실제 실행 기록의 범위와 기존 미실증 항목은 후속 대조에서 판정한다. Step 23-1을 완료했다. 이 실행 단위에 필요한 수동 작업은 없다.

### Step 23-2 정적 검사와 Unity 실행 범위 대조 (2026-12-27)

Windows PowerShell 5.1에서 현재 작업 트리와 설치된 Unity 6000.3.5f2의 참조 DLL 메타데이터를 사용했다. 명령은 `Tools/Validation`의 기존 스크립트를 실행했고 C# 분석은 구문·타입 바인딩을 확인했다. Unity 컴파일과 Edit Mode 실행 근거는 아래 기존 기록을 사용했다. [검증 도구](../../../../../Tools/Validation/README.md)

|실행 명령|종료 코드와 결과|
|---|---|
|`Test-CSharpAnalysis.ps1` 기본, `-SaveVerificationProfile AndroidRelease`, `-SaveVerificationProfile AndroidVerification`|각각 0. 기본 소스 559개에서 오류·경고 0건. Android 두 프로필은 각각 소스 347개와 검증 경계 8개를 대조했다. 오류 0건이며 `ThemeAssetCatalogV2._descriptor`, `_validatedFingerprint`의 기존 CS0649 경고가 프로필마다 총 2건 재현됐다. [이전 분석 기준](#step-11-4-사전-검사-2026-12-24)|
|`Test-Architecture.ps1`, `Test-StaticProject.ps1`|각각 0, 오류 0건. 시스템 10개와 예정 어셈블리 8개, 문서·상대 링크 및 제품 asmdef 8개를 대조했다.|
|`Test-ProjectBaseline.ps1`|1. 경로를 프로젝트 상대 경로로 비교한 결과 오류 6건 모두 `Assets/Settings/Renderer2D.asset`의 등록된 미해결 GUID와 일치했다. 신규 오류와 미생성 스크립트 메타 지적은 0건이다. 엄격 기준선 검사의 실패와 기존 지적의 열린 상태를 유지한다. [기존 GUID 지적](../../../../../Tools/Validation/KnownFindings.json)|
|`Test-Phase02Contracts.ps1`|0, 등록 오류 0건. 메서드 1,495개에서 전체 예정 4,031건을 확인했다. Roadmap 03 Phase 2는 1,123건, Phase 3은 413건이다.|
|`Test-TimePolicy.ps1 -JsonReport`, `Test-SavePolicyCases.ps1 -JsonReport`, `Test-OfflinePolicyCases.ps1 -JsonReport`|각각 0. 시간 89건, 저장 구조 64건, 오프라인 정책 55건 통과.|
|`Test-SavePolicyCrossCases.ps1 -JsonReport`, 같은 명령에 `-OfflineLedger` 추가|각각 0. 저장 교차 검증 56건과 오프라인 원장 53건 통과. 원장 검증에는 승인 소비·상한·효과 경계 사례가 포함된다.|
|`Test-PrototypeGame.ps1` 기본 및 `-SkipFixtures`로 Step 14·15의 구성·정책 지정|각각 0, 오류 0건. 정상 제품 결합과 두 기능 차단용 JSON 구성을 대조했다.|

|현재 등록과 이전 실행의 차이|확보된 실행 근거와 후속 범위|
|---|---|
|Step 11 전체 4,018건 → 현재 예정 4,031건|2026-12-24의 사용자 컴파일 성공과 XML의 전체 4,018건 통과(Phase 3 407건, 실패·건너뜀 0건)를 과거 기준으로 유지한다. 그 이후의 전체 Edit Mode 실행 기록은 확보되지 않았다. [전체 실행 기록](#step-11-3-최종-실행-결과-2026-12-24)|
|Step 12 저장 루트 사례 6건 추가|현재 `PrototypeProductStorageSelectionTests.AndroidRootSelectionPreservesExistingSaveEvidence`에 레거시 파일 부재·잠금만 존재·저장본·알 수 없는 증거·양쪽 충돌·접근 불가의 6개 매개변수가 있다. 이 6건의 사용자 Edit Mode 실행 근거는 확인되지 않았다. Step 23-8 전체 실행에서 직접 대조할 항목으로 지정한다. [추가 기록](#step-12-2-android-저장-경로-수정-2026-12-24) · [대상 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductStorageSelectionTests.cs)|
|Step 13 전면·복귀 대기열 사례 2건 추가|당시 XML에서 `ForegroundTicksDrainPendingSegmentsBeforeObservingMoreTime`과 `ResumeDrainsPendingForegroundSegmentsBeforeSettlingOffline` 2건이 통과했다. 별도 수명·복원 6건은 Step 13-5의 XML 및 사용자 보고 범위를 유지한다. [선택 실행 기록](#step-13-5-테스트-대조-결과-2026-12-25)|
|Step 20 UTC·상한·생산 사례 5건 순증|세 선택 실행의 XML에 UTC 4건, 상한 4건, 생산 1건 통과가 기록돼 있다. 최신 로컬 XML의 SHA-256은 `447fe775cefe8cf09f8225f5be511aae74b5e28605ff3b35452d0f23367a1224`이며 생산 사례 `CappedSettlementRecordsOnlyApprovedProductionAndConsumption` 1건 통과, 실패·건너뜀 0건을 직접 확인했다. [시간·정산 실행 기록](#step-20-6-완료-판정과-인계-2026-12-27)|

- Step 23-2의 정적 검사와 실행 기록 대조를 완료했다. 현재 단계의 수동 작업은 없다. Step 23-8에서 변경 범위가 확정된 후 사용자가 최종 소스를 Unity Editor에서 임포트해 스크립트 컴파일과 Console의 예상치 못한 오류·경고 여부를 확인하고, **Window > General > Test Runner > EditMode > Run All**로 최종 전체 실행을 확보한다. 발견·실행·성공·실패·건너뜀과 `TestResults.xml`을 대조한다. 현재 예정 수 4,031건을 기준으로 해당 시점의 등록과 실제 발견을 비교하며, 저장 루트 6건 포함 여부를 확인한다. 기존 테스트의 코드와 실행 시점 차이를 포함하므로 과거 전체 수와 선택 실행 수를 합산하지 않는다.

### Step 23-3 APK와 시나리오 구성 대조 (2026-12-27)

- 로컬 APK 6개의 SHA-256은 Step 23-1 표와 일치했다. Unity 6000.3.5f2의 Android SDK Build Tools 36.0.0에서 `aapt2 dump badging`과 `apksigner verify --print-certs`가 각각 모두 종료 코드 0이었다. 6개 모두 패키지 `com.morakmorak.prototype.game0003`, 버전 1.0(코드 1), 최소 API 25·컴파일/대상 API 36, `UnityPlayerGameActivity`, `arm64-v8a` 및 `libil2cpp.so`를 확인했다. 서명 인증서 SHA-256도 6개가 동일했다. 같은 패키지와 서명을 사용하는 격리 시험은 AVD별 앱 데이터를 기준으로 비교한다. [전체 APK 지문과 파일명](#step-23-1-최종-소스와-기존-검증-기준-2026-12-27)
- 일반 Step 12·13 APK는 매니페스트에서 `debuggable`이 설정되지 않았고 IL2CPP 메타데이터에 `AndroidSaveVerification`, `morakmorak.saveVerification`, `before-w4`, `after-current-name`, `after-w6`가 없었다. Step 11-4·14·15·16 APK는 `debuggable`이 설정됐고 5개 표식이 모두 있었다. 해당 코드의 빌드 조건은 Android 플레이어, Development Build 및 `MORAKMORAK_SAVE_VERIFICATION`이다. 현재 **Android Save Verification** 프로필과 보관된 Android 플레이어 응답 파일에서 개발 빌드와 검증 기호를 확인했다. 슬롯은 일반 `game-0003 / slot-0001`, 검증 `game-0003 / slot-0002`다. [검증 조건](../../../../../Assets/MorakMorak/Runtime/Contracts/AndroidSaveVerification.cs) · [부트스트랩](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeGameBootstrap.cs) · [기존 검증 프로필 기록](#step-11-4-결과-2026-12-24)
- Step 15 업데이트본과 Step 16 정상 검증본은 매니페스트·`libil2cpp.so`·`libunity.so`·IL2CPP 메타데이터의 항목별 SHA-256이 각각 일치했고, `data.unity3d`의 지문은 달랐다. Step 12·13과 Step 14·15도 각 쌍의 매니페스트는 일치했으나 `libil2cpp.so`와 메타데이터 지문은 달랐다. 정책과 구성의 연결은 보관된 빌드 입력, 기기 진단 및 저장 출처를 근거로 삼았다. Unity 데이터 묶음은 바이트 지문만 계산했다.
- 소스의 SAVE·OFFLINE·TIME·NUMERIC 제품 리소스 위치와 정상·차단 조합을 대조했다. Step 21 W6 재부팅 후 첫 실행 전 저장본의 제품 정책 및 오프라인 정책 출처는 Step 23-1에 기록한 현재 원본 바이트 지문과 각각 일치했다. Step 14는 보관된 원장의 자동 생산 차단과 보유량 1, Step 15는 `restore.localSave` 시작 거절과 슬롯 미생성으로 구성 적용을 대조했다. Step 15의 신규 진행 원장은 관측되지 않아 해당 APK를 통한 저장 정책 출처 대조는 근거가 없다. APK에 든 개별 정책 리소스의 바이트 일치는 미확인이다. [제품 리소스와 출처](#step-22-3-원본-정책-출처와-게시-근거-대조) · [W6 파일](#step-21-3-w6-os-재부팅-결과)

|관측과 APK|구성·기기 및 재사용 범위|
|---|---|
|Step 11-4 정상 검증|개발 빌드·검증 기호가 연결된 초기 산출물이다. 정적 프로필 근거에 사용한다. 중단점 실행과 재부팅의 기기 근거는 이후 Step 16 APK에 연결한다.|
|Step 12 일반 시작·저장·회전|정상 제품 구성·정책, API 37 AVD의 일반 슬롯이다. 빈 슬롯 안내와 명시 승인, 저장 및 회전은 시점별로 실제 설치 지문에 연결한다. 현재 폴더의 Step 12 APK는 최종 정상 재실행과 Step 13 초기 비교 기준이다. [Step 12 최종 기록](#step-12-5-정상-재실행-결과와-인계-2026-12-25)|
|Step 13 일반 복귀·재실행|정상 제품 구성·정책, API 37 AVD의 일반 슬롯이다. 일반 APK의 복귀 2건과 새 프로세스 1건, UTC·영수증·소비 위치 관측에 사용한다. Step 15까지의 시작 안내 변경을 포함한 최종 일반 APK는 미확보다. [복귀·재실행](#step-13-6-완료-판정과-인계-2026-12-25)|
|Step 14 자동 생산 차단|**Android Save Verification**과 `Step14BlockedProductionGame.json`·`Step14OwnedAutomationPolicy.json`, 별도 Medium Phone의 검증 슬롯이다. 복귀 지급·영수증·소비 0의 근거로 사용한다. 시작 안내 변경 전 산출물이다. [차단 결과](#step-14-4-완료-판정-2026-12-25)|
|Step 15 로컬 저장 차단|**Android Save Verification**과 `Step15BlockedLocalSaveGame.json`·`PrototypePolicy.json`, 별도 `Medium_Phone_Step_15`의 검증 슬롯이다. 현재 APK는 UI 수정 후 설치 지문과 일치한다. 시작 차단·내부 슬롯 미생성과 화면 관측에 사용한다. [차단 결과](#step-15-4-완료-판정-2026-12-26)|
|Step 16 정상 검증 및 Step 17~19·21|**Android Save Verification**과 정상 제품 구성·정책, API 37·Arm64 앱 프로세스의 격리 검증 슬롯을 사용했다. 게시 전 중단, W5/W6, 시작 잔여 파일, 복원·수리 및 보류 결과에 사용한다. Step 21의 ext4 `/data`와 OS 재부팅에 해당하는 파일 보존 보장을 대조하며 물리 전원 중단은 미실증으로 유지한다. [정상 검증 구성](#step-16-1-정상-저장-기준-준비-2026-12-26) · [프로세스 종료](#step-17-8-완료-판정과-인계-2026-12-26) · [OS 재부팅](#step-21-9-보장-판정과-인계-2026-12-27)|

- `Test-AndroidPreparation.ps1`은 종료 코드 0, 오류 0건이며 현재 Player 설정의 앱 ID·Editor 버전·SDK·ABI와 API 37 AVD 이미지 입력을 확인했다. 현재 `ProjectSettings.asset`의 기준 커밋 대비 추적 차이는 Android 기본 텍스처 압축 항목이며 Step 11 기록에도 해당 설정 추가가 있다. Step 16 APK 직후의 파일 수정 시각만으로 새 저장 동작 변경이나 당시 압축값을 확정할 수 없다. 매니페스트·바이너리·기기 관측으로 확인된 범위를 위 표에 기록했다. [Step 11 설정 기록](#step-11-5-결과-2026-12-24) · [준비 검사](../../../../../Tools/Validation/Test-AndroidPreparation.ps1)
- Step 23-8에서 최종 일반 APK가 필요하다. Unity Editor의 **Build Profiles**에서 일반 Android 설정을 선택하고 **Development Build**를 끈다. 전역 및 프로필 스크립팅 기호에 `MORAKMORAK_SAVE_VERIFICATION`이 빠져 있는지 확인한다. **PrototypeGameBootstrap**의 **Configuration**은 `PrototypeGame.json`, **Policy**는 `PrototypePolicy.json`을 사용한다. `Builds/Android/Roadmap03-Phase03-Step23/MorakMorak.apk`에 빌드해 최종 일반 시작과 표시를 확인할 산출물로 사용한다. 영향 범위상 검증 APK 재빌드가 필요해지면 **Android Save Verification**의 Development Build·검증 기호를 사용하고 같은 폴더에 일반 APK와 이름을 구분해 보존한다. 재현에 필요한 차단 구성 연결과 복구 절차는 해당 Step 기록을 따른다. [자동 생산 차단 연결](#step-14-2-격리-실행-준비-결과-2026-12-25) · [로컬 저장 차단 연결](#step-15-2-격리-실행-준비-결과-2026-12-25)
- APK·프로필·기기 관측의 범위를 확정해 Step 23-3을 완료했다. 이 단계에 필요한 수동 작업은 없다.

### Step 23-4 시작과 기능 차단 시나리오 대조 (2026-12-27)

Step 23-3에서 식별한 일반 APK, Step 16 정상 검증 APK, Step 14·15 차단 APK의 기존 기기 관측을 현재 소스의 분기 및 Edit Mode 단언과 대조했다. C는 현재본, B는 직전 정상본, T는 임시본이다.

|시나리오|현재 경로와 테스트 단언|기기 근거 및 판정|
|---|---|---|
|전체 부재와 명시적 새 게임 승인|복구가 `NoData`를 반환하고 `AtomicCreate` 확인을 통과하면 현재 슬롯의 새 게임 선택을 제공한다. 현재 대기 중인 선택을 승인해야 `StartNewGame`으로 진입한다. `EmptySlotWaitsForItsOwnOneTimeApproval`은 승인 전 세션 미공개, 해당 슬롯의 선택, 승인 후 최초 저장 요청과 선택 재사용 거절을 단언한다. [시작 구현](../../../../../Assets/MorakMorak/Runtime/Bootstrap/PrototypeProductController.Startup.cs) · [시작 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductStartupTests.cs)|Step 18-2 검증 슬롯은 승인 전에 0바이트 잠금만 있었고, 승인 후 플레이 화면과 C 세대 1을 확인했다. B·T·격리본·게시 근거는 부재했다. Step 12 일반 슬롯도 승인 후 진입했고 새 프로세스에서 자원 1을 복원했다. 일반 APK의 내부 파일 읽기 제한으로 승인 직후 세대와 B 부재 관측은 Step 18 검증 APK 범위로 유지한다. [일반 슬롯](#step-12-3-기기-관측-결과-2026-12-24) · [승인 전후 파일](#step-18-2-새-게임-승인-전후-확인-2026-12-26)|
|부분 T만 있는 슬롯|복구는 `StorageRecoveryEvidenceHeld`(`storage.temporary`)로 입장을 보류한다. `EvidenceOrDamageWithoutAValidCurrentOrBackupIsNotAnEmptySlot`와 `HeldSlotNeverOffersNewGameOrPublishes`의 단언은 빈 슬롯 선택과 자동 게시를 차단하는 경계를 확인한다. [복구 구현](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveRecovery.cs) · [복구 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveRecoveryTests.cs) · [시작 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductStartupTests.cs)|Step 18-3 화면과 진단이 일치했다. 입장과 새 게임 선택은 보류됐고, 실행 전후 1바이트 T의 지문이 같았다. 잠금 이외의 새 진행 파일은 관측되지 않았으며 C/B는 생성되지 않았다. [부분 T 관측](#step-18-3-부분-t-검증-결과-2026-12-26)|
|정상 C와 부분 T가 있는 슬롯|유효한 현재본은 `ReadReady`로 복원하고 `StorageMaintenanceRequired`(`storage.directory`)로 저장을 보류한다. `PartialTemporaryAllowsOnlyVerifiedCurrentAndRetainsAllEvidence`는 현재본 선택, 원본 보존 및 게시·정리 호출 0회를 단언한다. [복구 구현](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveRecovery.cs) · [시작 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductStartupTests.cs)|Step 18-4에서는 C 세대 19로 입장해 전면 생산이 진행됐다. 자동 저장 평가 주기 30초를 넘겨도 C·B·T·게시 근거의 지문이 같았고 새 저장 세대, T 승격 및 원본 삭제가 없었다. [복원 및 쓰기 보류 관측](#step-18-4-정상-c와-부분-t-검증-결과-2026-12-26)|
|자동 생산 요청 Off에서 같은 프로세스 복귀|오프라인 생산은 자동 생산과 로컬 저장에 의존한다. 자동 생산 Off로 인해 과거 가용성 검토에서 제외된 구간은 `HistoricalPolicyBlocked`로 분류된다. `CloseWithoutAward`는 구간 종료 기록의 저장 회전을 허용한다. `DependencyBlocksRetainTheirPathsAndAvoidStorageProbes`는 의존 경로와 오프라인 저장 capability 조회 생략을, `VerifiedPastOffOrUnsupportedIsExcluded`는 과거 구간 제외를 단언한다. `ExplicitOfflineOffClosesTheBoundaryWithoutAReceiptAndReopensInput`은 오프라인 기능 자체 Off 입력으로 무지급 종료 경로를 대조한다. [복귀 처리](../../../../../Assets/MorakMorak/Runtime/Application/SessionSavePump.Offline.cs) · [단언과 근거](#step-14-1-정적-대조-결과-2026-12-25)|Step 14에서는 자동화 1을 보유한 상태에서 69.144211초가 전부 제외됐다. 세대 20→21의 원장에서 지급·새 영수증·승인 소비 증가가 모두 0이고, B는 직전 C와 일치했다. 세대 28에도 같은 제외와 소비 위치가 보존됐다. 무지급 판정의 근거는 저장 원장과 생산 획득 기록이다. [자동 생산 차단 관측](#step-14-4-완료-판정-2026-12-25)|
|로컬 저장 요청 Off에서 시작|복원 요청 입장 검사에서 `FeatureUnavailable`(`restore.localSave`)로 중단해 슬롯 파일 읽기, 시작 선택과 세션 공개 이전에 멈춘다. Android 저장 루트 선택과 포트 조립은 그보다 먼저 실행될 수 있다. `Evaluate_LocalSaveOffOrServiceMissing_BlocksWithoutAnApplicableCandidate`와 제품 의존성 테스트는 진단과 복원 후보 부재, 오프라인 기능 차단을 단언한다. [복원 진입](../../../../../Assets/MorakMorak/Runtime/Application/SessionProgressRestore.cs) · [입장 검사](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveAdmission.cs) · [단언과 근거](#step-15-1-정적-대조-결과-2026-12-25)|Step 15 첫 실행과 UI 수정본 실행에서 같은 차단을 확인했다. 내부 `files` 루트는 비어 있었고 신규 슬롯·진행 파일·게시 근거·지급 채택이 관측되지 않았다. 입장 실패로 소비를 기록할 원장이 생성되지 않았다. 당시 외부 레거시 경로는 미관측이다. [로컬 저장 차단 관측](#step-15-4-완료-판정-2026-12-26)|

- 읽기 전용 PowerShell 검사에서 Step 18의 보관 입력 목록이 0개·1개·4개임을 확인했다. 두 부분 T는 동일한 1바이트 `{`이며 C와 게시 근거는 동일한 바이트다. C 세대 19와 직계 부모 B 세대 18, C의 영수증 1건도 대조했다. Step 14·15 JSON은 각각 자동 생산과 로컬 저장 요청만 정상 구성과 다르며 Step 14 정책은 자동화 1의 초기 보유량만 0에서 1로 다르다. 기존 기기 기록은 파일과 관측 시점으로 연결했고 위 테스트는 현재 소스 단언으로 확인했다. [보관 입력 기준](#step-18-1-시작-상태-준비-기록-2026-12-26) · [정적 검사와 기존 실행 범위](#step-23-2-정적-검사와-unity-실행-범위-대조-2026-12-27)
- 대조한 시작·보류·차단 경로에서 신규 불일치가 확인되지 않아 Step 23-4를 완료했다. 이번 단계에 필요한 수동 작업은 없다. Step 23-8의 최종 일반 APK는 별도 격리 앱 데이터에서 빈 슬롯 안내와 명시 승인 후 진입을 다시 확인한다. Step 14·15·18의 시험 구성은 관련 코드나 구성의 변경이 확인될 때 영향받은 사례를 재검증한다. [최종 일반 APK 설정](#step-23-3-apk와-시나리오-구성-대조-2026-12-27)

### Step 23-5 게시·복원·수리와 저장 포트 보장 대조 (2026-12-27)

Step 16 정상 검증 APK와 API 37 AVD의 격리 슬롯 `game-0003 / slot-0002`에서 확보한 기기 결과를 현재 Android 저장 경로와 대조했다. C는 현재본, B는 직전 정상본, T는 임시본, Q는 격리본이다. A는 게시 직전 C, P는 게시 직전 B, N은 게시 후보를 뜻한다. [APK·슬롯 대조](#step-23-3-apk와-시나리오-구성-대조-2026-12-27)

|중단 경계|보관 파일과 기존 첫 실행 관측|현재 경로와 판정|
|---|---|---|
|Step 16 파일 게시 전, `before-w4`|C 세대 13·B 세대 12에 영수증이 없고, 지급 후보가 있는 세대 14는 T로 남았다. 게시 근거는 없었다. 재실행은 `CompatibilityReviewRequired`(`#/payload/ledger`, 상세 `StartupLedgerWitnessUnavailable`)로 보류됐다.|W5 미진입 마커와 C/B 보존을 근거로 게시 효과를 `NotApplied`로 판정한다. 반환값은 미관측이며 T의 후보 지급은 채택되지 않았다. [게시 전 중단](#step-16-5-완료-판정과-인계-2026-12-26)|
|Step 17 W5, C 이름 변경 뒤 프로세스 종료|C=N 세대 9, B=P 세대 7, 회전 사본=A 세대 8 및 N과 동일한 게시 근거가 보존됐다. 재실행은 `StorageRecoveryEvidenceHeld`(`storage.directory`)였다.|다음 디렉터리 동기화 진입 전에 종료됐고 호출 반환은 미관측이다. 게시 결과는 `OutcomeUnknown`으로 판정한다. 후보 지급 634가 파일에 남았으며 입장·추가 쓰기·지급은 보류됐다. [W5 관측](#step-17-3-새-프로세스-관측-결과-2026-12-26)|
|Step 17 W6, 파일 확정 뒤 라이브 채택 전 종료|C=N 세대 19, B=A 세대 18 및 게시 근거가 보존됐다. 재실행에서 지급 317의 영수증과 소비 위치 `158252751/500000`초를 복원했다.|W6 확인과 `DirectorySync, AtomicReplaceWithBackup`이 관측됐다. `ReadReady`로 확정 파일과 원장을 복원했고 후속 세대 21까지 같은 범위의 재지급은 없었다. [W6 관측](#step-17-7-새-프로세스-관측-결과-2026-12-26)|
|Step 21 W5, OS 재부팅|C=N 세대 5, B=P 세대 3, 회전 사본=A 세대 4, 게시 근거 및 잠금이 재부팅 전후 같았다. 첫 실행에서 `StorageRecoveryEvidenceHeld`(`storage.directory`)였다.|Android API 37·Arm64 앱 프로세스·ext4 `/data`의 해당 경계에서 부분 변경 파일의 보존을 확인했다. 최종 동기화 전이므로 게시 결과 불명이며 입장·쓰기·지급은 보류됐다. 지급 후보 102는 후보 파일에만 남았다. [재부팅 전후](#step-21-6-w5-os-재부팅-결과) · [첫 실행](#step-21-7-w5-첫-실행-결과)|
|Step 21 W6, OS 재부팅|C=N 세대 4와 B=A 세대 3, 게시 근거 및 잠금이 재부팅 전후 같았다. 첫 실행에서 지급 244의 영수증과 소비 위치 `244117827/1000000`초를 복원했다.|위 AVD 환경에서 W6 확정 파일과 `ReadReady` 복원을 확인했다. 후속 세대 5에서도 영수증은 1건이고 같은 범위의 재지급은 없었다. [재부팅 전후](#step-21-3-w6-os-재부팅-결과) · [첫 실행](#step-21-4-w6-첫-실행-결과)|

|복원·수리 입력|현재 판정과 기기 근거|
|---|---|
|손상 C와 유효 B|사용자의 첫 승인으로 B 세대 19가 세션에 적용됐다. 별도 수리 승인 전 C/B·게시 근거는 변경되지 않았다. 수리 후 C·B·게시 근거는 기존 B와 같은 바이트였고 Q는 기존 손상 C 1바이트를 보존했다. `WriteConfirmed` 후에도 쓰기는 보류됐으며 재실행에서 `StorageRecoveryEvidenceHeld`(`storage.quarantine`)와 파일 5개 보존을 확인했다. 현재 소스의 별도 수리 요청·쓰기 보류와 일치한다. [수리와 재실행](#step-19-9-완료-판정과-인계-2026-12-27) · [수리 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductRepairTests.cs)|
|서로 다른 계보의 정상 파일|세대 8 C와 다른 계보의 세대 17 B에서 `InconsistentSaveHistory`(`storage.previousNormal`)가 표시됐다. 파일을 보존하고 시작 승인을 제공하지 않는 분기에 대응한다. [계보 진단](#step-19-6-계보-불일치-검증-결과) · [시작 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductStartupTests.cs)|
|정책 출처 지문 불일치|정책 출처 지문을 바꾼 C에서 `CompatibilityReviewRequired`(`#/payload/provenance`)가 표시됐고 C/B는 보존됐다. 원본 정책 출처가 확인돼야 하는 판정에 대응한다. [정책 진단](#step-19-7-정책-지문-불일치-검증-결과) · [호환 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveCompatibilityTests.cs)|
|원장 게시 근거 누락|세대 19 C의 영수증이 있어도 독립 게시 근거를 확인할 수 없어 `CompatibilityReviewRequired`(`#/payload/ledger`)로 시작·추가 쓰기·지급 채택이 보류됐다. C/B가 보존됐고 게시 근거가 새로 생성되지 않았다. [원장 진단](#step-19-8-게시-근거-누락-검증-결과) · [원장 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveRestoreValidationTests.cs)|

- 읽기 전용 PowerShell로 Step 16의 현재본·이전본·임시본의 세대와 영수증 수를 확인했다. Step 17의 중단 시점과 종료 후, Step 21의 재부팅 전과 첫 실행 전에서 W5 5개·W6 4개 쌍의 파일명·길이·SHA-256이 각각 일치했다. W5에서는 회전 사본이 N의 직계 부모였고 W6에서는 B가 N의 직계 부모였다. 네 쌍의 게시 근거 본문은 해당 C와 일치했다. Step 19 인덱스의 원본 6개·입력 4종 및 수리 출력 5개의 기대 바이트도 대조했다.
- 포트는 실제 소유 슬롯 경로에서 지원을 검사한다. Android는 신규 생성·C 부재 수리에 `AtomicCreate`, 정상 회전에 `AtomicReplaceWithBackup`, 손상 C 교체에 `AtomicRepairPreservingBackup`을 확인하고 해당 모드의 `DirectorySync`를 확인한다. 부재 수리와 손상 C 수리는 각각 별도 capability를 조회한다. 요청 모드가 지원되지 않으면 게시를 거절하므로 같은 앱이라도 다른 저장 경로의 보장으로 대체할 수 없다. W5에서 변경이 발생한 뒤 동기화나 반환이 불확실하거나 W6에서 재읽기가 일치하지 않으면, 일부 성공 신호만으로 확정하거나 지급을 채택하지 않는다. 실제 W6 회전에서 관측한 보장은 `DirectorySync, AtomicReplaceWithBackup`이다. 손상 C 수리의 기기 근거는 별도 승인과 확정 후 파일 보존이며, C 부재 수리 동작과 동기화·재읽기 실패 세부 결과는 기존 대역 테스트 단언 범위다. [Android 보장 판정](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidProgressSavePublication.cs) · [게시 및 동기화](../../../../../Assets/MorakMorak/Runtime/Infrastructure/AndroidSavePublicationExecution.cs) · [재읽기 검증](../../../../../Assets/MorakMorak/Runtime/Application/ProgressSaveWritePreparation.Verification.cs) · [W6 후 채택](../../../../../Assets/MorakMorak/Runtime/Application/SessionSavePump.Offline.cs)
- 프로세스 종료와 Android OS 재부팅의 기존 관측을 각각 연결했다. 물리 전원 중단 내구성과 다른 파일시스템·기기의 경로별 지원은 이번 대조에서 미실증이다. 비교한 시작·쓰기·지급 결과에 신규 불일치가 확인되지 않아 Step 23-5를 완료했다. 이 단계에 필요한 수동 작업은 없다. 관련 포트나 복구 경로가 바뀌면 Step 23-7에서 영향 범위를 확정하고 Step 23-8에서 해당 검증 APK와 중단점을 다시 대조한다. [전원 중단 범위](#step-21-8-전원-중단-검증-범위)

### Step 23-6 수명·시간·정산 및 후속 데이터 대조 (2026-12-27)

#### 정상 복귀·재실행과 지급

Step 13 일반 APK의 기존 진단에서 구간 6·7·8의 UTC 시작·종료 틱을 다시 뺐다. 1초당 10,000,000틱을 기준으로 유리수 초와 교차 곱해 승인 길이와 소비 위치가 일치함을 확인했다. 세 구간은 양수이고 서로 겹치지 않으며 86,400초 미만이다. 자동화별 지급량의 합을 대조했다. [기기 관측](#step-20-5-android-utc와-수명-전환-대조) · [APK·슬롯 기준](#step-23-3-apk와-시나리오-구성-대조-2026-12-27)

|관측|UTC 경과 틱|승인 길이와 소비 위치(초)|지급과 복원|
|---|---:|---:|---|
|일반 슬롯 · 구간 6 · 같은 프로세스 복귀|144,685,580|`7234279/500000`|28+320+600 = 948, 세대 41|
|일반 슬롯 · 구간 7 · 같은 프로세스 복귀|194,240,300|`1942403/100000`|38+400+600 = 1,038, 세대 64|
|일반 슬롯 · 구간 8 · 새 프로세스|285,595,600|`713989/25000`|56+560+1,200 = 1,816, 세대 73. 구간 6·7은 같은 영수증 ID·범위·소비 위치를 복원했고 지급 채택 기록은 0회였다. [새 프로세스 관측](#step-13-4-재실행-검증-결과-2026-12-25)|
|검증 슬롯 · Step 17 W6 · 프로세스 종료|3,165,055,020|`158252751/500000`|세대 19의 영수증 1건, 지급 317. [첫 복원](#step-17-7-새-프로세스-관측-결과-2026-12-26)|
|검증 슬롯 · Step 21 W6 · OS 재부팅|2,441,178,270|`244117827/1000000`|세대 4의 영수증 1건, 지급 244. [첫 복원](#step-21-4-w6-첫-실행-결과)|

- 두 검증 슬롯의 W6 사본에서 `Suspend`→`Restart` UTC 경계, `rawDuration`, 승인 끝, 영수증 끝, 소비 위치와 정책 출처 지문을 파일에서 다시 대조했다. 후속 게시 세대와 재지급 부재는 Step 17·21의 첫 실행 및 후속 저장 기록으로 확인했다. 일반 슬롯의 영수증 근거는 당시 진단 기록이다. 중복 수명 콜백과 전면 생산 대기열 회귀는 Step 13-5의 선택 실행 근거에 연결된다. [기존 수명 회귀](#step-13-5-테스트-대조-결과-2026-12-25) · [게시 확정과 복원 범위](#step-23-5-게시복원수리와-저장-포트-보장-대조-2026-12-27)

#### 고정 입력 검증과 제품 연결

|확인 항목|현재 코드와 검증 범위|
|---|---|
|UTC 동일·역행·미측정 및 상한|Step 20의 UTC 4건에서 정상 진행, 동일 0초, 역행 0초·`ClockRollback`, 미측정·`RestartUtcUnavailable` 경계를 확인했다. 양의 경과가 없는 세 입력에는 승인·소비·영수증이 없었다. 제품 정책은 최초 부재 구간당 86,400초, 정산 배율 1이다. 상한 1틱 직전·일치·1틱 초과·1초 초과의 4건과 승인 초과·상한 재적용 거절은 고정 입력 근거다. 위 UTC 예외 3종과 정확한 상한 경계는 Android 미실증이다. [UTC 결과](#step-20-2-utc-재실행-경계-검증) · [상한 결과](#step-20-3-상한과-승인-순서-검증)|
|승인 생산·정확 나머지·분할 소비|Step 20의 승인 1초 사례에서 완료 1회, 개체 합산 3회, 나머지 `1/6`초, 지급 1 및 소비 위치 1초를 확인했다. 최신 XML에서 해당 테스트 1건을 다시 확인했다. 일괄 5초와 `1/3 + 4/3 + 10/3`초는 주기 `5/3`초와 기존 진행 `5/6`초에서 모두 완료 3회 및 나머지 `5/6`초다. `O10-split-and-retry`와 `O13-shared-progress`는 승인 소비와 원시 위치의 대응을 검증했다. 일부 소비 후 저장·복원과 기존 영수증 재등록 방지는 세션 테스트 단언에 연결한다. [생산 결과](#step-20-4-승인-구간의-생산과-지급-검증) · [분할 소비](#step-22-5-분할-소비와-정확-나머지-보존-대조) · [복원 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/SessionOfflineTimeRestoreTests.cs)|
|콘텐츠 ID 이전과 과거 정책 출처|이전 모델은 원본 소유·지문·읽기 버전을 승인에 고정하고 정확 수치·계보·소비 위치와 영수증을 보존하는 후보를 만든다. 실패 시 원본 보존은 테스트 단언으로 확인했다. 현재 제품 시작에는 콘텐츠 ID 이전의 적용·게시 연결이 없고, 제품 정책 보관본 경로 `ProgressPolicies/History`에 현재와 다른 원본은 확인되지 않았다. Android의 이전 적용·게시 및 과거 정책을 사용한 정산 복구는 미실증이다. 현재 정책의 출처 일치와 출처·게시 근거 부족 시 보류는 기존 기기 기록으로 확인한다. [이전 대조](#step-22-2-저장-스키마와-무손실-이전-대조) · [정책 출처](#step-22-3-원본-정책-출처와-게시-근거-대조) · [이전 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/ProgressSaveMigrationTests.cs)|
|기간제 효과 만료와 미지원 데이터|모델은 만료→생산→입력 순서를 적용한다. 호스트의 승인 4초 일괄·분할에서 완료 2회, 지급 3, 정확 나머지·효과 잔여 0초, 소비 위치 4초가 일치했다. 만료 효과의 재사용과 검증되지 않은 효과 입력은 거절됐다. 현재 제품 지원 등록에는 기간제 생산 부스트가 없고 제품 정산은 `effects: null`로 연결된다. 효과가 있는 정산 저장 후보는 `UnsupportedOfflineEffect`이며, 알 수 없는 `payload.effects`를 담은 v1 원본은 `UnknownField`로 보류한다. 효과가 포함된 Android 정산·저장·복원은 미실증이다. [효과 경계](#step-22-4-기간제-효과-만료와-생산-경계-대조) · [미지원 필드](#step-22-6-미지원-효과의-보존과-제품-노출-범위) · [제품 정산](../../../../../Assets/MorakMorak/Runtime/Application/GameSession.OfflineSettlement.cs) · [효과 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineProductionEffectTests.cs)|

- PowerShell에서 `Test-TimePolicy.ps1 -JsonReport` 89건, `Test-OfflinePolicyCases.ps1 -JsonReport` 55건, `Test-SavePolicyCases.ps1 -JsonReport` 64건, `Test-SavePolicyCrossCases.ps1 -JsonReport` 56건 및 같은 명령의 `-OfflineLedger` 53건을 다시 실행했다. 모두 종료 코드 0, 오류 0건이다. Step 20 기존 Edit Mode 선택 실행 9건과 호스트 fixture, 현재 소스의 테스트 단언을 각 확인 범위에 연결했다.
- 대조한 수명·정산 결과에 신규 불일치가 확인되지 않아 Step 23-6을 완료했다. 이 단계의 수동 작업은 없다. 영향을 받는 회귀와 최종 일반 APK의 확인 범위는 Step 23-7~23-8에서 확정한다. 제품에 연결되지 않은 이전·기간제 효과의 기기 검증과 고정 입력으로만 검증한 Android UTC·상한 경계는 해당 조건을 확보할 때 다시 판단한다. [후속 데이터 확인표](#step-22-7-확인표-완료-판정과-step-23-인계-2026-12-27)

### Step 23-7 실패 판정과 최종 재검증 범위 (2026-12-27)

- Step 23-2~23-6의 결과에서 현재 코드·설정 수정이 필요한 재현 실패를 확인하지 못했다. 시작·기능 차단, 저장 게시·복원·수리, 수명·정산의 기기 관측과 현재 분기가 일치했다. W5 결과 불명, 손상·근거 부족으로 인한 입장 및 쓰기 보류는 저장 증거를 지키는 계약에 해당한다. [시작·기능 차단](#step-23-4-시작과-기능-차단-시나리오-대조-2026-12-27) · [게시·복원·수리](#step-23-5-게시복원수리와-저장-포트-보장-대조-2026-12-27) · [수명·정산](#step-23-6-수명시간정산-및-후속-데이터-대조-2026-12-27)
- 엄격 기준선 검사의 Renderer2D 미해결 GUID 6건과 Android 정적 분석의 프로필별 기존 CS0649 경고 2건은 각각의 기존 기록으로 유지한다. 전체 Unity 실행과 최종 일반 APK의 부재는 남은 검증 항목으로 기록했다. 로컬 `TestResults.xml`은 Step 20-4의 기존 통과 1건이며, `Builds/Android/Roadmap03-Phase03-Step23/MorakMorak.apk`는 미확보다. [정적 지적과 실행 기록](#step-23-2-정적-검사와-unity-실행-범위-대조-2026-12-27) · [기존 GUID 지적](../../../../../Tools/Validation/KnownFindings.json)
- Step 23-1과 동일한 방법으로 소스·설정 635개와 구성·정책·UI·프로필 25개의 목록 지문을 다시 계산해 각각 일치함을 확인했다. 제품과 테스트 코드를 수정할 근거가 없어 이번 변경은 계획서와 작업 상태 기록에 한정했다. [비교 입력](#step-23-1-최종-소스와-기존-검증-기준-2026-12-27)

#### Step 23-8 실행과 완료 기준

|검증|사용자 실행 또는 확보할 기록|대조 기준|
|---|---|---|
|Unity 스크립트 컴파일과 Edit Mode|Unity Editor에서 임포트와 스크립트 컴파일이 끝난 뒤 Console의 예상치 못한 오류·경고를 확인한다. **Test Runner → EditMode → Run All**을 실행하고 발견·실행·성공·실패·건너뜀 수와 `TestResults.xml`을 확보한다.|현재 등록 4,031건과 실제 발견을 대조한다. `AndroidRootSelectionPreservesExistingSaveEvidence`의 여섯 사례를 포함하고 실패·건너뜀과 발견 차이가 있으면 사례별 원인을 확인한다. 기존 전체 실행과 선택 실행은 각 시점의 근거로 유지한다. [테스트 범위](#step-23-2-정적-검사와-unity-실행-범위-대조-2026-12-27)|
|최종 일반 APK|컴파일 확인 후 **Build Profiles**에서 일반 Android 설정을 사용하고 **Development Build**를 끄며 `MORAKMORAK_SAVE_VERIFICATION`이 전역 및 프로필에 없는지 확인한다. `PrototypeGameBootstrap`의 정상 연결은 **Configuration** `PrototypeGame.json`, **Policy** `PrototypePolicy.json`이다. `Builds/Android/Roadmap03-Phase03-Step23/MorakMorak.apk`에 빌드하고 사용한 프로필과 경로를 기록한다.|AI가 APK 지문·패키지·SDK·ABI·서명과 IL2CPP 메타데이터의 검증 표식 부재를 대조한다. 일반 슬롯 `game-0003 / slot-0001`을 확인한다. [일반 APK 설정](#step-23-3-apk와-시나리오-구성-대조-2026-12-27)|
|최종 일반 APK의 시작·저장·복귀 및 재실행|기존 검증 앱 데이터와 분리된 AVD에서 설치해 빈 슬롯 안내, 중앙 안내의 가독성과 **Start New Game** 승인 후 진입을 확인한다. 탭으로 자원 10을 모아 자동화 1을 구매하고 초당 생산 1, 전면 생산 및 30초 이상 플레이 후 Home 전환과 복귀를 확인한다. 앱을 종료하고 다시 열어 동일 슬롯에서 자동화와 진행이 복원되는지 확인한다. AVD 이름, 표시 결과, 예상치 못한 메시지가 있으면 코드와 필드를 기록한다.|기존 일반 APK의 정상 판정과 최종 빌드의 시작 안내·입력·저장·복귀를 대조한다. 화면의 자원 증가는 전면 생산과 오프라인 생산이 합쳐질 수 있다. 영수증 및 재지급 판정에는 기존 Step 13·17·21의 관측을 사용하고, 최종 일반 APK에서 확보 가능한 추가 진단은 해당 실행 범위로 기록한다. [시작 기준](#step-23-4-시작과-기능-차단-시나리오-대조-2026-12-27) · [복귀·재실행 기준](#step-23-6-수명시간정산-및-후속-데이터-대조-2026-12-27)|
|검증 APK와 기기 미실증 항목|Step 14·15 차단 및 Step 16 검증 APK의 Step 16~19·21 실행을 기존 근거로 사용한다. 포트·복구·차단 구성이 이후 바뀌거나 새 불일치가 확인되면 영향받은 APK와 사례만 다시 대조한다.|물리 전원 중단, Android UTC 예외·정확한 상한 경계 및 제품에 연결되지 않은 이전·과거 정책·기간제 효과는 기존 증거 범위와 재개 조건을 유지한다. [포트 보장 범위](#step-23-5-게시복원수리와-저장-포트-보장-대조-2026-12-27) · [시간 및 데이터 범위](#step-23-6-수명시간정산-및-후속-데이터-대조-2026-12-27)|

- Step 23-7을 완료했다. 이번 단계에는 수동 작업이 없다. Step 23-8에서 컴파일·Edit Mode·일반 APK와 AVD 실행 결과를 확보하고, 새 실패가 확인되면 해당 입력과 영향 경로를 기록해 수정 및 재실행 범위를 갱신한다.

### Step 23-8 최종 Unity 실행과 일반 APK 시작 확인 (2026-12-28)

- 사용자가 스크립트 컴파일 성공과 Edit Mode 4,031건 전부 성공을 보고했다. 두 실행 모두 예상치 못한 오류·경고가 없었다고 확인했다. 로컬 `TestResults.xml`의 실행 시각은 2026-12-27 23:51:45~23:52:55 KST이고, SHA-256은 `8fba26253fe876e5a47701ef8404e44202a2cda2872d563847e9fbe8329a45bd`다. 발견·실행·성공은 각각 4,031건, 실패·건너뜀·미결은 각각 0건이다. `AndroidRootSelectionPreservesExistingSaveEvidence` 여섯 사례는 모두 `Passed`였다. [예정 사례 및 기존 범위](#step-23-2-정적-검사와-unity-실행-범위-대조-2026-12-27)
- Editor 로그에서 Release APK가 `Builds/Android/Roadmap03-Phase03-Step23/MorakMorak.apk`로 복사됐고 2026-12-27 23:59:26 KST에 빌드가 성공했음을 확인했다. 파일은 39,238,729바이트, SHA-256은 `99dd146890c23cb29e9edf9d253206baa5638d2b80c6fa65eb797c8a33320e05`다. 패키지 `com.morakmorak.prototype.game0003` 1.0(코드 1), 최소 API 25·대상 API 36, IL2CPP·Arm64를 확인했다. 서명 검증은 성공했고 인증서 지문은 이전 일반 APK와 같다. 매니페스트의 `debuggable`과 IL2CPP의 저장 검증 표식 5종은 확인되지 않았다.
- 사용자가 `Medium Phone_Step_23_7`에서 `This save slot is empty.`, **Start New Game**, `game-0003 / slot-0001` 안내를 확인했다. 선택 후 자원 10을 모아 자동화 1을 구매하고 Home으로 전환했다. 읽기 전용 ADB 확인에서 `emulator-5554`, `Medium_Phone_Step_23_7`, API 37, 설치 APK의 로컬 파일과 같은 SHA-256, PID 3825 유지와 Android 런처 전면 상태를 확인했다.
- 사용자는 Home 이후 복귀에서 자동화 1 보유량 1, 초당 생산 1, 자원 증가를 확인했다. 최근 앱 목록에서 게임을 닫고 다시 실행한 뒤에도 같은 자동화 보유량·초당 생산과 자원 증가를 확인했다. 읽기 전용 ADB 확인에서 같은 AVD의 게임 Activity가 새 PID 4378로 전면 실행 중이었다. 종료 전후의 정확한 자원 잔액은 기록되지 않았다. 최종 일반 APK에서는 진행 복원과 전면 생산 재개를 확인했고 영수증·중복 지급·저장 포트 보장은 앞 단계의 관측 범위를 사용한다. [정산과 포트 증거 범위](#step-23-6-수명시간정산-및-후속-데이터-대조-2026-12-27)
- 컴파일·전체 Edit Mode, 최종 일반 APK 일치, 빈 슬롯 승인·구매·복귀 및 새 프로세스에서 자동화 복원을 확인해 Step 23-8을 완료했다. 추가 수동 작업은 없다. [재검증 완료 기준](#step-23-8-실행과-완료-기준)

### Step 23-9 필수 시나리오 판정과 Step 24 인계 (2026-12-28)

Step 23-1의 소스·설정 635개와 구성·정책·UI·프로필 25개 목록 지문이 현재 작업 트리와 각각 일치했다. 최종 일반 APK는 Step 23 산출물, 강제 종료·복원·수리·재부팅은 Step 16 검증 APK, 기능 차단은 Step 14·15의 전용 APK에 연결했다. 최종 일반 APK·Step 16 검증 APK·전체 Edit Mode XML의 SHA-256을 해당 기록과 다시 대조해 일치를 확인했다. [비교 입력과 기존 APK](#step-23-1-최종-소스와-기존-검증-기준-2026-12-27) · [프로필·슬롯 대조](#step-23-3-apk와-시나리오-구성-대조-2026-12-27) · [최종 실행 기록](#step-23-8-최종-unity-실행과-일반-apk-시작-확인-2026-12-28)

|필수 시나리오|판정과 근거 범위|
|---|---|
|정상 시작·저장·복귀·재실행|최종 일반 APK의 API 37 AVD에서 빈 슬롯 승인, 자동화 1 구매, Home 복귀, 새 프로세스의 자동화 1 복원과 초당 생산 1을 확인했다. 정확한 종료 전후 자원 잔액은 미측정이다. 기존 일반 APK의 저장 회전과 복귀·재실행 기록에서 정산 영수증과 소비 위치 복원, 동일 범위 재지급 방지를 확인했다. [최종 일반 APK](#step-23-8-최종-unity-실행과-일반-apk-시작-확인-2026-12-28) · [영수증·소비 대조](#step-23-6-수명시간정산-및-후속-데이터-대조-2026-12-27)|
|빈 슬롯·잔여 증거·기능 차단|검증 슬롯에서 명시 승인 뒤 최초 C 생성, 부분 T만 있을 때 입장 보류, 정상 C와 부분 T가 있을 때 복원 후 쓰기 보류 및 원본 보존을 확인했다. 자동 생산 차단 시 지급·영수증·승인 소비 증가가 0이었다. 로컬 저장 차단 시 `FeatureUnavailable`(`restore.localSave`)로 입장이 보류됐고 관측한 내부 루트에 새 슬롯·진행 파일이 없었다. [시작·차단 판정](#step-23-4-시작과-기능-차단-시나리오-대조-2026-12-27)|
|게시 전 중단·W5 결과 불명·W6 확정 이후 중단|검증 APK에서 게시 전 C/B 보존과 미지급, W5 파일 보존 및 입장·쓰기·지급 보류, W6 확정 파일·영수증 복원과 중복 지급 방지를 확인했다. 앱 프로세스 종료 및 API 37·Arm64·ext4 `/data` AVD의 OS 재부팅을 각각 실증했다. W5 호출 반환은 미관측이며 이름 변경·동기화 마커와 파일을 근거로 결과 불명을 판정했다. 응답 소실·동기화 실패·재읽기 불일치의 세부 변형은 기존 Edit Mode 대역 근거에 연결했다. [게시·재부팅 판정](#step-23-5-게시복원수리와-저장-포트-보장-대조-2026-12-27)|
|복원·명시 수리·계보 및 출처 검사|유효 B의 세션 복원과 손상 C의 별도 승인 수리를 확인했다. B와 Q가 보존됐으며 수리 후 쓰기 보류와 재실행 시 격리 증거 보존을 확인했다. 계보 불일치, 정책 지문 불일치, 게시 근거 누락에서는 파일을 보존하고 입장이 보류됐다. [복원·수리 판정](#step-19-9-완료-판정과-인계-2026-12-27)|
|UTC·상한·정확 정산|Android 양의 UTC 경과와 지급·소비·복원은 기기 기록 및 W6 파일에서 확인했다. UTC 동일·역행·미측정과 86,400초 상한 직전·일치·초과, 승인량 초과 거절과 정확 나머지는 기존 Edit Mode와 호스트 고정 입력에서 확인했다. 위 예외·상한 경계의 Android 관측은 미실증이다. [시간·정산 판정](#step-23-6-수명시간정산-및-후속-데이터-대조-2026-12-27)|
|후속 저장 데이터·기간제 효과|저장 스키마와 소유·출처, 무손실 이전, 원본 보존, 만료·생산 경계, 일괄·분할 소비 및 미지원 입력 보류를 확인표와 테스트·호스트 근거로 연결했다. Android 콘텐츠 ID 이전 적용·게시, 다른 과거 정책에 따른 정산 복구, 기간제 효과를 포함한 Android 저장·정산·복원은 미실증이다. 후속 기능의 연결과 해당 입력 확보가 재검증 조건이다. [후속 데이터 확인표](#step-22-7-확인표-완료-판정과-step-23-인계-2026-12-27)|

#### 저장 보장의 영향과 Step 24 인계

- Android 게시 보장은 실제 소유 슬롯 경로와 게시 모드에 의존한다. 신규 생성·C 부재 수리의 `AtomicCreate`, 정상 회전의 `AtomicReplaceWithBackup`, 손상 C 수리의 `AtomicRepairPreservingBackup`과 해당 모드의 디렉터리 동기화를 검사한다. 필요한 보장이 부족하면 게시를 차단하며, 파일 이름이 일부 변경됐어도 확정 근거가 없으면 추가 쓰기·지급을 보류한다. W6 정상 회전에서 실제 관측한 보장은 `DirectorySync, AtomicReplaceWithBackup`이다. 물리 전원 중단과 다른 기기·저장 경로·파일시스템의 보장은 미실증이다. [포트 보장 대조](#step-23-5-게시복원수리와-저장-포트-보장-대조-2026-12-27)
- 최종 사용자 컴파일 성공, 예상치 못한 오류·경고 없음, Edit Mode 4,031건 전체 통과와 실패·건너뜀 0건을 인계한다. 호스트 시간 89건·오프라인 정책 55건·저장 구조 64건·저장 교차 56건·원장 53건의 통과 결과를 함께 연결한다. 기준선 엄격 검사의 기존 Renderer2D 미해결 GUID 6건은 열린 지적이며 Android 정적 분석의 기존 CS0649는 프로필별 2건이었다. 이 범위에서 수정이 필요한 신규 실패는 확인되지 않았다. [정적 검사](#step-23-2-정적-검사와-unity-실행-범위-대조-2026-12-27) · [호스트 검사](#step-23-6-수명시간정산-및-후속-데이터-대조-2026-12-27) · [사용자 최종 실행](#step-23-8-최종-unity-실행과-일반-apk-시작-확인-2026-12-28)
- 계획에서 요구한 정상 복원·예외 처리와 후속 검증 기준을 위의 기기 및 고정 입력 범위에서 확인해 Step 23-9와 상위 Step 23을 완료했다. Step 24에서 이 판정과 미실증 조건을 `Completion.md`·누적 근거·로드맵·Tasks에 반영한다. 이번 단계의 추가 수동 작업은 없다.

## Step 24 실행 단위

Step 23의 시나리오별 판정을 Phase 3의 완료 조건에 대응시킨 후 완료 문서와 근거를 작성한다. 확정된 판정과 문서 경로를 사용해 실행 계획·로드맵·Tasks의 상태를 함께 갱신한다. 기존 실행 기록을 기준으로 하며 미확보 근거가 완료 판단에 영향을 주는 경우 해당 범위와 재개 조건을 기록한다. [로드맵 완료 조건](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_03.md#phase-3-종료와-복귀-검증) · [Step 23 종합 판정](#step-23-9-필수-시나리오-판정과-step-24-인계-2026-12-28)

|실행 단위|선행|수행 작업|검증과 완료 기준|상태|
|---|---|---|---|---|
|24-1 Phase 3 완료 조건 판정|23-9|로드맵의 두 완료 조건인 정책에 따른 복원·예외 처리와 후속 저장 데이터·시간 효과 검증 기준을 Step 23 인계에 대응시킨다. 기기 관측과 고정 입력에서 확인한 범위, 저장 포트 보장 및 기존 지적을 대조한다.|조건별 충족·보류와 근거를 기록한다. 물리 전원 중단, 기기 미실증 경계와 후속 기능의 미검증 범위가 완료 판정에 미치는 영향 및 재개 조건을 명시한다.|완료|
|24-2 완료 문서와 누적 근거 작성|24-1|Phase 3 폴더에 `Completion.md`를 작성하고 누적 근거에 최종 소스·구성의 기준, APK 지문·기기·슬롯, 검증 결과 및 남은 조건을 연결한다. 후속 단계에 넘길 데이터 이전·정책 출처·효과 정산 기준을 정리한다.|완료 조건과 실행·미실증 기록을 원본 근거까지 추적할 수 있어야 한다. 전체 Edit Mode 4,031건의 실제 결과와 정적 등록·호스트 검사의 집계를 각각 대조한다.|완료|
|24-3 로드맵·Tasks 상태 반영과 최종 문서 검증|24-2|실행 계획, Roadmap03, Tasks에 완료 문서 링크·조건별 판정·진행 상태를 반영한다. 완료 조건을 충족하면 Step 24와 Phase 3을 완료 처리하고, 보류하면 남은 조건과 관련 실행 범위를 표시한다.|문서의 상태·완료 조건·날짜·집계와 상대 링크가 일치하는지 정적으로 검증한다. 후속 범위와 기존 열린 지적이 완료 기록에서 빠지지 않았는지 확인한다. [최종 반영](#step-24-3-로드맵과-tasks-완료-상태-반영-2026-12-28)|완료|

### Step 24-1 Phase 3 완료 조건 판정 (2026-12-28)

로드맵의 두 완료 조건을 Step 23-9의 종합 판정에 대응시켰다. 현재 Phase 3 범위에서 두 조건을 모두 충족했다. 최종 일반 APK, 시나리오별 검증 APK, 사용자 Edit Mode 4,031건 통과, 호스트 고정 입력 결과를 각 실행 범위의 근거로 사용했다. [로드맵 완료 조건](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_03.md#phase-3-종료와-복귀-검증) · [Step 23 종합 판정](#step-23-9-필수-시나리오-판정과-step-24-인계-2026-12-28)

|로드맵 완료 조건|판정과 근거|
|---|---|
|정책에 따른 복원·예외 처리를 확인했다.|**충족.** 최종 일반 APK에서 빈 슬롯 승인, 구매, 백그라운드 복귀와 재실행 후 자동화 복원·생산 재개를 확인했다. 검증 APK에서 빈 슬롯·잔여 임시본·기능 차단·손상 파일의 복원과 별도 수리·계보와 근거 불일치 시 보류를 확인했다. 게시 전·W5의 보존 및 미지급과 W6 확정 영수증의 복원·중복 지급 방지를 대조했다. UTC 동일·역행·미측정 및 정확한 상한 경계는 Edit Mode와 호스트 고정 입력에서 확인했다. [시작·차단](#step-23-4-시작과-기능-차단-시나리오-대조-2026-12-27) · [저장·복원](#step-23-5-게시복원수리와-저장-포트-보장-대조-2026-12-27) · [시간·정산](#step-23-6-수명시간정산-및-후속-데이터-대조-2026-12-27) · [최종 일반 APK](#step-23-8-최종-unity-실행과-일반-apk-시작-확인-2026-12-28)|
|후속 기능의 저장 데이터 확장과 시간 효과 연계 검증을 이어갈 기준이 준비되어 있다.|**충족.** 저장 스키마·소유·정책 출처, 콘텐츠 ID 이전의 정확 수치와 원장 보존, 효과 만료와 생산의 동시 경계, 일괄·분할 소비, 미지원 입력의 보류를 확인표에 정리했다. 확인표는 현재 제품의 기기 관측과 모델·테스트 근거를 구분하고 후속 제품 연결 시 검증할 입력과 기대 결과를 제공한다. [후속 데이터·효과 확인표](#step-22-7-확인표-완료-판정과-step-23-인계-2026-12-27)|

|남은 범위|완료 판정에 미치는 영향과 재개 조건|
|---|---|
|물리 전원 중단 및 다른 기기·저장 경로·파일시스템|기기 보장은 API 37·Arm64·ext4 `/data` AVD의 관측 경로와 프로세스 종료·OS 재부팅 범위다. W6 정상 회전의 `DirectorySync, AtomicReplaceWithBackup`를 확인했다. 필요한 경로별·모드별 보장이 부족하면 게시가 차단되며, 확정 근거 부족 시 쓰기와 지급이 보류된다. 물리 전원 중단 내구성과 다른 경로의 지원은 미실증으로 인계한다. 물리 시험은 중단 시점과 저장장치 재기동을 제어·기록할 수 있을 때, 새 기기나 경로는 해당 슬롯의 보장과 파일 관측을 확보할 때 다시 판정한다. [포트 보장 판정](#step-23-5-게시복원수리와-저장-포트-보장-대조-2026-12-27) · [전원 중단 범위](#step-21-8-전원-중단-검증-범위)|
|Android의 UTC 예외·정확한 상한 경계와 자원 잔액|UTC 예외·상한은 고정 입력에서 정책 판정이 확인됐으며 해당 Android 관측은 미실증이다. 격리 환경에서 실제 입력 경계와 승인·소비 결과를 통제·채집할 수 있을 때 추가한다. 최종 일반 APK의 종료 전후 정확한 자원 잔액은 미측정이며 자동화 복원과 전면 생산 재개가 해당 실행에서 확인된 범위다. 영수증·소비 위치·중복 지급의 판단에는 별도로 보존된 기기 기록과 검증 저장본을 사용한다. [수명·시간 대조](#step-23-6-수명시간정산-및-후속-데이터-대조-2026-12-27) · [최종 실행](#step-23-8-최종-unity-실행과-일반-apk-시작-확인-2026-12-28)|
|Android 콘텐츠 ID 이전·과거 정책 정산·기간제 효과|Phase 3에서 확인한 범위는 후속 검증 기준의 준비다. 이전 적용·게시, 다른 과거 정책을 통한 정산 복구, 효과가 포함된 Android 저장·정산·복원은 미실증이다. 해당 기능을 제품에 연결하고 원본·대상 정의, 과거 정책이나 검증된 효과 입력을 확보하면 적용 전후의 원본 바이트·정확 수치·소비 위치·영수증을 대조한다. [후속 데이터·효과 확인표](#step-22-7-확인표-완료-판정과-step-23-인계-2026-12-27)|
|기존 정적 지적|엄격 기준선의 Renderer2D 미해결 GUID 6건은 열린 지적이다. Android 정적 분석의 기존 CS0649 경고는 프로필별 2건이다. 최종 사용자 컴파일·Edit Mode와 이번 시나리오 대조에서 새 실패가 확인되지 않아 두 완료 조건의 보류 사유는 없다. 관련 에셋이나 코드가 바뀌거나 해당 지적의 새 영향이 확인되면 관련 검사와 실행 범위를 다시 대조한다. [기존 지적](../../../../../Tools/Validation/KnownFindings.json) · [정적 검사](#step-23-2-정적-검사와-unity-실행-범위-대조-2026-12-27)|

Step 24-1을 완료했다. 이번 단계에 필요한 수동 작업은 없다. 두 완료 조건의 판정과 위 미실증·재개 조건을 Step 24-2의 완료 문서와 누적 근거에 인계한다. Phase 3의 공식 상태 반영은 Step 24-3에서 수행한다.

### Step 24-2 완료 문서와 누적 근거 작성 (2026-12-28)

- Phase 3의 조건별 판정과 후속 검증 조건을 `Completion.md`에 정리했다. `Evidence.json`에 소스·구성 목록 지문, APK 7개 경로·지문·관측 범위, 기기·슬롯, 검증 집계 및 각 판정의 원본 근거를 기록했다. [완료 문서](Completion.md) · [누적 근거](Evidence.json)
- `Test-Phase02Contracts.ps1`을 다시 실행해 오류 0건과 예정 4,031건을 확인했다. XML의 클래스·메서드별 사례 수와 1,495개 등록 메서드가 일치했다. 실제 통과는 전체 4,031건, 그중 Roadmap03 Phase 3은 413건이며 실패·건너뜀·미결은 0건이다. APK 7개와 XML 지문을 재확인했고 호스트 고정 입력의 집계는 Step 23-6의 종료 코드와 기록에 대조했다. [최종 사용자 실행](#step-23-8-최종-unity-실행과-일반-apk-시작-확인-2026-12-28) · [호스트 검사](#step-23-6-수명시간정산-및-후속-데이터-대조-2026-12-27)
- Step 24-2를 완료했다. 추가 수동 작업은 없다. 문서 간 상태·집계의 최종 반영은 Step 24-3에 인계한다.

### Step 24-3 로드맵과 Tasks 완료 상태 반영 (2026-12-28)

- Phase 3 완료 조건 두 가지가 충족됐음을 확인해 Step 24-3, 상위 Step 24 및 Phase 3을 완료 처리했다. 실행 계획·로드맵·Tasks·완료 문서·누적 근거에 2026-12-28의 완료 판정과 근거 링크를 반영했다. [완료와 인계](Completion.md) · [누적 근거](Evidence.json) · [로드맵](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_03.md#phase-3-종료와-복귀-검증) · [Tasks](../../../README.md)
- 사용자의 Edit Mode 실행 4,031건 전부 통과, Roadmap03 Phase 3의 413건과 정적 등록 집계를 대조했다. 물리 전원 중단, 기기별 저장 보장, Android UTC 예외·정확한 상한 경계, 후속 데이터·효과의 Android 적용은 해당 관측 범위와 재개 조건을 유지했다. Renderer2D GUID 6건의 열린 지적과 Android 프로필별 기존 CS0649 경고 2건도 완료 근거에 남겼다. [조건별 판정](#step-24-1-phase-3-완료-조건-판정-2026-12-28) · [집계 대조](#step-24-2-완료-문서와-누적-근거-작성-2026-12-28)
- 문서 상태·날짜·집계와 상대 링크를 정적으로 검증했다. 이번 단계에 필요한 수동 작업은 없다.

# 검증과 기록

- CSharpAnalysis, Architecture와 StaticProject를 기본으로 실행하고 변경 범위에 맞춰 저장·시간·오프라인·구성 검사를 추가한다. Step 3에서 확장한 Phase02Contracts로 예정 사례를 집계한다. 최종 통합 검사는 기존 등록 지적과 신규 지적을 구분한다. 임시 경로 제한으로 검사가 중단되면 동일 입력의 격리 복사본에서 해당 검사를 반복한다. [검증 도구](../../../../../Tools/Validation/README.md) · [정적 검사 기존 지적](../../../../../Tools/Validation/KnownFindings.json)
- Edit Mode Unit Test는 고정 UTC·단조 시계, 플랫폼·포트 대역과 격리 경로를 사용한다. 실패 지점별 파일 역할·버전, 세대·승인 소비 위치, 지급 횟수·정확 금액과 세션 게시 여부를 단언한다. [포트 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/StoragePortContractTests.cs) · [제품 재실행 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypeProductRestartTests.cs) · [기간제 효과 회귀](../../../../../Assets/MorakMorak/Tests/EditMode/OfflineProductionEffectTests.cs)
- 정확한 입력과 기대값은 [저장 fixture](../../../../../Tools/Validation/Fixtures/SavePolicyCases.json) · [오프라인 fixture](../../../../../Tools/Validation/Fixtures/OfflinePolicyCases.json) · [시간 fixture](../../../../../Tools/Validation/Fixtures/TimePolicyCases.json)를 재사용한다. 기기에서는 해당 빌드로 만든 격리 저장본을 사용한다.
- Unity Editor 컴파일·빌드·Test Runner·Scene 작업과 기기 실행은 사용자가 수행한다. AI는 구현·테스트 작성·정적 검사와 결과 대조를 담당한다. Scene 연결이 필요하면 해당 Step에서 편집 절차를 안내한다. 새 Unity 에셋 메타데이터는 Editor가 생성한다. [AI 작업 원칙](../../../../01_Rules/AI_RULE.md) · [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- 소스·구성과 APK 지문, 앱 ID·OS/API·ABI, 포트 capability, 저장 파일과 게시 근거, 구간·영수증·소비 위치를 기록한다. 예정 테스트 수와 실제 실행 결과를 구분하고 미실증 시나리오를 남긴다. 첫 실제 검증 결과는 이 계획에 기록하고, 기록을 분리할 필요가 생기면 별도 근거 문서를 만든다.
