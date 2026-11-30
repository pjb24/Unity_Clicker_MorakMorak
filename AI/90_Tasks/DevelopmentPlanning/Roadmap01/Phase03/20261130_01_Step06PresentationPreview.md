# 작업 정보

## 작업명

Roadmap 01 · Phase 3 · Step 6 공통 Unity 표현 어댑터·Scene 독립 실행 미리보기

## 작업 일자

20261130

## 작업 담당자

Codex — 코드·NUnit 작성·정적 검증. 사용자 — Step 9의 Unity 컴파일/빌드·Test Runner·실제 화면/입력 확인.

## 상태

Step 6 완료 — 6-1~6-4 공통 매핑/뷰/실행 호스트 코드와 테스트 작성·정적 준비 완료. 실제 화면/클릭/글꼴/재생과 새 NUnit 실행은 Step 9 대기이다. Phase 3 전체는 진행 중이다.

# 작업 목적

Step 5의 실제 공급·검증·Apply와 동일 묶음을 공통 Unity UI Toolkit 뷰로 표시할 준비를 하고, 테마/동작 독립성과 입력·피드백·해제 경계를 연결한다.

# 작업 대상

Application의 PresentationDisplayPlan/PresentationPreviewController, Presentation의 UnityPresentationViewFactory/선택 사운드 포트·AudioSourcePresentationFeedback, Editor의 PresentationPreviewWindow, 새 EditMode suite와 정적 목록·감사·현재 상태 문서.

# 작업 전 상태

Step 1~5 완료, C# 122개·asmdef 7개·정적 NUnit 예정 1,028개/273개 메서드이다. Warm/Cool·구성 1/2·Configured/Off/명시 선택과 구성/자원/비활성 뷰의 조립 포트가 있었고 실제 공통 뷰/호스트는 없었다. 기존 수정/미추적 파일은 보존했다.

# 조사 내용

GamePresentation의 고정 역할·중립 값과 초기화 전 Apply 정책을 사용했다. Presentation은 Application/Contracts만 참조하므로 표시 값 매핑/실행 조정은 Application, 실제 색상/문구/에셋·Unity 객체 수명은 Presentation, 파일 공급과 조립은 Editor 호스트가 담당한다. 설치된 Unity metadata/XML로 UI Toolkit API를 확인하고 기존 정적 C# 분석 도구를 사용했다. Scene 내용/메타데이터·빌드 목록은 조사하지 않았다.

# 작업 내용

## 6-1. 공통 표시 매핑과 Unity 수명 — 완료

PresentationDisplayPlan은 검증된 테마의 title/action-label·세 색·선택 아이콘/사운드 키를 매핑한다. Off/미지정만 정의 문서의 공통 중립 값을 사용하며 손상/다른 종류의 역할을 중립 성공으로 숨기지 않는다. 가격/생산/수량·테마 이름 switch를 넣지 않았다. 표시할 게임 수치가 없어 NumberFormatter 호출과 가짜 잔액을 추가하지 않았다.

UnityPresentationViewFactory는 동일 구성 revision의 판정·에셋 identity/유효성을 확인한다. UI Toolkit Label/Button/Image에 문구·색·아이콘을 연결하고 rich text는 끈다. 요청/실제 구현 지원/판정은 전달된 가용성을 읽어 표시하며 별도 evaluator를 만들지 않는다. Sprite/AudioClip은 PreparedUnityThemeAssets를 통해 실제 타입/파괴 null을 확인하고 선언된 참조가 없거나 필요한 사운드 포트가 없으면 준비를 거부한다.

후보 트리는 전용 호스트 영역에 display=None·버튼 비활성으로 staging한다. 패널에 연결될 수 있지만 화면/입력에는 노출되지 않는다. Publish는 이미 준비된 트리의 표시 스타일과 활성 토큰만 교체하고 계층 Add/Remove·입력 활성화·외부 콜백을 호출하지 않는다. 그 후 Application이 Current를 게시하고 이전 뷰를 해제한다. 입력 Refresh는 게시 밖에서 수행한다. 전용 영역은 어댑터가 소유하며 외부 코드가 후보/현재 트리를 변경하거나 lifecycle 이벤트로 호스트를 바꾸는 사용은 지원하지 않는다. Unity 렌더링은 주 스레드 직렬 호출을 전제로 한다.

