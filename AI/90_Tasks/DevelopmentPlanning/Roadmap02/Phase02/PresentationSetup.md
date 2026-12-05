# 작업 정보

Phase2 제품 표현 연결·확인 참조. 기존 정상 연결은 유지하며 새 Scene을 재현할 때만 사용자가 적용한다. AI는 Scene 내용/메타/빌드 목록을 조사하지 않았다.

# 작업 목적

분산된 연결 명세와 사용자 확인 방법을 하나의 안정된 문서에 보관한다.

# 작업 대상

기존 Bootstrap/Host/UIDocument와 사전 제작 UI·Object·효과·Camera/오디오 연결.

# 작업 전 상태

Step15-7과Step17에서 기존 제품 연결의 정상 동작을 사용자에게 확인받았다. 아래는 연결 명세이며 현재 Scene을 AI가 확인한 결과가 아니다.

# 조사 내용

상세 필드/역할/배치의 명세와 실제 연결을 구분한다. 원본/revision·상태의 현재 기준은 Completion.md와Evidence.json이다.

# 작업 내용

## 연결 명세

## 실제 조립 회귀

PlayerActualThemeCompositionTests는 기존 Editor panel/제품 도메인 fixture를 빌리되 별도의 실제 원본 복제본을 사전 슬롯으로 만들고 영구 제품 카탈로그를 읽는다. 합성 descriptor/임의 fileID/임시 봉인으로 제품 공급을 대체하지 않는다. 테스트만 일시 Prefab 복제와 anchor를 만들며 AI는 실행하지 않는다. audio port와 표시 clock은 주입해 실제 소리 출력/대기를 제외한다.

| 사례 | 개수 | 실제 단언 |
|---|---:|---|
| Warm/Cool/Off 비활성 준비→게시/단일 tap→700ms 반환 |3|준비 입력0/장식 숨김, 아이콘·오디오·UI/Object/입자 활성, Off 무요구, StopClear/해제|
| Warm/Cool 부족 구매→정확한1개 구매/콘텐츠 효과 |2|실패 효과0, 구매1회/잔액0·보유1, 구매 슬롯만 활성, 중복 Up0·추가 실패 재생0|
| Warm/Cool 슬롯 누락/게시 취소→fresh 재획득 |2|누락 진단, 취소 미디어/슬롯 정리, 같은 슬롯의 새 세대/정확한 단일 입력|
| Warm→Cool→Warm→Off 같은 사전 슬롯/원본·낡은 owner |1|late 명령0, UI 부모/인스턴스 및 공유 Sprite/material/원본 생존, old Dispose 무해|

기존24개 합성 조립/각 원본/수명 suite의 완료 근거는 보장 경계를 유지하며 재사용한다. 이번에는 runtime/공유 fixture가 바뀌지 않아 기존 suite를 형식적으로 전부 재실행하지 않는다.

## Step15-7 연결표: Host와 UIDocument

아래는 사용자가 다음 단계에서 적용할 명세다. 현재 Scene이 이미 이렇게 연결되어 있다는 뜻이 아니다. 이번15-6에서 Scene을 배치할 필요는 없다. Play를 정지한 상태에서 사용 중인 제품 Host/UIDocument/Bootstrap을 대상으로 한다.

| 위치/필드 | 설정 값 |
|---|---|
| UIDocument / Source Asset | Assets/MorakMorak/UI/PlayerGameplay.uxml |
| UIDocument / Panel Settings | 기존 정상 화면용 설정 유지, 화면 출력 사용(target texture를 새로 도입하지 않음) |
| Host / Bootstrap, Document | 해당 제품 Bootstrap과 위 UIDocument 연결 유지 |
| Host / 사용할 테마 | 연결 완료 후 Warm부터 선택. Cool/Off는 정지→선택→Play 방식 |
| 테마 리소스 연결 / 테마 정의(_themeDefinitions) | Size2: ThemeMediaV2/theme-0001.json, theme-0002.json |
| 에셋 카탈로그(_themeCatalogs) | Size0. v1 원본 파일은 보존하되 이번 v2 구성에 중복 공급하지 않음 |
| v2 에셋 카탈로그(_themeCatalogsV2) | Size2: ThemeMediaV2/warm-catalog-v2.asset, cool-catalog-v2.asset |
| 호스트 기본 Shader(_themeHostShaders) | Size2: URP/2D/Sprite-Unlit-Default, URP/Particles/Unlit의 실제 Shader asset |
| 테마 오디오 출력(_themeAudioSource) | 기존 제품 AudioSource. 활성/enabled, playOnAwake=false, 화면 효과 Prefab 밖에 둠 |

