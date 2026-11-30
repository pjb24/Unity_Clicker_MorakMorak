# 시스템 개요

## 시스템명

GamePresentation

## 목적

중립적인 게임 계약을 선택된 테마와 Unity 화면·입력·피드백으로 표현한다. 설계 정의이며 아직 제품 코드로 구현하지 않았다.

# 시스템 책임

- 테마 에셋·표시 문구·입력 영역·피드백 매핑과 화면 구독 수명을 소유한다.
- 사용자 입력을 GameCommand·조회 요청으로 변환하고 세션의 읽기 전용 결과를 표시한다.
- 기능 상태·콘텐츠 잠금·구매 조건·처리 오류의 서로 다른 상태를 표현할 수 있게 한다.
- 재화·가격·생산량의 공통 수치 표시는 [Resource](../03_Features/Resource.md)의 단위·길이 계약을 따른다. 표시를 위해 게임 원본 값이나 계산 정밀도를 바꾸지 않는다.

# 시작 조건

세션 조회/요청 포트와 표현 구성이 연결되어 표시를 시작할 때.

# 종료 조건

화면 비활성화·교체·세션 종료 때 구독과 입력 연결이 해제되었을 때.

# 관리 대상

ThemeDefinition·Unity 에셋 참조·화면 표시 상태·입력/구독 수명. 진행 데이터와 밸런스 정의는 소유하지 않는다.

# 입력

GameSession의 상태/조회/피드백 값, 실제 기능 상태, 테마 선택 키·표현 에셋과 사용자 입력.

# 출력

플레이어에게 화면·피드백을 제공하고 GameSession에 명시적 요청을 전달한다. 제작자 설정 UI의 표현은 Editor 계층에서 같은 판정 계약을 사용한다.

# 시스템 경계

표현 책임이다. 가격·재화·효과를 직접 계산·수정하거나 저장하지 않는다. 테마의 가격·확률·저장 키 변경을 허용하지 않는다. Theme Off/실패를 자원·생산의 상위 의존성으로 만들지 않는다.

# 관련 System

- [GameSession](GameSession.md)
- [FeatureAvailability](FeatureAvailability.md)
- [StatisticsQuery](StatisticsQuery.md)
- [GameConfiguration](GameConfiguration.md)

# 제약 사항

Presentation은 Contracts·Application을 참조하며 Core·Infrastructure를 직접 사용하지 않는다. Unity 객체 null 검사는 [Coding Style](../01_Rules/CODING_STYLE.md)을 따른다. 아래 Phase 3 값 계약은 확정 설계이며 구현/실행 완료가 아니다. Scene 연결은 사용자가 수행한다.

## Roadmap 02 초기 플레이 UI와 입력 경계

이 절은 Phase 1 Step 5의 **레이아웃/표현·후속 구현 명세**이다. 실제 Player UI나 Scene/에셋 연결 구현 완료가 아니다. 기능 입력/지급 조건의 원본은 [TapResource](../03_Features/TapResource.md), 구매/생산은 각 Feature를 따른다. UI가 잔액/가격·생산을 직접 계산하지 않는다.

Step 6부터 조정 수치의 단일 편집 원본은 [프로토타입 정책](../../Assets/MorakMorak/Policies/PrototypePolicy.json)의 input/layout이다. 아래 수치/식은 기본 프로필 설명이다. 입력 모드의 의미는 TapResource, 원본 형식/불변 값·검증/공급 경계는 GameConfiguration을 따른다. 이 파일을 읽는 코드/테스트 준비는 실제 Player 포인터 인식기·UI 제작 완료가 아니다.

### 세로 레이아웃과 영역 판정

- Presentation이 화면 픽셀·안전 영역·UI 배율을 UI 논리 사각형 W/H로 변환한다. 상단/하단 안전 영역 밖은 장식만 가능하고 입력 대상이 아니다. 게임 명령에는 픽셀 위치/화면 좌표 상수를 전달하지 않고 유효 입력과 대상 ID·예상 revision만 전달한다.
- 기본 지원 최소 유효 크기는 W>=280, H>=384 UI 논리 단위이다. 상단/중앙/하단 최소 높이는 64/160/160이다. 남는 높이 `L=H-384`를 18/44/38%로 나눠 각각 `64+18L/100`, `160+44L/100`, `160+38L/100`으로 배분한다. 합은 정확히 H이며 영역은 겹치지 않는다. 배치는 위→아래, 각 영역은 왼쪽/위 포함·오른쪽/아래 제외의 반열린 사각형이다.
- W/H는 배율 적용 **후**의 값이다. 지원 최소보다 작으면 입력을 차단하고 화면/배율 조정 안내를 제공한다. 영역을 겹치거나 문자를 잘라 억지로 탭을 받지 않는다. 가로 화면은 Roadmap 08 대상이다. 영역/안전 영역/배율 변경 시 진행 입력을 취소하고 다음 Down부터 새 배치를 사용한다.

