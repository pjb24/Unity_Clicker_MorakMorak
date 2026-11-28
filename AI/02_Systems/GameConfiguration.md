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

- 기능 구성의 제작자 원본은 UTF-8 JSON의 기존 `definitionSchema: 1` 객체이다. 필수 필드는 `definitionSchema`, `gameId`, `contentRevision`, `themeId`, `featureFlags`, `contents`이며 기존 이름·타입·의미를 유지한다. `featureFlags` 항목은 `id`와 bool `requested`이다. 부분 목록 허용과 기반 고정값은 [FeatureConfiguration](../03_Features/FeatureConfiguration.md)을 따른다.
- Phase 2는 새 제품 콘텐츠·게임·테마를 발급하지 않는다. themeId는 기존 ID 검증만 수행하며 샘플 테마 ID의 존재를 실제 테마 지원으로 표시하지 않는다. 빈 contents도 ID 계약상 허용하며 실제 플레이 가능한 정의를 뜻하지 않는다.
- 중복 JSON 키·필수 필드/타입 오류·미등록 ID·중복 ID·잘못된 참조·지원하지 않는 schema를 거부한다. v1에 정의되지 않은 속성은 `UnknownConfigurationField`로 거부하여 읽기/재저장 시 손실을 방지한다. 기존 IdentifierPolicy는 최소 구조 검사이므로 제품 로더의 엄격 파싱과 기반 Off 검사 성공까지 보증하지 않는다.
- 기존 schema 1 최소 계약을 바꾸지 않고 상위 기능 구성 검증을 추가한다. 새 직렬화 필드가 필요하면 버전/읽기/이전 계약을 먼저 정한다. Phase 2에서 schema 1 파일을 무음 확장하거나 기존 389개 정책 테스트의 기대값을 바꾸지 않는다.
- 파일 선택·읽기/쓰기·JSON 구문/타입 변환은 Infrastructure의 정의 입출력 경계가 담당한다. Core는 경로·Unity 객체 없이 분리된 값만 받는다. Editor는 이 입출력 경계와 순수 검증을 사용하고 별도 파서/판정 원본을 만들지 않는다.
- 저장은 명시적 동작이며 JSON 전체 검증 후 같은 디렉터리의 임시 파일에 쓰고 다시 읽어 검증한 다음 원자 교체한다. 실패 시 이전 대상 파일을 유지하고 오류를 반환한다. 파일이 없으면 명시적 새 파일 생성만 허용하며 기존 파일 덮어쓰기를 생성 성공으로 대체하지 않는다. 외부 변경/쓰기 충돌도 거부한다. 이 동작은 제작자 구성 파일에 한정하며 기기의 진행 저장 내구성을 뜻하지 않는다.
- 왕복 보존 대상은 필드 값·명시값/누락·ID·contents 참조이다. 공백·속성 순서 등 바이트 동일성을 요구하지 않는다. featureFlags/contents 정렬로 ID를 재발급하지 않는다. 항목별 기능 요구는 Phase 2에서 별도 타입 입력으로 검증하며 v1 contents에 미정 필드를 추가하지 않는다. 실제 콘텐츠 serializer 연결은 Phase 3 이후 해당 정의 schema 작업이다.

## revision·후보 적용·호환 책임

- `contentRevision`은 구성 revision으로 재사용한다. gameId별 1~2147483647 정수이며 요청값의 존재/값·콘텐츠 동작 정의가 변경되면 증가한다. 단순 읽기/동일 값 저장은 올리지 않는다. 같은 revision에 다른 정의를 적용하거나 낮은 revision으로 되돌리는 요청은 거부한다. 최댓값에서는 `ConfigurationRevisionExhausted`로 실패하며 순환하지 않는다.
- 고정 의존 정의 `graphRevision`, 명시적 지원 목록 `supportRevision`, 기본값/해석 `policyRevision`도 각각 1~2147483647 정수로 분리한다. 최초 제품 계약은 각 1부터 시작하며 내용이 바뀌면 증가한다. 지원 목록은 구성 파일에서 제작자가 입력하지 않는다. registry/기반 분류 변경은 policyRevision, 간선/요구 변경은 graphRevision, 실제 핸들러 지원 변경은 supportRevision에 반영한다. 같은 번호의 다른 내용은 충돌이다.
- 유효 후보는 gameId·구성/그래프/지원/정책 revision과 불변 값 전체를 묶는다. 모든 컬렉션을 복사하고 가변 원본을 노출하지 않는다. 평가 결과의 수명과 오래된 결과 거부는 [FeatureAvailability](FeatureAvailability.md)를 따른다.
- 적용 허용 수명은 초기화 전 후보 준비/초기화 중 하나로 제한한다. 실행·중단·종료 중 거부와 편집/저장의 의미는 FeatureConfiguration을 따른다. 읽기/검증/호환/게시 중 하나라도 실패하면 후보 전체를 버리고 이전 적용값을 유지한다. 실제 세션 게시 권한은 GameSession에만 둔다.
- 이전 구성·진행 데이터와 contentRevision 또는 graph/support/policy revision이 달라지면 `CompatibilityReviewRequired`를 반환한다. 진행 데이터가 전혀 없는 명시적 새 세션은 유효 후보로 시작할 수 있다. 진행 데이터의 존재/호환 메타데이터가 미확인이면 새 게임으로 간주하지 않는다.
- 표시 이름·번역만 변경하고 ID/동작/요청값이 동일하면 기존 ID/동작 revision을 유지한다. On/Off 전환·기능/콘텐츠 추가/삭제·실제 지원/의존성 변화·ID 변경은 기존 데이터가 있을 때 자동 호환으로 승인하지 않는다. ID rename 유효성은 IdentifierPolicy를 재사용하고 실제 무손실 이전은 Roadmap 03에 맡긴다.
- saveSchema 1에는 graph/support/policy revision 필드가 없다. Phase 2에서 이 필드를 저장 파일에 몰래 추가하지 않는다. 후속 저장 구현은 어떤 구성 묶음으로 생성된 데이터인지 검증할 메타데이터와 schema/이전 계약을 정해야 하며, 이전 출처가 불명확하면 호환 검토로 보류한다.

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
- ConfigurationFileStore는 전용 구성 루트 아래 상대 JSON 키만 받는다. UTF-8·SHA256 읽기 version, 같은 디렉터리 임시 쓰기/재읽기, 새 파일 Move/기존 파일 Replace를 사용한다. 초기 읽은 version과 다르면 거부하고 실패를 빈 구성으로 대체하지 않는다. 협조 저장자 간에는 전용 lock 파일 핸들을 사용한다. OS의 원자 교체는 비협조 외부 프로세스와의 완전한 compare-and-swap이나 기기 진행 저장의 내구성 보장이 아니며, 최종 version 확인 이후의 비협조 경합/링크 경로/전원 장애 검증을 완료한 것으로 보고하지 않는다.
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

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.

