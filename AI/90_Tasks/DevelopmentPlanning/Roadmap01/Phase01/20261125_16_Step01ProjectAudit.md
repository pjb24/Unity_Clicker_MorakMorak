# 작업 정보

## 작업명

Roadmap 01 · Phase 1 · Step 1 프로젝트와 Android 환경 조사

## 작업 일자

20261125

## 작업 담당자

Codex: 정적 조사와 기록. 사용자: Editor·Scene·빌드·기기 실행.

## 상태

20261125 최초 조사에서 Step 1-1~1-5를 완료했다. 20261126 사용자 실행 결과를 반영하여 Step 1-6과 Step 1 전체를 완료했다. [완료 판정 기록](20261126_01_Step01ExecutionVerification.md)을 참조한다. 아래 설치·설정·정적 결과는 최초 조사 시점의 기록이며 Phase 1 전체 완료를 의미하지 않는다.

# 작업 목적

기존 프로젝트의 재사용 범위와 Android 실행 준비 상태를 근거로 확인하고, AI가 처리한 정적 조사와 사용자가 수행할 실행 확인을 분리한다.

# 작업 대상

Assets 파일 목록, Scene을 제외한 에셋·설정, 패키지 선언·잠금·캐시, 해당 Unity Editor 설치·Android 도구 설치 흔적, 기존 구현·테스트 유무.

사용자 지시에 따라 Unity 실행·컴파일·빌드·Test Runner·Scene 내용 조사 및 편집은 수행하지 않았다. Scene은 파일명과 개수만 목록에서 확인했다. Scene 메타데이터와 Build Settings의 Scene 목록도 이번 검사에서 제외했다.

# 작업 전 상태

기존 Git 변경은 문서 작성·폴더 정리와 템플릿 수정에 해당한다. 루트의 미추적 `기록.txt`는 조사·수정 대상에서 제외했다. 기존 변경을 되돌리거나 커밋하지 않았다.

# 조사 내용

## Step 1-1. 버전과 패키지 기준 확인 — 완료

| 항목 | 확인 결과 | 근거 |
|---|---|---|
| Unity | 6000.3.5f2, revision 3fa8bc678cb0 | ProjectVersion.txt |
| 직접 선언 패키지 | 52개, 잠금 버전과 모두 일치 | manifest.json ↔ packages-lock.json |
| 잠긴 전체 패키지 | 65개, 의존 대상 누락 없음 | packages-lock.json |
| 로컬 패키지 캐시 | 잠긴 이름·버전과 일치하는 65개 확인 | 각 캐시 package.json |
| URP / Input System / Test Framework | 17.3.0 / 1.17.0 / 1.6.0 | 선언·잠금·캐시 대조 |

잠금 파일의 간접 의존성 요구 버전은 해석된 최종 버전과 반드시 같아야 하는 값으로 검사하지 않았다. 패키지 캐시가 있다는 사실은 컴파일·테스트 통과를 의미하지 않는다.

## Step 1-2. 비 Scene 에셋과 설정 정적 조사 — 완료, 발견 사항 있음

| 항목 | 결과 |
|---|---|
| Assets의 파일 구성 | .asset 4개, .inputactions 1개, .unity 2개, .scenetemplate 1개; 메타데이터 제외 |
| 프로젝트 C# / asmdef / 프리팹 | 각각 0개 |
| 비 Scene 메타데이터 | 8개; GUID 형식·중복·원본 존재 검사 정상 |
| 비 Scene 에셋의 메타데이터 누락 | 없음 |
| 에셋·ProjectSettings 참조 검사 | 27개 파일, 로컬 GUID 9건·패키지 173건·내장 16건 해석, 6건 미해석 |
| 입력 설정 | Player 9개 액션·35개 바인딩, UI 10개 액션·38개 바인딩 |
| 입력 내부 정합성 | 액션 ID·이름·바인딩 대상 검사 정상 |
| 입력 방식 | activeInputHandler=1, NewInputSystem; 캐시의 EditorPlayerSettingHelpers.cs에서 확인 |
| 렌더링 연결 | 모든 Quality 단계가 UniversalRP를 참조하고 해당 에셋이 Renderer2D를 참조함 |
| Android 기본 Quality | 인덱스 2, Medium |
| Graphics 전역 기본 파이프라인 | m_CustomRenderPipeline은 null; Quality별 URP 참조는 존재함 |