| 영역 | 표시/조작 | 입력 소유 |
|---|---|---|
| 상단 | 보유 자원, 전체 생산 환산 정보·사용 불가/오류 상태 | 정보 표시 전용, 자원 획득 없음 |
| 중앙 | 명확한 탭 표면·안내 문구·누름/성공 피드백 | TapResource의 소유 포인터 규칙만 사용 |
| 하단 | 세 종류 자동화의 이름·보유·회당 생산/Period·현재 가격·구매 1개 버튼, 사유/정보 | 버튼은 해당 contentId 구매만. 행/빈 공간/스크롤은 탭 지급 없음 |
| 모달/오류/외부 가림 | 대화/재시도 등 해당 조작 | 중앙 입력보다 우선. 가림이 생기면 진행 탭 취소 |

- 하단은 내부 세로 스크롤이다. 행 최소 높이 80, 주요 버튼 터치 영역 최소 48x48 논리 단위를 목표로 한다. 긴 이름/사유·확대 글자는 줄바꿈/행 높이 확장으로 처리하고 중앙 영역 위로 넘겨 그리지 않는다. 최소 높이는 가독성/Android 검증 목표이며 실제 기기 검증을 대체하지 않는다.
- 중앙 기본 안내는 `탭하여 자원 획득`, 자동화 버튼은 `1개 구매`와 같이 플레이 조작을 설명한다. 상단 환산 생산율은 조회 결과이며 실제 개체별 진행/지급을 균등 연속 생산으로 바꾸지 않는다.
- 피킹 우선순위는 모달/오류 가림→정보/구매/스크롤→중앙→외부 무효이다. 판정은 실제 보이는 UI 대상/조상 경로와 유효 사각형을 같이 확인한다. 이벤트 전파 중단만 믿고 부모의 탭 요청을 허용하지 않는다. 장식/피드백은 입력을 받지 않으며 모달 배경은 반대로 아래 입력을 막는다.
- UI Toolkit의 공통 Player 호스트/입력 어댑터를 Phase 2에서 준비한다. 기존 EditorWindow 미리보기와 Player 호스트를 구분하고 Core/테마에 Panel/Scene 참조를 넣지 않는다. 중앙 포인터 처리와 구매 버튼 처리의 등록 지점은 각각 하나이다. 구독자는 등록/해제 델리게이트를 소유하고 disable/교체/Dispose 시 캡처·상태·콜백·자기 피드백 자원을 해제한다.
- 원시 좌표→피킹/논리 입력은 Presentation, 허용 검사·명시 요청/반환은 Application, 지급/구매 전이와 사실은 Core/GameSession 경계이다. 필수 거래를 구독 순서/전역 이벤트 버스에 맡기지 않는다. 상태/피드백 알림은 게시 후 관찰용이며 UI 실패가 재지급을 만들지 않는다.

### 테마 확장 단위·원본/수명과 실행 순서

첫 플레이의 최소 표현은 공통 UI 구조·기존 문구/색·중립 표현·필수 시각 피드백이다. 선택 Sprite/AudioClip의 **실데이터 공급**, 이펙트, 사전 제작 UI/Object 교체는 아래 별도 Task로 수행한다. 기존 데모 문구/색이나 선택 에셋 API를 전체 구상 완료로 간주하지 않는다.

| 순서/후속 Task | 시점·선행 조건 | 산출물/검증 |
|---|---|---|
| T1 공통 Player UI/입력 | Roadmap 02 Phase 2, 실제 세션·명령/조회·Step 6 정책 준비 후 | 상/중/하·픽킹/취소/구독 수명·필수 피드백. 순수 입력/어댑터 Unit Test, 사용자 Editor 연결/플레이 |
| T2 테마 이미지/사운드 실데이터 | Phase 2 후반, T1·유효 에셋 공급/수명 기반 후 | 두 테마의 동일 action-icon/action-sound 역할에 실제 출처 확인 Sprite/AudioClip을 공급. 필수/선택·누락/파괴·소유 검사와 실제 이미지/재생 사용자 확인 |
| T3 확장 schema/역할·타입 계약 | Phase 2 후반, T1/T2·새 역할/카탈로그·버전/호환/예산 정의 후 | themeSchema 2 및 카탈로그/manifest 버전 영향 설계 Task를 먼저 완료하고 parser/validator/자원 포트를 함께 확장. 현재 schema 1에 새 필드를 끼워 넣지 않음 |
| T4 이펙트·사전 제작 UI/Object 교체 | Phase 2 후반, T3 reader/검증·공통 호스트/소유 포트 후 | 아래 고정 역할의 비활성 준비/게시/취소/해제·실제 두 테마 매핑과 실패 보존 테스트. Phase 3 Android 진입 전에 별도 Task의 구현/Editor 증거 확보 |
| 모바일 통합 | Phase 3, T1~T4 실제 구현/정적·필수 사용자 검증 후 | 세로 화면/안전 영역·단일/다중 터치/스크롤·테마 실데이터/사운드/효과·반복 교체/중단을 사용자 Android에서 확인 |

T1~T4는 Phase 2 실행 계획에 분리하여 포함한다. 지금 해당 Task를 구현/완료 처리하지 않는다. 에셋 출처/디자인은 실제 데이터 작업에서 확인하고 사용자 에셋/권리를 임의 가정하지 않는다. 별도 Task의 완료와 실제 사용자 검증 없이는 UI/Object 전체 교체를 완료라 표시하지 않는다.

