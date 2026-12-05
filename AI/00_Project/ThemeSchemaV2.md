# 목적

GamePresentation의 v2 테마·Unity 참조 카탈로그·패키지·장식/효과 포트를 확정한다. Roadmap02 Phase02 Step12의 확정 설계 계약이다. Step13에서 버전별 reader/작성/내보내기와 typed 공급을 구현하며 사용자 실행 확인은 [구현 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)에서 관리한다. 실제 장식/효과 어댑터는 Step14~15 범위다. 기계 판독 기준은 [THEME_SCHEMA_V2.json](THEME_SCHEMA_V2.json), 설계 기대값은 [fixture](../../Tools/Validation/Fixtures/ThemeSchemaV2Cases.json)이다.

# 버전과 문서 책임

| 문서/자원 | 현재 | 확정 확장 |
|---|---|---|
| 테마 JSON | themeSchema=1 | themeSchema=2, themeRevision은 별도 양수 Int32 |
| 선택 JSON | selectionSchema=1 | 그대로1, Configured/Off/Explicit 유지 |
| Unity 참조 카탈로그 | 기존 ThemeAssetCatalog의 Sprite/Audio 참조 | 별도 v2 카탈로그/순수 descriptor catalogSchema=2. 기존 ScriptableObject를 자동 재해석하지 않음 |
| 패키지 manifest | packageSchema=1 | packageSchema=2, 각 entry에 documentSchema 추가 |
| 게임/수치/시간/ID 정책 | 현재 계약 | 변경 없음 |

GamePresentation이 역할/바인딩/장식 수명을, Core가 순수 버전·키·참조 검증을, Infrastructure가 strict JSON/원문·파일 공급을, Editor가 타입/의존/작성/내보내기를 소유한다. Bootstrap은 이미 준비된 실제 자원/호스트 포트를 주입한다. descriptor만으로 GUID를 런타임 AssetDatabase/Resources/Scene 검색에 전달하지 않는다.

버전 조합 fixture에서 catalog1은 기존 무버전 ThemeAssetCatalog 경로를 뜻하는 모델 표기다. 현재 catalogSchema1 JSON reader가 존재한다는 뜻이 아니다. v1 테마는 기존 resolver로 처리하며 새 catalogSchema2 필드나 revision을 기존 에셋에 강제로 추가하지 않는다.

# 테마 v2 형식과 역할

루트 필드는 정확히 themeSchema/themeId/themeRevision/roles다. 각 role은 정확히 key/kind/value이며 value는 문자열이다. role/asset key는 Ordinal·대소문자 구분, 중복/미정 필드는 거부한다. asset key는 v1과 같은 소문자 단어와 단일 하이픈, 최대64자다. 등록 themeId와 필수5개 text/color·색 #RRGGBBFF·텍스트256자/제어문자 계약은 v1 그대로다. v2는 최대14개 역할이다.

| 역할 | kind | 필수 | 실제 타입/용도 |
|---|---|---|---|
| title, action-label | text | 예 | 일반 텍스트, rich text/실행 문자열 없음 |
| background, foreground, accent | color | 예 | 불투명 RGBA 값 |
| action-icon / action-sound | sprite / audio | 아니오 | Sprite / AudioClip, 중앙 탭 이미지/성공음 |
| purchase-icon / purchase-sound | sprite / audio | 아니오 | Sprite / AudioClip, 구매 전용 표현 |
| tap-surface / automation-row | ui-template | 아니오 | VisualTreeAsset + 명시된 StyleSheet 의존 |
| scene-decoration | object-prefab | 아니오 | GameObject prefab의 장식 모델 |
| tap-success-effect / purchase-success-effect | effect-prefab | 아니오 | GameObject prefab의 성공 효과 모델 |

미선언 선택 역할은 공통 최소 표현이다. 선언한 키의 누락/타입 불일치/owner·revision 불일치/파괴 null/의존 오류는 전체 준비 실패다. 같은 asset key를 다른 kind로 사용하지 않는다. ui-template/object-prefab/effect-prefab은 구별되는 의미 타입이며 GameObject라는 이유로 역할을 바꾸지 않는다. 구매 역할에 action 역할을 몰래 대입하지 않는다.

# 카탈로그 v2와 타입/의존

