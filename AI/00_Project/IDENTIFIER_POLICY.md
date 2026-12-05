# 목적과 적용 범위

카테고리를 읽을 수 있는 공통 prefix와 고정 4자리 일련번호로 콘텐츠·기능·테마·파생 게임을 구분한다. 이 문서는 계약이며 제품 구현이 아니다. [기계 판독 프로필](IDENTIFIER_POLICY.json)과 [호스트 검증기](../../Tools/Validation/Test-IdentifierPolicy.ps1)는 같은 계약을 사용한다. 실제 게임 정의 에셋은 아직 없으며 검증 fixture를 제품 데이터로 취급하지 않는다.

# 식별자 형식

| 종류 | 예시 | 유일성 범위 |
|---|---|---|
| gameId | `game-0001`, `game-0002` | 배포·이전 대상 전체 게임 목록 |
| contentId | `resource-0001`, `resource-0002`, `automation-0001` | 한 gameId의 전체 콘텐츠 목록; 카테고리 prefix 포함 |
| featureId | `feature-0001`, `feature-0002` | 공통 기능 레지스트리 |
| themeId | `theme-0001`, `theme-0002` | 배포된 테마 레지스트리 |
| slotId | `slot-0001`, `slot-0002` | 해당 gameId의 저장 슬롯 |

- 모든 작성 데이터 ID는 `<category-prefix>-<number>`이며 전체 최대 96자이다. prefix는 등록된 소문자 ASCII 단어를 하이픈으로 연결한다. 숫자는 ASCII **4자리 고정 `0001`~`9999`**, 카테고리당 최대 9,999개이다. `0000`, `1`, `01`, `001`, `00001`, `10000`과 전각 숫자는 거부한다. 숫자를 포함한 기본 정규식은 `\A(?<prefix>[a-z]+(?:-[a-z]+)*)-(?<number>[0-9]{4})\z`이며 `0000`과 미등록 prefix는 별도 거부한다. `0999`와 `1000`은 모두 유효하다.
- 비슷한 부류는 같은 prefix를 공유한다. 예: 자원 `resource-0001`/`resource-0002`, 자동화 `automation-0001`/`automation-0002`, 탭 강화 `upgrade-tap-0001`/`upgrade-tap-0002`, 생산 강화 `upgrade-production-0001`/`upgrade-production-0002`. 각 개체의 이름을 ID에 붙이지 않고 표시 이름·설명·번역 키를 별도 필드로 관리한다.
- prefix의 종류와 의미는 [프로필의 categories](IDENTIFIER_POLICY.json)에 등록한다. 기본 콘텐츠 종류는 `resource`, `automation`, `upgrade`, `item`, `achievement`, `condition`, `milestone`, `reward`, `effect`이다. `upgrade-tap`/`upgrade-production`/`upgrade-automation-cooldown`은 upgrade, `item-production-boost`/`item-instant-resource`는 item에 대응한다. prefix 추가 시 카테고리 의미·소유 종류·검증 사례를 함께 등록하며 개체마다 임의 prefix를 만들지 않는다.
- 번호는 해당 카테고리 안에서 발급하는 영구 번호이다. 콘텐츠는 `(gameId, prefix)`, 슬롯은 `(gameId, slot)`, 게임·공통 기능·테마는 각 공통 레지스트리의 prefix 범위에서 발급한다. 서로 다른 카테고리는 `0001`부터 독립적으로 사용한다. 같은 카테고리의 중복 번호는 거부한다.
- 배열 인덱스·표시 순서·생산 순위에서 번호를 매번 계산하지 않는다. 정렬·삽입·삭제 시 기존 번호를 바꾸지 않고, 삭제한 번호와 prefix는 이력으로 예약하여 다른 의미에 재사용하지 않는다. 다음 발급 번호는 삭제 이력을 포함한 기존 최대 발급 번호 + 1이다. 빈 번호를 자동으로 메우지 않는다.
- 카테고리의 발급 번호가 `9999`에 도달하면 추가 발급은 IdentifierRangeExhausted로 실패한다. `10000`으로 늘리거나 `0001`로 순환하지 않는다. 새 카테고리가 필요하면 실제 분류 의미를 설계하고 명시적으로 등록한다. 발급 원장·동시 발급·삭제 이력 검사 구현은 후속 제작 도구 작업이며 현재 검증기는 ID 문법·등록·중복을 검사한다.
- 입력을 trim·소문자화·Unicode 정규화하거나 숫자를 자동 패딩하여 보정하지 않는다. 비정규 입력은 InvalidIdentifier이다. 비교는 문화권에 독립적인 Ordinal 완전 일치이며 `resource-0001`과 `Resource-0001`을 별도 유효 ID로 등록하지 못한다.
- gameId·themeId·featureId·slotId는 각 prefix 종류를 검사하며 서로 대체하지 않는다. 콘텐츠 참조는 prefix 레지스트리에서 얻은 contentKind와 expectedKind를 비교한다. 하위 카테고리가 달라도 같은 종류인지 판정할 수 있어야 한다.
- 표시 이름·번역·테마 변경이나 콘텐츠의 화면상 재분류로 배포한 ID를 바꾸지 않는다. 반드시 ID 변경이 필요하면 아래 이전 계약을 적용한다. 코드의 클래스·메서드·변수 이름은 기존 의미 있는 명명 규칙을 유지하며 숫자 ID 방식은 작성 데이터 식별자에 적용한다.

