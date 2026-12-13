# 시스템 개요

## 시스템명

FeatureAvailability

## 목적

제작자 설정을 보존하면서 구현 지원·의존 관계를 반영한 실제 기능·항목 상태를 제공한다. Step 2~3의 값/그래프 계약에 이어 Step 4에서 전체 기능의 실제 상태·모든 차단 원인/경로 판정기를 작성했다. Step 5에서 항목 요구 작성/검증·독립 항목 판정과 공통 예산을 연결했다. Step 6에서 초기화 적용·현재 적용 표식/실제 기능·항목의 실행 검사와 구성 파일 경계를 작성했다. Step 7에서 Editor 창/순수 표시 모델을 작성했다. 기능 구성/제작자 창의 사용자 실행 근거는 [Phase 2 완료 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261129_02_Phase02Completion.md)을 따른다. 전체 게임 세션/실제 핸들러 연결은 후속 책임이다.

# 시스템 책임

- 체크값, 구현 지원 목록과 의존성을 서로 다른 입력으로 취급한다.
- 기능·항목의 사용 가능 상태와 차단 원인·경로, 잘못된 구성 진단을 반환한다.
- 실제 실행과 화면이 같은 평가 revision의 결과를 사용하도록 읽기 전용 판정을 공급한다.

# 시작 조건

유효 구성 후보와 실제 구현 목록이 전달되거나 기능·항목 상태 판정이 요청될 때.

# 종료 조건

FeatureStateSnapshot 또는 구성 오류를 반환했을 때.

# 관리 대상

평가 revision의 기능·항목 상태와 진단. 제작자 체크값을 변경하거나 진행 데이터를 소유하지 않는다.

# 입력

GameConfiguration의 체크값·의존 정의, 구현된 핸들러의 지원 목록, 콘텐츠별 참조 기능 목록.

# 출력

GameSession·GameState·ConditionEvaluation·StatisticsQuery·GamePresentation에서 사용할 실제 상태와 원인·경로.

# 시스템 경계

기능 제공 가능성만 판정한다. 콘텐츠 조건 달성, 구매 재화·한도 검사, 상태 변경과 저장 정책은 다른 계약이다. 상세 규칙은 [FeatureConfiguration](../03_Features/FeatureConfiguration.md)을 따른다.

## Step 7 제작자 표시 경계

- `FeatureConfigurationRow`는 실제 카탈로그 정의와 판정기의 `FeatureAvailabilityState`를 그대로 표시한다. 요청값/명시·기본 출처/구현 지원/실제 가용성을 구분하고 모든 원인과 전체 경로에 기능 이름/ID를 붙인다. UI에 판정 로직을 복제하지 않는다.
- 현재 편집의 유효 Preview와 이전 Applied.Availability를 분리해 보여준다. 손상/미검증 초안은 미확정 상태이며 오류 배너와 일반적인 Off/미구현 차단을 구분한다. 차단된 하위 기능도 숨기지 않고 편집 가능하다.
- 구성 제작자 미리보기는 제품 조립과 별도로 preview 지원 입력을 사용한다. 테스트 대역을 등록해 사용 가능으로 만들지 않는다. 실제 창의 배치/클릭/가독성과 사용자 테스트 실행은 Step 9의 별도 완료 조건이다.

## 실제 지원의 근거