각 뷰가 Button.clicked 등록/해제를 소유한다. Dispose는 자기 트리/입력·이미지 참조·피드백만 해제하고 새 활성 뷰를 제거하거나 공유 Sprite/AudioClip을 파괴하지 않는다. RequestAction은 활성 토큰/자원·현재 실행 허용을 다시 검사하고 피드백까지 포함한 재진입을 거부한다. 피드백 실패는 이미 성공한 실행의 재요청/롤백으로 바꾸지 않고 LastError에 별도 기록한다.

IUnityPresentationFeedbackFactory는 후보별 고유 lease를 준비한다. 현재/다른 준비 뷰의 lease 재사용은 현재를 해제하지 않고 거부한다. AudioSourcePresentationFeedback은 호출자가 주입한 전용 AudioSource에 PlayOneShot을 연결하고 재생 소유 lease만 Stop한다. 객체/Scene 생성·검색은 하지 않는다. 실제 데모에는 사운드/아이콘이 없어 이 포트/Scene 연결이 필요하지 않다. native 재생 성공은 미확인이다.

## 6-2. 실제 공급·공통 조립 실행 호스트 — 완료

`MorakMorak > Presentation > Runtime Preview` 메뉴의 EditorWindow를 추가했다. current-package.txt의 제한된 package 이름을 확인한 뒤 PresentationPackageFileSource→공통 loader/codec/순수 검증→PresentationCompositionWorkspace→공통 뷰를 호출한다. Editor 전용 JSON 파서·역할 원본·기능 evaluator는 없다. 실제 공급이 반환한 game/selection 목록으로 선택지를 채운다.

공급 읽기→명시적 초안 적용→실행 시작을 분리했다. 표현 선택은 초안만 바꾸며 이전 적용을 유지한다. 다른 gameId는 종료/새 미리보기를 통해 새 소유자에서 읽어야 하고, 표시 선택과 초안의 gameId가 다른 상태에서는 이전 초안을 새 구성처럼 적용/실행하지 않는다. 실행 중 Apply는 기존 조정자가 거부한다. 준비 취소는 초안/현재를 유지한다. 초기 실패에는 진단/재시도 조작만 있고 실행 뷰를 게시하지 않는다.

Play Mode 전환/닫기/GUI 재생성은 실행 소유자를 Dispose하고 적용/실행 표식을 복원하지 않는다. static playMode 구독은 등록/해제를 짝으로 관리하고 Dropdown 콜백도 재생성/종료에서 해제한다. 편집/저장/Undo/dirty·원본 내보내기 GUI는 Step 7 책임이다. 이번 창은 실제 런타임 뷰의 조작/관찰 호스트이다.

## 6-3. 제품/격리 실행 경계 — 완료

PresentationPreviewController가 실행 수명과 정확한 Current plan/availability를 확인해 기존 ExecuteFeature에 요청한다. 제품 창에는 게임 핸들러/테스트 지원을 주입하지 않는다. 제품 지원은 계속 비어 있어 On도 미구현/차단이며 버튼은 비활성이다. 독립 테스트 지원 인스턴스만 Resource/TapResource 두 등록과 콜백·고정 수량 대역을 주입한다. 구성 1은 Running의 콜백 1회·7→8, 구성 2는 Resource Off 때문에 콜백 0회·7 유지의 기대값을 작성했다. 실제 제품 탭/재화·생산/구매 구현 완료가 아니다.

## 6-4. 동일 경로의 행렬과 실패 보존 — 완료

실제 두 구성 × Warm/Cool/Off/Configured를 파일 공급부터 공통 조정자/Unity 뷰까지 거치는 NUnit을 작성했다. 제목/문구·세 색과 기능 요청/판정·제품 입력 차단을 독립 기대값으로 대조한다. Warm→Cool→Off→Warm은 초기화 전 같은 소유자에서 적용하고 구성 1/2는 독립 소유자에서 연다. 미지정은 NeutralUnassigned/사유를 보존한다. 잘못된 JSON/선택·IO·취소·무효 자원·낡은 plan/evaluation은 기존 화면/구성을 유지한다.

# 영향 범위

새 C# 8개(런타임 6·Editor 1·테스트 1)와 비 Scene meta, suite 목록·System/Memory/로드맵/계획·작업/정적 증거이다. Step 5의 기존 122개 C#·실제 입력/생성 공급/pointer·제품 지원·asmdef와 참조 방향을 보존한다. Scene/Bootstrap·전체 GameSession·저장 구현은 포함하지 않는다.

# 검증 내용