입력 자산의 UI 바인딩은 재사용 후보지만 게임 탭 로직이나 UI 이벤트 연결 구현은 없다. 렌더링 참조 존재 검사는 GUID 수준이며 fileID·타입 호환성, Scene 연결과 실제 화면 출력은 검증하지 않았다.

### 발견 사항 A. Renderer2D의 미해석 GUID 6건

위치: `Assets/Settings/Renderer2D.asset`의 `probeVolumeResources` 아래 다음 필드.

| 필드 | 미해석 GUID |
|---|---|
| probeVolumeDebugShader | e5c6678ed2aaa91408dd3df699057aae |
| probeVolumeFragmentationDebugShader | 03cfc4915c15d504a9ed85ecc404e607 |
| probeVolumeOffsetDebugShader | 53a11f4ebaebf4049b3638ef78dc9664 |
| probeVolumeSamplingDebugShader | 8f96cd657dc40064aa21efcc7e50a2e7 |
| probeSamplingDebugMesh | 57d7c4c16e2765b47a4d2069b311bffe |
| probeSamplingDebugTexture | 24ec0e140fb444a44ab96ee80844e18e |

로컬 Assets와 잠금 버전 캐시에서 대상 메타데이터를 찾지 못했다. URP 17.3.0의 `Runtime/Deprecated.cs`에 위 필드와 컨테이너가 Obsolete로 선언되어 있고 새 ProbeVolumeDebugResources로 이동되었다고 명시되어 있다. 해당 캐시에서 `probeVolumeResources` 코드 참조는 Deprecated.cs에서만 확인했다.

이는 레거시 직렬화 잔재 가능성을 뒷받침하지만 실행 영향이 없다고 확정하지 않는다. 검사기는 이 6건을 숨기지 않고 종료 코드 1로 보고한다. 조사 Step은 발견 사항을 기록하여 완료하며, 참조 검사 전체 통과나 렌더링 정상 판정으로 기록하지 않는다. 이번 조사에서는 에셋을 수정하지 않았다. 비 Scene 에셋 정리·검증은 후속 AI 작업으로 다룰 수 있으며 사용자에게 GUID 수동 검색을 요구하지 않는다.

## Step 1-3. 기존 구성의 재사용 여부 판단 — 완료

| 대상 | 판단 | 이유·후속 작업 |
|---|---|---|
| Unity 버전·패키지 기반 | 재사용 | 잠금·캐시가 일치함; 실행 확인은 별도 |
| URP·Renderer2D·Volume 설정 | 조건부 재사용 | 2D 표현 기반은 존재함; 레거시 GUID 6건과 실행 결과를 후속 확인 |
| InputSystem_Actions의 UI 영역 | 재사용 후보 | Point·Click 등 정의와 내부 참조가 존재함; 실제 연결은 미구현 |
| Player 액션 영역 | 필요성 검토 | Move·Jump 등 범용 템플릿 액션은 클릭 게임 요구와 직접 일치하지 않음; 이번에 제거하지 않음 |
| SampleScene·Scene Template | 사용자 확인 후 판단 | 파일 존재만 확인했으며 내용·재사용 적합성은 미판정 |
| 클릭·재화·구매·생산·저장 등 게임 코드 | 신규 작성 필요 | 프로젝트 자체 스크립트·어셈블리·프리팹이 없음 |
| 프로젝트 Unit Test | 신규 작성 필요 | 프로젝트 자체 C#·테스트 어셈블리가 없음; 패키지 내 테스트는 게임 테스트로 계산하지 않음 |
| Android Player Settings | 후속 수정 필요 | 화면 방향과 목표가 다르고 Android 식별자 명시값이 없음 |