- **교체 단위:** 공통 호스트가 입력 영역/명령 버튼과 슬롯을 소유한다. 사전 제작 UI는 각 슬롯의 장식 하위 트리 전체, Object는 전달받은 표현 앵커의 장식 자식 전체를 교체한다. 명령 소유자/영역 경계·상태/저장·실제 자동화 개체는 테마가 교체하지 않는다. 장식은 입력/게임 명령/독자 타이머를 만들지 않는다.
- **예정 역할:** 기존 문구/색/Sprite/AudioClip은 유지한다. 확장은 tap-surface/automation-row의 `ui-template`(VisualTreeAsset와 연결 StyleSheet), scene-decoration의 `object-prefab`, tap-success-effect/purchase-success-effect의 `effect-prefab`(전용 효과 포트가 재생하는 GameObject 표현)로 한정해 설계한다. 역할/키는 표현 계약이며 영구 콘텐츠 ID/Scene 경로가 아니다. 자동화 행은 같은 템플릿에 읽기 전용 데이터만 바인딩한다.
- 기존 action-icon/action-sound는 T2에서 중앙 탭의 이미지/성공 사운드로 연결한다. 구매 전용 이미지/음성은 T3의 purchase-icon/purchase-sound 선택 역할로 명시하고 기존 v1 역할을 임의 의미로 재사용하지 않는다.
- **안전한 연결:** Unity 참조 카탈로그가 타입/키/소유 테마·에셋 의존성을 소유하고 순수 값은 참조 키만 가진다. Object/효과 prefab은 T3에서 명시할 표현 컴포넌트/주입 포트만 허용하며 임의 게임 스크립트·Scene 검색·추가 구매 콜백을 허용하지 않는다. 실제 타입/컴포넌트 허용 목록·효과의 유한 동시 수/수명·입출력 한계와 manifest 카탈로그의 변경 버전은 T3에서 확정하고 그 전에는 공급하지 않는다.
- **schema 호환:** 현재 v1 reader의 엄격한 거부는 유지한다. T3의 새 reader는 기존 v1을 공통 최소 표현으로 읽고 그대로 v1 저장할 수 있게 하며 v2로 무음 재저장/승격하지 않는다. 새 역할은 명시적인 v2 작성/지원에서만 허용한다. 미래/미지원 버전은 원본/기존 Current를 보존하고 적용을 거부한다. 장식 역할 부재는 공통 최소 표현이지만 선언된 누락/타입 불일치·손상은 후보 전체 실패이다.
- **준비/게시:** 같은 구성/평가·themeRevision/hash·소유자/세대로 모든 에셋·UI 트리/Object를 비활성 staging한다. 생성/바인딩 실패는 후보만 정리하고 현재를 유지한다. 준비 중 입력/게임 명령/효과 재생은 없다. 주 스레드 직렬 게시에서 Current와 대상 lease를 함께 교체하고 입력은 게시 후 연결한다. 실행 중 테마 교체는 기존 계약대로 허용하지 않는다.
- **해제/공유:** 교체/취소/닫기는 해당 세대의 콜백·생성한 트리/Object·전용 효과/음성 lease만 한 번 정리한다. 공유 Sprite/AudioClip/원본 prefab/카탈로그는 Destroy하지 않는다. 오래된 lease가 새 뷰·다른 음성을 정지/제거하지 않는다. 성공 게시 후 정리 오류는 별도 CleanupError이며 이미 성공한 게임/구매를 롤백하지 않는다.
- **명령 독립:** 성공 피드백에만 효과를 1회 요청한다. 효과 실패/종료 알림은 자원/구매 명령을 호출할 수 없다. Warm/Cool/Off 등의 테마 이름별 게임 분기를 두지 않는다. 테마 On/Off가 자원·가격·생산·저장 키를 바꾸지 않으며 중립에서도 필수 시각 피드백을 유지한다.

명세 검토/수용 행렬과 후속 책임은 [Step 5 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase01/20261130_14_Step05InputPresentation.md)을 따른다.

## Phase 3 표현 원본 계약

### 사용자 테마 교체 구상과 현재 범위

20261130 [사용자 구상](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_04_Step09UserReport02.txt)은 UI·Object의 공통 역할/연결 지점에 테마별로 미리 준비한 표현 구성요소를 연결해 교체하는 방식이다. 이미지 위치에는 테마별 이미지, 사운드 위치에는 테마별 사운드, 이펙트 위치에는 테마별 이펙트를 매핑한다. 테마 변경은 게임 판정/수치/저장 소유를 바꾸지 않는다. 문구/색만 바뀌는 최소 데모를 이 전체 구상의 구현 완료로 간주하지 않는다.

현재 Phase 3 schema 1은 아래 문구/색·선택 Sprite/AudioClip 역할과 참조 카탈로그/Unity 연결 경계까지 제공한다. 정상 데모는 문구/색만 사용하며 사용자의 Runtime Preview 확인도 그 실제 데이터 범위의 증거이다. 이펙트 역할·에셋 타입/재생/종료·UI/Object 전체 또는 일부의 사전 제작 변형 교체는 아직 구현하지 않았다. 역할별 에셋 교체와 구성요소 자체 교체의 구체 단위, 이펙트 표현 방식·준비/해제/실패 계약은 추가 설계/구현 대상이며 schema 1의 미지원 필드를 임의로 허용하지 않는다. 인수인계 시 이 차이를 명시하고 반영할 작업 범위를 대조한다.