순수 descriptor 루트는 catalogSchema/themeId/themeRevision/entries/effectSettings다. entries 각 행은 key/kind/reference/dependencies만 가진다. reference와 각 dependency는 guid/fileId/typeName/sha256만 가진다. guid는 소문자32 hex, fileId는 0이 아닌 signed Int64 정규 십진 문자열, sha256은 대문자64 hex다. 숫자 정밀도 손실을 피하려고 fileId를 JSON number로 저장하지 않는다. GUID만으로 fileID/타입을 검증했다고 처리하지 않는다.

reference 타입은 sprite=UnityEngine.Sprite, audio=UnityEngine.AudioClip, ui-template=UnityEngine.UIElements.VisualTreeAsset, object/effect-prefab=UnityEngine.GameObject로 고정한다. Sprite의 Texture2D, UI의 StyleSheet, renderer의 Material/Texture2D/Mesh, 명시된 prefab 의존만 허용한다. 각 의존의 실제 타입과 닫힌 전이 의존 집합을 검사하고 Scene 객체 참조/순환/누락/소유 혼합을 거부한다. v2 UI의 중첩 VisualTreeAsset/Template/Instance는 첫 버전에서 지원하지 않는다.

닫힌 파일 의존 집합은 프로젝트/패키지의 자원 파일을 대상으로 한다. 공통 호스트가 사용하는 엔진 기본 글꼴/material/shader는 공유 실행 환경으로 유지하고 테마가 별도 선택/교체하지 않는다. Material을 선언하면 shader가 호스트가 제공한 기존 기본 shader 참조와 같은지 검사한다. 외부/custom Shader·폰트 공급은 이 v2 범위 밖이며 미지원 의존으로 거부한다. 엔진 기본 자원을 원본 파일 SHA를 가진 프로젝트 파일로 꾸며 기록하지 않는다.

Sprite/AudioClip의 동일한 원본을 여러 역할에서 같은 kind로 빌릴 수 있다. key는 유일하고 중복 원본은 소유를 나누지 않는다. prefab은 검증된 원본으로서 빌리며 실제 활성화할 인스턴스의 소유/세대는 별도 lease가 가진다. SHA는 Editor 내보내기 시 원본/의존 바이트의 근거이며 런타임에서 Unity 객체 바이트의 무결성을 증명하는 샌드박스가 아니다. 런타임은 사전 연결된 typed 참조와 내보낸 owner/revision/fingerprint·lease 유효성을 검사한다.

effectSettings 각 행은 key/durationMs/maxConcurrent/space만 가진다. key는 effect-prefab entry에 정확히 한 번 대응한다. 다른 kind에 설정하거나 빠뜨리면 오류다. durationMs는 정수1~2000, maxConcurrent는 정수1~8, space는 panel-local 또는 anchor-local이다. 효과 두 역할의 동시 활성 lease 총수는 뷰당16개 이하이고 host가 이 한계를 강제한다. 숫자 상한을 테마 설정으로 확장할 수 없다.

# 사전 제작 UI와 슬롯

사용자 지시에 따라 모든 제품 시각 트리는 Play 전에 제작한다. v2 ui-template는 제작자 검증/원본 대응용 VisualTreeAsset이며 런타임이 CloneTree/Instantiate/new VisualElement/Add로 슬롯을 만들 권한이 아니다. UIDocument의 사전 제작 트리 안에서 이미 존재하는 테마별 장식 root를 준비/바인딩/표시 전환한다. 없는 root는 MissingPreparedDecorationSlot으로 실패하며 생성 fallback이 없다. 실행 중 Source Asset을 교체해 트리를 다시 만들지 않는다.

공통 호스트가 입력 표면/명령/안전 영역·상중하 경계와 자동화 행을 소유한다. tap-surface는 player-decoration 안, automation-row는 각 공통 행의 명시 장식 슬롯 안에서만 교체한다. T4에서 해당 슬롯도 UXML에 먼저 제작한다. host가 장식의 picking-mode=Ignore와 clipping을 강제하고 기존 명령 버튼/콜백/부모를 교체하지 않는다. 행에는 읽기 전용 contentId/이름/표시 값/가용 상태만 전달한다.