새 NUnit 32개 사례/15개 메서드의 실제 공급 행렬·색/일반 문구·중립/역할 거부·숨긴 준비/게시/취소·입력 허용/낡은 평가·구독 해제/재진입·Unity 참조 파괴·피드백 0/1회/예외·재사용/해제를 작성했다. Clickable의 등록 델리게이트를 직접 호출하는 테스트는 구독 횟수/해제 검사이며 실제 포인터/패널 전달·사용자 클릭/가독성/소리 성공을 증명하지 않는다. 선택 에셋 테스트의 요청/피드백 포트는 대역이며 실제 제품 실행 허용은 공통 controller의 격리 테스트로 구분한다.

[감사 스크립트](20261130_01_Step06PreviewAudit.ps1)로 Step 5의 기존 소스/실제 입력·생성 지문 보존과 신규 파일/meta·현재 C# 진단/예정 NUnit 목록·통합 15종 결과를 대조한다. Roslyn metadata 구문/타입 분석만 사용하고 Emit/DLL 생성/컴파일러·Unity·Test Runner를 실행하지 않는다.

# 검증 결과

[통합 정적 결과 요약](20261130_01_Step06StaticValidationSummary.json)는 15종 KnownFindingsOnly·종료 코드 1, 신규 발견 0·기존 Renderer2D GUID 6건이다. [소스/공급 감사](20261130_01_Step06PreviewAudit.json)는 오류 0, 기존 C# 변경 0개·신규 8개와 데모 공급 보존을 확인했다. C# 130개·asmdef 7개, 구문/타입 오류/경고 0이다.

정적 NUnit 예정 목록은 Phase 1 389+Phase 2 393+Phase 3 278=1,060개·288개 메서드이다. 실제 새 테스트의 발견/실행/통과는 미확인이다. 이전 782개 성공은 Phase 2의 사용자 증거이다. Step 6 완료 기준인 실제 공통 경로로 표시/실행할 준비를 충족했으며 실제 화면 확인과 Phase 3 전체 완료는 선언하지 않는다.

# 후속 작업

다음은 Step 7 제작자 선택/작성·저장/재열기 UI이다. 기존 편집 모델·저장 보호·Undo/dirty/복사를 재사용하고 이번 공통 뷰/조정자를 연결해야 한다. 현재 필수 수동 작업은 없다. Unity Editor/빌드·Test Runner·Scene 작업은 수행하지 않았다.

Step 9에서 사용자가 확인할 절차는 다음과 같다. 정적 검사 대상 파일을 다시 수동 조사할 필요는 없다.

1. Unity가 컴파일한 후 위 메뉴를 열고 `실제 공급 읽기`→`초안 적용`을 누른다. Warm 제목/문구·색과 제품 미구현/차단을 확인한다.
2. 실행 전 Cool/Off/Configured를 선택하고 매번 `초안 적용`을 누른다. 표시만 바뀌고 요청 On·제품 차단은 유지되어야 한다. Off와 등록된 원본 미지정의 사유는 구별한다. 정상 데이터는 미지정을 만들기 위해 수정하지 않는다.
3. `실행 시작` 후 변경/Apply가 거부되고 실행 버튼이 비활성인지 확인한다. `종료 / 새 미리보기` 후 구성 2를 읽어 적용하고 Resource Off에 따른 차단을 확인한다. 닫기/재열기·Play Mode 전환 뒤 자동 적용/실행이 복원되지 않아야 한다.
4. EditMode Test Runner에서 전체 테스트를 실행하고 발견/실행/실패/건너뜀·XML 또는 상세 결과를 전달한다. 실제 화면의 글꼴/색 가독성·클릭/재연결 결과와 예상 밖 Console 오류도 함께 확인한다. 이 절차는 AI가 실행하지 않는다.

Scene 연결은 필요하지 않다. 후속 제품에서 사운드를 쓰려면 사용자가 전용 AudioSource를 준비해 피드백 factory에 주입해야 하지만 현재 정상 데이터/Step 6의 필수 작업은 아니다. 실제 native 사운드 재생·픽셀 검증은 정적/문자열 테스트로 대체하지 않는다.

# 관련 문서

- [Phase 3 실행 계획](20261129_03_Roadmap01Phase03Plan.md)
- [Architecture](../../../../00_Project/ARCHITECTURE.md)
- [GamePresentation](../../../../02_Systems/GamePresentation.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)

# 관련 작업 기록

- [Step 5 조립/인수인계](20261129_08_Step05Composition.md)
- [Step 4 실제 원본/행렬](20261129_07_Step04DemoData.md)

# 작성 완료 기준

실제 공급부터 공통 뷰·실행 허용까지 코드와 정적/작성 테스트를 대응시키고, 후속 제작자 GUI와 사용자 native/시각/전체 NUnit 증거를 구분하여 인계한다.