- 테마의 단일 편집 원본은 UTF-8 JSON이다. 루트는 정확히 `themeSchema`, `themeId`, `themeRevision`, `roles`이며 themeSchema는 정수 1, themeRevision은 1~2147483647이다. 역할 행은 정확히 문자열 `key`, `kind`, `value` 세 필드이다. 미정 필드·중복 JSON 키·중복 역할·다른 타입·미지원 버전은 거부한다. `roles`는 아래 고정 역할만 받으며 순서에 의미가 없다.
- themeId 문법/등록과 예시·제품 구분은 [식별자 정책](../00_Project/IDENTIFIER_POLICY.md)의 Phase 3 분류를 따른다. 테마 ID가 등록되어 있어도 원본·실제 에셋이 준비됐다는 의미는 아니다.

| key | kind | 값 계약 | 필수 여부 |
|---|---|---|---|
| `title` | `text` | 화면 제목 | 필수 |
| `action-label` | `text` | 기능 실행 요청 버튼 문구 | 필수 |
| `background` | `color` | 배경 | 필수 |
| `foreground` | `color` | 제목/본문/버튼 글자 | 필수 |
| `accent` | `color` | 버튼 배경 | 필수 |
| `action-icon` | `sprite` | 참조 카탈로그의 Sprite 키 | 선택 |
| `action-sound` | `audio` | 참조 카탈로그의 AudioClip 키 | 선택 |

- text는 공백만인 값·NUL을 거부하고 UTF-16 코드 단위 1~256자, 줄바꿈은 LF만 허용한다. CRLF 편집 입력은 저장 전 명시적 편집 변환으로 처리하고 파서가 조용히 보정하지 않는다. 일반 문구이며 rich text/서식 치환/실행 코드를 해석하지 않는다. 올바르지 않은 Unicode는 기존 엄격 JSON 파서와 같은 기준으로 거부한다.
- color는 대문자 ASCII `#RRGGBBAA` 9자만 받는다. Phase 3 필수 세 색의 AA는 `FF`로 고정한다. 순수 값에서는 8비트 채널로 보관하고 Unity 표시 경계에서만 Color32 등으로 변환한다. 색상 값은 게임 수치가 아니다. 최소 원본의 글자 가독성은 사용자 시각 검증 대상이며 이 형식 검사가 가독성을 보증하지 않는다.
- 에셋 키는 소문자 ASCII 단어를 하이픈으로 연결한 1~64자 문자열이다. 영구 콘텐츠 ID나 파일 경로가 아니며 테마별 카탈로그 범위에서 Ordinal 비교한다. `action-icon`은 Sprite, `action-sound`는 AudioClip만 해석한다. 참조 키가 있으면 해당 카탈로그 항목·타입·Unity의 실제 유효 객체까지 필수이다. 선택 역할의 **부재**는 아이콘 없음/무음이지만, 선언된 잘못된 참조는 대체하지 않고 실패한다.
- Unity 참조 카탈로그는 별도 ScriptableObject가 `(themeId, key, kind, Unity 객체)` 매핑만 소유한다. 테마 문구/색/역할을 복제하지 않는다. 키/테마 중복·다른 타입·파괴된 객체는 실패이다. JSON이 표현 의미의 원본, 카탈로그가 Unity 참조의 원본이며 GUID/path를 순수 Core에 넣지 않는다. 참조 카탈로그 에셋 생성은 Step 4, 타입/파괴 null 테스트는 후속 EditMode 작성과 사용자 실행으로 구분한다.
- 파일당 최대 65,536 UTF-16 코드 단위·UTF-8 262,144바이트·JSON 컨테이너 중첩 8단계·역할 7개이다. 루트 객체를 깊이 1로 세고 컨테이너 진입 전에 검사한다. 경계값은 허용, 하나라도 초과하면 전체 실패한다. 이 값은 초기 안전 한계이며 모바일 성능 측정값이 아니다. 읽기 전 바이트 한계와 읽기 후 문자 한계 모두 검사한다.
- 가격·생산량·확률·기능 flag·저장 키·콘텐츠 정의는 어떤 위치에서도 테마 필드로 허용하지 않는다. 테마는 입력 대상 featureId나 실행 핸들러를 지정하지 않는다. 역할 키는 표현용 고정 키이며 새 영구 ID가 아니다.

## 선택·중립 표현·실패 계약