## Step 1-4. 로컬 Editor·Android 도구 설치 상태 — 완료, 환경 미준비

| 항목 | 정적 확인 결과 |
|---|---|
| 대상 Editor | `C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe` 존재 |
| 다른 Editor | 6000.4.10f1도 설치되어 있음; 이번 프로젝트 버전의 대체 검증으로 사용하지 않음 |
| 대상 Editor PlaybackEngines | windowsstandalonesupport만 확인 |
| Android Build Support | 대상 Editor의 `Data/PlaybackEngines/AndroidPlayer` 없음 |
| Editor 내장 SDK·NDK·OpenJDK | 위 AndroidPlayer 하위 경로 모두 없음 |
| 도구 환경 변수 | ANDROID_HOME·ANDROID_SDK_ROOT·ANDROID_NDK_HOME·JAVA_HOME 미설정 |
| PATH의 adb·java | 발견되지 않음; 실행하지 않음 |
| 일반 외부 SDK 경로 | `%LOCALAPPDATA%/Android/Sdk` 없음 |
| 일반 AVD 경로 | `%USERPROFILE%/.android/avd` 없음 |
| 확인한 EditorPrefs 경로 | HKCU의 Unity Editor 5.x·Unity Editor 키가 없어 별도 도구 경로를 확인하지 못함 |
| 조사 시점 Unity 프로세스 | 0개 |
| 연결 기기 | 미확인; adb를 시작하거나 기기 검색을 수행하지 않음 |

위 결과는 확인한 경로 범위의 설치 상태이다. 다른 사용자나 임의 경로의 SDK·기기가 없다고 단정하지 않는다. 다만 프로젝트 버전에 대응하는 표준 Android Build Support가 없으므로 현재 Android 실행 준비 완료로 판정할 수 없다.

## Step 1-5. Android 설정과 목표 대조 — 완료, 차이 기록

설정은 `ProjectSettings/ProjectSettings.asset`에서 읽었다. enum 값은 설치된 6000.3.5f2의 UnityEditor.dll을 Mono.Cecil로 읽어 확인했다. Unity를 실행하거나 DLL의 게임 동작을 실행하지 않았다.

| 항목 | 현재값 | 목표와 판단 |
|---|---|---|
| 화면 방향 | defaultScreenOrientation=4, UnityEditor.UIOrientation.AutoRotation | 세로 기본 목표와 다름; 수정 후속 작업 필요 |
| 회전 허용 | Portrait·UpsideDown·LandscapeLeft·Right 모두 1 | 가로 방향도 허용하는 현재 상태 |
| Android 식별자 | applicationIdentifier 맵에 Android 항목 없음 | 파생 게임별 유효 ID 정책을 정한 후 명시 설정 필요; Editor의 실효값은 미확정 |
| 기존 식별자 | Standalone에 com.DefaultCompany.2D-URP | Android 값으로 확정하거나 그대로 복사하지 않음 |
| Android 최소 SDK | 25 | 저장값 확인; 지원 기기 정책은 미정 |
| Android 대상 SDK | 0, AndroidApiLevelAuto | 실제 선택 API는 SDK 설치·빌드 전 미확정 |
| CPU | AndroidTargetArchitectures=2, ARM64 | 현재 구성 유지 후보 |
| 스크립팅 백엔드 | Android=1, IL2CPP | 현재 구성 유지 후보; 내장 NDK 설치 필요 |
| 회사·제품 이름 | DefaultCompany / Unity_Clicker_MorakMorak | 표현·제품 정책 확정 후 수정 대상 |

주의: 직렬화된 UIOrientation의 Portrait는 0이다. 런타임 UnityEngine.ScreenOrientation의 Portrait=1·AutoRotation=5와 숫자가 다르므로 런타임 enum 숫자를 설정 파일에 그대로 쓰면 안 된다.

