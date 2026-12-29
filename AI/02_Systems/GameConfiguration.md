# 시스템 개요

## 시스템명

GameConfiguration

## 목적

파생 게임의 동작 정의를 검증하여 공통 로직에 읽기 전용 구성으로 공급한다. Phase 2 Step 2~6에서 구성 값/판정·후보/적용·JSON/구성 파일 경계를 작성했다. 전체 콘텐츠/테마 로더·GameSession의 상태/기록 게시·진행 저장 완료를 뜻하지 않는다.

# 시스템 책임

- 콘텐츠·밸런스·기능 체크값·테마 선택 키의 원본을 검증하고 구성 revision과 오류를 반환한다.
- 표현 에셋 원본과 게임 동작 데이터를 분리하며 유효하지 않은 정의를 활성 구성으로 노출하지 않는다.

# 시작 조건

정의 로더가 파생 게임의 DefinitionBundle을 전달하거나 새 구성 후보의 검증을 요청할 때.

# 종료 조건

유효한 GameDefinitionSnapshot 또는 구조화된 구성 오류를 반환했을 때.

# 관리 대상

콘텐츠·밸런스 정의의 값 스냅샷, 구성 revision과 검증 진단. 실행 중 재화·구매 내역은 관리하지 않는다.

# 입력

Infrastructure의 정의 로더에서 받은 파생 게임·콘텐츠·밸런스·기능 선택 정의. 최소 필드·읽기 쉬운 ID·중복·타입 참조 검증은 [식별자 정책](../00_Project/IDENTIFIER_POLICY.md)을 따른다. Phase 2의 기능 구성 원본은 아래 JSON 계약을 사용하고, 전체 콘텐츠·테마 에셋 작성 도구는 Phase 3에서 확장한다.

## 기능 구성 원본과 변환 경계

### Roadmap 02 첫 프로토타입 콘텐츠 정의

이 절은 Step 2~5에서 결정한 프로토타입 정의/기본값의 설명이다. Step 6부터 변경 가능한 값의 단일 편집 원본은 [PrototypePolicy.json](../../Assets/MorakMorak/Policies/PrototypePolicy.json)이며 아래 표는 그 기본 프로필을 설명한다. 별도 prototypePolicySchema 1의 실제 정책 입력이고 제품 구성/실행 공급이나 기존 definitionSchema 확장이 아니다. 불변 값/검증·읽기 코드를 준비했으며 실제 게임 조립·제작자 수치 UI는 Phase 2에서 연결한다. 기존 editor-demo의 구성/빈 contents·생성 패키지는 보존한다.

| contentId | 표시 이름 | 종류 | 소비/생산 자원 참조 | 초기 가격 | 개체당 회당 생산량 | Period(정확한 초) | 초기 보유 수량 |
|---|---|---|---|---|---|---|---|
| resource-0001 | 자원 | resource | 해당 없음 | 해당 없음 | 해당 없음 | 해당 없음 | 0 |
| automation-0001 | 자동화 1 | automation | resource-0001 | 10 | 1 | 1 | 0 |
| automation-0002 | 자동화 2 | automation | resource-0001 | 100 | 10 | 2 | 0 |
| automation-0003 | 자동화 3 | automation | resource-0001 | 1000 | 100 | 5 | 0 |

- 자동화는 정확히 3종이다. 숫자 셀은 정확한 정수값(분모 1)이며 가격은 해당 종류의 **첫 1개 구매 가격**이다. 단위 시간당 1개 생산율은 각각 1, 5, 20이다. 회당 생산량과 초당 환산량을 혼동하지 않는다. 수량은 비음수 정수이고 모든 자동화는 초기 0개이다.
- 표의 가격/생산량/Period는 첫 프로토타입의 **변경 가능한 기본 설정값**이다. 자동화 종류별 초기 가격을 코드 상수나 ID별 분기에 고정하지 않고 제작자용 콘텐츠/밸런스 데이터에서 읽는다. 종류별 가격 증가 배율 등 조정 매개변수도 아래 가격 설정과 같은 경계에 둔다. 기본값 변경을 위해 C# 수정·재컴파일을 요구하지 않는다.
- 제작자가 Unity의 콘텐츠/밸런스 편집 UI에서 종류별 이름이 붙은 가격·생산량·주기 필드를 수정하고 검증/저장할 수 있도록 한다. 원본 형식·버전/공급·검증은 Step 6, 해당 편집 UI와 실제 소비 연결은 Phase 2 구현 계획에 포함한다. 현재 제작자 창이 이 수치 편집을 이미 지원한다는 뜻은 아니다. 편집 UI와 런타임은 동일한 검증/설정 원본을 사용하며 코드/JSON 양쪽에 같은 값을 수동 관리하지 않는다.
- 값 변경 후에는 새 설정에서 가격 조회·구매 비교/차감·표시·생산 계산이 일치해야 한다. 잘못된 값은 기존 유효 설정을 보존하고 진단한다. 기존 초기화 전 Apply·동작 변경의 contentRevision/호환 계약을 유지하며 실행 중 즉시 변경 기능은 추가하지 않는다. 아래 성장 시간선과 고정 기대값은 표의 기본 설정 전용 수용 사례이다. 다른 설정에 같은 가격/성장 시간을 강제하지 않으며 밸런스 기준을 변경하면 해당 기대값도 별도 재계산한다.
- 모든 종류는 새 게임부터 목록에 노출하며 조건부 해금·업적·구매 한도·강화/보너스는 이번 프로토타입에 적용하지 않는다. 노출은 실행 허용이 아니다. 단건 구매에는 실제 Resource/AutomaticProduction/AutomationPurchase와 해당 항목이 사용 가능하고, 최신 요청/세션이 유효하며, 정확한 잔액이 그 시점 가격 이상이어야 한다. 반복 가격/인덱스와 상세 실패 우선순위는 AutomationPurchase의 단건 정책을 따른다.
- `resource-0001`은 탭 획득·모든 구매 차감·자동 생산 지급의 동일 대상이다. 유효 탭당 초기 1과 초기 잔액 0은 기존 Resource/TapResource 계약을 유지한다. 표시 이름은 테마가 덮어쓸 수 있는 중립 기본 문구이며 ID/밸런스는 테마에 속하지 않는다.
- 위 ID는 첫 프로토타입 **정의 내부의 정식 contentId**로 지정한다. 등록된 resource/automation 카테고리를 쓰고 각 카테고리의 이 정의 내 신규 번호를 0001부터 순차 배정했다. 해당 정의의 제품 콘텐츠/삭제 이력은 아직 없으며 기존 예시/오류 fixture의 ID를 제품 발급 이력으로 취급하지 않는다. 이 절은 전역 gameId/themeId·제품 registry 발급이 아니다. Phase 2의 실제 제품 소유 gameId 발급 시 기존 배포/삭제 이력·충돌을 먼저 대조하며 같은 ID의 다른 의미로 재사용하지 않는다. 예시 game-0001/0002를 제품 소유자로 묵시 승격하지 않는다.
- 정의 내 유일 ID는 자원 1개+자동화 3개이다. 최소 식별자 계약으로 표현할 참조 관계는 아래와 같다. 이 JSON 조각은 전체 제품 구성/새 schema가 아니며 가격/생산/Period 필드를 기존 contents에 넣지 않는다.

```json
[
  {"id":"resource-0001","references":[]},
  {"id":"automation-0001","references":[{"id":"resource-0001","expectedKind":"resource"}]},
  {"id":"automation-0002","references":[{"id":"resource-0001","expectedKind":"resource"}]},
  {"id":"automation-0003","references":[{"id":"resource-0001","expectedKind":"resource"}]}
]
```

### 관찰 목표와 Step 3~4의 인수 조건

유효 탭을 0.5초마다 1회(첫 탭 t=0.5초), 각 종류 첫 1개만 구매하며 구매 조작은 추가 Simulation 시간을 소비하지 않는 **계산상 기준 경로**를 사용한다. 모든 기능이 실제 허용되고 효과·정지·백그라운드·오프라인이 없는 새 게임이 사전조건이다. 관찰 구간은 t=0~180초이다. 이는 입력 속도 제한이나 플레이어 성능 측정값이 아니다.

| 관찰 목표 | 수학적 기준/수용 범위 | 후속 대조 |
|---|---|---|
| 첫 구매 가능 | 9탭 잔액 9는 부족, 10탭 잔액 10으로 첫 종류 1개. 기준 t=5초 | Step 3 정확 비교/차감 |
| 최초 생산 관찰 | 첫 구매 후 1 Period 이내에 첫 지급을 관찰하는 목표. 첫 구매 후 진행 0·즉시 지급 없음이라는 시나리오에서는 t=6초 첫 지급 | Step 4에서 개체별 진행 0·즉시 지급 없음으로 채택 |
| 두 번째 종류 첫 구매 | t=40초 이내. 아래 기준 생산 시작 가정에서 t=38.5초 | Step 4 시간선 대조 완료·Phase 2 실제 전이 대기 |
| 세 번째 종류 첫 구매 | t=180초 이내. 같은 가정에서 t=164.5초, 구매 후 잔액 8 | Step 4 시간선 대조 완료·Phase 2 실제 전이 대기 |
| 반복 구매의 초기 접근성 | 첫 종류의 두 번째 단건 가격은 10 초과·20 이하를 성장 목표로 둔다. 최초 구매 후 같은 탭+생산 가정에서 7초 이내에 잔액 21을 만들 수 있음 | Step 3에서 기본 배율 6/5·다음 가격 12로 충족. 사용자 설정 변경 시 재계산 |
| 복수 보유의 증가 관찰 | 첫 종류 2개·진행 0·추가 구매 없는 고정 상태에서 1초당 총 2 지급이라는 집계 목표 | Step 4 개체별 주기/동일 진행 수량 합산으로 채택 |