- 선택 상태는 `Configured`, `Off`, `Explicit`이다. Configured는 구성의 필수 themeId를 사용하고, Off는 테마를 읽지 않으며, Explicit은 별도 유효 themeId를 요구한다. 선택 객체 자체가 없으면 Configured이다. 빈/null themeId를 Off로 해석하지 않는다. 전체 선택 저장 형식은 GameConfiguration이 소유한다.
- Off는 `NeutralOff`로 표시한다. Configured의 등록된 예시 themeId에 대응하는 원본이 공급 목록에 없으면 `NeutralUnassigned`와 원인/ID를 표시한다. Explicit 대상의 원본 누락, 등록되지 않은 ID, 손상 JSON, 잘못된 schema/revision, 필수 역할 누락, 선언 에셋 누락/타입 오류는 후보 전체 거부이다. 초기 실패에는 오류 화면과 재시도 조작만 제공하고 기능 실행 입력을 연결하지 않는다. 이전 적용이 있으면 그대로 유지한다.
- 중립 표현은 외부 파일이나 가짜 `theme-0000`이 아닌 공통 어댑터의 고정 기본값이다. title=`MorakMorak`, action-label=`실행 요청`, background=`#20242BFF`, foreground=`#FFFFFFFF`, accent=`#334155FF`, 아이콘 없음·무음이다. 이 기본값은 Off/미지정 두 상태만 사용하며 잘못된 정의의 성공 대체로 사용하지 않는다. 상태와 사유는 제작자 UI에서 구별한다.
- 테마 교체는 Phase 3에서 **초기화 전 명시적 Apply만** 허용한다. Running/Suspended/Closing/Closed의 표현 교체도 거부한다. 실행 중 교체를 위해 workspace 수명을 되돌리지 않는다. A/B를 비교하려면 진행 데이터 없는 미리보기 실행을 종료하고 새 실행을 시작한다. 실행 전에는 같은 동작 구성으로 A/B/Off를 재적용할 수 있다.
- Application은 원본 검증·에셋 준비·구성 Apply가 모두 성공한 같은 세대의 묶음만 게시한다. 준비 중인 뷰는 화면/입력에 연결하지 않고 기존 뷰를 유지한다. 활성화 직전 실패도 이전 묶음을 유지하도록 비활성 뷰/후보 소유권을 준비한다. 게시 뒤 이전 입력/구독/피드백과 에셋 핸들을 정확히 한 번 해제한다. 준비 실패/취소 후보만 해제하고 이전 뷰는 해제하지 않는다. 요청은 동기·직렬 처리하며 소유자와 단조 증가 세대가 다른 결과를 거부한다. 비동기 로더는 이번 범위에 도입하지 않는다.
- 동일 themeId의 표시 값/참조 변경은 themeRevision을 증가시킨다. 같은 revision 다른 값·revision 하락·최댓값 다음 증가는 거부한다. 에셋 바이트만 변경해도 공급 hash 변경과 themeRevision 증가를 요구한다. themeRevision은 contentRevision·저장 소유·호환 revision을 바꾸지 않는다.

## 공통 어댑터와 최소 입력

- Unity UI Toolkit 기반 공통 VisualElement 뷰를 Presentation에서 구성하고 EditorWindow는 이를 호스팅한다. 제목·배경·버튼 문구/색, 요청/실제 가용성의 읽기 전용 표시를 제공한다. 특정 테마 이름별 switch나 UI 전용 판정기를 만들지 않는다. Player용 진단 UX와 실제 GameCommand 연결은 Roadmap 02 책임이다.
- 이번 버튼은 호스트가 전달한 기능 실행 요청만 호출한다. 제품 문맥에서는 현재 빈 지원 목록과 Applied의 ExecuteFeature 차단을 그대로 표시한다. 재화 증가/생산/구매 성공을 흉내 내지 않는다. 긍정 사례는 명시적으로 격리된 테스트 문맥의 고정 콜백 1회/차단 0회로 검사한다.
- Step 4의 두 최소 테마는 문구/불투명 색만으로 구분하며 외부 이미지·사운드·폰트를 요구하지 않는다. 내장 기본 글꼴을 사용한다. 선택 sprite/audio가 나중에 선언되면 같은 어댑터에서 위 엄격 검사를 통과해야 한다. 정상 요청 콜백이 허용됐을 때만 피드백을 최대 1회 제공하고 차단/실패에서는 재생하지 않는다. 교체/닫기 때 재생과 입력을 해제한다.

| Step 4 미리보기 원본 | title | action-label | background | foreground | accent |
|---|---|---|---|---|---|
| theme-0001, revision 1 | Warm | 실행 요청 | #FFF4E6FF | #3B2414FF | #E6A15CFF |
| theme-0002, revision 1 | Cool | 요청 실행 | #EAF4FFFF | #142C46FF | #8CBCE6FF |

두 원본의 선택 역할은 모두 누락한다. 위 값은 실제 원본과 대조하는 독립 기대값이며 문자열/색 검사 통과를 실제 화면 검증으로 대체하지 않는다.

## Step 4 실제 데모 원본 준비

`Authoring/Themes/theme-0001.json`·`theme-0002.json`과 `Selections/configured.json`·`warm.json`·`cool.json`·`off.json`을 작성했다. 모두 `Assets/MorakMorak/` 아래의 editor-demo 표현 원본이며 제품 테마 발급을 의미하지 않는다. 문구/색상은 프로젝트 작성 값이고 Sprite/AudioClip 역할이 없어 별도 참조 카탈로그·외부 이미지/사운드가 필요하지 않다. 기본 글꼴/색상의 실제 가독성은 Step 9에서 확인한다.