- 기능 ID의 등록, 정책 클래스, asmdef, 테스트 대역의 존재는 기능 실행 지원의 증거가 아니다. 실제 조립 지점이 기능별 실행 핸들러/필수 서비스와 실행 허용 검사 연결을 명시적으로 등록할 때만 `Implemented`로 공급한다. 일부 구현/필수 서비스 누락은 `NotImplemented`이다.
- 지원 입력 자체 누락·중복·미등록 ID·잘못된 revision은 구성 오류이다. 유효한 지원 목록에서 빠진 등록 기능은 `NotImplemented`로 해석한다. 실제 제품 지원과 테스트 대역 지원은 다른 조립 문맥으로 격리하고 제작자 화면/제품 목록에 대역을 등록하지 않는다.
- FeatureConfiguration은 실제 판정/검증/적용 경계가 구현됐을 때만 지원 등록한다. Conditions는 조건 판정 서비스 구현 전까지 미구현이다. 기능별 실제 핸들러와 실행 검사 연결을 근거로 등록한다.
- 현재 `ImplementedFeatureRegistry.CreateProductSupport()`는 revision 2에 기본 제품 기능 5개를 등록한다. LocalSave와 OfflineProduction은 미등록이며, 검증된 구성에 요청 On이 있어도 실제 지원이 추가되지 않는다. `CreatePreviewSupport()`는 revision 1의 빈 목록이다. FeatureSupportInput은 조립자가 제공하는 featureId/implementationKey 등록과 제품/테스트 문맥을 보존한다. implementationKey는 구현 근거 표식이며 등록된 코드가 실제 연결됐는지 자동 증명하는 기능은 아니다. 실제 지원의 정확성은 신뢰된 조립 지점의 책임이고, 테스트 등록은 제품 목록으로 옮기지 않는다.
- 공통 조건 기반의 미구현은 조건을 사용하는 기능/항목을 차단하며 다른 독립 기능에 전파하지 않는다. 기반 요청 On 고정과 현재 구현 여부를 구분한다. 조건 소비 기능은 [Architecture](../00_Project/ARCHITECTURE.md)의 기반 의존성을 함께 검사한다.

## 결과와 진단 계약

- 정상 입력의 결과는 요청 On/Off와 출처, `Implemented`/`NotImplemented`, 실제 사용 가능 bool, 모든 차단 원인/경로를 별도 필드로 갖는다. 자체 Off와 미구현·상위 차단이 겹치면 하나의 상태 문자열로 원인을 잃지 않는다.
- 원인은 `(causeFeatureId, RequestedOff 또는 NotImplemented)`로 식별한다. 같은 ID의 Off와 미구현은 별개의 원인이며 각각 보존한다. 대상→요구 기능→원인 순의 전체 ID 경로를 포함한다. 자체 원인은 길이 1 경로이다. 같은 원인·같은 경로만 중복 제거하고 다이아몬드의 다른 경로는 보존한다.
- 노드/간선 입력 순서와 문화권에 관계없이 ID Ordinal, 원인 종류 RequestedOff→NotImplemented, 경로 ID의 사전순으로 정렬한다. 구조 검증은 Off·미연결 노드도 포함한 전체 그래프에 수행하며 오류가 있으면 부분 평가 결과를 게시하지 않는다.
- 오류 진단은 코드·대상 ID·필드/배열 위치·참조/원인 ID·경로와 가능한 revision을 가진다. 구조 오류(`UnknownFeature`, `DuplicateFeature`, `SelfDependency`, `DependencyCycle`, `DuplicateDependency`, `InvalidRequirementKind`)와 정상적인 사용 불가 원인(`RequestedOff`, `NotImplemented`)을 구분한다. 파싱 실패로 ID를 알 수 없을 때는 필드 위치와 원문 토큰 정보를 사용한다.
- 평가 결과는 gameId·contentRevision·graphRevision·supportRevision·policyRevision과 평가 소유 문맥/증가 evaluationRevision에 귀속된다. evaluationRevision은 소유 문맥 안에서 1~2147483647, 새 후보 평가마다 증가하며 최댓값에서는 명시적 실패한다. 재열기/새 소유 문맥의 같은 숫자는 같은 평가가 아니다. 결과에 파일 경로나 Unity 객체를 판정 키로 넣지 않는다.
- 제작자 미리보기와 적용/실행은 서로 다른 평가 소유 문맥을 사용한다. 미리보기 재평가가 현재 적용 결과를 낡게 만들지 않으며, 화면은 적용값과 미적용 미리보기값을 명확히 구분한다. 실행은 게시된 적용 후보와 평가만 참조한다.
- 실행 허용 검사는 적용된 바로 그 불변 후보/평가 문맥을 확인한다. 후보값·revision·소유 문맥이 다르거나 오래된 결과면 `StaleFeatureEvaluation`으로 거부한다. 체크값 bool만으로 실행할 수 있는 우회 API를 만들지 않는다. 실제 호출부가 아직 없으면 연결 대기 항목으로 기록하고 대역 성공을 제품 실행 성공으로 보고하지 않는다.

## 순수 기능 판정 진입점