조사 범위이므로 설정 파일은 변경하지 않았다. 화면 방향·명시 식별자 같은 파일로 처리할 수 있는 설정 변경은 후속 AI 작업으로 남기며 사용자에게 같은 값을 다시 수동 조사하도록 요청하지 않는다.

# 작업 내용

Step 1을 1-1~1-6으로 분리하고 위 정적 조사·판정을 기록했다. 재실행 가능한 읽기 전용 검사기 `Tools/Validation/Test-ProjectBaseline.ps1`와 실제 결과 JSON을 추가했다. 이는 Step 1 범위의 검사기이며 Step 7 전체를 완료한 것은 아니다.

## Step 1-6. 사용자가 수행할 Editor·Scene·Android 실행 확인 — 완료

20261126에 사용자로부터 로드·컴파일·SampleScene Android 빌드·에뮬레이터 앱 실행 성공을 전달받았다. 실행 환경과 APK 정적 확인은 [후속 결과 기록](20261126_01_Step01ExecutionVerification.md)에서 관리한다. 아래 절차는 당시 제공한 안내로 보존한다.

정적으로 확인한 버전·패키지·도구 누락·설정값·GUID를 다시 수동 조사할 필요는 없다. 아래 항목만 실제 조작과 실행 결과가 필요하다.

1. **Android 모듈 설치**: Unity Hub의 Installs에서 **6000.3.5f2**의 Add modules를 열고 Android Build Support 및 Android SDK & NDK Tools, OpenJDK를 설치한다. 설치 후 AI가 파일 경로를 정적으로 재검사할 수 있다. 이미 별도 도구를 쓰는 경우 해당 경로를 알려준다.
2. **Editor 로드·컴파일 확인**: 해당 버전으로 프로젝트를 열고 임포트가 끝날 때까지 기다린다. Console의 오류 유무와 오류 원문을 기록한다. C# 게임 코드가 없으므로 게임 기능 검증으로 계산하지 않는다.
3. **Scene 확인**: 사용자가 SampleScene을 직접 연다. Hierarchy·Inspector에서 Missing Script 등 누락, Camera·렌더링 상태와 Game 뷰 표시를 확인한다. 이번에는 클릭 게임 UI가 없을 수 있다. Scene 수정이 필요하면 사용자가 수행한다.
4. **빌드 Scene 목록 확인**: File → Build Profiles의 Scene List에서 테스트할 SampleScene의 포함 여부와 순서를 사용자가 확인한다. 필요할 때만 포함하고 템플릿 Scene은 실행 대상으로 추가하지 않는다. AI는 Scene 및 목록 파일을 편집하지 않는다.
5. **Android 개발 빌드**: Android 프로필을 활성화하고 Development Build를 사용하여 사용자가 Build 또는 Build And Run을 실행한다. 예시 출력 위치는 `Builds/Android/Step01/`이다. 빌드 전 Player Settings 오류가 나오면 오류 원문을 남긴다. 파일로 수정 가능한 설정은 AI가 후속 처리할 수 있으므로 임의의 식별자를 정할 필요는 없다.
6. **기기 실행 확인**: Android 기기의 개발자 옵션·USB 디버깅과 연결 승인을 완료하고 설치·실행 결과를 기록한다. 기기·OS 버전, 앱 시작·화면 표시·종료/재실행, 예외 로그를 확인한다. 현재 자동 회전 상태의 실행 결과와 향후 세로 고정 검증은 구분한다.

사용자가 남길 결과 형식:

```text
Editor 버전 / 로드·컴파일: 성공 또는 오류 원문
Scene: 파일명 / 누락·화면 표시 결과
Android 빌드: 성공 또는 오류 원문 / 출력 파일
기기·OS: 모델 / Android 버전
앱 실행: 성공 또는 오류 원문
미실행 항목: 이유
```