장식 UXML 허용 요소는 VisualElement/Label/Image뿐이다. Button/ScrollView/입력 컨트롤·IMGUIContainer·사용자 UXML 타입/Binding/이벤트/중첩 Template/Instance를 거부한다. USS는 장식 root인 .theme-decoration 아래로 한정하고 host/형제·전역 선택자나 외부 스타일 import를 거부한다. UXML/USS 참조 이미지는 모두 카탈로그 의존으로 명시한다. 실제 전체 노드/깊이·스타일 범위는 Editor에서 비 Scene 자원으로 검사하고 연결된 살아 있는 슬롯은 T4 준비에서 대조한다.

UXML 문서의 유일한 시각 root는 name=theme-decoration-root/class=theme-decoration인 VisualElement다. UXML/Style은 문서 메타데이터이며 Style은 루트 문서의 직접 자식으로만 허용하고 src는 명시한 StyleSheet 의존과 일치해야 한다. 요소 속성은 name/class/picking-mode 및 Label의 text/enable-rich-text=false만 허용한다. inline style/이벤트/Binding 속성은 첫 v2에서 거부하며 사전 제작 USS로 표현한다. Image의 정적 이미지는 USS의 검증된 의존을 사용하거나 아래 읽기 전용 명명 슬롯에 바인딩한다.

선택 바인딩 이름은 theme-action-label(Label), theme-action-icon(Image), theme-content-name/theme-owned-text/theme-price-text/theme-production-text/theme-reason-text(Label)다. 이름은 장식 root 내부에서만 조회하고 중복/타입 불일치는 ThemeBindingTypeMismatch다. 없는 선택 바인딩은 생성하지 않으며 공통 필수 정보는 호스트가 계속 표시한다. 장식은 player- 접두의 공통 호스트 이름을 사용하지 않는다. Label의 rich text는 host도 false로 강제한다. 원본 root 부재는 MissingThemeDecorationRoot, 이미 준비된 실제 슬롯 부재는 MissingPreparedDecorationSlot이다.

# Object/효과 허용 컴포넌트와 포트

prefab 내부 허용 컴포넌트는 Transform/SpriteRenderer/MeshFilter/MeshRenderer/ParticleSystem/ParticleSystemRenderer다. MonoBehaviour(프로젝트 스크립트 포함), Animator/Animation 이벤트, AudioSource/AudioListener/Camera, Collider/Rigidbody, UI 입력/UIDocument·UnityEvent 기반 명령/독립 coroutine/Scene 검색은 허용하지 않는다. host 어댑터는 prefab 바깥에서 주입한다. ParticleSystem은 playOnAwake=false, loop=false, stopAction=None, collision/trigger/sub-emitter를 사용하지 않는다. 자식 prefab/의존은 같은 검사와 합산 예산을 통과해야 한다.

실제 Object/효과 인스턴스도 사용자/제작자가 Play 전에 앵커/유한 풀에 배치한다. runtime Instantiate나 풀 자동 증설을 요구하지 않는다. generic host는 전달받은 비활성 인스턴스를 빌려 position/scale/tint·명시 Play/Stop을 적용하고 반환한다. 전달받은 Scene 앵커는 소유 root 밖으로 이동/파괴하지 않는다. Scene의 조사/배치는 사용자 담당이며 현재 Step의 작업이 아니다.

Step13의 계획된 순수 포트는 IPreparedThemeDecoration(유효성/owner/세대/해제), IThemeDecorationHost(이미 있는 슬롯의 준비/게시), IThemeEffectOutput(성공 토큰으로 재생 요청), IThemeEffectLease(취소/완료/해제)다. Contracts/Core는 Unity 객체를 받지 않고 Presentation 어댑터만 실제 타입을 다룬다. 테마에는 세션 명령/저장/타이머/Scene 검색 포트나 임의 delegate를 주입하지 않는다.

Step14-3의 공통 조정 계약에서 IThemeDecorationHost.Prepare는 검증된 테마/빌린 자원과 발급 generation을 받아 새 비게시 장식 lease를 반환한다. IPreparedThemeDecoration.IsPublished로 준비 상태를 대조한다. TryPublish의 expectedGeneration은 후보 발급 세대가 아니라 현재 게시된 세대이며, 실패/예외는 이전 물리 화면을 보존한다. 포트는 게시 중 로드/실패 가능 준비/외부 callback을 수행하지 않고 Dispose는 자기 장식/구독만 해제한다. 조정자가 소유한 자원 lease나 교체된 새 표현을 해제하지 않는다.