# 정의 검증 입력과 참조

정의의 최소 논리 입력은 아래 JSON 형태이다. Phase 2의 기능 구성 원본은 이 schema 1을 유지하는 UTF-8 JSON으로 확정했다. 엄격 파싱·누락 체크값·기반 분류·후보 적용은 [GameConfiguration](../02_Systems/GameConfiguration.md)·[FeatureConfiguration](../03_Features/FeatureConfiguration.md)을 따른다. 전체 콘텐츠/테마 작성 도구는 Phase 3에서 구체화한다.

```json
{
  "definitionSchema": 1,
  "gameId": "game-0001",
  "contentRevision": 1,
  "themeId": "theme-0001",
  "featureFlags": [{"id": "feature-0007", "requested": true}],
  "contents": [
    {"id": "resource-0001", "references": []},
    {"id": "automation-0001", "references": [
      {"id": "resource-0001", "expectedKind": "resource"}
    ]}
  ]
}
```

- definitionSchema는 현재 1, contentRevision은 1~2147483647의 JSON 정수이다. bool·문자열·소수·범위 밖 값은 버전으로 받지 않는다. contentRevision은 해당 게임의 콘텐츠/밸런스/참조/요청 체크값 묶음이 바뀔 때 올린다. 테마 표현만 변경하면 게임 동작 revision을 올릴 필요가 없다. 시간 순서나 UTC를 버전으로 사용하지 않는다.
- 필수 필드와 배열·bool·문자열 타입, 모든 ID, 각 목록의 중복, 등록된 테마·기능, 참조 대상 존재와 expectedKind 일치를 검사한다. Off 기능도 중복·참조 검사를 생략하지 않는다. 모든 검사가 성공해야 구성 후보를 게시한다.
- 같은 ID의 나중 항목으로 덮어쓰거나 참조 누락 항목을 제거해서 성공시키지 않는다. 오류는 코드·필드 경로·대상 ID를 포함한다. 호스트 참조 모델은 오류 코드와 입력 보존을 검사하며 제품의 구조화된 진단은 후속 구현이다.
- [기능 레지스트리](IDENTIFIER_POLICY.json)의 30개 featureId와 기존 PascalCase Feature 문서명은 명시적으로 대응한다. Feature 문서·System명·C# 타입·예정 asmdef 이름을 일괄 개명하지 않는다. 레지스트리 존재는 구현 완료/사용 가능을 뜻하지 않는다. 실제 상태는 FeatureAvailability가 판정한다.
- 일반 콘텐츠 참조의 순환 금지는 일괄 적용하지 않는다. 기능 의존성·조건 그래프처럼 순환이 금지된 관계는 해당 검사기가 검사한다. 이 단계의 공통 검사는 ID와 타입·참조의 유효성이다.

# Phase 3 예시·미리보기와 제품 등록