표의 ThemeMediaV2는 Assets/MorakMorak/Art/ThemeMediaV2/다. Shader asset은 Project의 Packages/com.unity.render-pipelines.universal/Shaders/2D/Sprite-Unlit-Default.shader 및 Shaders/Particles/ParticlesUnlit.shader다. 이름을 입력해 runtime Shader.Find로 보충하지 않는다. Host의 foldout 표시명은 현재 Editor 코드 기준이며 아래 직렬화 필드명도 함께 표기한다. Bootstrap 정책/게임 초기화/선택 UI를 새로 만들지 않는다.

## Step15-7 연결표: 사용자 native 사전 배치

Scene에서 ThemeStage(활성) 아래 DecorationAnchor(활성)와 EffectAnchor(활성)를 형제로 준비한다. 둘 다 local rotation0/scale1이며 서로 다른 소유 인스턴스 아래에 두지 않는다. prefab 원본은 Project에 유지하고 아래는 별도 Scene 인스턴스다.

| 부모 | 사전 인스턴스명 | Project 원본 | 초기 상태 |
|---|---|---|---|
| DecorationAnchor | WarmDecoration | Art/ThemePresentation/WarmDecoration.prefab |비활성|
| DecorationAnchor | CoolDecoration | Art/ThemePresentation/CoolDecoration.prefab |비활성|
| EffectAnchor | WarmTapEffect | Art/ThemePresentation/WarmSuccessEffect.prefab |비활성|
| EffectAnchor | WarmPurchaseEffect1 | 같은 Warm 효과 원본 |비활성|
| EffectAnchor | WarmPurchaseEffect2 | 같은 Warm 효과 원본 |비활성|
| EffectAnchor | WarmPurchaseEffect3 | 같은 Warm 효과 원본 |비활성|
| EffectAnchor | CoolTapEffect | Art/ThemePresentation/CoolSuccessEffect.prefab |비활성|
| EffectAnchor | CoolPurchaseEffect1 | 같은 Cool 효과 원본 |비활성|
| EffectAnchor | CoolPurchaseEffect2 | 같은 Cool 효과 원본 |비활성|
| EffectAnchor | CoolPurchaseEffect3 | 같은 Cool 효과 원본 |비활성|

Art 경로는 Assets/MorakMorak/Art/다. 모든 인스턴스는 표의 부모의 직접 자식이다. 원본을 활성화하거나 원본 Prefab 내용을 고쳐 배치를 맞추지 않는다. Object 인스턴스 local position(-0.75,0,0)/rotation0/scale(0.75,0.75,1), 효과 인스턴스 local position0/rotation0/scale1을 초기 배치 기준으로 사용한다. effect의 particle은 초기 정지/비어 있음이어야 하며 코드가 동적으로 추가하지 않는다.

## Step15-7 연결표: Presentation Bindings

Host → 사전 제작 장식·효과 연결 → 연결 설정(_presentationBindings)을 펼친다.

- Decoration Anchor(_decorationAnchor): 위 Scene DecorationAnchor.
- Ui(_ui) Size2: 아래2행. Role=tap-surface, Content Id=빈 문자열, Container Name=theme-tap-slot은 공통이다.

| Theme Id | Instance Name |
|---|---|
| theme-0001 | theme-tap-warm |
| theme-0002 | theme-tap-cool |

이 UI 이름들은15-2에서 이미 제품 UXML에 제작했다. Scene에서 새 UI 노드를 만들지 않는다. 따로 automation-row 장식 행을 추가하지 않는다.

Object Slots(_objects) Size2:

| Theme Id | Source Prefab(_sourcePrefab) | Instance(_instance) |
|---|---|---|
| theme-0001 | Project WarmDecoration.prefab | Scene WarmDecoration |
| theme-0002 | Project CoolDecoration.prefab | Scene CoolDecoration |