- `FeatureAvailabilityEvaluator.Evaluate(configuration, graph, owner, evaluationRevision)`는 Step 2에서 검증된 불변 구성과 Step 3의 검증된 그래프를 받아 `FeatureValidationResult<FeatureAvailabilitySnapshot>`을 반환한다. 전체 노드 집합·graphRevision·선택 항목 ID/지원 목록 일치·게임/schema·평가 문맥/번호를 확인한다. 전체 콘텐츠/기반 분류 검증은 기존 구성 검증기의 책임이며 이 API가 원본 로더를 대신하지 않는다.
- 정상적인 사용 불가도 성공적인 평가이다. 각 FeatureAvailabilityState는 원래 FeatureSelection(요청값·명시/기본 출처·구현 지원), 실제 IsAvailable과 FeatureBlockReason 목록을 보존한다. 구조/입력 오류·불일치·예산 초과는 후보 없는 오류이며 일부 기능 결과를 반환하지 않는다.
- 요구 기능부터 계산한 모든 원인 경로를 대상에 접두 연결한다. 자체 Off와 미구현을 각각 추가하며, 자체가 막혀도 모든 요구의 원인 수집을 생략하지 않는다. 원인은 (causeFeatureId, kind)로 묶고 동일 경로만 중복 제거한다. 부모의 일반적인 사용 불가를 부모 Off로 바꾸지 않는다.
- 모든 대상/원인은 ID Ordinal, 같은 원인의 종류는 RequestedOff→NotImplemented, 경로는 ID 사전순으로 제공한다. 실제 상태는 자체 요청/지원과 모든 요구가 충족되어 원인이 없을 때에만 사용 가능이다. 구성이나 과거 평가 결과의 요청값을 변경하지 않는다.
- 평가 전체의 실제 원인 경로 ID 토큰을 공유하여 최대 100000까지 허용한다. 같은 원인의 두 종류도 별도 출력 경로로 센다. 초과를 검사한 후 경로 목록을 확장하며 실패한 평가의 로컬 중간 결과를 게시하지 않는다. FeatureAvailabilitySnapshot.PathTokens는 기능과 항목 원인 경로를 합친 최종 비용이다. Step 5 항목 계산도 같은 PathBudget을 사용하며, 초과하면 전체 평가를 실패시킨다.
- 출력 Stamp는 입력 구성의 게임/schema·구성/그래프/지원/정책 revision과 순수 owner Scope/evaluationRevision을 함께 가진다. 순수 판정기는 번호를 발급하거나 전역 최신값을 변경하지 않는다. 번호 증가/고갈·편집/적용 문맥 분리·낡은 결과 거부·제품/테스트 조립의 신뢰는 Step 6의 적용/실행 경계에서 연결한다. 결과 DTO를 만드는 것만으로 실행 권한이 생기지 않는다.

## 항목 판정과 요구 작성

- FeatureItemRequirementBuilder는 기존 카탈로그에서 역할의 ID를 찾아 통계 영역·자동 구매/구매 한도 대상·조건/효과·인벤토리 사용의 요구를 작성한다. 조건 참조/효과 기능 목록은 각각 필수 입력이며 둘의 중복은 한 요구로 합친다. 아직 직렬화되지 않은 미래 콘텐츠의 참조를 자동 추측하지 않는다.
- 기존 구성 검증기는 탭/자동화 통계·구매 대상·아이템 효과의 필수 요구 누락과 인벤토리 콘텐츠 종류를 검사한다. FeatureAvailabilityEvaluator는 Step 2 검증 후보의 Items를 사용하며 필수/중복 키·소유/추가 요구·콘텐츠 참조·예산도 재검사한다. DTO 직접 생성이 역할 검증을 대신하지 않는다.
- 항목은 소유 기능과 추가 요구가 모두 제공 가능해야 한다. 모든 원인을 합치되 항목 차단을 기능/독립 항목으로 되돌리지 않는다. FeatureAvailabilitySnapshot.Items와 Features는 같은 stamp/호출 결과이며 원자적으로 반환한다. 항목 입력/예산 실패에는 부분 기능 결과도 반환하지 않는다.
- 원인 경로는 요구 기능에서 원인으로 가는 실제 featureId 경로이다. 항목 키(소유 ID+contentId 또는 areaKey)는 Requirement에 별도로 보존한다. 같은 원인이라도 소유 기능과 추가 요구를 거친 다른 경로는 유지하고 동일 경로만 제거한다. 항목은 소유 ID·contentId·areaKey Ordinal 순서이고 오류 위치는 원본 배열 기준이다.
- 항목의 IsAvailable은 기능상 제공 가능성만 뜻한다. 조건 미달·지불 불가·구매 한도 도달·잠금·아이템 소비/효과 성공을 이 bool이나 기능 차단 원인으로 바꾸지 않는다. 진행 수량을 입력/소유하지 않아 차감/삭제를 수행하지 않는다. 실제 차단 시 소비/효과 호출 0회와 수량 보존은 실행 경계/실제 핸들러에서 검증한다.
- 실제 콘텐츠 serializer/생산·구매/조건/아이템 핸들러는 후속 단계에서 이 타입 작성/판정 경계에 연결한다. 샘플 테스트 입력을 실제 제작자 데이터 검증/실행 완료로 계산하지 않는다.