성공 입력은 실행 identity·뷰 세대·게시 revision·입력 sequence·action/contentId와 정확 획득/소비량의 읽기 전용 값만 가진다. 위치는 host가 계산한 유한 슬롯 내부 로컬 좌표이며 raw Scene 경로/게임 계산 함수가 아니다. 성공 토큰을 외부 재생 전에 소비한다. 준비/차단/실패/취소/정보 갱신에는 재생0, 중복·이전 세대/종료 후0, 표현 실패 후 게임 명령 재실행0이다.

공간별 표현 좌표는 host가 정규화해 제공한다. anchor-local은 사전 연결 anchor의 로컬 Rect/양의 축을, panel-local은 해당 panel의 top-left 원점 좌표를 사용한다. panel의 render Camera/viewport와 anchor 평면 연결은 테마 JSON이 아닌 제품 호스트 입력이다. 위치 변환은 표현 경계에서만 근사하며 게임 상태/수치를 바꾸지 않는다. 실제 입력/렌더 연결 및 사용자 실행 상태는 해당 Task를 따른다.

효과 수명은 주입된 단조 표현 시계의 실제 경과로 관리하고 Simulation/생산 진행을 바꾸지 않는다. 최대2000ms의 명시 deadline에서 중단/반환하며 OS 중단/초점 상실/disable/취소/Dispose는 즉시 해당 lease를 종료한다. 종료 알림은 정확히 한 번 소비하고 낡은 완료가 새 인스턴스를 중단하지 않게 generation/lease identity를 검사한다. 풀 초과는 PresentationEffectCapacityExceeded 진단으로 선택 효과만 생략하며 이미 게시한 게임 결과는 보존한다. 빌린 원본을 Destroy/ReleaseAsset하지 않는다.

# 예산

| 대상 | 확정 상한 |
|---|---|
| 테마 JSON | 65536 UTF-16 char / 262144 UTF-8 byte / container depth8 / 값 노드4096 / 역할14(v1=7) |
| v2 catalog descriptor | 131072 char / 524288 byte / depth12 / 값 노드16384 / entries64 |
| 의존 | entry당16 / 고유 전이 의존 전체256 / UI당 StyleSheet4 |
| 장식 UI | template당128노드 / 최대 깊이8 / UXML·개별 USS 각각65536 UTF-8 byte |
| 장식 prefab |128 GameObject / 깊이8 / 컴포넌트256 / renderer32 / material slot32 |
| 효과 | 역할당8동시·뷰 전체16 / 수명1~2000ms / ParticleSystem8개·총 maxParticles512 |
| 파일/패키지 | 기존 asset16MiB / 문서와 고유 Unity 의존 바이트 총64MiB / manifest262144 char·1MiB·depth8·nodes32768·entries4096 |

문자·바이트·깊이·노드는 각각 검사하며 경계 일치는 허용, 초과는 후보 전체 실패다. 참조 공유는 고유 source 바이트만 한 번 계산하되 활성 인스턴스/renderer/particle 한계를 우회하지 못한다. 이는 초기 안전 한계이며 Android 성능 성공/보안 격리 증거가 아니다.

# manifest v2와 혼합 버전

루트 packageSchema/scope/entries 및 scope editor-demo/product를 유지한다. v2 entry는 기존 kind/key/sourcePath/sourceSha256/payloadPath/payloadSha256에 documentSchema가 추가된 정확한7개 필드다. source/payload 상대 경로·중복·case 충돌·SHA·필수 profile/graph/configuration 계약은 유지한다. 문서별 실제 schema 필드와 documentSchema가 같아야 한다.

기존 theme-assets kind를 catalogSchema=2 descriptor에 사용한다. themeId/key/owner revision과 theme 문서가 대응해야 한다. v2 manifest는 v1/v2 테마를 섞을 수 있지만 v2 테마의 선언 자원에는 같은 themeId/revision의 v2 카탈로그가 필요하다. v1 패키지에 v2 theme/catalog가 들어오면 PresentationPackageVersionMismatch다. v1 manifest와 v1 카탈로그/역할 reader는 그대로 유지한다. 알려지지 않은 theme/package/catalog 버전은 UnsupportedThemeSchema/UnsupportedPresentationPackageSchema/UnsupportedThemeCatalogSchema다.