Effects(_effects) Size8: 모든 행 Key=success-effect, Space=anchor-local, Anchor=위 Scene EffectAnchor, Area Rect의 X=-1/Y=-0.5/Width=2/Height=1이다.

| Theme Id | Content Id | Source Prefab | Scene Instance |
|---|---|---|---|
| theme-0001 | 빈 값 | WarmSuccessEffect.prefab | WarmTapEffect |
| theme-0001 | automation-0001 | WarmSuccessEffect.prefab | WarmPurchaseEffect1 |
| theme-0001 | automation-0002 | WarmSuccessEffect.prefab | WarmPurchaseEffect2 |
| theme-0001 | automation-0003 | WarmSuccessEffect.prefab | WarmPurchaseEffect3 |
| theme-0002 | 빈 값 | CoolSuccessEffect.prefab | CoolTapEffect |
| theme-0002 | automation-0001 | CoolSuccessEffect.prefab | CoolPurchaseEffect1 |
| theme-0002 | automation-0002 | CoolSuccessEffect.prefab | CoolPurchaseEffect2 |
| theme-0002 | automation-0003 | CoolSuccessEffect.prefab | CoolPurchaseEffect3 |

Source Prefab은 Project asset, Instance는 Scene 객체다. 같은 인스턴스를 여러 행/테마에 중복 연결하지 않는다. tap의 Content Id에 tap 또는 null이라는 문자열을 넣지 않고 비운다. Panels(_panels)는 Size0이다. anchor-local이라 투영용 Panel 연결은 없지만 실제 화면을 렌더하는 Camera는 필요하다.

## Camera·가시성과 다음 단계 확인

실제 renderer/Camera는 다음 사용자 단계에서 설정한다. 기존 제품 화면용 Camera를 사용할 수 있으면 유지하고 native stage가 그 Camera의 culling 대상에 들어가도록 한다. 기준 portrait360×640에서 Camera orthographic size5, viewport(0,0,1,1), position(0,0,-10)/rotation0, ThemeStage position0·rotation0·scale1을 초기값으로 사용할 수 있다. 다른 이미 존재하는 화면/Camera 배치를 AI가 조사한 것은 아니므로 기존 Camera를 무조건 덮어쓰라는 뜻은 아니다. 필요 시 사용자가 stage와 Camera를 같은 기준으로 맞춘다.

native는 기본 Layer에서 UI 뒤에 렌더하고 배경을 어두운 색으로 둔다. 중앙 UI는 투명/반투명, 상·하단은 불투명이다. 표시영역에 맞는 실제 원근/renderer·레이어/Target Display·safe area·크기 변경 가시성은15-7에서 확인한다. anchor-local Area는 입력 위치를 중앙 world2×1 영역에 매핑하며 구매 효과도 중앙에 표시한다. Camera/UI의 자동 위치 정렬이나 손가락 위치 그대로의 panel 투영 기능은 없다.

15-7 확인은 Warm/Cool/Off의 실제 이미지·소리·테두리·native 장식/효과, 단일 탭/구매·스크롤, 유한 종료/동일 콘텐츠 재사용, retry 세대 증가/진행 유지·늦은 입력0, Host/UIDocument 재활성·초점/크기 변경·종료 정리를 포함한다. Host 메뉴 Log Player Input Snapshot의 Bound=True/Blocked=False와 PresentationGeneration≥1을 정상 기준으로 삼고 retry 뒤에는 세대 증가를 확인한다. 같은 콘텐츠 슬롯은1개여서700ms 안의 빠른 반복은 효과만 거절될 수 있으며 게임 지급은 한 번씩 처리되어야 한다. 실제 sound output·OS pointer/renderer 품질은 이번 코드 테스트가 대신하지 않는다.

## 사용자 적용·확인 방법

아래는 필요 시 재현용 절차다. 이미 확인한 현재 제품에 모두 다시 적용하라는 요청이 아니다.

## 1. Play를 정지하고 제품 오브젝트를 선택한다

현재 사용 중인 플레이 Scene에서 기존 PlayerGameplayHost가 붙은 오브젝트를 선택한다. Bootstrap/UIDocument는 기존 정상 제품 연결을 유지한다. AI는 Scene 이름/Hierarchy를 확인하지 않았으므로 기존 오브젝트 이름을 특정하지 않는다. 아래 변경은 Play 정지 상태에서 적용한다.