두 구성 × Warm/Cool/Off/Configured와 부재/미지정/명시 오류를 같은 공급/해석 코드에서 검사할 데이터와 NUnit을 준비했다. 고의 오류 원본은 Tools/Validation/Fixtures/PresentationDemo에 격리하고 정상 Authoring/생성 사본을 덮어쓰지 않는다. 동기 세대 게시 조립은 아래 Step 5에서 준비했고 실제 뷰/화면 실행은 Step 6~9 책임이다. [수행/검증 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261129_07_Step04DemoData.md)을 따른다.

## Step 5 준비/게시/해제 포트

Contracts의 IPresentationViewFactory.Prepare는 동일 DerivedPresentationSnapshot·IPreparedThemeAssets·FeatureAvailabilitySnapshot을 받아 비활성 IPreparedPresentationView를 준비한다. Publish는 동기 직렬 호스트에서 하나의 대상만 교체하고 자기 lease를 성공 반환한다. 실패/예외는 기존 대상을 보존해야 하며 게시 구간에 입력/이벤트/렌더링을 실행하지 않는다. Dispose는 자기 대상만 제거하고 교체된 새 대상을 제거하지 않으며 정상적으로 예외 없이 끝나야 한다. 포트가 임의 외부 부작용을 일으킨 경우 Application이 이를 자동 복원하는 계약은 아니다. 실제 Unity 구현/파괴 null·표시 검증은 Step 6/9이다.

PresentationCompositionWorkspace는 비활성 준비 후 소유/세대·현재 구성 비교·자원 유효성·테마 이력을 재검사하고 Publish 성공 뒤 단일 Current를 교체한다. 이전 뷰→에셋은 그 후 한 번 해제한다. ThemeId별 revision/역할·선언 에셋 hash 이력은 Off/다른 테마를 거쳐도 유지하고 같은 revision 변경/하향을 거부한다. Off의 중립 lease도 같은 수명 계약을 따른다. 현재 자원/뷰를 새 후보로 빌려 주는 포트는 현재를 해제하지 않고 거부한다.

로드/준비/게시 실패·취소·낡은 후보에서 현재와 기능 요청값을 보존한다. 성공 게시 후 예상 밖 해제 예외는 CleanupError로 별도 보고하고 게시를 실패/롤백으로 기록하지 않는다. 호스트는 이 진단을 노출해야 한다. 조정자는 멀티스레드/비동기 큐가 아니며 직렬 호출과 재진입 거부를 제공한다. 실제 진행/게임 수량 전이는 포함하지 않는다. [Step 5 수행 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261129_08_Step05Composition.md)을 따른다.

## Step 3 Unity 에셋 해석 구현 경계

Step 3의 UnityThemeAssetResolver는 별도 ThemeAssetCatalog ScriptableObject에서 Sprite/AudioClip을 준비한다. TextAssetPackageSource는 주입된 manifest/JSON/바이너리 TextAsset만 읽고 파일 경로·AssetDatabase·AI 문서를 조회하지 않는다. Presentation의 Unity 참조를 활성화하되 Contracts/Application 이외의 프로젝트 참조는 추가하지 않았다.

선택 에셋을 선언하지 않은 테마는 카탈로그 없이 정상 준비된다. 선언한 역할은 카탈로그 소유 themeId·키·종류와 실제 Unity 객체의 `== null`/타입을 검사한다. PreparedUnityThemeAssets는 매핑을 복사하고 객체/카탈로그 파괴를 IsValid에서 다시 확인한다. Dispose는 자신의 참조만 한 번 해제하고 공유 Sprite/AudioClip/카탈로그를 Destroy하지 않는다. SO Configure는 제작 원본 편집 API이며 Editor 호출자가 Undo/dirty/명시 저장을 소유한다. 테스트는 임시 SO/Texture/Sprite/AudioClip으로 작성했고 실제 Unity/NUnit 실행은 Step 9이다.

asset provenance의 serialized byte hash와 Unity의 현재 객체 타입/수명은 다른 증거이다. 원본 `.asset`/png/wav의 `.bytes` 사본과 실제 Unity 참조는 조립자가 같은 공급으로 연결해야 한다. import 후 참조의 대응/fileID·렌더링 검증은 후속 데이터/호스트·사용자 실행에서 확인한다. 최소 데모는 문구/색만 사용할 예정이므로 기존 Renderer2D GUID 문제에 의존하지 않는다.

## Step 2 순수 값·검증 구현 경계