## 그래프와 항목 입력의 안전 한계

- 제품 의존 그래프는 Architecture의 부모·추가·기반 요구를 단일 원본으로 구현한다. 각 간선은 `Parent`/`Additional`/`Foundation` 중 하나이며 같은 대상/요구 쌍의 중복도 오류이다. GameConfiguration이 graphRevision과 유효성 검사를 묶어 공급한다. asmdef/System 참조 그래프를 기능 그래프로 사용하지 않는다.
- 원본은 [FeatureDependencies.json](../../Assets/MorakMorak/Configuration/FeatureDependencies.json)의 graphSchema 1·graphRevision·dependencies이다. 간선의 featureId/requiredFeatureId는 등록된 ID이고 kind는 위 3개 문자열의 정확한 일치만 허용한다. 노드 배열을 중복 저장하지 않는다. 파싱 완료 값은 `FeatureDependencyGraph.FromDefinition(value, catalog)`에 전달하며 실제 파일/엄격 파서 연결은 후속 Step 책임이다.
- `FeatureDependencyGraph`는 비공개 생성자로 전체 검증 후에만 생성한다. `Validate(nodes, dependencies, revision)`는 고정 소규모 그래프용 구조 검증 진입점이고 제품 원본 진입점은 카탈로그 전체를 노드로 사용한다. 평가기가 구성과 결합할 때 노드 집합/graphRevision의 일치를 확인해야 하며 일부 노드만 가진 일반 그래프를 제품 전체 그래프로 간주하지 않는다.
- 구조 검사는 선택값을 입력받지 않으므로 Off/미연결 부분도 검사한다. 자기 참조/순환 오류는 원본 간선 위치와 대상/요구 ID·닫힌 경로를 반환한다. 닫힌 진단 경로는 시작 노드 반복을 포함해 최대 노드 수+1이며 유효 관계 경로와 구분한다. 정상 결과는 요구 기능 우선·동시에 준비된 노드는 Ordinal 최소 ID 우선의 결정적 평가 순서이다.
- 초기 검사 프로필은 기능 256개·간선 2,048개·콘텐츠 판정 항목 4,096개·항목당 추가 요구 256개까지이다. 정상 제품 30개 기능의 수용과 제한된 검사 비용을 위한 초기 보호 한계이며 성능 측정/모바일 보증이 아니다. ID 발급 상한이나 수치 연산 1,024회와 관계없다.
- 경로는 전체 평가에서 최대 100,000개 ID 토큰까지 생성한다. 경로 길이는 기능 수 이하이며 경로 순회/추가 전 누적 한계를 검사한다. 한계를 넘으면 `FeatureEvaluationBudgetExceeded`로 평가 전체를 실패시키고 이전 결과를 보존한다. 일부 경로 생략·잘림을 완전한 원인 결과로 반환하지 않는다. 노드/간선/항목 한계 초과도 같은 명시적 실패로 처리한다.
- 구조 검증은 각 노드의 자기 경로를 포함한 모든 대상→조상 경로의 총 ID 토큰 비용을 DAG 동적 계산으로 먼저 검사한다. 공통 조상을 여러 경로로 지나는 기여도 각각 센다. `FindPaths(target, cause)`는 유효 그래프에서 해당 원인까지의 모든 관계 경로를 Ordinal 사전순으로 반환하며 무관한 두 노드는 빈 목록, 없는 노드는 오류이다. Step 3의 구조 비용은 전체 실제 상태 평가를 대신하지 않는다. Step 4에서 Off/미구현 원인·항목 경로를 생성할 때도 평가 단위의 공유 예산을 적용해야 한다.
- 항목은 소유 기능·해당 게임 내 항목 키·참조 조건/효과의 추가 요구 목록을 별도 입력으로 받는다. 소유 기능과 추가 요구 모두 사용 가능해야 한다. 중복 키/요구·없는 소유/대상·잘못된 ID는 오류이고 항목 하나의 정상적인 차단은 독립 항목이나 기능 전체를 차단하지 않는다.
- 콘텐츠 항목 키는 기존 콘텐츠 ID를 재사용한다. 통계 영역처럼 콘텐츠 ID가 없는 고정 영역은 소유 기능 ID와 `overall`/`tap`/`automation`의 제한된 영역 키 조합으로 구분하며 새 영구 콘텐츠 ID를 임의 발급하지 않는다. 조건 참조 기능과 효과 대상 기능을 각각 요구 목록에 포함한다. 실제 조건 값·가격·구매 한도·아이템 소비는 평가하지 않는다.