- 기존 프로필의 `theme-0001`/`theme-0002`와 `themeRegistryStatus: design-examples-only`를 유지한다. 이 ID는 Phase 3 `editor-demo` 문맥에서만 실제 샘플 테마 원본을 연결할 수 있다. JSON/에셋을 만들었다는 이유로 제품 발급·제품 지원으로 승격하지 않는다. 제품 묶음은 이 예시 등록을 실제 제품 테마 등록으로 받아들이지 않는다.
- Phase 3의 두 테스트 구성은 예시 gameId `game-0001`/`game-0002`를 각각 사용한다. 영구 제품 발급이 아닌 격리된 제작자 미리보기 식별이며 제품/진행 저장을 호출하지 않는다. 같은 예시 ID를 제품 레지스트리에 자동 등록하지 않는다. 제품 게임 등록 시에는 소유자·기존 배포/삭제 이력과 번호 충돌을 먼저 조사하고 영구 번호를 발급한다. 이번 Step은 새 영구 ID나 제품 게임 레지스트리를 만들지 않는다.
- 미리보기 1은 `feature-0005`(Resource)와 `feature-0006`(TapResource)를 명시 On, 미리보기 2는 Resource 명시 Off·TapResource 명시 On으로 정한다. 나머지 선택 기능은 누락/기본 Off, 기반은 누락/On 고정, contents는 빈 배열, contentRevision은 각각 1, 구성의 themeId는 `theme-0001`이다. 동일 게임 저장의 파생본이 아닌 서로 다른 예시 소유자이며 두 테마 비교는 별도 표현 선택으로 수행한다. 실제 원본/분류 검증은 [Step 4 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261129_07_Step04DemoData.md)을 따른다. 제품 발급으로 승격하지 않는다.
- 제품 등록 절차는 기존 공통 프로필/발급 이력을 먼저 조사하고 다음 번호를 배정한 뒤 소유자·종류·예시/제품 분류를 계약 원본에 반영하고 엄격 검증한다. 테마 원본/선택 에셋의 실제 바인딩을 준비한 뒤 배포 snapshot을 재생성해 원본 hash·종류·분류를 대조한다. 예시만 있는 현 프로필로 `product` 테마 묶음을 승인하지 않는다. 실제 발급이 필요해지면 프로필 버전/reader 및 기존 검증을 함께 갱신하고 예시 번호를 조용히 재사용하지 않는다.
- 미리보기 테마 표시 이름은 `Warm`/`Cool`로 정하며 의미 있는 제품 테마를 확정한 것으로 취급하지 않는다. 두 원본은 프로젝트 작성 문구/색만 사용하고 외부 에셋 권리를 가정하지 않는다. Theme Off는 등록 ID가 아니며 새 featureId·theme-0000을 발급하지 않는다.
- 배포 카탈로그는 기존 프로필의 검증된 생성 사본이다. 수동으로 별도의 themeIds/featureRegistry를 작성하지 않는다. 테마 schema/revision·역할·대체 규칙은 [GamePresentation](../02_Systems/GamePresentation.md), 선택/패키지와 공급 출처는 [GameConfiguration](../02_Systems/GameConfiguration.md)을 따른다.

## Roadmap 02 Phase 2 Step 3 제품 게임 발급

제품 소유 ID의 원본은 [ProductGameRegistry.json](../../Assets/MorakMorak/Policies/ProductGameRegistry.json)이다. 별도 registrySchema 1/revision 1·reuseDeletedNumbers=false와 entries(id/scope/status)를 사용한다. 기존 프로필/Authoring/배포와 문서 이력을 대조해 game-0001/0002는 editor-demo/reserved로 유지하고 다음 신규 번호 game-0003을 모락모락 프로토타입 product/active로 발급했다. 현재 저장/출시/삭제 이력이 없다는 워크스페이스 근거이며 외부 출시 이력을 자동 검증했다는 주장은 아니다. 이후 삭제도 tombstone으로 남기고 번호를 재사용하지 않는다.

identifierPolicySchema 3의 ID 형식/카테고리/featureRegistry/themeIds는 유지한다. 선택적 메타데이터 productGameRegistry 경로와 gameRegistryStatus=prototype-product-registry-v1을 추가했다. 기존 v3 catalog reader는 추가 메타데이터를 무시하여 과거 editor-demo 프로필과 호환되고, 제품 공급은 별도 버전 검증된 ProductGameRegistry를 필수 주입받는다. 프로필의 발견 경로를 runtime 파일 자동 접근으로 사용하지 않는다. 동일 schema의 definition/정책/테마 필드를 확장한 것이 아니다.

theme-0001/0002는 여전히 design-examples-only다. 제품 초기 표현은 명시 Theme Off이며 definitionSchema 1의 필수 themeId 키를 제품 테마로 승격하지 않는다. 실제 제품 테마/실데이터는 T2 발급 절차에서 별도 처리한다. 설정 데이터 발급은 실제 Feature 구현 지원이 아니므로 지원 registry revision1/빈 목록은 유지한다.