- Contracts의 `ThemeDefinitionSnapshot`·`ThemeRoleValue`·`ThemeRgba`는 역할/8비트 색/선택 참조를 복사한 불변 값이다. `ThemeSelectionSnapshot`은 Configured/Off/Explicit과 선택 원본 부재 여부를 구별한다. DTO를 직접 생성하는 것은 검증/Unity 에셋 해석/실행 권한을 발급하지 않는다.
- Core의 `ThemeDefinitionValidator.Validate`는 파싱 완료 `IDictionary<string, object>`/`object[]` 값을 엄격 검사해 기존 `FeatureValidationResult<T>`/`FeatureDiagnostic`으로 반환한다. `ThemeCatalog.FromDefinitions`는 모든 정의를 검증한 뒤에만 비공개 생성자로 카탈로그를 만들며 같은 themeId 중복/부분 성공을 거부한다. 역할/참조와 테마 목록은 Ordinal 순서이다. 같은 에셋 키를 sprite/audio 양쪽으로 요구하면 `ConflictingThemeAssetReference`이다.
- `ThemeSelectionValidator.Validate(null)`은 **호출자가 선택 원본의 부재를 확인한 경우만** 의미한다. JSON의 리터럴 null은 유효한 선택 원본이 아니며 Step 3 codec에서 루트 객체 검사를 통해 거부해야 한다. 손상/읽기 실패를 null로 전달하지 않는다. 명시 Configured와 원본 없음은 같은 선택 의미라도 `IsSpecified`가 다르다.
- `ThemeSelectionResolver.Resolve`는 순수 `DerivedPresentationSnapshot`으로 기존 동작 구성 참조·선택·Themed/NeutralOff/NeutralUnassigned·이유를 묶는다. 필수 구성 themeId의 문법/등록을 확인하고 Off에서는 테마 카탈로그를 조회하지 않는다. 나머지 선택은 동일 FeatureCatalog 소유자의 검증된 ThemeCatalog가 필수이며 공급 실패/null/다른 소유자를 정상 미지정으로 바꾸지 않는다. 같은 문맥에서 빈 카탈로그의 Configured만 NeutralUnassigned이다. Explicit 누락은 실패이다.
- 이 순수 결과는 구성의 실제 Apply나 유효한 실행 표식이 아니다. 구성/기능 판정의 검증은 기존 validator/workspace가 담당하고 이 해석기는 요청/지원/수치/저장 소유를 변경하지 않는다. 중립 팔레트의 실제 렌더링·Unity 참조 타입/파괴 null·revision 간 비교/증가와 세대별 게시/수명은 후속 조립 단계 책임이다.
- 순수 입력에서는 `ThemeValidationLimits`로 테마/선택 각각 문자열 키+값 합계 65,536/4,096 UTF-16 단위, 컨테이너 깊이 8/4, 입력당 값 노드 4,096개까지 검사한다. 키는 문자 합계에 포함하며 노드는 루트/배열/객체/스칼라 각각 1개, 키 자체는 별도 노드로 세지 않는다. 순환 객체도 깊이/노드 한계로 거부한다. theme 원본 목록은 최대 4,096개이다. 이 추가 순수 입력 보호 한계는 ID 번호 범위나 실제 파일 크기 한계를 바꾸지 않는다. 원본 바이트/직렬화 문자 수·중복 JSON 키는 Step 3의 codec이 별도 검사한다.
- 성공/실패 모두 원본 값을 수정하지 않는다. 실패는 Value가 null이며 코드/원본 필드 경로, 확인된 themeId/역할 키를 진단에 보존한다. 예산 검사처럼 themeId 검증 전 실패는 대상이 미확인일 수 있다. UnknownThemeField/UnknownThemeRole·MissingThemeRole·ThemeRoleKindMismatch·InvalidThemeColor/InvalidThemeText/InvalidThemeAssetKey·버전/ID·예산 오류를 정상 중립 상태와 구별한다.

## Phase 3 Step 6 공통 뷰/실행 연결

Application의 PresentationDisplayPlan이 검증된 title/action-label·세 색·선택 에셋 키를 표시 값으로 매핑한다. 중립 값은 위 Off/미지정 계약만 사용하고 잘못된 역할/종류는 거부한다. 테마 이름별 분기·동작/밸런스/정확 수치 변경을 하지 않는다. PresentationPreviewController는 현재 plan/availability 참조·실행 수명을 확인하고 기존 composition ExecuteFeature에 요청을 전달한다. 제품 기본 인스턴스에는 핸들러/테스트 지원을 주입하지 않는다.

Presentation의 UnityPresentationViewFactory는 같은 구성 revision의 평가와 에셋 identity를 확인해 UI Toolkit Label/Button/Image에 일반 문구·Color32·Sprite를 바인딩한다. 문구는 rich text를 끄고 요청/구현/판정은 전달된 가용성을 읽는다. 선언된 참조는 실제 PreparedUnityThemeAssets의 Sprite/AudioClip·파괴 null을 확인하며 잘못된 참조/사운드 포트 부재를 무음 성공으로 바꾸지 않는다.

후보는 어댑터 소유 전용 VisualElement 영역에서 display=None·버튼 비활성으로 staging한다. 패널에 붙을 수 있어도 화면/입력에는 노출하지 않는다. Publish는 표시 스타일/활성 토큰만 바꾸며 계층 추가/제거·입력 활성화·콜백을 호출하지 않는다. Current 게시 뒤 이전 뷰 해제·입력 Refresh를 수행한다. 외부가 후보/현재 트리를 변경하거나 lifecycle 콜백으로 호스트를 변경하는 사용은 지원하지 않는다. 주 스레드에서 직렬 호출해야 한다.