# 관련 System

- [GameConfiguration](GameConfiguration.md)
- [GameSession](GameSession.md)
- [GameState](GameState.md)
- [ConditionEvaluation](ConditionEvaluation.md)
- [StatisticsQuery](StatisticsQuery.md)
- [GamePresentation](GamePresentation.md)

# 제약 사항

Step 6 실행 경계는 Application FeatureConfigurationWorkspace의 단일 AppliedFeatureConfiguration.Availability를 사용한다. 미리보기 결과나 숫자만 같은 외부 표식으로 실행할 수 없고, 항목 명령은 ExecuteItem에서 소유/항목 키와 해당 항목 상태도 검사한다. 검사 성공 결과는 실행 콜백 호출의 영수증이며 실제 구매/생산/소비/저장 성공을 뜻하지 않는다. 판정 DTO의 public 생성은 실행 권한을 발급하지 않는다.

Core의 순수 판정이다. 기능 의존 그래프와 어셈블리 참조 그래프를 혼동하지 않는다. 기본 체크값·라이브 적용 정책은 FeatureConfiguration, 구성 호환은 GameConfiguration을 따른다. 기본 게임 명령은 아래 실제 조립 기록을 따른다. 진행 저장·오프라인 지원 등록은 해당 서비스의 조립과 검증을 전제로 한다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.


## Phase 2 Step 6 실행 사전 검사

FeatureConfigurationWorkspace.CheckFeature/CheckItem은 기존 ExecuteFeature/ExecuteItem과 같은 내부 검사를 재사용하는 부작용 없는 admission이다. 실제 핸들러 실행/게임 게시 영수증으로 승격하지 않는다. GameSession은 입력 전 admission과 실제 도메인 진입의 최종 Execute를 구분하고 같은 private Applied를 유지한다. 순서/진단·실패 보존과 테스트는 [Step 6 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을 따른다.
## Step 8 제품 지원 revision 2

ImplementedFeatureRegistry.CreateProductSupport는 FeatureConfiguration(0001)·Resource(0005)·TapResource(0006)·AutomaticProduction(0007)·AutomationPurchase(0008)의5개를 등록한다. 같은 제품 조립에서 private 구성 workspace·자원 조회·실제 Tap/Purchase/Tick과 실행 게이트를 연결한다. Conditions(0027)는 필수 Requested 기본값을 유지하지만 실제 공통 조건 서비스가 없어 NotImplemented로 남는다. 현재 네 기본 게임 기능의 정의된 의존성은 모두 지원하며, 미구현 Conditions 소비 기능은 활성화하지 않는다. 정의되지 않은 전역 차단이나 임의 AND/OR 조건 정책을 추가하지 않는다.

CreatePreviewSupport는 revision1/빈 목록으로 고정하여 editor-demo package와 구성 제작자 미리보기에 제품 핸들러를 공급하지 않는다. 기존 미지원 테스트도 명시 preview 입력으로 격리했다. 제품 조립은 테스트 지원/등록 인수를 받지 않고 실제 제품 registry만 사용한다. [Step 8 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을 따른다.