프로필 바이트 변경은 기존 명시 exporter로 새 editor-demo 공급 snapshot을 생성했다. 이전 package/사용자 결과/감사 바이트를 보존하고 새 package만 current pointer로 선택했다. 새 package의 원본 바이트는 .gitattributes의 -text 규칙으로 보존한다. 제품 정책/구성을 기존 editor-demo manifest에 넣거나 제품 scope로 바꾸지 않았다. [Step 3 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)에 발급/정적 근거와 사용자 확인 대기를 남긴다.

# 게임별 데이터와 저장 키

- 저장 소유자는 `(gameId, slotId)`이다. 콘텐츠별 키는 `(gameId, slotId, contentId)`이며 각각 별도 필드로 전달한다. 화면 이름·themeId·contentRevision·버전을 소유 키에 포함하지 않는다. 테마·revision 변경으로 새 저장을 만들지 않는다.
- 논리 파일 키는 `saves/<gameId>/<slotId>/progress.json`이다. 예: `saves/game-0001/slot-0001/progress.json`. gameId·slotId 자체가 카테고리 prefix를 포함하므로 접두사를 중복해서 붙이지 않는다. schema 숫자를 파일명에 넣지 않는다. ID에 슬래시·역슬래시·콜론·점·제어 문자·공백·URI 인코딩 문법을 허용하지 않으며 `con`, `nul`도 등록 ID 형식이 아니므로 거부한다.
- PlatformServices가 이 논리 키를 앱의 신뢰된 저장 루트 아래에 조합한다. 절대 경로를 ID로 받지 않고 정규화 후 루트 포함 여부를 검사한다. 심볼릭 링크·실제 루트 결정·파일 권한·원자 쓰기는 Roadmap 03 구현과 기기 검증 범위이다. 호스트 검증기는 상대 키만 생성하며 실제 진행 파일은 읽거나 쓰지 않는다.
- 별도 앱/패키지는 기본 저장 루트가 달라질 수 있다. 같은 gameId가 자동으로 앱 간 데이터를 공유함을 의미하지 않는다. 같은 앱에 파생 게임 여러 개를 넣으면 위 키로 분리한다. gameId 변경은 새 소유 영역이다. 이전 게임의 저장을 자동 탐색·복사·합치지 않는다. 명시적인 게임 이전 도구는 Roadmap 03의 별도 작업이다.

# 저장 메타데이터와 호환성

최소 봉투 필드는 `saveSchema`, `gameId`, `slotId`, `contentRevision`, `numericSchema`, `timeSchema`, `payload`이다. 초기 지원 버전은 각각 saveSchema 1·numericSchema 1·timeSchema 1이며 definitionSchema와 분리한다. payload는 객체이고 내부 정확 수치·시간·원장·영수증 구조는 [수치 정책](NUMERIC_POLICY.md)·[시간 정책](TIME_POLICY.md)과 Roadmap 03에서 구체화한다. 봉투 v1 정의가 제품 serializer 구현 완료를 뜻하지 않는다.

| 입력 상황 | 처리 계약 |
|---|---|
| 다른 gameId 또는 slotId | SaveOwnerMismatch, 적용·원본 덮어쓰기 금지 |
| 지원하지 않는 saveSchema/numericSchema/timeSchema | UnsupportedSaveSchema, UnsupportedNumericSchema, UnsupportedTimeSchema; 원본 보존 |
| 저장 contentRevision과 현재 revision 다름 | CompatibilityReviewRequired; 높거나 낮다는 이유로 자동 초기화/승인하지 않음 |
| 없는 콘텐츠 ID·미지원 기능 payload | 보존된 복원 후보로 격리하고 적용 보류; 해당 수량/기록/미처리 시간 삭제 금지 |
| 기능 Off·의존성 차단 | 데이터 유지, 해당 기능 실행·정산 금지; 다시 On일 때의 정산 기여는 Phase 2/Roadmap 03에서 확정 |
| 동일 게임/슬롯/버전·유효한 ID | 복원 후보 검증의 선행 조건 충족; 완전한 상태 검증·내구성 성공을 의미하지 않음 |