UIDocument의 Source Asset은 제품 PlayerGameplay.uxml이고 기존 화면용 Panel Settings를 사용한다. 별도 RenderTexture/Canvas나 runtime UI 생성은 추가하지 않는다. Host의 `테마 리소스 연결`에는15-6 표대로 v2 정의2개·typed 카탈로그2개·호스트 Shader2개·기존 AudioSource를 연결하고 v1 카탈로그 배열은 비운다. 기존 v1 원본 파일 자체는 삭제하지 않는다.

공급 원본이 그대로라면 준비 메뉴를 반복할 필요 없다. 원본 변경으로 봉인이 해제된 경우에는 아래 복구 절차에 따라 현재 원본을 기준으로 다시 준비한다. 원본 Prefab/material/JSON 값을 별도로 손으로 검사하거나 수정할 필요도 없다.

## 2. native 사전 인스턴스10개를 배치한다

Scene에 아래 계층을 준비한다. 기존에 같은 용도로 연결한 객체가 있다면 목표 계층에 해당하는지 사용자가 판단해 재사용하며 불필요한 중복을 만들지 않는다. 이름/부모/원본/초기 transform 값은15-6의 native 배치 표를 따른다.

```text
ThemeStage (활성)
├─ DecorationAnchor (활성)
│  ├─ WarmDecoration (비활성)
│  └─ CoolDecoration (비활성)
└─ EffectAnchor (활성)
   ├─ WarmTapEffect (비활성)
   ├─ WarmPurchaseEffect1 (비활성)
   ├─ WarmPurchaseEffect2 (비활성)
   ├─ WarmPurchaseEffect3 (비활성)
   ├─ CoolTapEffect (비활성)
   ├─ CoolPurchaseEffect1 (비활성)
   ├─ CoolPurchaseEffect2 (비활성)
   └─ CoolPurchaseEffect3 (비활성)
```

Project의 Art/ThemePresentation/WarmDecoration.prefab와 CoolDecoration.prefab를 DecorationAnchor 아래로 드래그한다. WarmSuccessEffect.prefab는 EffectAnchor 아래4개, CoolSuccessEffect.prefab도4개를 만들고 위 이름을 붙인다. 같은 효과 원본의 Scene 인스턴스를 복제할 수 있다. 모든 소유 인스턴스는 해당 anchor의 직접 자식이며 시작 상태는 비활성이다. Stage/anchor 자체는 활성 상태로 유지한다.

Project 원본 Prefab을 열어 활성화/수정하지 않는다. 위치/크기 조정은 Scene 인스턴스의 override로 수행한다. 원본에 게임 스크립트나 타이머를 추가하지 않는다. 배치 시 particle 미리보기를 사용했다면 Play 시작 전에 정지/비활성 상태로 둔다.

## 3. Host의 연결 배열을 채운다

`사전 제작 장식·효과 연결 → 연결 설정`을 펼친다.15-6의 Presentation Bindings 표를 그대로 적용한다.

- Decoration Anchor에는 Scene의 DecorationAnchor를 드래그한다.
- Ui Size2는 UXML 이름 문자열을 입력한다. Container Name은 theme-tap-slot, Instance Name은 theme-tap-warm/theme-tap-cool이다. Ui 행에는 Scene 오브젝트를 드래그하지 않는다. UI는 이미 UXML에 제작되어 있다.
- Objects Size2의 Source Prefab에는 Project의 원본, Instance에는 위 Scene 인스턴스를 연결한다.
- Effects Size8은 tap1+automation-0001/0002/0003 구매3개를 두 테마에 연결한다. Source Prefab과 Instance를 구분하고 매 행 다른 Scene 인스턴스를 연결한다.
- Effects의 Anchor는 모두 Scene EffectAnchor, Key/Space/Area는15-6 표를 따른다. tap Content Id는 빈 값이며 tap/null 같은 문자열을 입력하지 않는다.
- Panels는 Size0이다. 이 공급은 anchor-local이며 panel-local 투영 연결을 추가하지 않는다.