Step 4에서 [AutomaticProduction](../03_Features/AutomaticProduction.md)의 개체별 독립 주기·구매 시 진행 0/즉시 지급 없음·기존 진행 보존·무소유 시간 제외 정책을 확정했다. Step 2의 성장 계산 가정을 채택했으므로 첫 종류별 1개씩 구매하는 기준 경로와 잔액은 유지된다. 진행값이 다른 동종 개체는 분리하고 같은 진행만 수량으로 묶는다. Off/정지/OS 중단과 실패 보존도 해당 Feature를 따른다. 반복 가격은 이 첫 종류 1개씩 경로의 계산에 사용하지 않는다. 이후 정책/밸런스를 바꾸면 기대값도 재계산한다.

첫 종류 1개만 보유하고 구매 후 10초간 추가 탭/구매 없이 관찰하면 10회·자원 10, 남은 진행 0을 기대한다. 같은 조건에서 2/3번째 종류를 각각 단독 1개 보유하면 10초간 5회·50, 2회·200이다. 실제 초기 콘텐츠는 위 정수 표만 사용한다. 분수 가격/Period·대규모 잔액·수치 한계 사례는 정책 검증 fixture/후속 수용 사례이며 새 콘텐츠 종류가 아니다.

정확 산술·고정 시나리오와 선택 근거는 [Step 2 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase01/20261130_11_Step02Content.md)에 연결한다. 현재 단계는 재미·터치·화면·Android 성능의 실행 검증 완료가 아니다.

생산 시작/동종 집계는 위 Feature의 공통 정책이며 첫 프로토타입에서 개별/공유 주기를 선택하는 임의 flag를 추가하지 않는다. 종류별 생산량/Period는 기존 요구대로 데이터에서 편집한다. 진행 그룹 표현/파서·교차 조건은 Step 6/Phase 2, 영속 진행 schema/호환은 Roadmap 03에 인계한다.

### 종류별 가격 설정

가격식/인덱스·정확 비교/실패 규칙의 원본은 [AutomationPurchase](../03_Features/AutomationPurchase.md)이다. 아래는 변경 가능한 **기본 프로필**이며 기존 콘텐츠 표의 초기 가격을 basePrice로 사용한다.

| 자동화 contentId | growthRatio 기본값 |
|---|---|
| automation-0001 | 6/5 |
| automation-0002 | 6/5 |
| automation-0003 | 6/5 |

- 제작자 편집 필드는 종류별 `초기 가격(basePrice)`·`가격 증가 배율(growthRatio)`이다. 둘 다 정확 수치로 저장/표시하고, 배율은 1 초과를 검증한다. 입력은 1.2 같은 십진값이나 6/5 같은 분수도 지원한다. 종류별 값을 독립적으로 변경할 수 있고 전역 1.2 상수나 contentId별 코드 분기를 두지 않는다.
- 새 정의를 작성할 때 기본 프로필로 필드를 채울 수 있으나 저장/읽기 입력의 필수값 누락을 무음 기본값으로 보정하지 않는다. basePrice/growthRatio 변경은 동작 변경이므로 기존 contentRevision/호환 검토와 초기화 전 Apply 계약을 따른다. 테마 변경으로 가격을 바꾸지 않는다.
- 기본 배율의 첫 세 구매가(n=0/1/2)는 첫 종류 (10, 12, 14), 두 번째 (100, 120, 144), 세 번째 (1000, 1200, 1440)이다. 첫 종류 n=3은 17이다. 기본 관찰 목표의 두 번째 단건 가격 (10,20]를 만족한다.
- 대체 설정의 구매가는 basePrice=25·growthRatio=3/2에서 25, 37, 56이며 basePrice=3/2·growthRatio=5/4에서 1, 1, 2이다. [자동화 구매](../03_Features/AutomationPurchase.md)
- Step 6의 정책 파일/불변 값·검증기와 Phase 2의 Unity 제작자 편집·실제 구매/조회/표시가 같은 설정을 소비하도록 인계한다. 기존 definitionSchema 1 contents/테마 schema/제품 지원은 변경하지 않는다.

### Step 6 실제 정책 입력/버전·검증·공급 경계

- 실제 원본은 `Assets/MorakMorak/Policies/PrototypePolicy.json` 한 곳이다. prototypePolicySchema 1·policyRevision 1·scope=`prototype-definition`이며 별도 gameId/themeId·제품 지원 발급이 아니다. root는 정확히 prototypePolicySchema/policyRevision/scope/resource/automations/input/layout이다. 기존 definitionSchema/saveSchema·테마/manifest에는 새 필드를 추가하지 않는다.
- schema/revision은 1~Int32.MaxValue의 JSON 정수 토큰이다. 수치 값은 모두 **문자열**로 정확 파싱한다. 금액/배율/Period는 기존 유리수 문법을 재사용하고 수량/레이아웃 최소 크기는 정수 조건을 추가한다. 가격/생산/Period·이동 한계/표시 시간·높이/비율은 양수, growthRatio>1, 초기 자원 0·탭당 1을 지킨다. 자동화 초기 수량은 비음수 정수이며 실제 기본값은 모두 0이다.
- resource는 id/displayName/initialAmount/tapAmount, automation은 id/displayName/resourceId/basePrice/growthRatio/production/periodSeconds/initialCount를 가진다. 정의 내 중복 ID·타입이 다른 참조·정의에 없는 자원 참조·미정/누락 필드·0주기·분수 수량·수치 예산 초과를 진단한다. 공백만인 이름·NUL·줄바꿈을 거부하고 최대 128 UTF-16 단위이다.
- input의 trigger/pointerMode/holdMode는 PointerUp/FirstUntilAllReleased/NoRepeat, cancelOnExit/cancelOnLayoutChange는 bool true로 고정한다. 조정 수치는 maximumMovement/successSeconds/amountLabelSeconds이며 초 단위 피드백 시간은 최대 5이다. layout은 minimumWidth/minimumHeight/topMinimum/centerMinimum/bottomMinimum/rowMinimum/touchMinimum과 topWeight/centerWeight/bottomWeight이다. 최소 높이 합=minimumHeight, 가중치 합=1, 버튼이 들어갈 최소 폭/중앙/하단/행>=touchMinimum을 검증한다.
- 정책별 안전 한계는 PrototypePolicyLimits가 소유한다. 문자/값 그래프 문자열 합 262,144·깊이 8·값 노드 4,096·자동화 정의 1~64개·레이아웃 최소 크기/이동 한계 최대 16,384 논리 단위이다. 기존 수치 한계와 **정의 전체의 공유 1,024회 예산**도 유지한다. 이 한계는 초기 보호 범위이고 Android 성능 보증이나 플레이어 구매 수량 상한이 아니다.
- Infrastructure의 PrototypePolicyJsonCodec은 기존 StrictJson을 재사용하고, PrototypePolicyFileReader는 주입된 IConfigurationStore의 읽기만 사용한다. ConfigurationFileStore가 루트/상대 경로·엄격 UTF-8/기존 최대 4 MiB 파일 읽기 경계를 소유하고 정책 codec이 별도의 문자/깊이 한계를 적용한다. 새로운 무제한 파일 로더/복제 JSON 파서를 만들지 않는다. 이 어댑터는 쓰기/Apply를 하지 않는다.
- Core의 PrototypePolicyValidator는 FeatureCatalog/IdentifierPolicy·NumericPolicy와 공통 DefinitionValueBudget을 사용해 읽기 전용 PrototypePolicySnapshot 후보 또는 경로/대상을 포함한 FeatureDiagnostic을 반환한다. 순수 입력은 경로/Unity/파일을 읽지 않는다. 실패에는 부분 후보가 없고 원본/기존 정책을 수정하지 않는다. 컬렉션을 복사해 호출자가 원본을 바꿔도 후보가 변하지 않는다. DTO 생성 자체는 유효/실행 허가가 아니다.
- PrototypePolicyMath는 공유 NumericBudget을 받는 정확 가격과 단일 진행 그룹의 생산 **투영 계산**만 제공한다. 기존 Power/TimePolicy.AdvanceCycle을 재사용하고 Phase 2가 같은 함수를 사용하도록 인계한다. 지갑/구매·생산 명령/입력 인식기/사실 게시·Off 라우팅·영수증·저장·제품 지원 등록은 구현하지 않는다.
- policyRevision은 정책 내용 변경 시 증가시키고, 실제 게임 정의에 결합할 때 contentRevision/구성 identity에도 동작 변경을 반영해야 한다. Phase 2는 유효 구성의 contents와 정책 ID/자원 참조를 결합 대조하고 동일 게임/정책 출처를 게시해야 한다. 현재 독립 validator의 성공만으로 이 결합/호환·실행을 승인하지 않는다. 런타임은 주입된 정책 데이터/포트로 공급받으며 AI 경로를 읽지 않는다. editor-demo 패키지에 이 원본을 임의 추가하지 않는다.
- v1만 읽는다. 미지원 schema는 원본 보존/거부이고 무음 이전/기본값 채움·재저장을 하지 않는다. 실제 제작자 편집/저장·배포 묶음/게임 소유 발급은 Phase 2의 별도 작업이다. 테스트/호스트 오류 fixture는 임시 사본에만 만들며 제품 원본에 등록하지 않는다.
- 고정 회귀 입력은 Tools/Validation/Fixtures/PrototypePolicyDefinition.json에 테스트 전용으로 분리한다. 실제 정책 공급 검사는 편집된 실제 값을 읽고, 고정 산술 기대값은 회귀 fixture에만 적용한다. 이 fixture는 두 번째 제품 원본/공급이 아니며 런타임/제작자 편집에 사용하지 않는다.