지원하지 않는 버전은 읽을 수 없는 payload를 그대로 보존하고 호환 작업을 기다린다. 호환 실패를 빈 데이터나 새 게임 성공으로 반환하지 않는다. 실제 오류 표시·백업·복구 흐름은 Roadmap 03에서 확정한다.

시간 원장의 영수증 sequence·같은 시각 event sequence는 [시간 정책](TIME_POLICY.md)의 범위 검사를 따른다. 문자열 콘텐츠 ID 규칙을 정수 sequence에 적용하지 않는다. ClockEpoch는 측정 원천의 기술 토큰이며 저장 소유 키·콘텐츠 ID가 아니다. 진단에서 `gameId`, `slotId`, 구간 sequence처럼 이름 있는 필드로 보여준다. durable 영수증의 세대 구분과 재시작 시 exactly-once 보장은 Roadmap 03에서 정의하고 검증한다.

# 변경과 이전의 책임

- 기본은 ID 고정이다. 표시 이름/번역/테마 교체에 rename map을 만들지 않는다. gameId가 같아도 동작 의미가 달라지면 새 콘텐츠 ID를 발급한다.
- 불가피한 콘텐츠 ID 변경에는 sourceRevision·targetRevision·gameId와 명시적인 일대일 rename 목록을 둔다. 예: `automation-0002` → `automation-0004`. 동일 contentKind만 허용하고 이전/새 정의에 실제 존재하는 ID인지 검사한다. `upgrade-tap-0001` → `upgrade-production-0001`은 양쪽 모두 upgrade 종류이므로 명시적 계획의 후보가 될 수 있지만 자동 재분류는 하지 않는다.
- 중복 source, 중복 target(자동 합산), 자기 매핑, 연쇄/순환 매핑, 게임 간 이전을 거부한다. 각 source는 target 정의에서 제거되고 각 target은 source 정의에 없던 ID여야 한다. 임의 문자열 치환을 하지 않는다. 미매핑 삭제·kind 전환·다대일 병합은 별도의 명시적 변환 계약과 테스트가 필요하며 공통 rename으로 처리하지 않는다.
- rename 검증 성공은 실제 이전 완료가 아니다. Roadmap 03은 잔액·수량·누적 사실·구매/한도·조건 참조·원장·영수증 등 모든 참조를 후보에 함께 변환하고 무손실 검사 후 원자 적용해야 한다. 실패 시 원본·라이브 상태를 보존한다. 이 단계는 rename 계획 유효성만 호스트에서 검증한다.
- Phase 2: [체크값 기본값·초기화 적용·On/Off 보존](../03_Features/FeatureConfiguration.md)과 [의존성/지원 변경의 호환 검토](../02_Systems/GameConfiguration.md)를 확정했으며 실제 구현은 후속 Step에서 수행한다. 기존 schema 1·ID 레지스트리와 ID 정책 검증 API는 유지한다. Phase 3: 테마 선택/표현의 독립성과 파생 게임 등록. Roadmap 03: 저장/콘텐츠 revision별 변환, 미지원 데이터 보존, 복구와 원자 쓰기. Phase 1의 본 정책 순수 코드/NUnit 사용자 결과는 기존 완료 증거를 따른다.

# 검증과 완료 범위

고정 fixture로 카테고리·0001/0999/1000/9999 경계·0000/10000/다른 자릿수 거부·중복·하위 카테고리의 종류 참조·필수 필드·게임/슬롯 키 분리·표시 변경 안정성·경로 탈출 거부·봉투 호환·rename 계획을 검사한다. 오류에서도 입력을 변경하지 않는다. 실제 정의가 없으면 `design-only`와 제품 콘텐츠 미검증을 출력한다. 문서 계약과 호스트 모델 검증 완료를 Unity 제품 Unit Test·빌드·플랫폼 저장 검증 완료와 구분한다.

프로필 identifierPolicySchema 3은 이전 식별자 초안을 대체한다. 제품 정의·저장 구현이 없는 설계 단계의 수정이므로 definitionSchema/saveSchema의 초기 값 1은 유지한다. 실제 배포 후 ID 형식을 바꿀 때는 기존 저장을 조용히 새 형식으로 해석하지 않고 별도 버전·이전 계획을 마련한다. 기존 Step 6 결과는 과거 증거로 보존하고 최신 변경 결과는 [카테고리·4자리 번호 작업 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_11_FourDigitIdentifierPolicy.md)을 따른다.