뷰마다 Button.clicked 등록/해제와 전용 피드백 lease를 소유한다. 취소/교체/닫기는 자기 트리/입력/이미지 참조·피드백만 해제하며 새 대상/공유 에셋을 제거하지 않는다. RequestAction은 현재 토큰·자원·실행 허용을 다시 검사하고 요청부터 피드백까지 재진입을 거부한다. 피드백 실패는 이미 성공한 게임 요청을 재실행/롤백하지 않고 LastError에 기록한다. 동일 피드백 lease 재사용은 거부한다.

AudioSourcePresentationFeedback은 호출자가 제공한 전용 AudioSource만 사용하며 객체/Scene 생성·검색 없이 PlayOneShot을 호출한다. 실제로 재생을 소유한 lease만 Stop한다. 선택 역할이 없는 현재 데모는 아이콘 없음/무음이며 이 포트/Scene 연결이 필요하지 않다. 실제 사운드/클릭/픽셀·글꼴/가독성 성공은 Step 9 사용자 확인 대상이다.

Scene 독립 PresentationPreviewWindow는 `MorakMorak/Presentation/Runtime Preview`에서 실제 생성 공급 읽기·선택 초안·명시적 적용·실행 시작·취소·종료를 제공한다. 파서/테마 원본/기능 evaluator를 복제하지 않는다. 다른 gameId는 새 소유자로 열고 Play Mode/닫기/GUI 재생성은 실행 표식을 해제하며 자동 복원하지 않는다. 작성/저장/Undo GUI는 Step 7이다. [Step 6 작성/정적 증거](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_01_Step06PresentationPreview.md)를 따른다.

## Phase 3 Step 7 제작자 JSON 편집

`MorakMorak/Presentation/Authoring`의 PresentationAuthoringWindow는 실제 manifest의 구성/테마/선택만 편집한다. 원본/생성 입력/편집 파일, 미검증/준비/적용/미저장과 Off/미지정/오류를 구별한다. 문구/색·기능 판정은 별도 구현하지 않고 기존 공통 공급/조정자/Unity 뷰를 사용한다. 기존 Runtime Preview와 구성 제작자 창은 유지한다.

Application의 PresentationDocumentEditorModel은 구성 편집/Undo/저장을 기존 FeatureConfigurationEditorModel에 위임하고 테마/선택에는 기존 codec/Core 검증과 문서 identity/버전·출처를 적용한다. 테마 Undo/Redo는 관측 최댓값보다 큰 revision으로 복원하고 상한에서는 거부한다. 재로드는 텍스트/저장 기준/version만 복원하고 검증/적용·실행 표식은 복원하지 않는다.

Infrastructure의 PresentationPackageOverlaySource는 등록된 구성/테마/선택 payload만 메모리로 복사·교체해 해당 hash를 가진 임시 manifest를 공급한다. 프로필/그래프/에셋 변경이나 미등록 경로는 거부한다. 메모리 검증/미리보기는 디스크 저장이나 배포의 증거가 아니다. UI 검증은 비활성 준비만 하고 명시적 Apply가 현재를 게시한다. 편집/Undo/선택 변경/취소는 후보만 해제하고 현재를 보존한다.

다중 행/명시 LF·JSON/진단/원인/경로 선택과 전체 복사·기능 요청/기본값·bounded Undo/Redo·dirty/닫기 안내를 제공한다. 저장은 GameConfiguration의 공통 파일 보호를 사용한다. 등록 원본에 저장한 검증 문서만 기존 정적 exporter를 명시 GUI로 호출할 수 있고 자동 Apply하지 않는다. 다른 이름 저장은 자동 ID/원본 등록이 아니다. 실제 GUI/내보내기·재열기/재로드/픽셀/입력 확인은 Step 9이며 [Step 7 작성/정적 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_02_Step07Authoring.md)을 따른다.

## 제작자 창의 역할·표시와 작업 수명

`Configuration/Feature Settings`는 기능 구성 JSON·요청/기본값·의존/차단 원인을 검토하고 그 창의 구성 snapshot을 Apply한다. `Presentation/Authoring`은 실제 공급의 구성/테마/표현 선택 JSON과 원본/생성 관계를 편집하고 구성/판정·테마/자원 묶음을 공통 뷰에 Apply한다. Authoring 내부의 구성 검증/편집/저장은 같은 기존 모델/backend를 재사용한다. 두 창은 편집/적용 상태가 독립이며 한 창의 Apply가 다른 창이나 실제 게임에 자동 반영되지 않는다. 공통 파일 저장 뒤 다른 창은 명시 재열기/검증을 사용한다.

Authoring의 IMGUI는 표시와 입력 수집만 하고 파일 대화상자/문서·미리보기 변경을 delayCall로 실행한다. 최신 편집 텍스트를 먼저 반영하고 닫기/Play Mode에서 대기 작업을 취소한다. JSON/진단의 자동 줄바꿈은 원문을 변경하지 않는다. LF 정리는 실제 CRLF/CR 줄 끝을 LF로 통일하는 명시 편집으로 Undo/dirty·재검증/저장 경계를 따른다. [사용자 피드백/수정 범위](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_05_Step09AuthoringFix.md)를 따른다. 실제 수정 후 Native GUI 확인은 사용자 증거로 구분한다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.