코드/검증의 작성 상태와 Unity 실행 대기는 [Step 6 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase01/20261130_15_Step06PolicyValidation.md)을 따른다.

### 기존 기능 구성 JSON 계약

- 기능 구성의 제작자 원본은 UTF-8 JSON의 기존 `definitionSchema: 1` 객체이다. 필수 필드는 `definitionSchema`, `gameId`, `contentRevision`, `themeId`, `featureFlags`, `contents`이며 기존 이름·타입·의미를 유지한다. `featureFlags` 항목은 `id`와 bool `requested`이다. 부분 목록 허용과 기반 고정값은 [FeatureConfiguration](../03_Features/FeatureConfiguration.md)을 따른다.
- Phase 2는 새 제품 콘텐츠·게임·테마를 발급하지 않는다. themeId는 기존 ID 검증만 수행하며 샘플 테마 ID의 존재를 실제 테마 지원으로 표시하지 않는다. 빈 contents도 ID 계약상 허용하며 실제 플레이 가능한 정의를 뜻하지 않는다.
- 중복 JSON 키·필수 필드/타입 오류·미등록 ID·중복 ID·잘못된 참조·지원하지 않는 schema를 거부한다. v1에 정의되지 않은 속성은 `UnknownConfigurationField`로 거부하여 읽기/재저장 시 손실을 방지한다. 기존 IdentifierPolicy는 최소 구조 검사이므로 제품 로더의 엄격 파싱과 기반 Off 검사 성공까지 보증하지 않는다.
- 기존 schema 1 최소 계약을 바꾸지 않고 상위 기능 구성 검증을 추가한다. 새 직렬화 필드가 필요하면 버전/읽기/이전 계약을 먼저 정한다. Phase 2에서 schema 1 파일을 무음 확장하거나 기존 389개 정책 테스트의 기대값을 바꾸지 않는다.
- 파일 선택·읽기/쓰기·JSON 구문/타입 변환은 Infrastructure의 정의 입출력 경계가 담당한다. Core는 경로·Unity 객체 없이 분리된 값만 받는다. Editor는 이 입출력 경계와 순수 검증을 사용하고 별도 파서/판정 원본을 만들지 않는다.
- 저장은 명시적 동작이며 JSON 전체 검증 후 같은 디렉터리의 임시 파일에 쓰고 다시 읽어 검증한 다음 원자 교체한다. 실패 시 이전 대상 파일을 유지하고 오류를 반환한다. 파일이 없으면 명시적 새 파일 생성만 허용하며 기존 파일 덮어쓰기를 생성 성공으로 대체하지 않는다. 외부 변경/쓰기 충돌도 거부한다. 이 동작은 제작자 구성 파일에 한정하며 기기의 진행 저장 내구성을 뜻하지 않는다.
- 왕복 보존 대상은 필드 값·명시값/누락·ID·contents 참조이다. 공백·속성 순서 등 바이트 동일성을 요구하지 않는다. featureFlags/contents 정렬로 ID를 재발급하지 않는다. 항목별 기능 요구는 Phase 2에서 별도 타입 입력으로 검증하며 v1 contents에 미정 필드를 추가하지 않는다. 실제 콘텐츠 serializer 연결은 Phase 3 이후 해당 정의 schema 작업이다.

### Roadmap 04 공통 강화 상품 정의

강화 상품은 한 게임의 `upgrade` 콘텐츠다. 아래 표는 작성·검증·공급에 필요한 논리 입력을 정의한다. 파일 구조와 실제 작성 UI는 Phase 2에서 연결한다.