선택된 테마가 선언한 역할의 슬롯이 빠지면 Host는 바인딩을 거절한다. 누락을 코드 생성으로 보충하지 않는다.

## 4. Camera를 중앙 native 표시 영역에 맞추고 Scene을 저장한다

기존 화면용 Camera가 native stage를 함께 그리도록 한다. layer/culling·출력 Display가 stage와 Game View에 맞아야 한다. 현재 Camera/renderer 설정을 AI가 조사한 것은 아니다.

15-6의 기준 배치(Camera 직교 size5, viewport 전체, Camera(0,0,-10)/rotation0, Stage 원점)를 출발점으로 사용할 수 있다. 기존 Scene에 다른 출력이 있다면 Camera를 무조건 덮어쓰지 말고 stage와 Camera의 상대 정렬을 맞춘다. UI 상·하단은 불투명하므로 native 장식/효과가 중앙 탭의 투명/반투명 영역 안에 보이게 배치한다. 기준360×640에서 먼저 확인하고 이후 Game View 크기도 바꿔 본다.

AudioSource는 기존 정상 테마 음성 출력을 재사용하며 활성/enabled·playOnAwake=false를 유지한다. Scene과 Host 연결을 저장한다. 아직 Play하지 않은 상태의 native 인스턴스는 비활성이다.

## 5. Warm부터 실제 동작을 확인한다

연결 완료 후 Host의 사용할 테마에서 Warm을 선택하고 Play한다. Host 컴포넌트 메뉴의 `Log Player Input Snapshot`을 실행한다. 정상 시작은 Bound=True, Blocked=False, PresentationGeneration이1 이상이다. Bound=False이면 같은 줄의 Error 원문을 전달한다. 처음부터 화면이 연결되지 않은 상태를 정상으로 판정하지 않는다.

아래 M1~M7을 확인한다. 일반 수치 계산은 기존 테스트 근거를 재사용하고 이번 확인은 실제 표시/입력·Scene 수명에 집중한다.

| 번호 | 사용자 동작 | 정상 기준 |
|---|---|---|
| M1 Warm 시작 | Warm으로 Play 후 화면/소리 확인 | Warm 테두리/표식·기존 아이콘과 별 Object 장식이 중앙에 표시. Cool 장식은 숨김. 탭 시 기존 Warm 소리와 별 burst가 보임. |
| M2 tap·유한 종료·재사용 | 탭1회→1초 이상 기다림→다시 탭. 그 뒤 짧은 연속 탭 | 한 번의 탭에 한 번의 게임 지급/피드백. burst가 남지 않고 다음 탭에서 재사용. 같은 슬롯이 바쁜 동안 효과 일부가 생략될 수 있으나 입력이 중복 지급되거나 영구 차단되지 않음. |
| M3 구매·스크롤 | 정상 플레이로 가격을 확보한 뒤 자동화1/2/3을 구매. 하단 스크롤/드래그 | 클릭당 보유1개 증가, 해당 콘텐츠의 효과가 중앙 표시 영역에 나타남. 구매 효과는 tap용 클릭음을 추가하지 않는 것이 설계다. 스크롤/드래그가 탭/구매로 처리되지 않음. 자동생산 중에는 잔액이 계속 증가할 수 있음. |
| M4 명시 retry | Play 중 Host 메뉴 Retry Player Presentation, 다음 프레임 Snapshot, 새 tap | Bound=True/Blocked=False, 세대 증가. 보유/진행이 초기화되지 않음(정상 생산 증가는 가능). 이전 피드백이 새 세대에 남지 않고 새 tap은 한 번만 지급. |
| M5 Host/문서 재연결 | Host 비활성→활성, 이어 UIDocument 비활성→활성. 새 tap | 화면/장식이 다시 연결되고 꺼진 동안의 늦은 지급/재생이 없음. Snapshot 정상/새 세대, 새 입력 정상. |
| M6 크기·초점·차단 | 누른 채 Game View 크기를 바꾸거나 다른 창으로 초점 이동 후 복귀해 뗌. 사용 중인 modal이 있으면 차단/해제 | 예전 입력이 뒤늦게 지급/재생되지 않고 새 tap은 정상. 크기를 바꿔도 native가 중앙에서 보이고 입력/정보를 가리지 않음. modal 미사용이면 해당 부분은 비해당으로 보고. |
| M7 Cool/Off·반복 종료 | Play 정지→Cool 선택→Play에서 M1~M3의 해당 테마 표시/입력 확인. 정지→Off→Play. 정지→Warm 재시작 | Cool 메달/청색 장식과 Cool 소리/효과. Off에서는 테마 이미지/소리/UI/Object/효과가 숨겨지고 공통 UI·게임 입력 정상. Off에서 배열을 지우거나 anchor를 새로 채울 필요 없음. Warm 재시작 때 원본/사전 슬롯이 다시 사용되고 효과 잔류/누락/중복 입력 없음. |