Step13의 실제 package2 공급에서는 descriptor entry의 key를 themeId, documentSchema를2로 고정한다. 각 고유 native source 파일은 같은 theme-assets kind의 `themeId/source-<guid>` key 및 documentSchema1의 불투명 바이트 provenance entry로 포함한다. 이1은 기존 native 바이트 경로이며 catalogSchema1 JSON을 신설한 것이 아니다. descriptor의 참조 SHA와 provenance payload SHA가 일치해야 하며 실제 payload 바이트 해시·16MiB/전체64MiB 예산도 검사한다. 같은 GUID의 Sprite/Texture2D subasset은 source를 한 번만 포함한다. 이 복사본은 `.bin`이며 원래 GUID의 `.meta`를 복제하지 않는다. 런타임 공급은 별도로 검증된 직접 Unity 참조를 사용한다.

descriptor만 전달하고 loader가 무시하는 성공은 금지한다. 실제 typed 카탈로그 공급/의존 검증이 모두 준비되어야 v2 후보를 반환한다. 패키지/테마 schema와 content/themeRevision은 별개이며 schema가 같아도 다른 owner/hash는 동일 후보로 취급하지 않는다.

# v1 보존·작성·내보내기와 실패

현재 v1 reader의 엄격한 필드/역할 거부를 바꾸지 않는다. 미수정 v1 문서는 원본 UTF-8 바이트를 그대로 저장하며, v1 편집 저장도 schema1과 기존 의미를 유지한다. 원문 바이트의 동일성과 편집 후 의미상 roundtrip은 구분한다. 알 수 없는/잘못된/미래 버전은 원본과 Current를 보존하고 읽기·적용/저장 덮어쓰기를 거부한다.

v2 작성은 명시적인 새 문서 작업이다. v1→v2 내보내기는 별도 대상에 명시 요청/검증된 후보로 수행하며 원본을 수정하지 않는다. themeRevision은 기존+1을 검사하고 Int32.MaxValue에서 ThemeRevisionExhausted로 실패한다. 기존 대상 덮어쓰기/낡은 파일 stamp/실행 중 Apply/취소/미지원 target schema는 원본·기존 대상/Current를 보존한다. 읽기 성공이나 UI 선택만으로 자동 저장/승격/라이브 교체하지 않는다.

입력 형식/JSON·문서 예산→버전→필드/식별자/역할→카탈로그·참조/소유·의존→Unity 실제 타입/구조/슬롯/예산→요청 세대/수명 순으로 실패를 판정한다. 공개 진단과 fixture 기대값은 Step13에 그대로 인계한다. 실패하면 후보만 정리하고 Current/원본/공유 자원/게임 root를 유지한다. 원본 검증은 준비, 게시, 해제와 구분하고 주 스레드 직렬 게시 중 실패 가능 로드/생성을 하지 않는다.

# 검증과 구현 인계

[설계 fixture](../../Tools/Validation/Fixtures/ThemeSchemaV2Cases.json)는 가상 참조/manifest 메타데이터와 독립 기대 진단이다. host 설계 모델 검사는 역할·버전/참조·예산·저장 의도 분기를 대조하며 실제 C# parser/Unity 타입 공급·파일 저장/게시가 아니다. raw JSON 문법 fixture는 Step13 strict codec 회귀용으로 남기고 모델 성공 개수에 섞지 않는다. 설치된 Unity DLL은 Mono.Cecil로 타입 메타데이터만 확인한다.

Step12의 설계 실행 근거는 당시 상태를 보존한다. Step13은 이 계약의 버전별 DTO/reader·실제 카탈로그/공급·작성/저장/명시 내보내기와 NUnit을 구현하고 사용자 확인을 받는다. Step14~15는 사전 제작 슬롯·풀/실제 어댑터와 사용자 연결 절차를 구현한다. Step11/T2는 후속 사용자 정상 확인으로 완료됐다.