|공통 입력|필수 값과 해석|
|---|---|
|상품 콘텐츠 ID `id`|해당 게임의 전체 콘텐츠 정의에서 유일하다. 등록된 강화 prefix와 고정 4자리 번호를 사용한다. 저장·조회·구매에서 같은 상품 ID로 식별하며, 목록 정렬이나 표시 이름 변경으로 ID를 바꾸지 않는다.|
|소유 기능 `ownerFeatureId`|아래 표에서 해당 ID prefix와 일치하는 등록 기능을 명시한다. 기능 요청값과 제품 지원은 적용된 기능 구성에서 판정한다.|
|효과 대상 범위 `targetScope`와 대상 `targetContentId`|범위와 대상 필드는 모두 명시한다. 특정 자원이나 종류를 지정하면 같은 게임 정의에 있는 해당 종류의 ID를 참조한다. 전체 자동화 범위에서는 대상 ID를 명시적으로 `null`로 둔다. 대상 ID 누락으로 전체 적용을 선택하지 않는다.|
|결제 자원 `resourceId`|같은 게임 정의에 등록된 `resource` 콘텐츠를 명시한다. 현재 자원 1종 구성에서는 그 자원의 ID를 지정한다. 효과 대상과 결제 자원이 같은 ID를 가리킬 수 있으며 각 필드의 역할을 보존한다. 위치나 목록의 첫 항목으로 결제 자원을 추정하지 않는다.|
|가격 설정과 효과 설정|공통 가격 입력은 정확한 양수 `basePrice`이며 순번 0의 버림 전 가격이다. 가격 매개변수는 [공통 강화 가격 계약](GameState.md#roadmap-04-강화-가격과-차감)을 따른다. 상품별 가격식·필수 추가 매개변수·효과·구체적인 작성 기본값은 Step 3~5에서 정한다. 정의 읽기에서 기존 자동화 구매 가격이나 임의의 효과값을 채우지 않는다.|

|소유 기능|상품 ID prefix|대상 입력|
|---|---|---|
|[탭 강화](../03_Features/TapUpgrade.md) `feature-0009`|`upgrade-tap`|`Resource` 범위와 탭으로 획득하는 자원 ID를 명시한다.|
|[생산량 강화](../03_Features/ProductionUpgrade.md) `feature-0010`|`upgrade-production`|`AutomationKind` 범위와 자동화 종류 ID를 명시한다. [종류별 상품 정의](../03_Features/ProductionUpgrade.md#대상과-단계별-회당-생산량)를 따른다.|
|[종류별 쿨타임 강화](../03_Features/AutomationCooldownUpgrade.md) `feature-0011`|`upgrade-automation-cooldown`|`AutomationKind` 범위와 자동화 종류 ID를 명시한다. [대상과 단계별 목표 주기](../03_Features/AutomationCooldownUpgrade.md#대상과-단계별-목표-주기)를 따르며 해당 종류의 보유 여부는 구매 정책에서 판정한다.|

- 게임에 정의된 강화 상품이 없으면 빈 상품 목록을 공급한다. 기존 게임 정의를 읽을 때 강화 상품을 자동 생성하지 않는다. 개별 상품을 작성했다면 필수 입력을 모두 제공한다. 제작 도구가 후속 정책의 작성 기본값을 사용하면 저장할 정의에 해당 값을 명시한다.
- 기능의 체크값을 생략했을 때의 기본 Off와 출처는 [기능 구성](../03_Features/FeatureConfiguration.md)을 따른다. 상품 정의가 있어도 체크값이나 제품 지원이 추가되지 않는다. Off인 기능의 상품도 식별자와 참조를 검증한다.
- 정의 전체에서 중복 ID는 `DuplicateContent`, 비정규 ID는 `InvalidIdentifier`, 미등록 소유 기능은 `UnknownFeature`, 등록 소유 기능과 상품 prefix의 불일치는 `UpgradeOwnerMismatch`로 진단한다. 같은 게임에 없는 대상·결제 자원은 `UnknownContentReference`, 존재하는 참조의 콘텐츠 종류가 다르면 `ReferenceKindMismatch`로 진단한다.
- 필수 입력 누락은 `MissingField`, 필수 값의 잘못된 자료형이나 허용되지 않은 null은 `InvalidShape`, 소유 기능에서 허용하지 않는 범위 또는 범위와 대상 지정의 불일치는 `InvalidUpgradeTarget`이다. 진단에 필드 경로와 식별 가능한 상품·참조 ID를 포함한다. 하나의 상품이 잘못돼도 정의 후보 전체를 거절하고 원본과 이전 유효 구성을 보존한다. 기존 ID 문법과 참조 검사는 [식별자 정책](../00_Project/IDENTIFIER_POLICY.md)을 사용한다.

- 강화 상품을 대상으로 한 제작자 한도의 참조는 해당 상품의 소유 기능 ID와 상품 ID를 사용한다. [한도의 대상 식별과 참조 검증](../03_Features/PurchaseLimit.md#적용-대상과-한도-식별-키)은 자동화 보유 구매의 대상과 강화 상품의 효과 대상을 구분한다. [모드와 기본값](../03_Features/PurchaseLimit.md#설정-모드와-작성-기본값)의 설정 출처는 기능 요청값과 별도로 유지한다.

## revision·후보 적용·호환 책임

- `contentRevision`은 구성 revision으로 재사용한다. gameId별 1~2147483647 정수이며 요청값의 존재/값·콘텐츠 동작 정의가 변경되면 증가한다. 단순 읽기/동일 값 저장은 올리지 않는다. 같은 revision에 다른 정의를 적용하거나 낮은 revision으로 되돌리는 요청은 거부한다. 최댓값에서는 `ConfigurationRevisionExhausted`로 실패하며 순환하지 않는다.
- 고정 의존 정의 `graphRevision`, 명시적 지원 목록 `supportRevision`, 기본값/해석 `policyRevision`도 각각 1~2147483647 정수로 분리한다. 최초 제품 계약은 각 1부터 시작하며 내용이 바뀌면 증가한다. 지원 목록은 구성 파일에서 제작자가 입력하지 않는다. registry/기반 분류 변경은 policyRevision, 간선/요구 변경은 graphRevision, 실제 핸들러 지원 변경은 supportRevision에 반영한다. 같은 번호의 다른 내용은 충돌이다.
- 유효 후보는 gameId·구성/그래프/지원/정책 revision과 불변 값 전체를 묶는다. 모든 컬렉션을 복사하고 가변 원본을 노출하지 않는다. 평가 결과의 수명과 오래된 결과 거부는 [FeatureAvailability](FeatureAvailability.md)를 따른다.
- 적용 허용 수명은 초기화 전 후보 준비/초기화 중 하나로 제한한다. 실행·중단·종료 중 거부와 편집/저장의 의미는 FeatureConfiguration을 따른다. 읽기/검증/호환/게시 중 하나라도 실패하면 후보 전체를 버리고 이전 적용값을 유지한다. 실제 세션 게시 권한은 GameSession에만 둔다.
- 이전 구성·진행 데이터와 contentRevision 또는 graph/support/policy revision이 달라지면 `CompatibilityReviewRequired`를 반환한다. 진행 데이터가 전혀 없는 명시적 새 세션은 유효 후보로 시작할 수 있다. 진행 데이터의 존재/호환 메타데이터가 미확인이면 새 게임으로 간주하지 않는다.
- 표시 이름·번역만 변경하고 ID/동작/요청값이 동일하면 기존 ID/동작 revision을 유지한다. On/Off 전환·기능/콘텐츠 추가/삭제·실제 지원/의존성 변화·ID 변경은 기존 데이터가 있을 때 자동 호환으로 승인하지 않는다. ID rename 유효성은 IdentifierPolicy를 재사용하고 실제 무손실 이전은 Roadmap 03에 맡긴다.
- saveSchema 1에는 graph/support/policy revision 필드가 없다. Phase 2에서 이 필드를 저장 파일에 몰래 추가하지 않는다. 후속 저장 구현은 어떤 구성 묶음으로 생성된 데이터인지 검증할 메타데이터와 schema/이전 계약을 정해야 하며, 이전 출처가 불명확하면 호환 검토로 보류한다.

## Phase 3 파생 구성 묶음·공급 계약

- 기존 definitionSchema/saveSchema 1과 구성의 필수 themeId를 유지한다. 테마 원본·선택·배포 manifest는 별도 schema로 관리하며 기존 JSON에 추가하지 않는다. 동작/기능 요청은 기존 구성 원본 하나, 표현 역할/중립/오류 정책은 [GamePresentation](GamePresentation.md) 하나가 소유한다.
- 표현 선택 파일은 UTF-8 JSON의 정확히 `selectionSchema`, `mode`와 조건부 `themeId`이다. selectionSchema는 정수 1, mode는 `Configured`/`Off`/`Explicit`이다. Explicit만 themeId가 필수이고 나머지 모드에 themeId가 있으면 오류이다. 파일 부재는 Configured이며 손상 파일은 부재로 취급하지 않는다. 파일당 기존 codec보다 엄격한 문자 4,096·바이트 16,384·컨테이너 깊이 4 한계를 적용한다. 중복/미정 필드·미지원 버전 거부와 원본 보존은 테마/구성과 동일하다.
- 읽기/쓰기 구현은 Infrastructure, 순수 테마 값/진단은 Contracts, 검증은 Core, 조정은 Application, Unity 참조 해석/뷰는 Presentation이다. codec의 엄격 JSON 토큰 파서는 기존 ConfigurationJsonCodec에서 공통으로 추출해 재사용하고 테스트 FixtureJson을 제품으로 복사하지 않는다. 기존 IConfigurationCodec의 구성 Encode 계약은 유지하고 테마/선택은 별도 codec 포트를 둔다. 새 포트/API의 실제 C# 타입은 Step 2~3에서 작성한다.
- 단일 원본 경로는 기존 `AI/00_Project/IDENTIFIER_POLICY.json`과 `Assets/MorakMorak/Configuration/FeatureDependencies.json`을 유지한다. Step 3에서 프로필 전체의 검증된 배포 snapshot을 생성하며 수동 편집을 금지한다. 제품 런타임은 AI 경로/AssetDatabase를 읽지 않고 공급 포트가 주입한 TextAsset의 JSON 값과 Unity 참조 카탈로그만 사용한다. Core는 경로/생성 시각 없이 값만 검증한다.
- 예정 작성 경로는 `Assets/MorakMorak/Authoring/Themes/<themeId>.json`, `Authoring/DemoConfigurations/<gameId>.json`, `Authoring/Selections/<name>.json`, `Authoring/ThemeAssets/<themeId>.asset`이다. 카탈로그는 선택 에셋을 선언한 경우만 필요하다. 경로의 `<name>`은 선택 파일의 로컬 파일명이며 영구 ID가 아니다. 실제 파일과 공급/정적 발견 구현은 Step 3~4/8에서 함께 추가한다. 지금 존재하는 것으로 보고하지 않는다.
- 배포 산출물은 `Assets/MorakMorak/Generated/Presentation/`에 두며 packageSchema 1 manifest는 정확히 `packageSchema`, `scope`, `entries`를 가진다. scope는 `editor-demo`/`product`이고 한 묶음에서 섞지 않는다. 각 entry는 정확히 `kind`, `key`, `sourcePath`, `sourceSha256`, `payloadPath`, `payloadSha256`이다. kind는 `identifier-profile`/`feature-graph`/`configuration`/`theme`/`selection`/`theme-assets`, key는 각각 `identifiers`/`dependencies`/gameId/themeId/선택 파일명/themeId이다. 같은 kind+key 중복은 거부한다. 필수 profile/graph는 각각 한 개, configuration은 1개 이상이며 설정된 테마/선택 참조의 전체성을 검사한다. theme-assets entry는 참조 카탈로그를 선언한 테마에만 둔다.
- sourcePath는 repo 상대 경로, payloadPath는 패키지 루트 상대 경로이다. 절대 경로·`..` 세그먼트·루트 탈출·링크 경로를 거부한다. hash는 실제 바이트의 대문자 SHA256 64자리이다. JSON snapshot은 원본 바이트를 복사하여 source/payload hash가 같아야 한다. Unity 카탈로그는 동일 원본 에셋 참조를 주입하고 그 에셋 및 선언된 의존 에셋의 바이트 hash를 검사한다. 의존 에셋은 kind=`theme-assets`의 별도 key `<themeId>/<asset-key>`로 등록해 종류별 중복/누락을 검사한다. GUID만 존재하는 것은 타입 승인 증거가 아니다.
- manifest 자체를 콘텐츠 등록 원본으로 사용하지 않는다. Editor/정적 검사는 원본에서 재생성해 경로/분류/누락/추가/hash 차이를 검사한다. 런타임은 원본 경로를 열지 않고 공급된 payload의 무결성/버전/참조를 검사한다. 해시는 보안 서명이나 실행 호환 증거가 아니다. manifest는 UTF-8 최대 1,048,576바이트·262,144 UTF-16 코드 단위·깊이 8·entries 4,096개를 허용한다. 초과/미정 필드/타입/버전은 묶음 전체 실패이다.
- 참조 전체성에서 Explicit 대상은 반드시 실제 theme entry가 있어야 한다. Configured의 등록 ID에 theme entry가 없는 경우는 GamePresentation의 NeutralUnassigned라는 정상 결과로 명시하며 거짓 theme entry를 생성하지 않는다. Off는 테마 참조를 요구하지 않는다. 단 manifest에 포함된 theme/asset entry는 현재 선택 여부와 무관하게 모두 검증하고 손상/미정/중복을 거부한다. 미사용 손상 파일을 포함하지 않도록 원본 발견/분류 검사도 함께 유지한다.
- 새 schema 1(theme/selection/package)은 아직 배포 이력이 없으므로 이전 변환은 제공하지 않는다. 현재 버전만 읽고 쓰며 미래/미지원 버전은 원본을 유지하고 재저장/적용을 거부한다. 기존 구성/저장은 기존 v1 계약으로만 읽고 쓴다. 무음 schema 승격·구버전 의미 추정은 금지한다.
- 저장은 개별 원본마다 명시적으로 검증/관측 version/덮어쓰기 동의·충돌 거부·임시 교체를 적용한다. 여러 원본 파일을 원자 저장했다고 주장하지 않는다. 내보내기는 모든 입력을 읽어 검증한 고정 묶음을 새 임시 출력 디렉터리에 생성하고 검증 성공 뒤 새 패키지로 게시한다. 실패 패키지는 현재 공급으로 선택하지 않는다. 외부 변경이 있으면 이전 유효 공급/현재 초안을 유지하고 다시 준비한다. Unity 참조 카탈로그는 Unity Undo/dirty·명시적 저장이며 생성 JSON을 직접 수정하지 않는다.
- 동작 구성과 테마/표현 선택을 묶는 Application 조정자는 준비 전용 workspace/비활성 뷰로 후보를 만들고 둘 다 준비된 뒤 현재 묶음 참조를 한 번 교체한다. 실패한 staging workspace의 Applied는 외부에 노출하지 않는다. 이전 Applied workspace를 먼저 변경한 뒤 렌더링 실패를 롤백하는 방식은 사용하지 않는다. 세대/소유자·구성/그래프/지원/정책/theme revision·hash가 다른 후보는 거부하고 기존 유효 묶음을 보존한다. 기존 workspace의 Apply 수명/호환 검사와 재진입 가드는 그대로 사용한다.
- 미리보기는 진행 데이터가 없는 명시적 문맥이다. 실행을 새로 시작하면 새 workspace를 소유하고 제품/테스트 지원 문맥을 구별한다. 같은 실행 전 workspace에서 동일 gameId를 다시 적용할 때 기존 revision 충돌/하락 검사를 유지한다. gameId가 다른 구성 선택은 별도 미리보기 소유자에서 시작한다. 전체 GameSession·진행 데이터 복원/이전은 이번 조정자의 책임이 아니다.
- staging workspace 생성이 기존 적용 대비 revision/동작 identity 검사를 초기화하는 우회가 되지 않도록 조정자가 현재 같은 소유자의 Applied와 후보를 비교한 뒤 staging Apply한다. themeRevision도 themeId별로 비교하며 서로 다른 테마의 revision 크기를 비교하지 않는다. 초기화 전 재적용은 현재 미리보기 소유자의 마지막 유효 묶음을 기준으로 검증한다. 실제 이전 게임 진행의 알려진 출처는 기존 ConfigurationRestoreContext 검사가 별도로 담당한다.

# 출력

FeatureAvailability·GameState·GameSession에 전달할 값 스냅샷 또는 필드·대상·원인을 포함한 오류.

# 시스템 경계

정의 검증 책임이다. 실제 기능 사용 가능 판정은 FeatureAvailability, Unity 표현 에셋은 GamePresentation, 진행 데이터 복원은 SaveData가 담당한다.

## Step 6 구성 작업·파일 경계

- Application의 FeatureConfigurationWorkspace는 편집 Draft, 현재 PreparedFeatureConfiguration, 읽기 전용 AppliedFeatureConfiguration을 구분한다. 검증 실패·낡은 후보·호환/수명 실패는 이전 적용값을 바꾸지 않는다. 후보 생성자는 Application 내부에 두고 소유 인스턴스·편집/평가 revision이 맞는 현재 후보만 적용/저장한다. 전역 게임 상태나 진행 수량을 보관하지 않는다.
- Editing/Initializing에서만 Apply한다. Running/Suspended/Closing/Closed에서는 거부하고, 편집/다음 실행용 저장은 현재 적용값과 분리한다. 수명 전이는 허용 간선만 제공하며 실행 상태를 초기화로 되돌려 라이브 변경을 우회할 수 없다. 작업 인스턴스는 GameSession/Editor가 요청을 직렬화해 소유해야 하며 다중 스레드 동시 호출 계약이 아니다.
- 구성·그래프·지원·정책 각각의 값 식별을 Ordinal 정렬/길이 구분으로 비교한다. revision 하락·같은 revision의 다른 값은 거부한다. 표시용 themeId만 바뀌면 동작 identity에서 제외한다. 적용/실행 결과의 평가 Scope는 미리보기 Scope와 분리하고 번호는 양수 정수로 증가하며 고갈 시 실패한다.
- ConfigurationRestoreContext는 명시적 NewGame, 알려진 이전 적용 묶음의 Existing, Unknown을 구분한다. 기존 진행의 revision/묶음이 다르거나 출처가 불명확하면 CompatibilityReviewRequired이다. 이번에는 변환/승인 우회 API를 제공하지 않는다. 저장 봉투 v1에 없는 환경 메타데이터는 Roadmap 03이 이전 계약과 함께 공급하기 전까지 추정하지 않는다.
- Contracts의 IConfigurationCodec/IConfigurationStore를 사용한다. Infrastructure ConfigurationJsonCodec은 중복 키·엄격한 JSON 구문/문자열/Unicode·깊이/길이 한계를 검사한다. 소수/지수/long 밖 숫자는 정확한 ConfigurationJsonNumber 토큰으로 보존하여 버전 검증기가 거부한다. 근사 수치 변환이나 테스트 FixtureJson 재사용은 없다.
- Encode는 기존 schema 1 필드만 쓰고 명시적 flag만 저장해 미설정/명시적 Off·상위 Off/하위 On을 보존한다. Application ConfigurationRepository는 현재 검증 후보만 인코딩하고 다시 파싱/Core 검증·원본 동작 identity/게임/revision/theme 일치를 확인한 다음 Commit한다. Load도 검증 성공 뒤에만 편집값/후보와 파일 version을 교체하며 자동 Apply하지 않는다. 항목 요구는 별도 타입 공급을 유지한다.
- ConfigurationFileStore는 전용 구성 루트 아래 상대 JSON 키만 받는다. UTF-8·SHA256 읽기 version, 같은 디렉터리 임시 쓰기/재읽기, 새 파일 Move/기존 파일 Replace를 사용한다. 초기 읽은 version과 다르면 거부하고 실패를 빈 구성으로 대체하지 않는다. 협조 저장자 간에는 전용 lock 파일 핸들을 사용한다. Windows HRESULT의 sharing32/lock33/교체대상사용중1175만 최대4시도·10/20/40ms 대기(합계70ms)로 원자 Replace를 재시도하고 매시도 expectedVersion을 다시 확인한다. 다른 오류·1176/1177은 재시도하지 않으며 copy/delete 덮어쓰기 대체는 없다. 기본 포트는 File.Replace이고 좁은 replace/wait 주입은 고정 회귀용이다. OS의 원자 교체는 비협조 외부 프로세스와의 완전한 compare-and-swap이나 기기 진행 저장의 내구성 보장이 아니며, 최종 version 확인 이후의 비협조 경합/링크 경로/전원 장애 검증을 완료한 것으로 보고하지 않는다.
- 구성 파일/제작자 Editor 경계의 사용자 실행 근거는 [Phase 2 완료 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261129_02_Phase02Completion.md)을 따른다. 전체 GameSession·실제 게임 핸들러·진행 저장/이전·실제 콘텐츠 serializer와 Android 파일 저장은 후속 범위이다. 제작자 UI는 이 경계를 사용하며 별도 최신 적용값/판정기를 만들지 않는다.

## Step 7 제작자 편집 경계

- 작업 결과/오류도 읽기 전용 선택 입력과 전체 복사를 제공한다. 기존 대상에 새 저장/다른 이름 저장을 할 때는 대상의 현재 version을 읽고 덮어쓰기 동의를 받은 뒤 그 token으로 SaveTo한다. 취소/읽기 실패/외부 변경 시 현재 경로/저장 기준을 바꾸지 않는다. 일반 저장은 원래 FileVersion을 계속 사용한다.
- 파일 동기화의 `.lock`은 FileShare.None + DeleteOnClose로 소유한다. 정상/조기 반환/예외의 using 해제와 함께 삭제하고 핸들 해제 후 별도 삭제하지 않는다. 과거 남은 파일은 다음 저장에서 배타적으로 획득한 뒤 정리한다. 활성 잠금 획득 실패는 ConfigurationLockUnavailable이며 다른 소유자의 파일을 삭제하지 않는다. 진단의 선택적 Details에 IO 상세나 version 충돌 안내를 담고 UI에서 복사할 수 있게 한다.

- Step 9 사용자 피드백으로 JSON 입력은 자동 줄바꿈하고 원인/경로는 읽기 전용 선택/복사 입력 형태와 전체 복사를 제공한다. 새 초안은 schema 1의 예시 ID/빈 flag·contents 템플릿을 넣고 명시적 검증을 기다린다. 예시는 ID 발급/제품 파일 생성이 아니며 자동 저장/Apply하지 않는다.

- Editor-only `FeatureConfigurationWindow`는 `MorakMorak > Configuration > Feature Settings`에서 열며 기존 프로필/그래프·제품 지원을 검증해 순수 `FeatureConfigurationEditorModel`에 공급한다. 표시/편집 모델은 Application에 두고 Unity/파일 경로 없이 기존 workspace/repository를 사용한다.
- 명시적 검증/적용/저장/재열기를 구분한다. 요청 체크는 기반을 제외하고 차단된 하위도 편집 가능하며 상위 변경으로 하위 요청을 덮어쓰지 않는다. 체크 변경/유효 이력 복원은 contentRevision을 증가시키고 기본값 복원은 명시 flag를 제거한다. 원문 JSON 변경 후 검증 전 상태는 미확정이다.
- 창은 진행 데이터가 없는 새 게임 구성 검토용이며 Applied는 창의 검토 스냅샷이다. 실제 GameSession/진행 파일을 로드하거나 호환 승인하지 않는다. Unity 플레이 진입/실행 중에는 Apply를 거부한다. 후속 실제 세션 연결 시에는 진행 출처/수명/호환 어댑터가 필요하다.
- 창 전용 Undo/Redo는 32개/4194304문자 이력이며 유효 복원은 revision을 되돌리지 않는다. 도메인 재로드는 편집 초안/저장 기준/파일 version만 복원하고 Applied는 복원하지 않는다. 저장은 현재 유효 후보만 사용하고 외부 변경/기존 파일에 새 생성은 거부한다. 창 dirty/닫기 저장 안내를 사용하며 사용자 확인 범위는 위 Phase 2 완료 기록을 따른다.
- 현재 콘텐츠 항목 입력 공급/항목 편집기는 없음을 표시한다. 실제 콘텐츠 schema·제품 ID/지원 목록·진행 저장을 창에서 임의 추가하지 않는다. 코드/모델 테스트 작성·정적 준비와 실제 Unity/NUnit/물리 IO 확인을 구분한다.

## 현재 값 계약과 검증 진입점

### Phase 3 Step 3 실제 공급 경계

- Contracts의 IPresentationDataCodec/IPresentationPackageSource는 엄격 JSON 변환과 manifest/payload 바이트 공급을 분리한다. Infrastructure의 PresentationDataCodec과 기존 ConfigurationJsonCodec은 공통 StrictJson을 사용한다. 기존 구성 Parse/Encode·오류 코드·legacy 깊이 계약은 유지하고 새 문서만 컨테이너 기준 깊이/문자/UTF-8 바이트 한계를 적용한다. 원본 null/배열/스칼라는 실패이며 선택 원본 부재로 전달하지 않는다. DTO 인코딩은 기계적 변환이고 실제 저장 전 Core 검증/왕복 확인은 호출자 책임이다.
- PresentationPackageValidator가 strict manifest 필드/버전/종류·동일 kind+key/파일 경로 중복·논리 상대 경로·source/payload SHA256을 검사한다. PresentationRelativePath가 루트/빈·`.`/`..`/역슬래시·비정규 문자/Windows 예약 이름을 거부한다. FileSource는 실제 루트 포함/기존 조상의 reparse point·길이를 확인한 제한된 스트림만 읽고 쓰기/링크/누락 실패를 구조화한다. 링크 검사는 비협조 외부 프로세스의 경로 교체와의 완전한 원자성을 보증하지 않는다.
- PresentationPackageLoader는 주입 codec/source로 manifest와 모든 payload를 읽어 실제 바이트 hash를 대조하고 프로필→카탈로그·그래프·전체 구성/테마/선택을 검증한다. entry key와 정의 ID 불일치·명시 테마 누락·선언 에셋의 카탈로그/의존 provenance 누락도 거부한다. 마지막까지 성공한 새 PreparedPresentationPackage만 Current로 교체하고 실패 시 이전 공급을 유지한다. Current는 구성 Apply나 게임 세션 게시가 아니다.
- PreparedPresentationPackage의 Resolve는 같은 공급 안의 게임/선택만 해석한다. PreparePresentation은 Contracts의 IThemeAssetResolver로 Unity 에셋 준비를 요청하고 소유 ID/revision·유효성을 확인한 PreparedPresentationResources를 반환한다. 실패/다른 identity의 lease는 폐기하고 이전 자원을 건드리지 않는다. 이 준비는 뷰/입력을 활성화하지 않으며 묶음 Apply/세대 게시/교체는 아래 Phase 3 Step 5 조정자가 담당한다.

## Phase 3 Step 5 구성/표현 조립 경계

PresentationCompositionWorkspace는 불변 Draft·Prepared·Current를 분리하고 기존 FeatureConfigurationWorkspace의 Open/Apply/Compare/실행 허용을 사용한다. 별도 staging workspace를 만들기 전에 현재 적용 이력과 비교하고 첫 편집도 공급 원본의 같은 revision 동작 변경을 거부한다. 정의/그래프/지원/정책 revision 하향·같은 revision 다른 내용은 거부한다. 현재 진행 문맥을 NewGame으로 낮춰 호환 검사를 우회하지 않는다.

Edit는 미적용 원문을 보존하고 SelectTheme는 편집 원문/지원 문맥을 유지한다. 전체 Select는 검증된 공급 원본으로 새 초안을 만든다. 같은 소유자에서 현재 gameId 변경은 거부하며 다른 게임은 새 소유자에서 연다. 준비/Apply는 Editing/Initializing에서만 가능하고 현재 수명을 staging에 이어 준다. 기능/항목 실행은 정확한 Current 참조와 실제 가용성·Running·유효 자원을 확인한다. 전체 게임 상태/진행 저장은 제공하지 않는다.

Prepared는 같은 초안 참조·소유자·generation의 구성/판정·테마/에셋·비활성 뷰만 묶는다. 동기 직렬 게시 성공 후 Current를 교체하고 이전 표현을 해제한다. Cancel/편집/선택/다음 준비가 버린 후보만 해제하며 낡은 후보·재진입·generation 상한은 명시 거부한다. 표현 포트의 원자 게시/해제 계약은 [GamePresentation](GamePresentation.md)의 Step 5~6을 따른다. [조립 작성/정적 증거](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261129_08_Step05Composition.md), [Step 6 공통 어댑터/호스트 준비](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_01_Step06PresentationPreview.md)를 완료했다. 실제 사용자 실행은 Step 9 대기이다.
- PresentationDataLimits는 테마/선택/manifest의 공통 I/O 한계를 소유하고 기존 ThemeValidationLimits는 같은 상수를 참조한다. manifest 값 그래프는 32,768노드, 바이너리 payload는 파일당 16 MiB, 묶음은 64 MiB 이하이다. 현재 소규모 입력의 초기 보호 한계이며 모바일 성능/배포 메모리 보증이 아니다.
- 실제 editor-demo 원본은 `Authoring/DemoConfigurations/game-0001.json`·`game-0002.json`, 두 테마와 네 표현 선택이다. 생성 패키지 선택은 `Generated/Presentation/current-package.txt`가 관리하며 작성 프로필/그래프·구성은 바이트 그대로 복사한다. current가 아닌 불변 사본은 보관 산출물로 내부 hash/구조를 검사하고 현재 원본 변경을 소급 반영하지 않는다. 현재 사본만 전체 원본/추가/누락/출처를 대조한다. 실행 공급은 원본의 AI 경로를 열지 않는다. 현재 Configured는 theme-0001/Warm을 선택하며 정상 미지정은 테마 원본이 없는 격리 문맥에서 구별해 검사한다. [Step 4 실제 원본/행렬](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261129_07_Step04DemoData.md)은 공급/검증 준비이며 실제 Apply/뷰 실행은 후속 책임이다.
- `product` 패키지는 현재 영구 제품 게임/테마 registry가 없으므로 ProductPresentationCatalogNotIssued로 거부한다. profile의 임의 status 문자열 변경만으로 제품 승격하지 않는다. 제품 발급/등록과 함께 그 승인 계약/검증을 확장해야 하며 제품 지원은 빈 목록을 유지한다.
- 내보내기/출처 검사의 호스트 도구는 [검증 도구 안내](../../Tools/Validation/README.md)를 따른다. 불변 새 디렉터리를 검증한 뒤 pointer 파일을 교체하며 실패 시 기존 선택을 보존한다. Windows PowerShell의 null 문자열 바인딩은 NullString.Value로 명시한다. 원본의 지속적인 외부 변경에 대한 전역 compare-and-swap, 기기 진행 저장 내구성을 제공하는 API가 아니다.

- Phase 3 Step 2는 Contracts의 `DerivedPresentationSnapshot`으로 기존 `FeatureConfigurationSnapshot`을 불변 테마 선택 결과와 묶는다. Core의 ThemeCatalog/ThemeDefinitionValidator/ThemeSelectionValidator/ThemeSelectionResolver가 순수 값 검증·참조 해석을 담당하며 동작 구성 JSON/schema와 workspace를 변경하지 않는다. 입력/진단·중립/오류의 상세 경계는 [GamePresentation](GamePresentation.md)의 Step 2를 따른다. 이 카탈로그는 검증된 메모리 값이며 Step 3의 배포 snapshot/파일 공급 구현을 뜻하지 않는다.

- `FeatureCatalog.FromIdentifierProfile`은 외부에서 전달한 파싱 완료 프로필 값으로 기존 featureRegistry의 ID/문서명·기반 분류와 IdentifierCatalog를 함께 만든다. 런타임이 AI 문서 경로나 Unity 에셋을 직접 읽지 않으며 별도 ID 대응표를 하드코딩하지 않는다. 실제 프로필 파일 공급/배포 경계는 후속 조립 작업이다.
- `FeatureConfigurationValidator.Validate`는 파싱 완료 schema 1 정의, 명시적 지원 입력, 항목별 요구, graphRevision/policyRevision을 검증한다. ID 문법과 콘텐츠 종류 판정은 기존 IdentifierPolicy를 사용한다. 상위 검증에서 기반 Off·미등록/중복 지원·항목/참조·미정 필드도 거부하고 Off 기능의 정의를 검사한다.
- 성공은 읽기 전용 `FeatureConfigurationSnapshot`, 실패는 후보가 없는 `FeatureValidationResult`와 첫 구조 오류의 코드/필드/대상/원인·확인 가능한 revision이다. 원본 값은 변경하지 않는다. 진단의 DependencyPath 값 계약은 준비했으며 실제 의존 경로 생성은 Step 3~4에서 구현한다.
- FeatureSelection은 요청값·명시/기본 출처·구현 지원·자체 요건 차단만 표현한다. 자체 요건 통과는 전체 의존성 통과나 실행 허용이 아니다. FeatureEvaluationStamp는 구성 revision과 순수 Scope/evaluationRevision을 분리하고 Step 6 workspace가 번호 발급/낡은 후보·적용 표식 거부에 연결한다.
- Step 3의 실제 기능 그래프 원본은 [FeatureDependencies.json](../../Assets/MorakMorak/Configuration/FeatureDependencies.json)이며 `FeatureDependencyGraph.FromDefinition`이 카탈로그 전체 노드·graphRevision과 함께 구조를 검증한다. 구성과 그래프를 결합하는 후속 경계에서는 동일 노드 집합·graphRevision을 확인한다.
- Step 4의 FeatureAvailabilityEvaluator가 구성/그래프의 노드·revision과 선택/지원 입력 일치를 확인하고 전체 기능의 실제 상태·모든 원인을 계산한다. 결과에는 입력 revision과 평가 문맥이 보존되고 입력 구성은 변경하지 않는다. Step 5에서 같은 평가/stamp의 항목 상태와 기능/항목 공통 예산을 연결했다. 역할별 작성은 FeatureItemRequirementBuilder, 필수 역할 요구 검사는 구성 검증기, 실제 항목 차단은 FeatureAvailabilityEvaluator가 담당한다.
- JSON 파싱/구성 파일·초기화 적용/호환 검사는 위 Step 6 경계에서 구현했다. 실제 콘텐츠 serializer·전체 세션 상태 게시·진행 저장/이전은 후속 책임이다. DTO 생성은 검증 완료/실행 권한의 증명이 아니며 실행 경계는 검증된 적용 결과를 다시 확인해야 한다.

# 관련 System

- [FeatureAvailability](FeatureAvailability.md)
- [GameState](GameState.md)
- [GameSession](GameSession.md)
- [GamePresentation](GamePresentation.md)

# 제약 사항

Core의 순수 값 영역이다. ScriptableObject·Scene·파일 시스템을 직접 읽지 않는다. 기능 구성의 기본값·초기화 적용 정책은 확정 계약이며 serializer·후보 적용 코드와 전체 콘텐츠 작성 도구의 구현 완료를 뜻하지 않는다.

## Phase 3 Step 7 문서 저장/편집 경계

PresentationDocumentEditorModel은 실제 공급의 등록된 configuration/theme/selection을 한 문서씩 편집하며 구성 판정/요청/Undo/저장은 기존 FeatureConfigurationEditorModel을 재사용한다. 현재 검증 텍스트만 저장하고 문서 identity·구성/테마 revision 충돌/하향·명시 테마/선언 에셋 출처 오류를 거부한다. 파일 열기는 별도 모델에서 검증한 뒤에만 편집 문서를 바꾼다. 실패/취소는 본문/저장 기준/version/dirty를 유지한다.

JSON 저장은 기존 ConfigurationFileStore의 엄격 구문/UTF-8·version 검사·FileShare.None/DeleteOnClose·임시 파일 검증/교체를 사용한다. 현재 대상의 외부 변경은 거부하고 다른 기존 대상은 관측 version과 명시 동의를 필요로 한다. 생성 사본 직접 저장·다른 종류/ID의 등록 원본 덮어쓰기를 막는다. 명시 내보내기는 저장된 등록 원본에 기존 exporter를 사용하고 결과/오류를 표시한다. 별도 사본 저장을 자동 등록/내보내기/Apply로 취급하지 않는다.

미리보기는 등록 payload만 대체하는 메모리 overlay→공통 loader/검증/Prepare→명시 Apply를 사용한다. 임시 hash는 편집본을 가리키며 실제 디스크 원본 저장의 증명이 아니다. 원본 저장/배포 pointer 갱신과 적용 표식을 분리한다. 실제 GUI/저장/재열기·전체 NUnit 실행은 Step 9 대기이며 [작성/정적 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_02_Step07Authoring.md)을 따른다.

## Roadmap 02 Phase 2 실행 계약

Step 3/8의 공급 결합 계약이며 기존 schema 1/원본은 이번 정의 작업에서 변경하지 않는다.

- 예정 `PrototypeGameDefinition`은 검증된 FeatureConfigurationSnapshot+PrototypePolicySnapshot+게임 소유/출처를 묶는 Contracts 값이다. Core의 `PrototypeGameDefinitionValidator`가 유효 콘텐츠 집합을 정책 자원 1종+정책 자동화 목록과 **완전 일치** 대조한다. 자원 참조/expectedKind도 같은 정의 안에서 일치해야 한다. 자동화 수/값은 실제 정책에서 읽으며 기본 3종을 ID별 분기로 고정하지 않는다. 빈 editor-demo contents를 제품 정의로 승인하지 않는다.
- 항목 요구는 동일 결합 정의에서 파생한다. Resource/자원 항목, TapResource/자원 항목, AutomaticProduction/각 자동화 항목, AutomationPurchase/각 자동화 항목을 만든다. 각각 `(ownerFeatureId, contentId, areaKey=null, additionalFeatureIds=빈 목록)`이며 전체 의존은 기존 FeatureDependencies 그래프가 담당한다. Tap 실행은 ExecuteFeature와 검증된 자원 대상, 구매/생산은 각 ExecuteItem을 사용한다. 종류별 항목을 누락/중복하거나 정책과 다른 참조로 조립하면 `PrototypeContentMismatch`/`PrototypeItemMismatch`로 실패한다. 기존 PurchaseTarget builder는 AutoPurchase/PurchaseLimit용이므로 프로토타입 단건 구매에 오용하지 않는다.
- 결합 identity는 gameId·contentRevision·기존 graph/support/식별자 정책 revision과 별도로 prototypePolicySchema/policyRevision·정규 정책 내용 identity·공급 출처의 바이트 SHA256을 식별한다. 기존 FeatureRevisionStamp.PolicyRevision은 기능/식별자 정책 revision이므로 프로토타입 policyRevision으로 덮어쓰지 않는다. 의미 identity는 정규 ExactValue와 Ordinal ID/필드를 사용하고 원본 바이트 hash와 구분한다.
- 정책 의미가 달라지면 policyRevision과 소유 게임 contentRevision을 함께 증가시킨다. 같은 policyRevision의 다른 의미/하향은 `PrototypePolicyRevisionConflict`/`StalePrototypePolicyRevision`, contentRevision을 유지한 밸런스 변경은 `ConfigurationRevisionConflict`이다. 기존 ConfigurationBundleIdentity가 밸런스를 포함하지 않는 부분을 이 **추가 결합 검사**로 보완한다. 단순 공백/정규화만의 바이트 차이는 추적하되 동일 의미를 동작 변경으로 오인하지 않는다. 진짜 의미 변경은 정의의 해당 필드 계약을 따른다.
- 정책·콘텐츠·기능/지원·테마 후보가 모두 유효한 초기화에서만 Apply한다. 진행이 있는 다른 정책/구성은 CompatibilityReviewRequired이며 기존 root/pending/원본을 보존한다. schema 변화나 미지원 버전을 무음 변환하지 않는다.
- 실제 공급은 Bootstrap이 명시적으로 주입한 `IPrototypePolicySource.Read()`(예정 Contracts, 파싱 입력+원본 version/hash 결과)와 기존 구성/테마 포트를 쓴다. Infrastructure가 기존 IConfigurationStore/PrototypePolicyFileReader/PrototypePolicyJsonCodec을 재사용한다. read-only reader는 지금 version을 버리므로 Step 3의 어댑터가 ConfigurationFileSnapshot.Version을 함께 보존하도록 보완한다. Application/Core는 Assets/AI 경로나 TextAsset/파일 API를 알지 않는다.
- Editor는 기존 파일 store의 엄격 UTF-8·크기·경로·expectedVersion/원자 교체를 재사용한다. ConfigurationFileStore.Commit의 ConfigurationJsonCodec.Parse는 **구문 검사**이므로 정책 JSON도 저장 가능하나 정책 의미 검증의 대체가 아니다. Step 3에서 정책 codec Encode/재파싱→동일 Core validator→정규 의미 왕복 검사→Commit을 연결하고 버전/dirty/취소/실패 보존을 제공한다. 기존 구성 전용 Encode/PresentationDocumentEditorModel을 정책 편집기로 그대로 사용하지 않는다.
- 배포는 프로토타입 전용 명시 입력 묶음(구성/정책 TextAsset과 기존 프로필/그래프·테마/선택 입력)에서 같은 검증기를 호출한다. 현재 editor-demo manifest의 document kind/scope에 정책을 임의 추가하거나 product라고 이름만 바꾸지 않는다. 첫 Player 공급은 주입 TextAsset 어댑터와 동일 바이트/version 대응으로 만들고 기존 패키지 exporter는 보존한다. 필요 이상 새 패키지 schema를 선행 구현하지 않는다.
- 제품 gameId/테마 영구 발급은 Step 3의 실제 공급 작성 시 기존 프로필/배포/삭제 이력을 대조하고 식별자 계약에 분류/발급 근거를 남긴 뒤 한다. Step 1 당시 `gameRegistryStatus=product-registry-not-created`였으며 Step 3의 실제 발급은 아래 절을 따른다. themeIds는 예시로 유지하고 예시 game-0001/0002·theme-0001/0002를 묵시 승격하지 않는다. Theme Off는 기존 중립 선택으로 실행할 수 있고 두 테마 실제 데이터/제품 등록은 T2에서 명시 처리한다. 프로필에 새 분류가 필요하면 해당 reader/호스트/회귀를 함께 갱신한다.

## Roadmap 02 Phase 2 Step 3 실제 공급·편집

- 실제 제품 구성 원본은 `Assets/MorakMorak/Configuration/PrototypeGame.json`이며 기존 definitionSchema 1을 그대로 사용한다. 콘텐츠/항목과 별도 `Policies/PrototypePolicy.json`을 Core PrototypeGameDefinitionValidator로 결합한다. 원본 누락·잘못된 참조/버전·정책 실패는 후보 없는 오류이며 Application PrototypeGameDefinitionLoader.Current를 바꾸지 않는다. 이 Current는 초기화용 공급 값이고 실제 GameSession/Applied 게시가 아니다.
- `Policies/ProductGameRegistry.json`의 별도 registrySchema 1/revision 1에 예시 game-0001/0002를 reserved로 보존하고 모락모락 프로토타입 제품 소유 game-0003을 active로 등록했다. ID 발급 근거/버전 호환은 Identifier Policy의 Step 3 절을 따른다. 현재 themeIds는 여전히 예시뿐이다. 제품 정의의 표현 선택은 명시 Off로 공급하며 schema 1 필수 themeId의 theme-0001은 구문상 키일 뿐 제품 테마 발급/실자원 사용이 아니다. Configured/Explicit 제품 테마는 T2에서 실제 등록 후 연결한다.
- IPrototypePolicySource.Read는 파싱 입력·텍스트·키·원본 바이트 SHA256 version을 반환한다. 기존 ConfigurationFileStore의 version 인코딩은 Base64이며 FileReader/주입 TextAsset 어댑터도 같은 바이트에 같은 Base64 SHA256을 제공한다. 의미 identity는 정규 ExactValue/Ordinal 항목의 별도 SHA256이다. BOM/줄 끝/분수 표기 변경과 실제 값 변경을 구분한다. 해시는 출처 추적이지 서명/실행 권한이 아니다.
- 기존 PrototypePolicyFileReader.Read(key)는 유지하고 새 Read()/ReadDocument에서 version을 보존한다. Presentation의 PrototypePolicyTextAssetSource는 주입 TextAsset/codec만 사용한다. 실제 제품 조립은 Step 8에서 같은 정책 snapshot·구성/항목·definition identity를 상태/명령/조회에 전달한다. runtime은 AI 경로나 Editor 파일 경로를 읽지 않는다.
- policyRevision 하락/동일 revision의 의미 충돌과 contentRevision 하락/같은 revision의 동작 변경을 거부한다. 기존 FeatureRevisionStamp.PolicyRevision은 식별자 정책 revision이며 프로토타입 policyRevision과 구분한다. 같은 supportRevision의 다른 구현 목록도 거부한다. 진행이 있거나 출처가 불명확한 변경은 CompatibilityReviewRequired다. 이전 정의 없는 새 게임은 단일 입력 묶음을 검증하며, 이전 적용/저장과의 호환 근거를 추정하지 않는다. 초기화 외 수명과 재진입은 공급 호출 전 거부한다. 실행 중 실제 적용 허용은 후속 세션 경계에서도 다시 검사한다.
- 항목 요구는 정책에서 자원/탭 각1개와 자동화별 생산/구매 각1개를 파생해 같은 구성 validator에 넣는다. 종류/수치는 ID 분기나 별도 GUI 상수로 복제하지 않는다. 완전 contents 일치와 자원 참조를 대조하며 빈 데모 contents를 제품으로 취급하지 않는다.
- PrototypePolicyEditorModel은 문자열 수치 초안과 마지막 저장 원본/version·최근 유효 후보·dirty·32개/4MiB Undo/Redo·관측 최대 revision을 분리한다. Edit/Undo/Redo는 revision을 증가시키고 상한에서는 거부한다. 검증/저장은 기존 validator→codec Encode/재파싱→동일 의미 왕복 검증→기존 store의 CAS/lock/임시 파일 원자 교체를 사용한다. 실패/재진입/닫기·잘못된 재열기는 초안/저장 기준을 보존한다. 진행 데이터/현재 게임을 Apply하지 않는다.
- Editor의 `MorakMorak > Configuration > Prototype Balance`는 종류 이름/ID와 B/r/생산량/초 필드, 검증/저장/재열기·Undo/Redo·선택/복사 가능한 JSON/진단을 제공한다. IO/모델 작업은 IMGUI 뒤 delayCall로 직렬 수행하고 닫기/Play 전환은 대기 저장을 취소한다. 저장 안 된 입력과 version 기준만 도메인 재로드에 복원하며 적용/실행 표식을 복원하지 않는다.
- 정책 저장은 구성 파일의 contentRevision을 암묵 수정하지 않는다. 의미 변경 후 기존 구성보다 큰 contentRevision으로 게임 구성도 명시 저장하고 새 초기화에서 같은 정책과 결합 검증한다. 이전 유효 공급이 있으면 정책만 바뀐 같은 contentRevision 입력은 거부/보존한다. 여러 원본 파일 저장을 하나의 디스크 거래라고 주장하지 않는다. GUI의 안내/구성 편집기 링크를 사용하고 실패한 조합을 기본값/데모로 대체하지 않는다.
- 작성/정적 검증·수동 절차는 [Step 3 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을 따른다. 실제 GUI·전체 NUnit은 Step 9/17의 사용자 실행 증거로 남긴다. 실제 핸들러/세션·제품 지원 활성화는 Step 4~8이다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.


## Step 8 배포 입력과 초기화

정책/구성/그래프/제품 registry 원본은 유지하고 런타임에서 AI 경로를 열지 않도록 Policies/IdentifierProfile.json을 정규 LF 사본으로 공급한다. 권한 있는 원본은 AI/00_Project/IDENTIFIER_POLICY.json 한 곳이며 사본은 수동 이중 편집하지 않는다. Editor 메뉴 MorakMorak > Configuration > Refresh Runtime Identifier Profile이 동일 검증/정규화로 갱신하고 Test-PrototypeGame이 일치/고의 stale fixture를 검사한다. editor-demo package/원본은 변경하지 않았다.

제품 Bootstrap의 입력은 이 사본·FeatureDependencies·ProductGameRegistry·PrototypeGame·PrototypePolicy의 TextAsset 다섯 개이다. bytes의 엄격 UTF-8/BOM/길이를 검사하고 기존 codec/바인딩을 소비한다. 라이브 설정/flag Apply는 거부하며 정책 제작자 저장이 실행 중 snapshot을 교체하지 않는다. [Step 8 사용자 Scene 연결](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을 따른다.