0.5초 particle과 최대700ms lease는 사람이 프레임 단위로 재측정할 필요 없다. 이미 고정 시간 테스트로 검증했고 여기서는 짧게 보인 뒤 종료/재사용되는지 확인한다. 효과는 입력 영역 내부 정규화 위치를 중앙 world 영역으로 매핑하며 손가락/구매 버튼 바로 위에 정확히 붙는 panel projection을 요구하지 않는다.

## 원본 변경으로 봉인이 해제된 경우

사용자 Play 진입에서 UnvalidatedUnityThemeCatalog가 보고되었다. 정적 대조 결과 WarmDecoration.prefab의 현재 SHA256이 warm-catalog-v2.json의 scene-object hash와 달랐고 Warm typed catalog의 검증 지문/배열은 비어 있었다. Cool 봉인은 남아 있다. 실제 원본 변경을 감지해 기존 검증이 무효화된 경로와 일치한다. Warm source는 여전히 비활성/중립 root이며 SpriteRenderer 직렬화 필드가 추가된 상태지만 변경 경위/의도를 Scene 조사 없이 단정하지 않는다.

Play 정지 → MorakMorak → Presentation → Prepare Prototype v2 Supply 실행 → 기존 성공 로그 확인 → 다시 Play 후 Log Player Input Snapshot을 남긴다. 이번 재실행은 원본이 바뀌었으므로 필요한 갱신이며 검증 생략/수동 지문 수정은 하지 않는다. catalog의 미저장 수정 때문에 메뉴가 중단되면 그 catalog 변경을 저장하거나 되돌린 후 실행하고 오류가 다르면 원문을 전달한다. Scene 배열을 다시 만들거나 기존 테스트 전체를 반복할 필요는 없다. 이후 사용자가 Step15-7 실제 동작 전항목 정상을 보고해 이전 Play 오류가 해소된 것으로 기록한다. 별도 재봉인 로그/단계별 Snapshot 값은 제공되지 않았다.

## 문제 발생 시 전달할 정보

Bound=False이면 Snapshot의 Error와 관련 Console 오류 원문, 선택 테마와 실패한 M번호를 전달한다. Bound=True인데 native가 안 보이거나 분홍색이면 실패한 테마/표현(UI 테두리·아이콘·Object·effect 중 무엇인지)과 실제 화면 상태를 알려준다. UI가 가리거나 Camera/layer/renderer가 맞지 않는지의 사용자 확인과 코드·원본 검토를 구분해 후속으로 처리한다. source JSON/봉인 지문을 임의로 바꿔 우회하지 않는다.

# 영향 범위

문서 통합만 수행했다. 원본 자산·Scene·코드 변경 없음.

# 검증 내용

필드/경로·역할·초기 상태는 원래 명세에서 보존했다. 실제 native import/렌더/음성은 사용자 결과를 근거로 유지한다.

# 검증 결과

기존 사용자 정상 보고를 유지한다. 정적 hash를 Scene 연결/기기 렌더 성공으로 확대하지 않는다.

# 후속 작업

필요한 Phase3 연결/기기 확인에서 참조한다. 현재 추가 Scene 작업은 없다.

# 관련 문서

- [완료·인계](Completion.md)
- [요약 근거](Evidence.json)

# 관련 작업 기록

현재 공개 기록은 위 두 문서에 누적하며 원래 단계별 기록은 로컬 보관한다.

# 작성 완료 기준

원본/인스턴스·정적/사용자 작업을 구분하고 재현 가능한 연결값을 보존한다.