이 Step에서는 프로젝트 자체 테스트가 없으므로 Test Runner 실행을 수동 작업으로 요구하지 않는다. AI도 Unity Test Runner를 실행하지 않는다.

### 완료 판정

- [x] Step 1-1: Git·버전·패키지 기준 기록.
- [x] Step 1-2: 비 Scene 에셋·설정 정적 조사와 발견 사항 기록.
- [x] Step 1-3: 재사용·수정·신규 작성 판단; Scene 적합성은 사용자 확인 대상으로 분리.
- [x] Step 1-4: 확인 가능한 도구 설치 상태와 미확인 범위 기록.
- [x] Step 1-5: 설정값과 목표 차이 기록.
- [x] Step 1-6: 사용자 Editor·컴파일·SampleScene 빌드·에뮬레이터 실행 성공 보고 확보.

1-1~1-5는 **조사 완료**이며 1-6은 **사용자 기본 실행 확인 완료**이다. 20261126에 Step 1 전체를 완료 판정했다. 발견 사항 해결·정적 검사 전체 통과·실기기 검증을 의미하지 않는다. 추가 미검증 항목과 후속 처리 범위는 완료 판정 기록을 따른다.

# 영향 범위

Phase 1 계획·진행 상태와 조사 기록, Step 1 정적 검사 도구. Assets·Packages·ProjectSettings는 변경하지 않는다.

# 검증 내용

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-ProjectBaseline.ps1
```

시스템 실행 정책으로 직접 ps1 호출이 차단되어 위 명령으로 해당 프로세스에서만 실행했다. 시스템 실행 정책은 변경하지 않았다. 검사기는 JSON을 표준 출력으로 내보내며 검사 대상 파일을 수정하지 않는다.

정상 fixture로 패키지 일치·로컬 GUID 해석과 종료 코드 0을 확인했다. 오류 fixture에는 manifest/lock 버전 불일치·누락 의존성·중복 GUID·미해석 참조를 넣어 비정상 종료와 오류 종류 검출을 확인했다. fixture에는 Scene을 만들지 않았고 검사 후 제거했다.

# 검증 결과

- 패키지 정합성·비 Scene 메타데이터·입력 내부 참조 검사 정상.
- GUID 6건 미해석으로 실제 프로젝트 정적 검사 종료 코드 1. [원시 결과](20261125_16_Step01Baseline.json)에 기록했다.
- 잘못된 fixture의 네 가지 오류 종류 검출과 종료 코드 1 확인.
- 정상 fixture의 종료 코드 0과 로컬 GUID 해석 확인.
- 상대 문서 링크 303개, 1-1~1-5 완료·1-6 대기 표시, Unity 실행 명령 제거와 원시 결과의 발견 사항 6건 보존 검사 통과.
- `git diff --check` 통과. Assets·Packages·ProjectSettings의 파일 47개에 대해 작업 전후 SHA-256 해시가 모두 동일함을 확인했다.
- 최초 AI 조사에서 Unit Test·Editor 컴파일·빌드·Scene 검사·기기 실행은 미실행이었다. 이후 사용자 실행 결과는 별도 완료 판정 기록에 반영했다. 테스트 미구현과 테스트 통과를 구분했다.

# 후속 작업

Step 1-6 사용자 결과 반영과 Android 도구 경로 재확인은 완료했다. 다음 작업은 Step 2이다. 비 Scene 레거시 참조 정리 검토와 설정 정책에 따른 수정은 후속 항목으로 유지한다. Step 2~9는 아직 수행하지 않았다.

# 관련 문서

- [Phase 1 실행 계획](20261125_13_Roadmap01Phase01Plan.md)
- [Roadmap 01](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_01.md)
- [프로젝트 개요](../../../../00_Project/PROJECT_OVERVIEW.md)
- [정적 검사기](../../../../../Tools/Validation/Test-ProjectBaseline.ps1)
- [일반 Task 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md)

# 관련 작업 기록

- [로드맵 작성](../../Roadmaps/20261125_11_ImplementationRoadmaps.md)
