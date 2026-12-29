# 목적

진행 저장의 소유·해석 출처·복원 후보 계약을 관리한다. 공통 ID/봉투 버전은 [식별자 정책](IDENTIFIER_POLICY.md), 정확 수치는 [수치 정책](NUMERIC_POLICY.md), 시간 원천/단위는 [시간 정책](TIME_POLICY.md)을 참조하며 규칙을 복제하지 않는다.

# 적용 상태와 경계

Roadmap03 Phase1에서 논리 필드와 호환·이전, 저장 요청과 파일 복구, 영속 구간과 정산 확정, 기계 형식과 한도를 정의했다. 자동 저장 간격은 사용자 선택에 따라 30초다. 진행 serializer·저장 포트·복원 적용·오프라인 서비스는 Phase2에서 구현한다.

- 최종 진행 파일은 기존 7필드 봉투 안에 `payload.provenance/state/facts/time/observation/lifecycle/capture/ledger`의 8개 필수 영역을 둔다. 세부 배치는 [저장 정책 프로필](SAVE_POLICY.json)의 `objects`를 따른다.
- 정책 프로필의 `profileSchema`와 진행 파일의 `saveSchema`는 각각 1이다. 저장 정책 JSON은 진행 파일의 해석과 검증 기준을 정의한다.
- 오프라인 배율과 상한은 [오프라인 생산](../03_Features/OfflineProduction.md)과 [오프라인 정책 프로필](OFFLINE_POLICY.json)을 따른다. 확인하지 못한 출처는 0이나 기본값·현재값으로 채우지 않는다.

# 소유와 최소 봉투

소유 원본은 [Identifier의 게임별 데이터와 저장 키](IDENTIFIER_POLICY.md)다. 신뢰된 요청의 `(gameId,slotId)`, 논리 키의 두 ID, 봉투의 두 ID가 모두 일치해야 한다. gameId는 같은 캡처의 유효 구성/게임 문맥에서도 일치해야 한다. slotId는 저장 요청자가 명시적으로 공급하며 현재 게임 root/메모리 Scope에 존재하는 값으로 추정하지 않는다.

게임/슬롯 ID는 해당 종류의 등록 형식·Ordinal 비교를 따른다. 논리 키 `saves/<gameId>/<slotId>/progress.json`는 검증된 두 ID에서 만든다. 절대 경로/표시 이름·themeId·revision·앱 applicationId를 소유 키로 사용하지 않는다. 저장 루트의 물리 경로·포트는 PlatformServices 책임이다. 예시 slot-0001은 기본 슬롯 선택/제품 슬롯 발급이 아니다.

아래 봉투7개 필드는 모두 필수다. 추가적인 최상위 필드/미지원 확장 처리와 최종 JSON 구문 규칙은2-6/6에서 다룬다.

|논리 필드|실제 원본|타입·정규형/범위·현재 지원|누락/불일치·역할|
|---|---|---|---|
|saveSchema|Identifier 정책의 저장 형식 버전|JSON 정수1~2147483647, 현재 지원1|누락 MissingField, 잘못된 타입/범위 InvalidVersion, 미지원 UnsupportedSaveSchema. definitionSchema와 다름|
|gameId|같은 SessionSnapshot.Definition.Configuration.Revision.GameId 및 요청 소유자|문자열, game 종류의 기존 ID 계약|누락/잘못된 ID 거부, 요청/경로/구성과 다른 소유는 SaveOwnerMismatch|
|slotId|신뢰된 저장/복원 요청의 명시 슬롯|문자열, slot 종류의 기존 ID 계약|없는 슬롯을 기본 슬롯으로 채우지 않음. 요청/경로와 다른 소유는 SaveOwnerMismatch|
|contentRevision|같은 유효 구성의 FeatureRevisionStamp.ContentRevision|JSON 정수1~2147483647|콘텐츠/밸런스/체크값 묶음 버전. 게임 상태 게시 revision이 아님. 현재 구성과 다르면 CompatibilityReviewRequired|
|numericSchema|같은 캡처에 적용된 지원 수치 계약|JSON 정수1~2147483647, 현재 지원1|미지원 UnsupportedNumericSchema. 개별 수치 정규형/왕복 검증은 별도|
|timeSchema|같은 캡처에 적용된 지원 시간 계약|JSON 정수1~2147483647, 현재 지원1|미지원 UnsupportedTimeSchema. 단조 Counter의 새 실행 재사용을 허가하지 않음|
|payload|같은 캡처의 게임 진행 값 후보|객체, null/배열/스칼라 거부|누락 MissingField/모양 오류 InvalidShape. header 유효만으로 전체 진행 복원 성공이 되지 않음|

JSON 정수 필드에 bool·문자열·소수/과학 표기 실수를 받지 않는다. 누락·null·0은 미확인 버전을 대신하는 센티널이 아니다. 높은 버전이나 같은 ID라는 이유만으로 초기화·이전·적용을 승인하지 않는다.

# 출처 메타데이터 필드

아래 필드는 `payload.provenance` 아래 논리 경로다. 각 행은 표기한 경우 외에는 필수이며 같은 유효 root의 Applied.Candidate와 Definition 및 그 검증 원본에서 함께 캡처한다. 후보 Draft/다른 세션·다른 관측 시점의 값을 섞지 않는다.

여기서 양수 버전은 JSON 정수1~2147483647, hex identity는 소문자 ASCII `[0-9a-f]`64자다. canonical identity는 아래 정규형 절의 **기존 생성 결과와 Ordinal 완전 일치하는 문자열**만 유효하다. 문자열/파일 전체 길이·깊이·노드 예산 수치는 Step6에서 별도로 확정한다. 새 예산 값을 이번 필드 설계의 기본값으로 만들지 않는다.

|필드|실제 원본/공급 책임|타입·범위/정규형|필수/선택·역할/검증|
|---|---|---|---|
|definitionSchema|Definition.Configuration.Revision.DefinitionSchema|양수 버전, 현재 지원1|필수. 정의 입력 해석 버전, saveSchema와 분리|
|graphRevision|Applied.Candidate.Configuration.Revision.GraphRevision 및 같은 Candidate.Graph.Revision|양수 버전|필수. 두 원본이 다르면 캡처 후보 거부|
|supportRevision|같은 FeatureRevisionStamp.SupportRevision|양수 버전|필수. 현재 실제 지원 묶음의 버전. 제작자 체크값으로 생성하지 않음|
|identifierPolicyRevision|같은 FeatureRevisionStamp.PolicyRevision|양수 버전, 현재 바인딩은 식별자 정책3|필수. 원래 이름 PolicyRevision을 저장 논리명에서 구분. 프로토타입 policyRevision으로 덮어쓰지 않음|
|registryRevision|Definition.RegistryRevision|양수 버전|필수. 제품 game registry 출처 버전. 현재 registry에서 gameId의 product/active 여부도 별도로 검증|
|configurationIdentity|Applied.Candidate.Identity.Definition|canonical identity 문자열|필수. 명시 flag·content/참조·항목 요구의 의미. ThemeId/표시 순서·원본 바이트 hash와 다름|
|graphIdentity|같은 Candidate.Identity.Graph|canonical identity 문자열|필수. 전체 노드/간선·의존 종류의 의미. graphRevision만 같다고 내용을 같다고 보지 않음|
|supportIdentity|같은 Candidate.Identity.Support|canonical identity 문자열|필수. Product/Test 분류와 featureId/implementationKey 목록의 의미. 지원 권한 자체가 아님|
|featurePolicyIdentity|같은 Candidate.Identity.Policy|canonical identity 문자열|필수. featureId/문서명/필수 기반 분류. 전체 식별자 프로필 파일의 hash가 아님|
|isTestSupport|Definition.Configuration.IsTestSupport 및 같은 Candidate.Configuration|JSON bool, 제품 진행은 false|필수. true면 TestFeatureSupportNotAllowed. false 하나만으로 제품 registry/실제 서비스 검증을 대신하지 않음|
|prototypePolicySchema|엄격하게 검증한 PrototypePolicyDocument.Input의 prototypePolicySchema와 지원 reader|양수 버전, 현재 지원1|필수. 현재 PrototypePolicySnapshot에는 이 필드가 없으므로 Phase2 캡처 공급에서 원본 결합 필요. Revision/identity로 추정하지 않음|
|prototypePolicyRevision|Definition.Policy.Revision|양수 버전|필수. 가격·생산/주기·입력/레이아웃의 별도 프로토타입 정책 버전|
|policySourceVersion|Definition.PolicySourceVersion, 같은 PrototypePolicyDocument.Version|Base64 정규 문자열: decode32byte·표준 re-encode 완전 일치(44문자)|필수. 원본 bytes의 SHA256. 의미 identity·저장 파일 세대/쓰기 version이 아님. 공백/다른 인코딩의 hash로 자동 보정하지 않음|
|policyIdentity|Definition.PolicyIdentity, 같은 정책의 PrototypePolicyIdentity.Compute 결과|hex identity|필수. 정규 ExactValue·정렬된 정책 값의 의미 hash. 원문 공백/BOM/분수 표기를 역산하지 않음|
|definitionIdentity|Definition.DefinitionIdentity 및 GameplayStamp.DefinitionIdentity|hex identity|필수. gameId+정책 의미+전체 기능 선택/명시·기본 출처의 결합. 다른 버전/graph/support 전체를 대신하지 않음|
|policySourceKey|Definition.PolicySourceKey / 같은 Document.Key|문자열, 있으면 null/빈 값/공백만인 값 거부, 원본을 trim/개명하지 않음|선택. 출처 표시/추적용이며 생략 가능, 생략이 나머지 필수 출처를 대체하지 않음. 저장 소유/파일 접근 권한이 아니고 이 값으로 자동 파일 IO를 시작하지 않음|

기존 타입에는 이 필드들의 **영속 DTO/일관 캡처 포트가 없다**. PrototypePolicySchema의 검증 원본 결합, 슬롯 입력, 같은 Applied/Definition의 출처를 불변 값으로 내보내는 경계는 Phase2 구현이다. 현재 코드에 이미 존재한다고 보고하지 않는다.

# identity 정규형과 비교 원칙

## 기존 의미 문자열

ConfigurationBundleIdentity의 Definition/Graph/Support/Policy는 hash가 아닌 길이 접두 문자열이다. 해당 helper가 사용하는 `Row`는 C# UTF-16 string.Length의 InvariantCulture 십진 길이와 `:`·값을 연결하고, null은 `-1:`로 구분한다. `Set`은 Row들의 StringComparer.Ordinal 정렬 후 다시 Row로 연결한다. 그대로 보존/비교하며 trim·재정렬·Unicode 정규화·JSON 원문 hash로 대체하지 않는다.

- Definition: 명시 flag의 On/Off, content ID와 참조(expectedKind 포함), 항목 owner/content/area/추가 요구. 누락 flag의 기본 출처 전체는 DefinitionIdentity의 별도 결합에도 들어간다.
- Graph: 모든 feature 노드와 feature/required/kind 간선.
- Support: Product/Test와 feature/implementationKey 목록.
- Policy: feature ID·문서명·필수/선택 분류. 이 값만으로 식별자 categories/theme 레지스트리 전체가 동일하다고 주장하지 않는다. 지원 식별자 schema/실제 ID 검증은 별도로 수행한다.

위 문자열은 **같은 적용 원본에서 기존 helper가 생성한 값**이 원본이다. 저장 reader가 임의 문자열을 신뢰된 의미 identity로 승인하는 것이 아니다. 원래 해석 원본/환경을 확보할 수 없으면 검증된 현재값으로 덮어쓰지 않고 CompatibilityReviewRequired로 보존·검토한다. 원본 확보/이전 경로와 세부 호환 행렬은2-5~2-6에서 정한다.

## 원본 bytes와 정책 의미

PrototypePolicyIdentity.Compute는 현재 정책의 resource/자동화·정확 값·이름·입력/레이아웃을 정규형으로 연결한 UTF-8 SHA256의 소문자 hex를 만든다. Binding은 gameId·이 정책 identity와 정렬된 전체 feature의 Requested/IsExplicit를 결합한다. 저장에서 임의의 새 hash 알고리즘·메모리 GetHashCode·인스턴스 주소로 대체하지 않는다.

policySourceVersion은 TextAssetSource/ConfigurationFileStore가 읽은 **원본 bytes 그대로**의 SHA256을 Base64로 표현한다. BOM/줄 끝/공백 차이와 실제 정책 값 차이는 구분한다. 바이트 hash 차이만으로 의미 변경을 확정하지 않으며, 반대로 바이트 hash만 같다고 소유/버전/전체 의미 검사를 생략하지 않는다. sourceKey의 표시/경로 변경도 새 저장 소유자를 만들지 않는다.

모든 identity/hash는 일관성/출처 추적용이다. 서명·시간 조작 방지·실제 파일 내구성·실행 권한을 증명하지 않는다. 한 문자열에 전체 호환성을 압축하지 않고 관련 버전·의미·원본을 각각 검증한다.

# 필드 누락·모순과 진단 계약

아래는 Step2-1의 구조/출처 검증 기대값이다. 읽기/격리/이전/재시도 전체 행렬과 검증 우선순위는2-4~2-6에서 종합한다. 실패 결과는 원본 bytes·기존 라이브 상태를 변경하지 않으며 새 게임 성공/0값으로 바꾸지 않는다.

|조건|필드 경로/기대 결과|
|---|---|
|헤더 필드 누락, payload 객체가 아님|해당 헤더 경로 MissingField 또는 payload InvalidShape, 적용 금지|
|game/slot 문법 오류 또는 종류 대체|해당 ID 경로 InvalidIdentifier, 키 생성/적용 금지|
|신뢰 요청·논리 키·봉투/구성의 gameId/slotId 불일치|gameId/slotId의 SaveOwnerMismatch, 다른 소유 저장을 덮어쓰지 않음|
|버전에 문자열/bool/소수·음수/0/Int32 초과|해당 경로 InvalidVersion, schema로 자동 변환하지 않음|
|지원하지 않는 save/numeric/time schema|기존 UnsupportedSaveSchema/UnsupportedNumericSchema/UnsupportedTimeSchema, 원본 보존|
|미지원 definitionSchema/prototypePolicySchema|각 출처 경로의 UnsupportedDefinitionSchema/UnsupportedPrototypePolicySchema, 읽을 수 있는 버전으로 추정하지 않음|
|필수 provenance 전체/일부가 없음 또는 원래 해석 출처 불명|누락 경로와 CompatibilityReviewRequired. 현재 환경 revision/identity를 채워 넣지 않음. 기존 최소 봉투만 통과한 fixture도 전체 진행 복원 성공 아님|
|provenance가 존재하지만 null/배열/스칼라임|payload.provenance의 InvalidSaveProvenance, 객체인 것처럼 강제 변환하지 않음|
|provenance의 잘못된 타입/버전, 대문자/잘못된 길이 hex, 비정규 Base64|해당 provenance 경로의 InvalidSaveProvenance, 보정/부분 적용 금지|
|한 캡처의 Definition/Applied/게임 stamp 또는 graph 원본이 모순|모순 경로의 InconsistentSaveProvenance, 캡처 후보 거부|
|같은 revision 주장인데 원래 출처 의미 문자열과 모순|모순 경로의 InconsistentSaveProvenance, 검증된 값으로 위장해 재작성하지 않음|
|각 원본은 유효하나 저장/현재 구성의 버전·의미가 다름|CompatibilityReviewRequired, 자동 승격/초기화 금지. 세부 조합은2-5|
|원본 bytes/SourceVersion만 다르고 검증된 의미/버전은 같음|바이트 출처 차이를 기록, 이 차이 단독으로 동작 불일치라고 단정하지 않음. 나머지 후보 검증/2-5 판정을 계속 요구|
|테스트 지원 true, 또는 현재 owner가 제품/active가 아님|TestFeatureSupportNotAllowed 또는 UnregisteredProductGame, 제품 진행 적용 금지|
|모든 소유/버전/출처 구조 검증 성공|메타데이터 선행 조건만 충족. 상태/기록/시간 검증·서비스 가용성·복원 적용·durable 성공은 아직 별도|

InvalidSaveProvenance/InconsistentSaveProvenance는 이 설계에서 정한 **예정 진단명**이며 현재 제품 오류 API가 이미 구현되었다는 뜻이 아니다. 기계 진단/fixture의 연결은6~9, 실제 진행 검증 구현은 Phase2다. 다른 진단은 기존 코드/정책의 의미를 재사용하며 경로/대상은 실제 확인한 범위만 담는다.

현재 Bind의 SourceVersion 검사는 Base64 decode32byte 여부이며 위 정규 re-encode 검사는 새 저장 메타데이터의 추가 계약이다. 제품 공급자가 원본 bytes에서 만드는 표준 Base64를 보존하고, 임의 stub/기존 후보의 비정규 표기를 제품 저장 성공으로 간주하지 않는다. 실제 검증/이전 경로는 후속 구현이며 현재 Bind를 변경하지 않았다.

# 보존과 제외 경계

- 봉투7개와 필수 출처15개는 보존/검증 대상이다. 선택 sourceKey는 기록했다면 그대로 보존하며 누락을 현재 경로로 채우지 않는다. 상위 단락의 논리적 필수성이 파일 쓰기/API 구현 완료를 뜻하지 않는다.
- GameplayStamp.Owner·FeatureEvaluationStamp.Owner·평가 객체·Prepared.Owner·Applied 객체 참조·실행 input token/generation을 gameId/slotId나 의미 identity로 직렬화하지 않는다. 같은 숫자 revision이어도 메모리 소유는 새 실행마다 다르다.
- 게시 revision/관측 revision·명령 sequence·receipt/영속 세대는 위 출처 버전과 별개다. 필드/일관 캡처는2-3~2-4, durable 세대/commit은5-2에서 설계한다.
- ThemeId/표시 이름·Unity 객체/에셋 lease·뷰·진단 버퍼는 소유 키가 아니다. 현재 정책 identity가 이름/입력/레이아웃도 포함하는 기존 규칙을 임의로 줄이지 않는다. 표현 테마만의 변경과 게임 정책 변경은 구분한다.
- metadata identity만으로 과거 정책/그래프 원본을 복원할 수는 없다. 없는 원본을 실행해 본 것으로 간주하지 않으며 Unknown/Off 데이터 보존/명시 이전은2-5~2-6에서 이어간다.

# 상태·공유 주기·누적 사실 필드

원본은 같은 `SessionSnapshot.Gameplay`의 State/Facts다. 다음26개 논리 필드는 **모두 필수·보존**한다. 배열 항목의 필드는 항목이 있을 때 필수이며 빈 배열은 필드 생략/null과 다르다. 현재 단일 자원·종류별 공유 주기 모델을 saveSchema1/numericSchema1에서 기술한다. 게시 Stamp의 값 표현/원자 캡처 결합은2-4에서 정하며 메모리 Scope/Evaluation 객체는 제외한다. 이 표만으로 완전 저장 후보가 되지는 않는다.

정확 값(E)은 기존 [NumericSavePolicy](../../Assets/MorakMorak/Runtime/Infrastructure/NumericSavePolicy.cs)의 `{numericSchema:1,numerator:"n",denominator:"d"}` 정규 객체다. 비음수 약분 분수, 양수 분모, 0/1, 각각4096자리 이내를 그대로 재사용한다. 봉투와 개별 numericSchema도 일치해야 한다. 양수(E+)는 추가로0을 거부한다. 정수(C)는 BigInteger의 InvariantCulture 십진 **문자열** `0|[1-9][0-9]*`, 최대4096자리다. JSON 수/실수/분수·부호·공백·선행0은 받지 않는다. C+는 양수다. C 문자열 선택은 새 진행 DTO의 설계이며 현재 BigInteger DTO에 serializer가 있다는 뜻이 아니다. Int32 가격 지수 연산 한계를 저장 카운터 한계로 사용하지 않는다.

ID(I)는 기존 식별자 정책의 content ID이며 resource/automation 종류까지 검증한다. 표시 이름·배열 위치로 대체하거나 trim/정규화하지 않는다. 정의 identity(H)는 출처의 definitionIdentity와 동일한 소문자64자 hex다. 모든 범위는 이미 해석·검증한 **저장 당시 정책 문맥**에 대한 것으로, 현재 정책값을 과거 진행에 덮어쓰지 않는다.

|논리 필드(payload 아래)|실제 원본|타입·범위/정규형·보존 이유|
|---|---|---|
|state.resourceId|GameStateSnapshot.ResourceId|I(resource). facts/정책 자원과 교차 검증|
|state.balance|GameStateSnapshot.Balance|E. 소액/분수 포함 실제 잔액, InitialAmount로 대체 금지|
|state.automations|GameStateSnapshot.Automations|객체 배열. 정책의 전체 자동화 ID 집합, 보유0도 항목 보존|
|state.automations[].contentId|AutomationState.ContentId|I(automation). 목록 키, 중복 금지|
|state.automations[].owned|AutomationState.Owned|C. 초기 보유 포함 현재 수량|
|state.automations[].purchaseIndex|AutomationState.PurchaseIndex|C. 성공 구매 인덱스. Owned와 별도 보존|
|state.automations[].groups|AutomationState.Groups|객체 배열. Owned=0이면0개, 양수면1개. 독립 구매 타이머로 분리 금지|
|state.automations[].groups[].automationId|ProductionGroup.AutomationId|I(automation). 부모 contentId와 일치|
|state.automations[].groups[].resourceId|ProductionGroup.ResourceId|I(resource). 상태/사실/정책 자원과 일치|
|state.automations[].groups[].definitionIdentity|ProductionGroup.DefinitionIdentity|H. 저장 provenance와 같은 정의 문맥|
|state.automations[].groups[].quantity|ProductionGroup.Quantity|C+. 부모 Owned와 동일한 생산 참여 수량|
|state.automations[].groups[].period|ProductionGroup.Period|E+, 초. 원래 정책 PeriodSeconds와 일치|
|state.automations[].groups[].production|ProductionGroup.Production|E+. 원래 정책의 단위 수량당 회당 생산량|
|state.automations[].groups[].progress|ProductionGroup.Progress|E, 초. 0≤Progress<Period, 정확한 공유 주기 진행|
|facts.resourceId|FactSnapshot.ResourceId|I(resource). 상태와 같은 자원|
|facts.tapCount|FactSnapshot.TapCount|C. 성공한 탭 누적 횟수|
|facts.tapAcquired|FactSnapshot.TapAcquired|E. 탭으로 실제 획득한 누적량|
|facts.productionAcquired|FactSnapshot.ProductionAcquired|E. 완료 생산의 누적 획득량|
|facts.totalAcquired|FactSnapshot.TotalAcquired|E. 초기 지급을 제외한 탭+생산 합계|
|facts.purchaseSpent|FactSnapshot.PurchaseSpent|E. 성공 구매의 누적 소비량|
|facts.automations|FactSnapshot.Automations|객체 배열. 상태/원래 정책과 같은 전체 ID 집합, 사실0도 보존|
|facts.automations[].contentId|AutomationFacts.ContentId|I(automation). 상태 항목과 대응하는 키|
|facts.automations[].purchases|AutomationFacts.Purchases|C. 성공 구매 횟수, 초기 보유는 포함하지 않음|
|facts.automations[].spent|AutomationFacts.Spent|E. 해당 종류의 누적 실제 구매 소비|
|facts.automations[].produced|AutomationFacts.Produced|E. 해당 종류의 누적 완료 생산량|
|facts.automations[].completedUnitCycles|AutomationFacts.CompletedUnitCycles|C. 완료 회차×그때 생산 수량의 누적, 시간 회차 수와 다름|

두 자동화 배열은 contentId의 Ordinal 오름차순으로 출력하고 입력은 순서에 의존하지 않고 ID로 대응시킨다. 중복/누락을 병합·0행 보충으로 복구하지 않는다. 유효 정책은 MaximumAutomations64, 도메인 그룹 전체는 MaximumGroups1024 한계를 이미 가지며 현재 단일 공유 주기 제약도 함께 적용한다. 새 파일 크기/노드/문자열 예산은6에서 정한다. Unknown/Off 데이터의 별도 보존·호환 판정은2-5~2-6이며 여기서 전체 배열을 현재 활성 항목으로 필터링하지 않는다.

## 중복 보존과 교차 불변 조건

검산 원본은 [GameplayStateValidator.CheckPair/CheckState/CheckGroup](../../Assets/MorakMorak/Runtime/Core/GameplayStateValidator.cs)이다. 이26개 필드의 중복은 의도적으로 보존하여 잘못된 후보를 검출한다. 한쪽을 신뢰해 다른 필드를 재작성하지 않는다. 비교·합산에는 기존 정확 수치/공유 요청 예산을 적용하고 예산 초과도 성공으로 처리하지 않는다.

|보존하는 중복/관계|필수 검산·재구성 금지|
|---|---|
|ResourceId와 전체 ID 집합|State/Facts/그룹/정책의 자원 일치. 상태·사실·정책의 자동화 ID 집합 완전 일치, 종류/중복 검증|
|Owned/PurchaseIndex/Purchases|PurchaseIndex=Purchases, Owned=InitialCount+Purchases. 초기 보유를 구매로 세거나 Owned로 Index를 대체하지 않음|
|그룹 Quantity/정의 값|Owned=0이면 빈 Groups, Owned>0이면1개 및 Quantity=Owned. Period/Production/DefinitionIdentity는 원래 정책·정의와 일치. 새 정책으로 자동 주기 변환/평균/재설정 금지|
|부분 진행|0≤Progress<Period. 추가 구매는 기존 공유 진행 유지, 무소유에서 첫 구매는0. 부분 진행에 Quantity나 Production을 곱해 재화로 미리 지급하지 않음|
|TapCount/TapAcquired|기본 탭만 지원하는 v1은 `TapAcquired = TapCount × TapAmount`를 검증한다. v2는 [당시 적용 단계별 탭 누계](#v2-필수-객체와-참조)를 대조한다.|
|TotalAcquired/Balance|TotalAcquired=TapAcquired+ProductionAcquired, funded=InitialAmount+TotalAcquired≥PurchaseSpent, Balance=funded−PurchaseSpent|
|종류별/전체 소비|ΣSpent=PurchaseSpent. Purchases=0이면 Spent=0이다. 정수로 버린 구매가가 0이면 구매 이력이 있어도 Spent=0일 수 있다. 기존 소수 구매 소비는 기록된 정확한 값으로 보존한다. 잔액으로 소비 이력을 역산하지 않는다.|
|종류별/전체 생산|기본 Running만 있는 경우 Produced=CompletedUnitCycles×정책 Production. 승인 Offline이 포함된 경우 아래 기계 형식의 영수증으로 Running 회차와 실제 Offline 지급을 대조한다. ΣProduced=ProductionAcquired. 각 정산의 단위 회차 증가량은 완료 시간 회차×그 당시 Quantity다.|

현재 validator는 InitialAmount=0/TapAmount=1인 프로토타입만 허용한다. InitialCount는0으로 고정하지 않는다. 위 식의 일반 기호는 기존 검산식을 표현하며 새 초기 지급·판매·환급·프레스티지·생산 배율 기능을 허용하는 확장이 아니다. 가격 총합을 현재 가격표로 재생산하는 검사는 현재 CheckPair에 없다. Spent는 실제 누적 사실로 보존하되 이 검사만으로 전체 구매 이력의 진위를 입증하지 않는다. 미래 효과/정의 변경은 명시 버전·이전/호환 규칙이 필요하다.

## Roadmap 04 강화 단계와 구매 원본

같은 게임·슬롯·진행 계보와 확정 파일 세대에서 캡처한 GameState와 ProgressRecords를 함께 사용한다. 상태와 사실의 대상은 [구매 대상 키](../03_Features/PurchaseLimit.md#적용-대상과-한도-식별-키) `(구매 기능 ID, 구매 콘텐츠 ID)`로 대응시킨다. 강화는 구매한 상품 ID로 식별하고, 효과 대상 범위와 필요한 자동화·자원 참조는 원래 적용된 상품 정의에서 확인한다. 같은 자동화를 대상으로 한 보유 구매·생산량 강화·쿨타임 강화는 각자의 키를 사용한다. 단건·일괄·부분 구매에 별도 누계 키를 만들지 않는다.

|논리 저장 원본|같은 캡처에서 검산할 관계|
|---|---|
|자동화 보유와 성공 구매량|현재 보유 `Owned`와 성공 누계 `C`를 구분한다. v1의 `PurchaseIndex`는 해당 종류의 `C`이며, 같은 대상의 사실 `Purchases`와 일치해야 한다. 현재의 초기 보유와 구매 증가만 있는 범위에서는 `Owned = InitialCount + C`를 확인한다. 통합 그룹이 있는 경우 수량은 `Owned`와 일치한다.|
|강화 현재 단계와 성공 구매량|상품별 현재 단계 `L`과 성공 누계 `C`의 의미를 각각 보존한다. `L`은 효과와 단계 상한, `C`는 가격 순번과 구매 한도에 사용하며 구매 사실 수량은 같은 키의 `C`와 일치해야 한다. 0에서 시작해 성공 구매당 한 단계만 오른 것이 검증된 범위에서는 `L = C`를 확인한다. 승인된 변환으로 관계가 달라지는 경우에는 변환 근거에서 각각 검산한다. [강화 단계와 구매 수량](../02_Systems/GameState.md#roadmap-04-강화-단계와-구매-수량)|
|실제 결제 자원과 소비 사실|대상별 성공 수량과 그 대상의 실제 결제 자원별 누적 소비를 보존한다. 소비의 결제 자원은 구매할 때 확인한 기록을 사용한다. 현재 정의의 결제 자원이나 가격으로 과거 사실을 환산하지 않는다. 같은 자원의 대상별 자동화·강화 소비 합을 그 자원의 구매 소비 누계와 대조한다. v1의 단일 자원 `Spent`와 `PurchaseSpent`는 원래 의미로 이어 간다.|
|실제 잔액과 획득|같은 결제 자원의 초기 잔액과 정확한 획득 누계에서 기록된 구매 소비를 차감한 값이 게시 잔액과 일치하는지 확인한다. 이 식은 초기 지급·탭·생산·구매만 있는 범위에서 적용한다. 소유 수·잔액·현재 가격으로 구매 수량이나 소비를 역산하지 않고, 이미 확정한 생산 수량·재화·영수증은 별도의 원본으로 유지한다.|

- 성공 게시에서 실제 구매량 `q`만큼 성공 누계와 구매 사실을 올리고, 해당 구매로 확정한 금액만 소비와 잔액에 반영한다. 단건 강화의 `q`는 1이고, 일괄 부분 구매는 승인된 실제 수량을 사용한다. 0원 성공이면 수량을 올리고 소비 증가분은 0이다. 이번 Roadmap의 구매가는 순번별 정수 내림 결과를 사용하며, 기존 저장에 기록된 분수 소비와 잔액은 정확한 값으로 보존한다. [일괄 구매 후보와 게시](../03_Features/BulkPurchase.md#구매-후보의-원자적-게시와-재요청)
- 초기 보유·탭·생산 지급·견적·거절·중복 요청은 구매 성공량과 소비를 증가시키지 않는다. 구매 한도 미적용 중에도 성공 구매는 집계한다. 한도 Off·하향이나 적용된 한도가 기존 누계보다 작은 상태에서도 기존 수량·단계·소비는 보존하고 남은 한도만 현재 검증된 설정으로 계산한다. [한도 변경과 기존 구매](../03_Features/PurchaseLimit.md#한도-변경과-기존-구매-보존)
- 저장과 복원은 누계와 사실을 같은 캡처에서 대조한다. 서로 다른 세대, 대상 키·자원 불일치, 필수 누계 누락·모순은 해당 진단으로 보존하며 한쪽 값을 다른 쪽에 복사해 후보를 보정하지 않는다. 이전 저장에 없는 강화의 단계·누계는 원래 지원·정의·진행에서 미적용을 확인하고 [승인 이전](#roadmap-04-승인된-저장-이전과-강화-참조-변환)이 검증된 경우에만 0으로 초기화한다. 저장에 반영할 원본은 확정 상태와 정확 누계이며, 견적·요청량·다음 가격·남은 한도·화면 값과 개별 구매 이벤트의 무제한 이력은 저장 원본에서 제외한다. 강화의 필드·인코딩은 [진행 저장 v2 형식](#roadmap-04-진행-저장-v2-형식), 기존 형식의 복원은 [버전과 구성 변경의 복원 호환](#roadmap-04-저장-버전과-구성-변경의-복원-호환)을 따른다.

## Roadmap 04 생산 회차와 효과의 복원 입력

같은 게임·슬롯·진행 계보의 확정 세대에서 상태·사실·시간을 함께 읽는다. 저장 당시 적용 문맥은 복원할 값을 검증하는 기준이며, 미처리 경과에는 그 구간에 적용된 원래 문맥을 연결한다. 활성 실행의 적용 문맥은 복원·호환 검사가 끝난 뒤의 실행과 조회에 사용한다. 저장의 숫자 리비전은 캡처와 참조를 대조하는 값이며 새 실행의 권한은 기존 세션 규칙을 따른다. [출처 메타데이터](#출처-메타데이터-필드) · [전체 캡처와 복원 후보](#전체-캡처와-복원-후보)

|복원 입력|보존할 값과 검산 기준|
|---|---|
|적용 구성·정의와 정책 출처|원래 게임·콘텐츠와 적용 구성, 정의·정책 버전과 식별 근거, 당시 요청 출처·지원·항목 가용성을 대조한다. 회차 시작, 캡처 및 미처리 구간의 적용 조건이 다르면 필요한 각 경계와 그 근거를 연결한다. 원래 구간의 정책을 확인할 수 없는 경우에는 현재 정의나 새 설정을 소급 적용하지 않는다. [과거 구간의 출처](../03_Features/OfflineProduction.md#과거-구간의-상태구성정책-출처)|
|강화 및 기간제 효과|강화 상품·대상 키와 현재 단계, 성공량·실제 소비는 [구매 원본](#roadmap-04-강화-단계와-구매-원본)에서 읽는다. 기간제 효과는 적용 대상·범위, 당시 정책 및 검증된 효과 값의 근거, 시작·만료의 정확한 Simulation 경계와 확인된 변경을 이어 간다. 활성·남은 시간은 적용 정책과 검증된 논리 시각에서 계산한다. 기존 활성 구간 `[시작, 만료)`과 만료 우선 순서를 유지하며, 저장·복원 자체로 새 효과를 지급하거나 만료를 앞당기지 않는다. [기간제 효과와 만료](../03_Features/OfflineProduction.md#기간제-효과와-만료) · [같은 시각의 처리 순서](TIME_POLICY.md#주기만료같은-시각의-순서)|
|실제 생산 회차와 대기 전환|종류별 보유·통합 그룹의 실제 `Period`와 `Progress`, 해당 회차에 적용한 주기 근거를 보존한다. `Period > 0`과 `0 ≤ Progress < Period`를 확인한다. 진행 중인 회차의 실제 주기와 상품 단계·보상으로 구한 다음 목표 주기를 따로 대조한다. 대기 목표가 있으면 값·적용 대상·전환 조건과 그 출처를 검산한다. 전환이 없다는 검증 결과와 필수 근거가 없는 상태를 구분한다. [회차와 전환 보존](../03_Features/AutomationCooldownUpgrade.md#저장복원에서-회차와-전환-보존)|
|관측·논리 시간과 확정 지급|ActivePlay·Simulation, 같은 캡처의 최신 관측·수명 정보, 미처리 경과의 원래 순서·길이·경로·문맥, 정산 소비 위치와 영수증을 서로 대조한다. 관측만 된 경과와 지급이 확정된 경과를 구분한다. 생산 진행·누적 지급·효과 전환은 같은 세대의 생산 사실과 확정 소비 위치를 읽는다. 선두 원래 길이와 `HeadConsumed`를 유지해 같은 경과를 중복 소비하지 않는다. [시간·관측 경계](#시간관측-경계수명-필드) · [확정 소비 위치](#영속-구간-식별과-소비-위치)|

- 전환 전 확정본은 기존 회차의 남은 경과와 검증된 대기 목표를 이어 간다. 전환 후 확정본은 새 주기·저장된 진행과 이미 확정한 지급·사실·소비 위치를 함께 복원한다. 대기 목표 자체는 지급을 만들지 않는다. v1 기본 주기 경로는 원래 지원과 정의에서 전환·기간제 효과 미적용이 확인된 경우에 적용한다. 필수 출처·대기 근거가 불명확하면 해당 호환 또는 지원 진단으로 적용을 보류한다. 상태·사실·시간이 서로 모순되면 전체 후보를 거절하고 원본과 기존 게시 상태를 보존한다.
- 복원·호환 검사를 끝낸 뒤 검증된 게시 상태에서 유효 강화·효과 입력을 해석하고, 정책이 허용하는 경계에서만 다음 회차의 목표를 다시 적용한다. 현재 가격은 성공 누계·가격 순번과 현재 적용 가격 정책에서, 남은 한도는 성공 누계와 현재 적용된 한도 판정에서 읽는다. 자동 목표·부족량·진행도·예상 시간은 그 게시 상태의 잔액·보유·실제 주기·진행·가용성으로 다시 계산한다. 조회의 가격·예상 시간 오류는 해당 조회 진단으로 남으며, 이미 검증 및 게시한 복원이나 확정된 지급은 유지한다. 복원에 **필수인 원래 정책·효과·회차 근거의 오류**에는 위 후보 검증을 적용한다. [한도 조회](../02_Systems/StatisticsQuery.md#roadmap-04-구매-한도-조회) · [자동 목표 조회](../03_Features/NextGoal.md#목표-갱신과-표시)

## 보존하지 않는 파생 값과 구현 경계

- Roadmap 04의 [구매 집계 수명과 이관](../03_Features/PurchaseLimit.md#집계-수명과-이관)은 같은 진행에서 확정된 성공량·가격 순번·구매 사실의 보존을 요구한다. 상품 이관은 [승인 이전](#roadmap-04-승인된-저장-이전과-강화-참조-변환)의 검산을 따르며 판매·환생의 실행 규칙은 해당 기능에서 정한다.

- 다음 가격·초당 생산 표시·축약 문자열·UI 정렬/캐시·validation cache·FactDelta/GameplayFact의 무한 이벤트 이력은 이 payload에 넣지 않는다. 다음 가격 계산 실패로 현재 유효 진행 저장을 실패시키지 않는다. 사실 원본은 FactSnapshot의 누적값이며 현재 잔액에서 과거 기록을 만들지 않는다.
- [자동 구매 목표의 갱신](../03_Features/NextGoal.md#목표-갱신과-표시)은 복원 후 활성 실행의 검증된 게시 상태를 읽는다. 선택된 목표·견적·부족량·진행도·예상 시간은 파생 조회값이며, 검증된 구매 누계·실제 소비·보유·생산 주기와 진행·확정 정산 기록에서 다시 계산한다. 다음 목표 안내는 자동 선정 방식으로 별도의 수동 지정 필드가 없다.
- 공유 주기 Progress는 **시간 나머지**다. 완료 지급의 분수는 Balance/획득 사실의 정확 값에 이미 포함된다. 현재 코드에 없는 별도 미지급 재화 버킷을0으로 만들어 중복 지급하지 않는다. pending 시간·HeadConsumed는2-3에서 별도로 보존 설계하며 Progress로 대체하지 않는다. 오프라인 계산과 분할 정산은 [오프라인 생산](../03_Features/OfflineProduction.md)의 공유 주기 절을 따른다. 기간제 효과는 4-6에서 대조한다.
- [쿨타임 강화의 회차 전환 복원](../03_Features/AutomationCooldownUpgrade.md#저장복원에서-회차와-전환-보존)은 Roadmap 04 확장의 논리 검산 기준이다. 기존 v1에서는 그룹 `Period`와 원래 기본 주기의 일치 검사를 적용한다. 확장에서는 실제 회차에 적용한 주기·진행과 검증된 대기 목표를 구분하고, 확정 소비 위치 및 생산 사실과 함께 대조한다. [진행 저장 v2 형식](#roadmap-04-진행-저장-v2-형식)의 근거와 [승인 이전](#roadmap-04-승인된-저장-이전과-강화-참조-변환)을 적용한다.
- 필수 필드가 없으면 MissingField, 잘못된 객체/배열은 InvalidShape로 적용을 막는다. 수치 정규형/범위는 기존 NonCanonical/NumericLimitExceeded/UnsupportedNumericSchema, 정수 의미는 InvalidCount, 도메인 모순은 기존 InconsistentGameState 등으로 구분한다. 이는 **예정 전체 저장 reader의 연결 계약**이며 현재 reader가 구현됐다는 뜻이 아니다. 구조/소유/호환/도메인 검사 간 우선순위는2-4~2-6에서 종합한다.
- 유효 스칼라·각 DTO 생성 성공만으로 복원하지 않는다. 새 실행의 검증된 소유/정의에 결합한 상태·사실·시간 후보를 한 번에 검증/게시하는 경계는2-4와 Phase2다. 실패는 원본 파일·기존 라이브 상태·누적 사실을 보존하며 부분 적용/초기화/무음 재시도하지 않는다.

## 정상·경계·오류 기대 사례

아래는 독립 계산한 **설계 기대값**이며 새 제품 테스트 실행 결과가 아니다. 수치는 fixture용이며 제품 밸런스/오프라인 배율·상한을 변경하지 않는다. 별도 표기 없으면 같은 소유/정의·정규 ID·나머지 필드/불변 조건이 유효하다고 가정한다.

|사례|입력·기대 결과|
|---|---|
|초기 양수 보유|InitialCount=3, 구매0이면 Owned=3/Index=Purchases=0, 그룹1개 Quantity3/Progress0, 사실0. Owned=Index를 강제하면 안 됨|
|무소유와 첫 구매|InitialCount=0/Owned0은 groups=[] 및 사실0행을 보존. 첫 성공 구매 후 Owned1/Index1/Quantity1/Progress0. 빈 배열 누락/null이나 가짜 Quantity0 그룹은 거부|
|전체 합계의 정상 후보|초기 재화0/탭량1/초기 보유2/기본 가격2/성장2/주기5초/회당1/3. 탭10→첫 구매1→10초 정산이면 Owned3/Index1/Purchases1/Spent2, CompletedUnitCycles6/Produced2, TapAcquired10/ProductionAcquired2/TotalAcquired12/PurchaseSpent2/Balance10, Progress0. 모든 식 정확 일치|
|공유 진행 구매 보존|주기5/현재 Progress2/Owned3에서 구매 성공: Owned4/Quantity4, Progress2 그대로. 구매만으로 회차·Produced 증가 없음|
|정확한 작은 나머지|Balance=10^1000+1/3은 numerator=(3×10^1000+1), denominator=3 그대로 왕복. Progress=1/(10^4096−1), Period=1도0으로 절삭하지 않음. 이 사례의 나머지 사실/정책도 같은 정확 값으로 일관되게 구성해야 함|
|공유 회차와 수량 가중|주기5/Progress2/Quantity3에서10초 생산: 완료2회/Progress2, 단위 회차 증가6. Production=1/3이면 획득2. 완료 회차2를 그대로 단위 회차에 저장한 후보는 InconsistentGameState|
|수치 경계와 정수 표기|정수 문자열2147483648은 수치 범위 내 보존 가능하며 다음 가격 연산의 Int32 한계와 별개. 4097자리 정수는 NumericLimitExceeded. "01"/"+1"/"1.0"/JSON 수/음수는 거부. E의2/4·0/2도 NonCanonical, 분모0/미지원 schema도 거부|
|상태/사실 모순|초기3/Purchases2에서 Owned5/Index2가 정상 관계. Index5 또는 Owned2는 InconsistentGameState. 전체 Balance/TotalAcquired/종류별 합계를 하나만 바꿔도 적용 금지, 다른 값을 보정하지 않음|
|그룹/정의 오류|Progress=Period는 InvalidProgress. Owned>0에 그룹0/2개 또는 Quantity≠Owned는 InconsistentGameState. 원래 정책과 Period 다름은 UnsupportedPeriodTransition, Production/정의 identity 다름은 StaleGameplayDefinition. 어느 쪽도0으로 초기화하지 않음|
|누락·중복·Unknown/Off|필수 필드 누락은 MissingField, 자동화 중복은 DuplicateGameplayContent. 알려진 원래 정책에서 행 누락은 InconsistentGameState/종류 오류·미등록 참조는 UnknownContentReference 등 기존 검사 의미로 거부. 해석 출처 불명/현재 Unknown·Off는2-5의 호환 판정 전까지 적용 금지·원본 보존, 현재 목록에 맞춰 삭제하지 않음|

# 영속 구간 식별과 소비 위치

이 절은 정산 이력을 비교하는 논리 모델이다. GameSession의 세션 내 큐와 [시간 정책](TIME_POLICY.md)의 검증된 열기·닫기 근거를 저장 후보에 연결한다. 정상 확정과 보상 노출 순서는 5-5, 중단 뒤 원본/정상본 채택은 5-6, 필드 인코딩·검사 예산·이력 보존 한도는 6에서 다룬다.

|값|소유와 역할|
|---|---|
|저장 소유와 진행 계보|명시적 gameId·slotId 아래 한 진행의 시작부터 이어지는 불변 계보 식별값. 기존 진행 복원·지원되는 이전은 계보를 보존하며, 승인된 새 진행만 새 계보를 만든다. 다른 소유/계보의 저장·영수증을 섞지 않는다.|
|파일 세대|해당 계보에서 하나의 저장 후보를 식별하고 검증된 직전 확정 세대에 연결한다. 세대 ID와 선행 관계는 원본 읽기 version·상태/정책 revision·파일 역할 C/B/T/Q와 별도로 검증한다. 같은 선행에서 갈라진 충돌 후보의 순서는 숫자 크기·mtime으로 판단하지 않는다.|
|원래 부재 구간 ID|저장 소유·계보·그 안에서 재사용하지 않는 구간 순번에 귀속된다. 같은 열린 경계의 반복 복귀, 재실행, 후보 재시도, 파일 세대 갱신, 분할 처리에서 같은 ID를 사용한다. 계보/순번의 생성·검증 표현은 Step6에서 정한다.|
|구간의 불변 출처와 할당|원래 시작/종료의 경계 역할·UTC 또는 미측정 사유, 같은 캡처/수명 전이의 출처와 진단, 정책 출처 및 해당 구간 전체의 순서 있는 승인·제외·보류 결정을 결합한다. 확정된 경계·할당은 처리하는 동안 유지한다.|
|영속 소비 위치와 영수증|한 구간의 승인 시간에서 이미 확정한 연속 선두 분량과 그 결과의 근거다. 영수증은 이전 위치·새 위치와 대응하는 원래 승인 범위, 상태/기록/논리 시간 후보 및 이를 함께 확정한 파일 세대를 연결한다.|
|세션 내 receipt와 HeadConsumed|현재 실행에서 큐에 편입한 구간 조각의 순서와 그 조각 안의 소비 오프셋이다. 원래 구간 ID·승인 범위에 대응시켜 복원하고 새 실행 입장을 검증한다. 세션 내 번호의 일치만으로 영속 중복이나 소유 권한을 판정하지 않는다.|

- 구간 ID의 할당은 같은 저장 소유의 직렬 처리 경계에서 원래 열린 경계와 연결한다. 검증된 시작 경계와 직전 이력에서 같은 부재에 이미 배정된 ID가 있으면 재사용한다. 처음 배정할 때는 검증된 계보의 미사용 다음 순번을 사용하며, 새 구간 등록과 순번 진행을 같은 후보로 연결한다. UTC 쌍·길이·파일 이름·정책 지문만으로 구간 ID를 합성하지 않는다. 종료 표본만 달라졌다는 이유로 같은 시작 경계를 새 지급으로 승인하지 않는다.
- 재실행에서 구간 등록의 결과가 불명확하면 먼저 파일 세대와 열린/닫힌 경계의 대응을 확인한다. 기존 등록이 확정되지 않았고 이전 시도가 확정본/소비 이력을 전혀 만들지 않았다는 사실까지 확인된 경우에만 동일한 미사용 순번에 후보를 다시 준비한다. 이미 닫힌 구간을 다시 발견하면 원래 등록과 해당 소비 위치를 따라간다. 동일 시작 근거의 중복 등록이나 중첩, 같은 ID에 서로 다른 확정 출처·할당이 있으면 충돌을 보존하고 지급을 보류한다.
- 파일은 한 계보의 검증된 현재 세대를 기반으로 후속 후보를 만들며 후보 식별과 직전 확정 세대를 함께 기록한다. 새 후보를 읽었다는 사실만으로 확정 세대로 승격하지 않는다. 정상본은 그 세대에서 보존한 역사적 사실을 제공한다. 이전 정상본보다 뒤의 확정 상태가 배제되지 않거나 서로 다른 계보/분기를 해소할 수 없으면, 잔액·영수증을 각 파일에서 골라 합치거나 과거 소비 위치부터 다시 지급하지 않는다. 기존 파일의 격리·보존 및 진단은 유지한다.
- 하나의 승인 위치 축은 원래 구간에 속하는 **승인 시간만 원래 순서대로 이어 붙인 정확한 초**다. 승인 범위별 원시 경계/오프셋을 별도로 유지하며 제외분은 승인 위치를 전진시키지 않는다. 승인 총량을 `A`, 확정 소비 위치를 `C`라 하면 `0 ≤ C ≤ A`, 미처리 승인 시간은 `A−C`다. 원시 구간의 미결 부분은 미처리 승인 시간과 구별한다. 할당의 선행 보류가 뒤의 승인 범위를 바꿀 수 있는 동안 해당 이후 위치를 확정하지 않는다.
- 다음 영수증은 현재 `C`에서 시작하는 양수 길이의 연속 승인 범위 `[C, C')`만 소비한다. 전체가 이미 소비된 동일 근거 요청은 AlreadyApplied, 시작점이 앞서거나 기존 확정 소비와 일부만 겹치는 요청은 순서/위치 불일치로 거부하고 미처리분을 다시 명시 요청한다. 범위를 임의 절삭해 남은 조각만 지급하지 않는다. 적용 실패는 `C`·기록·시간·잔액·파일 근거를 유지한다. 정산 상태와 영수증의 서로 다른 세대 혼합을 금지한다.
- 복원 시 원래 구간의 승인 위치와 큐 조각의 범위를 대조한다. 조각 원래 Duration을 유지하고 `HeadConsumed`를 조각 시작점 기준의 오프셋으로 재구성한다. 끝까지 소비된 조각은 검증된 완료 근거로만 건너뛰며, 시작·끝·큐 순서와 영속 승인 위치를 함께 검산한다. 원래 Duration에서 소비분을 빼고 동일한 HeadConsumed를 다시 적용하지 않는다. 원래 할당에서 상한이 이미 적용됐으므로 파일이 바뀌거나 큐에 다시 넣어도 같은 부재에 새 상한을 부여하지 않는다.
- 알려진 원본, 현재 파일과 정상본의 관계, 이전 확정 위치를 함께 확인할 수 없는 경우는 전체 관련 후보를 보류한다. 완료 구간을 요약하더라도 이전 후보가 재지급되지 않는 근거를 유지해야 한다. 이력 요약의 범위와 복구 가능 경계는 후속 설계에서 검증한다.

# 오프라인 정산의 정상 확정과 보상 노출

오프라인 지급을 포함한 정산은 **비공개 후보 준비 → 해당 파일 세대 확인 → 현재 세션 게시 → 보상 노출** 순으로 진행한다. 일반 저장은 이미 게시된 게임을 캡처한다. 오프라인 정산은 아직 공개하지 않은 후보를 파일에 확정한 뒤 세션에서 사용한다. 이 순서는 실패 전에 플레이어가 미확정 보상을 보거나 소비하는 상황을 막기 위한 계약이다.

|순서|검증 및 결과|
|---|---|
|1. 입장과 선행 경과|현재 소유·계보와 검증된 파일 세대/version, 적용 구성·수명·구간 ID와 고정 할당, 영속/세션 내 소비 위치를 함께 확인한다. 선행 유효 Running을 정산한 정확한 상태에서 Offline 후보를 계산한다. 선행 Running이 아직 저장되지 않았다면 그 결과도 후속 Offline 상태의 같은 캡처에 포함하며, 게시된 기존 Running의 성공 의미는 유지한다.|
|2. 비공개 후보 봉인|승인된 연속 범위의 재화·자동화 진행·효과·사실, 논리 시간·pending·새 소비 위치와 영수증을 한 후보에 묶는다. 같은 소유의 다음 파일 세대와 선행 세대/expected version을 연결한다. 승인된 시간이 진행됐다면 지급량 0이어도 시간과 소비 위치를 같은 후보로 저장한다. 정책 제외만 있는 경우 실제 지급·생산 성공을 만들지 않고 구간의 결정과 경계 근거를 보존한다.|
|3. 파일 기록 및 검증|같은 키의 직렬 writer에서 W0~W7을 사용한다. 임시본 재읽기·전체 검증, 게시 직전 소유/version 확인, 원자 교체와 이전 정상본 회전, 교체 후 C/B의 대응을 확인한다. 확인 대상은 잔액만이 아니라 동일 세대의 전체 후보와 해당 구간·영수증이다.|
|4. 파일 확정 후 메모리 채택|포트의 확인 단계와 W6의 증거가 해당 후보에 대응할 때만 정산 파일 확정을 기록한다. 현재 세션의 소유·입장·기준 상태를 다시 검사한 뒤 확인된 상태·사실·시간과 소비 위치를 한 번 게시한다. 파일은 확정됐지만 세션 대상이 바뀌었으면 옛 결과를 현재 세션에 덮어쓰지 않고 확정 세대의 재조회/복원을 요구한다.|
|5. 보상 및 입력 노출|파일이 확인되고 대상 세션에 게시된 이후에만 새 잔액·획득 사실·보상 표시/성공 알림을 제공한다. 추가 처리가 남으면 확정한 분량에 대해 결과를 표시하고 전체 정산 완료와 구분한다. 입력과 뒤 구간의 정산은 앞선 범위가 해결되고 기존 수명·입장 검사를 통과한 뒤 열린다.|

- 입장부터 파일 확인과 메모리 채택의 판정까지 정산 입장을 유지해 같은 소유의 충돌하는 writer와 이후 생산·구매·입력을 차단한다. 파일 핸들 정리만으로 정산 입장을 해제하지 않는다. 일반 자동/명시 저장 요청은 기존 lane 계약대로 대기 또는 재평가한다. 유효한 관측/수명 사실은 봉인 후보의 값이나 승인 경계에 끼워 넣지 않고 별도로 보존한다. 새 foreground 경과는 5-3의 기준점과 순서에 따라 정산 뒤 다시 연결한다. 대기 때문에 승인 구간을 연장하거나 새 관측 사실을 없애거나 관측 공백을 생산 시간으로 채우지 않는다.
- 사전 실패에서 파일 무변경이 확인되면 원래 상태와 미처리 승인분을 유지한다. 교체·재읽기 결과가 불명이면 해당 결과와 파일 근거를 보존하고 재확인까지 재지급·새 writer·보상 성공 노출을 보류한다. 파일 확인 이후 메모리 채택만 실패하면 파일 확정 사실을 유지한다. 이 경우 이전 상태를 새 파일에 자동 저장하거나 같은 영수증의 계산을 다시 실행하지 않는다.
- 표시와 성공 통지는 확인된 구간 ID·소비 범위·확정 세대에 대응한다. 알림 예외나 응답 소실은 정산 실패나 재지급 조건이 아니다. 동일 실행에서 중복 전달은 동일 결과로 처리한다. 실행 간에는 확정값을 복원해 보여 주며, 보상 알림을 반드시 한 번 수신한다는 보장은 이 계약에 포함하지 않는다.
- 파일 기록 성공, 확인된 파일 세대, 메모리 게시, 보상 노출은 별도 증거다. 포트가 실제 지원하고 확인한 보장 수준만 표시하며, 교체 호출이나 재읽기 성공으로 전원 차단 내구성까지 추정하지 않는다. 확정이 불명한 파일의 대조·정상본 채택·중단 이후 처리 표는 5-6, 포트 구현과 실제 기기 확인은 Phase2/3에서 수행한다.

# 오프라인 정산 중단 후 복구와 재시도

정산 중단 뒤에는 같은 저장 키의 쓰기를 보류하고, Step3의 안정 관측·읽기/복구 입장을 적용한다. 현재본 C, 이전 정상본 B, 임시본 T와 보존본 Q의 원본과 읽기 version을 확보한다. 검증한 소유·계보, 이전 확정 세대와 후보 세대의 연결, 원래 구간 ID·출처·할당, 해당 상태와 같은 세대의 영수증·소비 위치를 함께 대조한다. 파일이 읽힌다는 사실이나 값이 가장 크다는 사실만으로 이전 정산의 결과를 판정하지 않는다.

아래 A는 정산 전의 확인된 세대, N은 해당 정산 후보 세대다. `p → q`는 원래 구간의 승인 시간에서 확정할 소비 범위다.

|중단점 또는 복구 관측|판정과 후속 처리|
|---|---|
|후보 계산/봉인 전후, T 쓰기·flush·재읽기 검증까지 중단했으며 교체 미호출과 C/B 무변경이 확인됨|A와 소비 위치 p가 기준이다. T의 유효성만으로 승격하지 않는다. 원래 구간과 승인 범위를 유지하고 새 입장 검증 후 p부터 재시도할 수 있다.|
|게시 직전 버전/소유 충돌|기존 쓰기를 중단하고 관측한 원본과 충돌 근거를 보존한다. 새 expected version을 자동 수락하지 않는다.|
|W5 호출 중·직후 예외/응답 소실 또는 W6 재읽기 불가|OutcomeUnknown으로 남긴다. 정상본 회전, 확정 세대 및 동일 범위의 지급 여부를 확인할 때까지 쓰기·재지급·후속 입력 게시를 보류한다.|
|안정 재조회에서 A가 유지되고 N의 게시·소비가 없었다는 근거가 확인됨|p에서 원래 범위로 재입장한다. C가 A처럼 보이더라도 N이 한때 게시됐다가 사라졌을 가능성을 배제할 근거가 없으면 이 분기를 적용하지 않는다.|
|재조회에서 C=N, 상태/시간/영수증과 소비 q 및 B의 A 대응, 포트 확인 요건을 검증함|N의 확정을 복원한다. 이전 메모리 게시나 응답이 없어도 `[p,q)`를 다시 계산하지 않는다. 동일 구간의 남은 승인분은 q부터 검증한다.|
|현재본이 검증된 N의 후속 세대이고 같은 범위의 소비 근거가 계보에 남음|현재본 전체를 기준으로 복원하고 해당 범위는 이미 적용된 결과로 처리한다. 후속 세대는 계보와 영수증/검증된 요약으로 증명한다.|
|C=N처럼 보이나 B·세대·영수증·확정 위치가 불명/모순|각 원본과 불일치 사유를 보존한다. 파일을 섞거나 T를 자동 승격하지 않으며, 확인되지 않은 부분을 소비/미소비 어느 쪽으로도 확정하지 않는다.|
|파일 확정 후 메모리 채택에서 중단 또는 세션 교체|확정 세대의 상태를 검증해 현재 세션에 복원한다. 옛 후보를 새 세션에 직접 게시하거나 지급 전이를 다시 실행하지 않는다.|
|메모리 적용·보상 표시 뒤 알림 예외/응답 소실/재시작|확인된 상태와 소비를 유지하고 재조회로 결과를 연결한다. 재전달이 필요하면 기존 결과를 사용한다. 플레이어의 알림 수신 여부는 지급/소비 근거가 아니다.|
|C 손상·부재, 검증된 B만 복구 후보|Step3의 명시 복구 입장에 한해 B의 진행 복원을 검토한다. 이후 확정 세대가 없었는지 또는 복원할 소비 근거가 온전히 남았는지 확인하기 전에는 B의 과거 커서로 자동 지급하거나 같은 키에 정상 정산본을 덮어쓰지 않는다. 명시적 B 복원이나 파일 수리가 이 불명을 해소하지 않는다.|

- 재시도는 동일한 원래 구간의 고정 출처·끝·상한·승인 범위와 확인된 소비 위치를 사용한다. 이미 확정한 선두는 보존하고 검증된 미처리분만 이어 간다. 불명·실패 분량은 정책 제외로 이동시키지 않고, 최신 UTC로 같은 부재를 연장하거나 날짜/재실행/새 저장 세대로 상한을 다시 주지 않는다.
- 복구에서 지급의 중복과 손실을 함께 피할 수 있는 근거는 일관된 파일·영수증 세대가 남아 있고 검증 가능한 경우에 한한다. 확인 불가 상태는 보류와 진단으로 드러낸다. 전원 차단이나 파일 외부 교체로 최신 파일과 확정 증거를 함께 잃으면, 과거 정상본만으로 이미 보인 보상과 나중 진행을 복원하거나 손실 여부를 판별할 수 없다. 보상 재지급으로 그 공백을 자동 보정하지 않는다.
- Step6에는 계보/세대·구간 ID·경계·승인 위치·영수증의 기계 표현과 일관성 검사, 이력 요약 및 보존 한도를 인계한다. Phase2는 포트·검사·복구 및 UI 연결을 구현하고, Phase3는 중단/재실행·손상·알림 소실에서 실제 보장 범위를 확인한다.

## Roadmap 04 승인 소비 확정과 중복 재시도

[승인 선두](../03_Features/OfflineProduction.md#roadmap-04-복원-이후-정산-입장과-승인-선두)의 확정 소비 위치 `p`부터 검산한 양수 범위 `[p, q)`를 한 정산 후보로 봉인한다. 같은 게임·슬롯·계보·원래 구간 및 직전 확정 세대·읽기 버전, 원래 할당·정책 출처를 연결한다. 지급·잔액·완료 회차와 단위 회차·실제 주기·진행·대기 목표·효과 상태, 생산 사실, 논리 시간·미처리 큐, 새 소비 위치 `q`와 대응 영수증을 동일한 후속 세대에 둔다. 영수증의 대상별 지급은 상태·사실 증가분과 정확히 일치하고, 기존 확정 지급·영수증은 그대로 이어 간다. 배율 0에서도 양수 승인 경과를 처리하면 지급 0의 정산 후보와 소비 근거를 갖는다. 제외만 확인한 분량은 승인 소비나 지급 영수증을 만들지 않는다. [강화 회차 계산](../03_Features/OfflineProduction.md#roadmap-04-강화-경계와-승인-회차-계산)

|확인한 단계 또는 상태|채택·복구·재시도|
|---|---|
|W5 교체 전에 실패했으며 현재본·직전 정상본의 무변경이 확인됨|이전 확정 세대와 `p`가 현재 기준이다. 임시 후보는 지급 근거가 되지 않는다. 원래 할당과 미처리 경과를 보존하고 새 입장 검증 후 같은 선두부터 시도할 수 있다.|
|W5 교체 결과 또는 W6 재읽기·직전 정상본 대응이 불명확함|`OutcomeUnknown`으로 보존한다. 같은 키의 관련 쓰기·재지급·후속 입력과 보상 노출은 증거를 대조할 때까지 보류한다. 이전 파일이 읽힌다는 사실만으로 무변경을 추정하지 않는다. 확인 가능한 현재본·정상본·임시본 및 원래 요청을 비교하며, 이 시점에 소비 위치를 전진시키거나 되돌리지 않는다.|
|W6 또는 복구 대조로 후속 세대·직전 정상본과 영수증·소비 위치가 확인됨|확인된 파일 세대가 `q`의 원본이다. 메모리 채택 전에 실패했으면 확인된 세대에서 상태를 복원한다. 세션 소유·평가·기준 상태가 바뀌면 옛 후보를 직접 게시하지 않는다. 확인된 뒤에도 `[p,q)` 지급 전이를 다시 실행하지 않는다. 검증된 후속 세대는 그 세대의 원장과 위치를 사용한다.|
|파일 확인 뒤 세션 채택 성공|그 세대의 상태·사실·시간과 큐를 한 번 게시한다. 보상 표시와 성공 통지는 채택 후 해당 영수증의 결과에 연결한다. 콜백 예외와 응답 소실은 확정 소비를 취소하지 않는다. 선두의 남은 승인 범위는 새 확정 위치와 원래 할당에서 다시 선택한다.|

재요청은 같은 소유·계보·구간·할당과 확정 세대의 소비 증거에서 비교한다. 원래 승인 범위에 속하는 유효한 요청 전체가 확정 소비 위치 이내이면 `AlreadyApplied`다. 소비 위치를 가로질러 미처리 분량과 겹치거나 그 위치를 건너뛰는 입력은 `OutOfOrder`이며, 범위를 잘라 추가 지급하지 않는다. 요약 보존으로 퇴역한 구간은 기존 `RetiredInterval` 판정을 적용한다. 현재 확정 위치에서 시작하고 해당 선두에 포함된 미처리 범위만 다음 후보로 계산할 수 있다. 파일 세대나 적용 결과가 불명확하면 중복 여부도 추정하지 않고 보류한다.

세션의 로컬 영수증 번호나 `HeadConsumed`만으로 영속 중복을 판정하지 않는다. 같은 큐 조각의 원래 길이를 유지하고 새 소비 오프셋을 대조한다. 조각 일부를 처리했으면 로컬 마지막 완료 영수증은 그대로일 수 있어도, 새 영속 영수증과 소비 위치는 확정 세대에 남는다. 이 기준은 기존 파일·세션·표시 순서에 강화 효과와 회차 전환을 함께 묶는 Roadmap 04 계약이며, 포트의 확인 수준을 넘어 내구성을 가정하지 않는다. [파일 쓰기와 확인](#정상-쓰기-절차) · [이력 보존과 요약](#영속-세대정산-이력의-보존과-요약)

# 시간·관측 경계·수명 필드

Step2-3의 논리 경로다. 아래22개 필드는 모두 필수·보존하며 nullable 표기는 **필드가 존재하되 값이 null일 수 있음**을 뜻한다. 시간 단위/원천/UTC 역행 계약은 [시간 정책](TIME_POLICY.md)을 재사용한다. 현재 saveSchema1/numericSchema1/timeSchema1의 설계이며 새 시간 버전을 발급하지 않는다. E/E+는 앞 절의 정확 비음수/양수 유리수 초, L은 `0|[1-9][0-9]*` 정규 십진 문자열 중0~Int64.MaxValue, L+는1 이상이다. UTC(T)는 같은 정규 문자열 중0~3155378975999999999의 UTC ticks다. JSON 실수·로컬 시각·이전 Counter 차감으로 바꾸지 않는다. L/T 문자열 형식은 새 저장 DTO 계약이며 기존 long 타입에 이미 serializer가 있다는 뜻이 아니다.

|논리 필드(payload 아래)|실제 원본/공급 책임|타입·범위/필수·보존 의미|
|---|---|---|
|time.activePlay|최신 Holder.Pending.ActivePlay|E. 정산 게시된 활성 플레이 누적, pending을 미리 더하지 않음|
|time.simulation|같은 Pending.Simulation|E. 정산된 시뮬레이션 누적, 현재 구현은 ActivePlay와 같음|
|time.lastCompletedReceipt|같은 Pending.LastCompletedReceipt|L. 완전 소비한 마지막 receipt, 초기0|
|time.headConsumed|같은 Pending.HeadConsumed|E. 선두 원래 Duration에서 이미 처리한 부분, 빈 큐면0|
|time.pending|같은 Pending.Pending|객체 배열, 순서 보존·최대4096. 빈 배열도 필수|
|time.pending[].receipt|GameplayTimeSegment.Receipt|L+. 마지막 완료 다음부터 연속 순서|
|time.pending[].route|GameplayTimeSegment.Route|문자열 Running/GameplayPause/Suspended. enum의 숫자/다른 값은 거부. Offline은 현재 enum에 없음|
|time.pending[].duration|GameplayTimeSegment.Duration|E+. 원래 관측 구간 전체 길이, 부분 처리 후에도 줄이지 않음|
|time.pending[].productionIds|GameplayTimeSegment.ProductionIds|자동화 ID 배열, 빈 배열 허용·필수. 중복 없이 원래 정책에 존재, 최대64, 출력 Ordinal 순. 캡처 당시 대상이며 현재 실행 권한 아님|
|time.pending[].context.definitionIdentity|GameplayTimeSegment.Context.DefinitionIdentity|기존 소문자64자 hex. 같은 저장 provenance의 정의. 메모리 Context 객체는 제외|
|time.pending[].context.revision|GameplayTimeSegment.Context.Revision|L. 구간 관측 당시 게임 게시 revision. pending 보존 중 새 게시가 가능하므로 현재 root와 숫자 동일을 강제하지 않음|
|observation.revision|최신 Holder.ObservationRevision|L. 관측/재앵커 순서, 게임 게시 revision/receipt/영속 세대와 구별. 새 실행의 메모리 카운터로 주입하지 않음|
|observation.utcStatus|Phase2의 일관 캡처 경계 공급자, 현재 전용 필드 없음|Measured/Unmeasured 문자열. 성공한 관측 경계와 결합한 UTC를 확보한 경우만 Measured|
|observation.utcTicks|같은 경계 공급자, 현재 전용 필드 없음|T 또는 null. Measured면 T 필수, Unmeasured면 null. 현재 시각을 나중에 읽어 채우지 않음|
|observation.diagnostic|같은 공급자의 경계 측정 결과|문자열 또는 null. Unmeasured면 비어 있지 않은 원인 필수, Measured는 null. 오류/미관측을 성공한0초로 표현하지 않음|
|lifecycle.paused|같은 Holder.Paused|bool. 명시 게임 정지의 의미를 보존, 메뉴/timeScale/포커스로 추정하지 않음|
|lifecycle.suspended|같은 Holder.Suspended|bool. 원시 wall 경계가 열렸던 수명 문맥, 복원 직후 OS 상태를 지시하는 명령이 아님|
|lifecycle.closed|같은 Holder.Closed|bool. 캡처의 종료 문맥, 앱 재시작을 무조건 Closed로 실행하지 않음|
|lifecycle.timeFaulted|같은 Holder.Faulted|bool. 시간 원천 오류의 흔적/미측정 구간, 새 시계를 검증 없이 정상으로 승인하지 않음|
|lifecycle.wallStartUtcTicks|같은 Holder.WallStart.Ticks|T 또는 null. Suspend에서 성공한 경계 표본만 보존. suspended=false이면 null, true/null은 경계 미측정이며 기준점 추정 금지|
|lifecycle.boundaryDiagnostic|같은 Holder.BoundaryDiagnostic|문자열 또는 null. 있으면 빈 값/공백만 거부. 최신 경계 진단, 전체 제외 원장 아님|
|lifecycle.excludedWallDuration|같은 Holder.ExcludedWallDuration|E 또는 null. 마지막 측정·닫힌 경계의 제외 길이. null은 없음/열림/미측정, 측정된0과 구별|

## 최신 원본·일관성과 재실행 결합

- [GameSession](../../Assets/MorakMorak/Runtime/Application/GameSession.cs)의 Holder.Root.Time/Current는 마지막 게시 투영이다. ObserveCore는 root revision을 유지하면서 Pending/Anchor/ObservationRevision을 함께 바꿀 수 있다. 따라서 time은 같은 holder의 **최신 Pending**에서 캡처하고 root/출처/수명도 같은 캡처에서 결합한다. Root.Time와 최신 Pending을 각각 더하거나 둘 중 큰 값을 취하지 않는다. 전체 Stamp/검증·경합 거부 규칙은2-4, 캡처 트리거는3-1이다.
- [SessionTimeModel](../../Assets/MorakMorak/Runtime/Core/SessionTimeModel.cs)은 현재 ActivePlay=Simulation, 연속 receipt, 양수 pending Duration, 비음수 HeadConsumed 및 `빈 큐→0 / 비어 있지 않음→HeadConsumed<선두 Duration`을 검사한다. 남은 길이는 `ΣDuration−HeadConsumed`이며 논리 축은 이미 처리한 prefix를 포함한다. 원래 Duration을 줄이면서 HeadConsumed도 유지하면 이중 차감이므로 거부한다. 큐 정렬/병합/누락 보충/실패 구간 삭제는 하지 않는다.
- 구간 Context는 같은 실행/평가/정의여야 하지만 현재 CheckSegment는 게시 revision의 완전 일치를 요구하지 않는다. 원래 구간의 revision과 정의 값을 보존하고2-4에서 저장의 root 문맥과 검증한다. 복원은 저장 소유/출처/시간 후보 전체 검증 후 **새 Scope/평가 객체**에 결합해야 한다. 저장된 문자열/숫자를 살아 있는 메모리 권한으로 사용하지 않는다.
- 현재 ObserveCore는 Running 경과만 큐에 추가하고 GameplayPause에서는 앵커만 전진한다. 타입/validator가 GameplayPause/Suspended route를 받아도 그것이 해당 경과의 오프라인 생산 허가는 아니다. 현재 생산 전이는 Running 외 경로를 GameplayPause 배분으로 처리하며 승인 Offline 경로는 없다. 이 타입들을 자동 Offline으로 바꾸지 않는다. 빈 ProductionIds의 Running도 논리 시간만 처리할 수 있으며 후속 복원은 현재 기능 허용을 재검사한다.
- 이전 실행의 Counter/Frequency/Epoch·Anchor 객체는 **영속 경과 원본에서 제외**한다. 정확한 기존 pending은 보존하고 새 실행/정상 복귀에서는 검증한 새 단조 앵커를 만든다. ObservationRevision/게임 revision/receipt가 같은 숫자라고 실행 소유가 같아지지 않는다. 기존 단순 후보 ClockCaptureState/PendingTimeState를 실제 Holder.Pending 대신 직렬화하지 않는다.

## UTC·수명 공백과 보존/제외

현재 [GameSessionLifecycle](../../Assets/MorakMorak/Runtime/Application/GameSessionLifecycle.cs)은 Suspend에서 foreground 단조 관측 후 별도로 UTC를 읽고 WallStart에 둔다. 모든 foreground 관측의 UTC 필드/일관 저장 캡처 API는 없다. WallStart가 있다는 이유로 마지막 Anchor와 정확히 같은 시각의 UTC라고 선언하지 않는다. observation.utcTicks는 Phase2에서 관측 경계와 대응 관계를 확보할 공급이 필요하며, 확보하지 못하면 Unmeasured/null/원인으로 보존한다. 그 상태에서 임의 과거 게시 시각·파일 수정 시각·저장 완료 시각·현재 UTC를 사용하여 자동 보상을 계산하지 않는다. 알려진 진행/pending은 보존하며 실행 간 gap 승인은 보류한다.

실행 간 마지막 관측 UTC와 열린 Suspend의 WallStart 선택 및 종료 표본의 결합은 [시간 정책](TIME_POLICY.md)의 UTC 기준점과 출처 절을 따른다. 저장은 그 근거를 같은 캡처에 보존한다. 경과 판정과 수명 전이는 5-2~5-3, 영속 구간 ID·세대/receipt와 확정 및 복구는 5-4~5-6에서 정한다.

수명 bool과 WallStart/진단/제외량은 원래 캡처의 사실로 보존한다. bool은 JSON bool만 허용하고 모순된 출처/경계는 부분 보정하지 않는다. 새 실행은 [시간 정책](TIME_POLICY.md)의 명시 수명 전이(5-3)를 따라 복원한다. 특히 Paused의 제외 의미를 잃거나 SuspendedPaused를 생산 허용 구간으로 바꾸지 않는다. InputGeneration/SessionInputToken·HasCommand/LastCommand·스레드/재진입 가드/구독은 이 진행 payload에서 제외하고 새 실행에서 새로 만든다. 이전 명령을 자동 재생하지 않는다. 숫자 receipt는 저장 큐의 로컬 소비 위치로 보존한다. 재실행의 구간 식별과 영속 소비 위치 대응은 5-4~5-6에서 정한다.

## 시간 필드의 정상·오류 기대 사례

독립 설계 기대값이며 새 제품 테스트 실행이 아니다. 성공 스칼라/DTO 생성만으로 전체 복원을 승인하지 않는다. 오류 시 원본 bytes·기존 라이브 상태/사실·유효 pending을 보존하며 이번 단계에 저장 reader/복원 API는 추가하지 않는다.

|사례|기대 결과|
|---|---|
|root와 최신 관측|root revision7/논리 축10초/빈 큐 후 관측해 Pending에 receipt5/Duration1/3이 추가되어도 root는 그대로일 수 있음. 캡처는 최신 pending1/3과 같은 holder의 관측 revision/UTC를 사용, 논리 축에 아직 더하지 않음|
|부분 소비 보존|LastCompleted4, receipt5 Duration5/HeadConsumed2, receipt6 Duration1/3이면 남은 길이10/3. 다음에 receipt5의1초 처리 성공 시 완료4 그대로/HeadConsumed3, 논리 축+1, 남은 길이7/3. 실패 시 모두 원래 값 유지|
|완전 소비와 재요청|위 원래 후보에서3초 처리하면 완료5/선두 receipt6/HeadConsumed0, 남은1/3. 같은 receipt5 재요청은 AlreadyApplied, 미래 receipt7/소비 위치 선행은 OutOfOrder. 이 메모리 의미를 durable 보장으로 확대하지 않음|
|공백/불량 큐|완료4 다음 receipt6, 중복 receipt5,0 Duration은 거부. 빈 큐/HeadConsumed1 또는 HeadConsumed=선두 Duration은 InvalidProgress. 누락 필드는 MissingField, 잘못된 모양은 InvalidShape, 숫자/순서는 기존 InvalidTimeSequence/OutOfOrder/InvalidDuration 의미에 연결|
|용량/정규형|4096 pending은 큐 한도 내,4097은 PendingTimeCapacityExceeded 등 기존 용량 의미로 거부. 한 전이 prefix128 및 수치 예산1024는 별도. receipt의 음수/소수/선행0·Int64 초과, UTC 범위 초과·로컬 시각은 거부하며 감아 돌리지 않음|
|이전 실행 앵커|이전 Counter100/Frequency3/EpochA와 새 Counter1/EpochB는 차감하지 않음. 저장 pending1/3은 그대로 보존, 새 앵커로 이후 관측. 이전 토큰/receipt 숫자만으로 새 실행 권한 승인 금지|
|UTC와 미측정|Measured이면 T0도 유효한 순간, null은 오류. Unmeasured는 null/원인 필수,0으로 채우지 않음. utcStatus/utcTicks 조합 모순은 후보 거부, 미측정 상태는 임의 gap 지급 금지|
|UTC 기준 중복 방지|마지막 게시 UTC t0, 보존 pending이 t0~t1을 포함하면 실행 간 후보는 t1 이후만. 현재 API가 t1의 UTC를 공급하지 못하면 t0로 후퇴 계산하지 않음. 수명 UTC 역행은 기존 ClockRollback+0 후보/진단을 유지, 측정 실패와 구별|
|정지/오류 진단|Paused+Suspended를 원래 의미로 보존. wallStart=null/TimeFaulted=true를 현재 UTC로 보정하지 않음. ExcludedWallDuration null과 측정된0은 서로 다르며 보상 성공으로 바꾸지 않음|
|축/정의/대상 불일치|현 모델 ActivePlay≠Simulation은 InconsistentGameTime. 구간 소유 불일치는 SessionOwnerMismatch, 잘못된 route는 InvalidTimeRoute, 중복/미등록 대상은 DuplicateGameplayContent/UnknownContentReference. 미래 Offline 도입은4~5 및 Phase2에서 축/route/validator를 함께 확장해야 함|

# 저장 정책 기계 프로필과 진행 형식

[SAVE_POLICY.json](SAVE_POLICY.json)의 profileSchema 1은 정책 프로필 버전이다. 진행 파일은 기존 7개 필드 봉투와 saveSchema 1을 사용한다. 최소 봉투만 통과한 과거 fixture는 전체 진행 파일로 적용하지 않는다. 미지원 버전·누락·미등록 확장·모순은 원본을 보존하고 적용을 보류한다.

- 필드 배치의 원본은 프로필의 objects, 정확 값·ID·버전의 원본은 types와 공통 정책이다. 필수 키는 null을 허용하는 경우에도 존재해야 한다. provenance.policySourceKey는 기존 선택 문자열로 유지한다. UTF-8, 주석·후행 쉼표·중복 키·미등록 필드 거부, Ordinal 값 비교를 적용한다. 읽을 때 파일 시작의 UTF-8 BOM 하나를 허용하고 작성은 BOM 없이 한다.
- 기존 일곱 payload 영역에 필수 ledger를 추가한다. 계보·파일 세대·경계 ID는 영을 제외한 소문자 hex 32자리의 불투명 식별자다. 소유/계보 문맥에서 충돌을 검사한다. 부모 세대 null은 첫 세대에만 허용한다. 파일 역할과 선행 관계까지 확인하며 ID나 원본 지문만으로 확정을 증명하지 않는다. 구간 순번과 다음 순번은 양수 Int64 정규 문자열이며 고갈/충돌 시 새 값을 감아 돌리지 않는다.
- ledger.intervals는 원래 경계·할당·소비 위치, ledger.receipts는 승인 범위별 상태 세대와 실제 생산 증가량을 담는다. 열린 구간의 끝과 미측정 길이는 null이다. 유효한 닫힌 0초는 정규 0으로 표현한다. 원시 시간에는 승인·제외·보류를 보존하고, 영수증과 소비 위치는 승인 구간만 이어 붙인 축을 쓴다.
- 큐의 offlineSpan은 OfflineAccepted에서만 필수 객체이고 다른 경로에서는 필수 null이다. 조각 길이와 승인 범위의 차가 같아야 하며 확정한 부분은 원래 Duration과 별도의 HeadConsumed로 검산한다.
- 오프라인 영수증과 이력 체크포인트의 단위 회차와 실제 지급을 종류별로 합산한다. 누적 단위 회차에서 오프라인 회차를 뺀 값에 기존 Running 생산량을 적용하고 오프라인 실제 지급을 더해 생산 사실을 대조한다. Simulation은 ActivePlay와 확정된 승인 Offline 시간의 합과 일치해야 한다. 새 효과 지원은 검산 근거를 보존하는 별도 계약이 필요하다.
- 파일/구조·검증 작업 예산은 아래 한도 절을 따른다. 영수증 이력 요약/보존은 6-5, 저장 reader·validator는 Step7~9 범위다.

## Roadmap 04 진행 저장 v2 형식

Roadmap 04 확장은 `saveSchema: 2`로 식별한다. v1의 봉투 7개와 payload 8개 영역을 재사용하고 v2에 필수 `payload.roadmap04` 객체를 추가한다. v1은 현재의 닫힌 형식과 검산으로 읽는다. v2는 확장 필드의 존재와 실제 주기·강화 소비·생산 원장 검산이 필수이므로 헤더에서 전용 판독 경로를 선택한다. `numericSchema: 1`과 `timeSchema: 1`은 재사용한다. 구현 시 기계 프로필 `profileSchema: 2`에 v1·v2 규칙을 버전별로 등록한다. 현재 [기계 프로필](SAVE_POLICY.json)과 [제품 판독기](../../Assets/MorakMorak/Runtime/Infrastructure/ProgressSaveDocumentReader.cs)는 v1을 지원한다. v2 reader·writer·검사기·이전 연결은 Phase 2 구현 범위다.

### v2 필수 객체와 참조

`payload.roadmap04`는 아래 필드를 모두 가진다. 객체 내부 필드도 모두 필수이고, 표에 지정한 nullable 필드만 `null`을 허용한다. 해당 대상이나 이력이 없으면 배열은 `[]`로 기록한다. 현재 저장의 단일 자원 구조를 이어 사용하며 실제 결제 자원 참조를 `state.resourceId` 및 원래 정의와 대조한다. 숫자·ID 타입은 v1의 `UIntCount`, `Ratio`, `PositiveRatio`, `Version`, `NonnegativeInt64`, `PositiveInt64`, `OpaqueId` 및 해당 콘텐츠 종류의 정규형을 사용한다. 단계·수량은 정수 문자열, 소비·지급·초·배율은 정확한 수치 객체로 기록한다. 다음 순번의 가격 지수 범위와 저장 정수의 범위는 구분한다.

|필드|행 또는 객체의 형식|
|---|---|
|`upgradeStates[]` · `upgradeFacts[]`|두 배열의 키는 `purchaseFeatureId/purchaseContentId`다. 상태 행은 키와 `level/successfulPurchases`, 사실 행은 키와 `resourceId/purchases/spent`를 가진다. 구매 기능·상품 종류·효과 대상은 검증한 정의에서 확인한다. 자동화 보유 구매의 수량·소비는 기존 `state.automations`와 `facts.automations`를 사용한다. v2의 `facts.purchaseSpent`는 자동화 보유 구매와 강화 구매 실제 소비를 한 번씩 합한 값이다.|
|`productionSources[]` · `captureSourceId`|출처 행은 `sourceId`(OpaqueId), `contentRevision`(Version), `provenance`(기존 Provenance 객체)를 가진다. `captureSourceId`가 가리키는 행은 봉투의 콘텐츠 리비전과 `payload.provenance`에 대응한다. 생산과 탭의 과거 출처는 같은 저장 소유·계보의 검증 가능한 원래 정의와 연결한다.|
|`tapTotals[]`|탭 획득 누계 행은 `sourceId/appliedLevel/tapCount/acquired`를 가진다. 키는 원래 출처와 적용 단계의 쌍이다. `appliedLevel`은 단계 정수 문자열이며 원래 정책에서 강화가 적용되지 않았음이 확인된 분량은 `null`이다. `tapCount`는 양수 `UIntCount` 문자열, `acquired`는 정확한 비음수 `Ratio`다. 검증된 성공 탭이 없으면 빈 배열이다.|
|`effects[]`|`effectId/sourceId/featureId/scope/automationId/startSimulation/endSimulation/multiplier/minimumPeriod`를 기록한다. ID는 출처 및 승인된 효과 규칙을 가리킨다. 범위는 `AllAutomations` 또는 `Automation`이고 대상 ID는 전자에서 `null`, 후자에서 필수다. 종료 시각 `null`은 해당 효과 계약이 무기한을 명시할 때만 사용한다. `minimumPeriod`는 쿨타임 하한이 필요한 효과에서 양수 유리수 초, 해당하지 않는 효과에서 `null`이다. 기간제 효과는 종료 시각이 시작보다 뒤여야 한다.|
|`productionEvidence[]`|경계 근거 행은 `evidenceId/sourceId/generationId/gameplayRevision/simulation`, 해당 경계의 `upgradeLevels[]`와 `effectIds[]`, `automations[]`를 가진다. 강화 단계 행은 구매 키와 `level`, 자동화 행은 `contentId/owned/productionAllowed`를 가진다. 근거에서 유효 생산량과 전환 목표를 검산하는 데 필요한 적용 정의·지원 및 효과를 연결한다.|
|`productionCycles[]`|현재 양수 보유의 통합 그룹마다 `contentId/activeEvidenceId/pending`를 한 행 둔다. `activeEvidenceId`는 실제 주기를 적용한 경계를 가리킨다. `pending`은 `null` 또는 `{targetPeriod, evidenceId}`이며 적용 시점은 그 그룹의 현재 회차 완료다. `state.automations[].groups[]`의 `period/progress`에 실제 주기·진행을 기록한다. `production`은 원래 정의의 개체당 기본 회당량이며 효과 포함 지급량은 검증된 경계 근거에서 계산한다.|
|`pendingProduction[]` · `offlineReceiptEvidence[]`|미처리 행은 `receipt/evidenceIds`, 오프라인 영수증 행은 기존 `span`과 `evidenceIds`다. 각각 기존 `time.pending[]` 또는 `ledger.receipts[]`의 동일 항목을 가리킨다. 근거 목록은 적용 시간 순서로 두고 기존 원래 Duration·승인 범위·소비 위치를 재사용한다. 기존 오프라인 정책 출처의 배율·상한과 승인 범위는 원래 구간에서 검증한다.|
|`runningCheckpoint` · `runningProduction[]`|온라인 이력 요약은 `generationId/throughSimulation/automationTotals`를 가진다. 경계 전 이력이 없다면 `runningCheckpoint: null`이다. 온라인 상세 행은 `fromSimulation/toSimulation/generationId/gameplayRevision/evidenceIds/automationDeltas`, 경계 진행을 대조할 `cycleStarts[]/cycleEnds[]`를 가진다. 경계 회차 행은 `contentId/period/progress/activeEvidenceId/pending`을 기록한다. `automationTotals`와 `automationDeltas`는 기존 ProductionDelta 행 형식을 사용한다.|

키로 읽는 배열은 중복을 거절하고 키의 Ordinal 순서로 쓴다. 시간 구간과 근거 목록은 실제 처리 순서를 보존한다. 생산 상세 행의 시작은 이전 확정 상태이고, 종료 시각의 완료 회차는 해당 행에 한 번 포함한다. 효과와 생산 근거는 같은 원본에서 검증한 값으로 연결하며, 참조하는 범위나 원인을 생략하거나 가상의 기본 근거를 채우지 않는다. 온라인 상세·요약과 기존 오프라인 영수증·요약의 기여 범위는 겹치지 않아야 한다. 각각 검증한 정확 회차·지급을 생산 사실과 대조한다. v1 방식의 현재 기본 회당량으로 강화가 적용된 Running 이력을 일괄 역산하지 않는다. 확인한 이력만 체크포인트에 합산하며, 남은 상세 이력·미처리 경과·진행 중 회차가 참조하는 출처와 근거를 보존한다. 입장에는 기존 파일·작업 한도와 확정 세대 검증을 적용한다. [정산 입장과 승인 선두](../03_Features/OfflineProduction.md#roadmap-04-복원-이후-정산-입장과-승인-선두), [회차·분할 계산](../03_Features/OfflineProduction.md#roadmap-04-강화-경계와-승인-회차-계산), [파일 확정](#roadmap-04-승인-소비-확정과-중복-재시도)을 적용한다.

기본·강화 탭을 지원하는 v2에서 같은 출처와 적용 단계의 성공 탭만 같은 행에 누적한다. 금액은 검증된 원래 정의·지원 상태에서 [탭당 획득량](../03_Features/TapUpgrade.md#대상과-단계별-탭당-획득량)을 산출해 횟수와 곱해 대조한다. 행의 횟수와 지급 합은 각각 `facts.tapCount`와 `facts.tapAcquired`에 일치해야 한다. 탭 지급·사실·누계는 동일한 게시와 저장 캡처에서 확정한다. 같은 키의 중복을 거절하고 출처 ID는 Ordinal, 같은 출처 안에서는 `null`을 먼저 두고 단계를 숫자 오름차순으로 쓴다. 취소·차단된 탭은 누계에 들어가지 않는다. 확률·연속 탭을 저장하는 지원은 해당 효과의 검산 근거와 형식 계약이 마련될 때 추가한다. 현재 지원하지 않는 과거 효과를 기본 탭으로 변환하는 후보는 보류한다.

### 버전별 검증과 실패 위치

|순서|검증 및 진단 위치|
|---|---|
|봉투·소유·지원 버전|요청 소유와 봉투를 기존 순서로 검증한다. 미지원 진행 버전은 `#/saveSchema`에서 `UnsupportedSaveSchema`로 반환한다. 현재 v1 reader가 v2를 받는 경우도 이 경계다.|
|버전별 구조와 정확 수치|v1의 추가 필드는 `UnknownField`다. v2 필수 객체나 필드가 없으면 해당 경로의 `MissingField`, 허용하지 않는 형태·null은 `InvalidShape`로 처리한다. 중복·알 수 없는 필드·비정규 수치·범위 초과에는 기존 구조·수치 진단을 사용하며 구체 경로를 돌려준다.|
|소유·출처·지원 참조|원래 정의·정책 근거를 확인할 수 없는 경우 출처 경로와 `CompatibilityReviewRequired` 또는 해당 지원 진단을 반환한다. 제공한 출처·캡처가 서로 모순되면 기존 `InconsistentSaveProvenance` 또는 `InconsistentSaveCapture`를 적용한다. 알 수 없는 효과나 콘텐츠는 해당 ID·경로의 원래 진단을 전달한다.|
|상태·사실·회차·원장 대조|강화 상태 누계·구매 사실·총 소비·잔액이 어긋나면 관련 `state/facts/roadmap04` 경로의 상태 진단을 반환한다. 탭 누계의 출처·지급·횟수에 문제가 있으면 `tapTotals`의 관련 행 또는 `facts`의 불일치 필드를 지정한다. 그룹·대기 주기 근거 또는 진행 범위를 검증하지 못하면 해당 회차 경로를 지정한다. 확정 세대·승인 범위·소비 위치·영수증·이력 합계의 모순은 기존 시간·원장 진단에 연결한다. 한 경계라도 실패하면 원본 bytes와 기존 게시 상태를 보존한다.|

v1의 적법한 필드 부재는 v1 형식으로 판정한다. v2의 `[]`는 근거가 검증된 빈 집합, 지정된 `null`은 대기·종료·요약 등이 없다는 확인값이다. 다른 버전의 필드를 0·빈 값으로 보충해 복원하지 않는다. v1에서 v2로 넘어갈 조건과 원래 미적용의 검증은 [복원 호환](#roadmap-04-저장-버전과-구성-변경의-복원-호환)과 [승인 이전](#roadmap-04-승인된-저장-이전과-강화-참조-변환)을 따른다.

# 저장·정책 입력과 작업 한도

[SAVE_POLICY.json](SAVE_POLICY.json)의 limits가 공통 한도의 원본이다. 오프라인 프로필은 정책 입력·검증·정산 요청 한도를 참조한다. 모든 최대값은 경계를 포함하며 일반 한도와 필드/도메인 한도 중 먼저 도달하는 제약을 적용한다.

|단위|진행 파일|저장/오프라인 정책 프로필|
|---|---:|---:|
|원본 UTF-8 바이트(BOM 포함)|33,554,432|262,144|
|디코딩된 JSON 텍스트 UTF-16 코드 단위(제거한 선두 BOM 제외)|33,554,432|262,144|
|컨테이너 깊이(루트 객체 1)|24|16|
|JSON 값 노드|524,288|32,768|
|한 객체의 키 / 한 배열의 항목|64 / 4,096|128 / 1,024|
|키 / 문자열 값의 이스케이프 해제 후 UTF-16 코드 단위|128 / 1,048,576|128 / 16,384|

- 값 노드는 루트, 객체/배열, 스칼라와 null을 각각 1로 센다. 키 자체는 노드에 더하지 않고 멤버 및 키 길이 한도로 검사한다. 깊이는 객체/배열을 중첩할 때만 증가한다. 바이트는 읽기/쓰기 스트림과 실제 전송에 적용하고, 문자·노드·깊이·멤버·배열 한도는 파싱 중 다음 값을 받아들이기 전에 검사한다. 인코딩 오류는 예산 오류와 별도다. 작성 후보와 재읽기에도 같은 한도를 적용한다.
- 한 저장/읽기·복구 작업은 전용 소유 디렉터리에서 검사한 엔트리 128개, 확인 대상의 서로 다른 파일 16개, 실제 읽기+쓰기 합계 268,435,456바이트까지 허용한다. 역할 판정에서 제외된 엔트리도 이미 검사했다면 센다. 메타데이터 조회만 해도 확인한 파일은 파일 수에 포함하고, 같은 파일 재읽기는 바이트에 다시 더한다. 쓰기/교체 전 필수 검증·확인에 필요한 여유가 있는지 점검한다. 교체 뒤 확인 예산 초과로 실제 상태가 확정되지 않으면 OutcomeUnknown으로 남긴다.
- 한 논리 검증 작업은 값/참조 방문 1,048,576회, 수치 primitive 65,536회까지 허용한다. 객체/배열/스칼라 검증 방문 및 개별 관계·참조 조회를 센다. 다시 검사한 항목과 중첩 수치 호출도 누적한다. 정확 연산 부분 배치에는 기존 1,024회 한도를 사용하고 모든 배치를 같은 검증 작업의 누적 한도에 합산한다. 검증 작업의 수치는 게임 전이를 더 크게 실행할 수 있는 예산이 아니다. 완전한 검증 전에는 저장 후보를 적용하지 않는다.
- 실제 생산/정산 요청당 수치 primitive 1,024회, 선택 구간 128개와 pending 4,096개는 기존 한도를 참조한다. 같은 요청을 여러 조각이나 항목으로 나눠도 예산을 다시 부여하지 않는다. 새 요청에서 더 작은 연속 선두를 검증할 수 있으나, 실패한 요청은 원래 확정 위치와 미처리 시간을 보존한다.
- 입력 초과는 SaveInputBudgetExceeded/PolicyInputBudgetExceeded, 작업 초과는 SaveIoBudgetExceeded/SaveValidationBudgetExceeded로 경로와 초과 차원을 기록한다. 바이트·구조·내용을 잘라서 통과시키거나, 일부분만 적용하거나, 확인하지 못한 파일을 NoData로 처리하지 않는다. 정상본·임시본·복구 증거와 유효 pending을 보존한다. 파일/배열의 상한은 자동 정리 허용량이나 영수증 보존 정책을 뜻하지 않는다.

초기 상한은 기존 4 MiB 구성 파일 경계와 분리했다. 진행 파일에는 최대 4,096개 pending과 항목별 대상·정확 분수·영수증이 함께 들어가므로 더 큰 저장 입력 경계를 둔다. 정책 프로필은 이력 없이 고정 구조를 표현하므로 더 작은 경계를 사용한다. 한도에 들어오는 개별 값의 모든 조합이 파일/검증 전체 한도를 통과한다고 가정하지 않으며 실제 메모리·시간은 Phase2/3에서 확인한다.

# 영속 세대·정산 이력의 보존과 요약

초기 보존 한도는 [SAVE_POLICY.json](SAVE_POLICY.json)의 historyRetention을 따른다. 같은 소유·계보의 현재본 C 한 개와 직전 정상본 B 한 개를 유지한다. 현재 후보의 원장에는 상세 구간 256개, 상세 정산 영수증 1,024개, 현재 세대 외 선행 세대 연결 256개까지 둔다. 기존 한도에 더해 새 파일을 만들 때에는 해당 소유의 임시/복구 증거 파일 T·Q 합계가 8개를 넘지 않아야 한다. 이 수치는 관측/쓰기 입장에 쓰이며 이미 남은 원본을 삭제할 권한이 아니다.

- 요약은 확인된 현재본의 같은 계보에서 직전 확정 세대와 원본을 대조한 뒤, 요약 경계 바로 다음의 연속된 원래 구간에만 적용한다. 닫기·할당이 확정되어 있고 승인분 전체를 소비했으며 남은 범위는 확정 제외여야 한다. 열린·미측정 불명·부분 소비·보류·결과 불명 및 아직 pending이 참조하는 구간은 상세 상태를 유지한다. 앞선 구간이 남으면 뒤 구간을 건너뛰어 하나의 완료 경계로 요약하지 않는다.
- 새 체크포인트는 이전 요약과 이번에 제거할 상세 영수증으로부터 마지막 요약 구간 순번, 승인 소비 누계와 자동화 종류별 정확 단위 회차·재화 누계를 만든다. 첫 요약 순번과 누계는 0, 종류별 목록은 비어 있다. 요약한 범위와 남은 상세 이력은 겹치지 않는다. 요약 전후의 총소비·총회차·총지급, Simulation과 ActivePlay의 관계를 독립 비교하고 상태·사실·남은 승인 위치가 그대로인지 확인한다. 재화 잔액에서 누계를 역산하지 않는다.
- 세대는 최초 순번 1과 null 부모에서 시작한다. 새 후보에 선행 세대 ID와 다음 정확 순번을 함께 둔다. 직전 선행 세대 및 상세 구간 경계·영수증·미확정 복구 증거가 참조하는 세대는 남긴다. 검증했고 더는 이 상세 증거에 쓰이지 않는 오래된 연속 링크만 줄일 수 있다. 잘라낸 선두의 마지막 링크는 generationAnchor에 보존하고, 그 뒤부터 현재까지 parent ID와 순번이 이어져야 한다. 처음에는 앵커가 null이다. 파일 목록에서 관측한 C/B 관계, 쓰기 확인, 원본 검증을 함께 사용하며 저장 본문에 적힌 순번만으로 분기나 잃어버린 확정을 해소하지 않는다.
- 현재 계보가 검증되고 원래 구간 순번이 요약 경계 이하임을 확인한 요청은 RetiredInterval로 거부하고 재지급하지 않는다. 상세 영수증과 정확한 결과를 다시 보여 줄 수 있는 범위는 보존된 영수증까지다. 낡은 복구본이나 검증되지 않은 원래 경계를 새 순번이나 새 부재로 발급하지 않는다. 이후 확정 이력을 확인할 수 없는 B나 다른 계보/분기와의 충돌은 원본을 보존하고 5-6 기준으로 보류한다.
- 새 요약·남은 상세·파일 세대를 전체 진행 상태와 함께 검증해 같은 저장 후보로 기록하고 5-5 절차에 따라 확정한다. 요약을 별도 파일에 먼저 게시하거나 B에서 과거 상세를 지우지 않는다. 실패·결과 불명이면 기존 확정 근거와 원본을 유지하고 대조한다. T/Q는 기존 정리 또는 명시 복구 절차에서 불필요와 소유가 확인된 것만 정리할 수 있다.
- 한도 도달 시 적용 가능한 완료 선두를 먼저 검사한다. 검증된 요약으로도 파일/검증 예산을 만족하지 못하거나 보존이 필요한 기록을 줄여야 하면 SaveHistoryBudgetExceeded로 새 쓰기/정산 후보를 보류한다. 열린/미처리 시간·증거를 버리거나 순번을 다시 사용하지 않는다. 요약 검산·계보 모순은 InconsistentSaveHistory로 보존한다.

# 전체 캡처와 복원 후보

아래 계약은 Step2-1~2-3을 결합한다. 현재 [SessionSnapshot](../../Assets/MorakMorak/Runtime/Application/SessionSnapshot.cs) 생성자와 GameSession.Publish는 실행 객체/Stamp·정의 결합을 검사하지만 저장 capture/restore API는 없다. 생성자 통과만으로 누적 사실/시간 큐·출처/UTC 검증이 끝나지 않는다. 현재 GameSession.Create는 NewGame 경로이므로 저장 복원을 CreateInitial/NewGame으로 대체하지 않는다.

### 논리 payload 종합과 공통 revision

|payload 영역|책임·필수성|같은 캡처에서의 연결|
|---|---|---|
|provenance|필수 객체, 기존16개 중15개 필수/SourceKey 선택|봉투 소유/버전·Applied/Definition·검증한 정책 원본과 일치|
|state/facts|각각 필수 객체, 기존26개 논리 필드|같은 GameplaySnapshot, 자원/자동화 집합·잔액/누적 교차 검산|
|time|필수 객체, 구간 포함 기존11개 필드|같은 holder의 최신 Pending. State/Facts와 같은 게시 Stamp, 구간은 원래 관측 Context|
|observation/lifecycle|각각 필수 객체, 기존11개 필드|같은 holder의 관측 순서/수명·측정 경계. UTC 미측정은 명시 보존|
|capture|필수 객체, 아래2개 필수 필드|게시 revision과 관측 revision의 결합 값. durable 세대/순번/실행 소유 아님|

|필드(payload 아래)|실제 원본|타입·범위/보존·검증|
|---|---|---|
|capture.gameplayRevision|Holder.Root.Gameplay.State/Facts.Stamp.Revision 및 같은 Holder.Pending.Stamp.Revision|L(정규 십진 문자열0~Int64.MaxValue), 필수. 캡처 전 세 Stamp가 Matches하고 revision이 같음을 각각 확인한 뒤 하나로 저장. 미확인 값을 한 숫자로 덮어쓰지 않음|
|capture.observationRevision|같은 Holder.ObservationRevision|L, 필수. observation.revision과 중복 보존/완전 일치 검산. 게임 revision과 숫자가 같을 필요 없음|

L은 앞 시간 절의 계약을 재사용한다. 위 일곱 영역은 캡처의 기반이며 진행 파일은 기계 프로필의 ledger와 승인 Offline의 큐 대응을 함께 검증한다. 필수 영역/필드 누락과 nullable null을 구분하고 중복 키·미지원 확장은 거부하며 원본을 보존한다.

### 캡처 작성·봉인 경계

1. 신뢰된 명시 gameId/slotId 요청을 받고 GameSession 소유 스레드/직렬 요청 경계 안에서 holder H와 H.Root/Applied/Definition/Pending/Anchor/ObservationRevision/수명 문맥을 고정한다. 별도 Current/Lifecycle 조회 결과를 모으지 않는다. 저장이 필요한 관측 수행 여부/시점은 아래 Step3-2 절이며 이번에 자동 정산·구매·receipt 소비를 추가하지 않는다.
2. 같은 H에서 모든 필드와 검증된 정책 Document/schema·출처를 불변 값으로 복사한다. 요청/키/봉투/정의 소유를 대조하고 State/Facts/Pending의 같은 실행·평가·정의 및 정확한 게시 revision 일치를 확인한다. Root.Time는 최신 Pending의 대체 원본으로 쓰지 않는다. time의 이미 게시한 축/완료 위치는 root와 모순될 수 없고 관측으로 추가된 pending은 그대로 보존한다.
3. 관측 UTC 공급 결과는 바로 그 H의 관측 경계와 결합되어야 한다. 느린 UTC 읽기/재진입 중 관측·Pause·Suspend·Close·오류 복구 등으로 holder가 바뀌면 결과를 새 holder에 붙이지 않는다. 경계 대응을 확보하지 못하면 기존 Unmeasured/null/원인 계약으로 후보를 만들 수 있으나 자동 gap 지급은 허용하지 않는다. 오류를 Measured로 승인하지 않는다.
4. 봉인 전에 H가 현재 holder와 같은지, Applied/Definition 및 요청 소유/대상이 유지되는지 다시 확인한다. root revision이 같아도 관측/수명만 바뀐 다른 holder는 거부한다. 완성되지 않은 필드 조각을 재사용하지 않고 새 캡처 요청으로 다시 시작한다. 부분 필드 교체/무한 자동 재시도는 하지 않으며 최신 요청 선택은3-2, 재시도는3-3에서 정한다.
5. 같은 수치/도메인 정책으로 전체 후보를 검증하고 불변 저장 값으로 봉인한다. 이후 serializer/IO는 이 값만 사용하며 라이브 holder를 다시 읽지 않는다. 봉인 뒤 게임이 전진해도 그 후보는 해당 시점의 유효 스냅샷이다. 이것을 최신 저장 보장이나 파일 성공으로 보고하지 않는다. 비동기 쓰기 순서/오래된 파일 교체 방지는3-2/3-4~3-6/5-2 책임이다.

캡처 가드는 메모리 H/실행 소유·관측 문맥을 사용하며 그 참조를 payload로 직렬화하지 않는다. revision만 같거나 identity hash만 맞는 것으로 같은 캡처임을 입증할 수 없다. 저장 내용 검증은 우연한 모순을 검출하는 계약이며 모든 값을 일관되게 조작한 파일이나 해석 출처의 진위를 암호학적으로 증명하지 않는다.

### 복원 후보 검증 순서와 적용 경계

아래는 선행 조건 순서다. 같은 단계에서 여러 오류를 수집하더라도 뒤 단계 성공/라이브 적용으로 실패를 덮지 않는다. 구체 코드·필드 정렬/확장 판정은2-5~2-6/6으로 연결한다.

|단계|검사·산출물|실패/보류와 보존|
|---|---|---|
|R1 구조/소유/지원 버전|원본 bytes 보존→지원 parser의 구문/알려진 중복 필드/필수 영역·봉투/요청·키 owner·지원 schema 검사. 기계 예산은6에서 정함|MissingField/InvalidShape/SaveOwnerMismatch/Unsupported 계열 등. 미지원 payload를 현재 형식으로 강제 파싱/삭제하지 않음|
|R2 원래 출처/호환|출처 버전·정규형·identity와 해석 원본의 일관성 검증. 현재 구성과의 관계·서비스/등록·Off/Unknown 판정은2-5, 명시 이전 후보는2-6|원본 불명/다른 출처는 CompatibilityReviewRequired로 보류. metadata만 현재값으로 바꿔 다음 검사 통과시키지 않음|
|R3 값/교차 검산|정확 스칼라·전체 ID 집합/그룹·누적 식·두 시간 축/큐 순서/소비 위치·capture 두 revision·UTC status/null·수명 경계 검증|각 기존 도메인/수치 오류 및 아래 예정 캡처 진단. 예산 실패도 전체 후보 거부, 나머지를0으로 보정하지 않음|
|R4 새 실행 문맥 결합|호환/복원 허용된 후보만 격리된 workspace/검증된 Applied·Definition·새 Scope/평가에 결합. State/Facts/Time는 저장 gameplayRevision을 공유, 구간은 자기 revision/정의 값을 유지하고 같은 새 실행에 결합|현재 NewGame API/현재 Applied를 속여 기존 진행을 적용하지 않음. 원래 Source와 새 대상이 모두 검증돼야 하며 대상이 바뀌면 재검토|
|R5 재검증/원자 교체|결합 후 Core 게임/사실·시간 검사와 구성/실제 기능 허용을 다시 검증. 명시적 복원 요청의 같은 game/slot·대상 root/holder/Applied·수명/입력 경계가 아직 유효한지 검사 후 게임/사실/시간/pending/출처를 한 번에 교체|느린 읽기 중 대상 관측/입력/구성/소유가 바뀌면 자동 덮어쓰기 금지. 기존 라이브/파일 유지. 실제 입력 차단/교체 입장은3-2, 알림/수명은3-3/5-1, 구현은 Phase2|

R3의 추가 저장 불변 조건은 `capture.observationRevision=observation.revision`, 모든 원래 구간 정의가 provenance와 같음, `0≤구간 Context.Revision≤capture.gameplayRevision`이다. 마지막 상한은 **새 저장 후보 계약**으로 현재 SessionTimeModel.CheckSegment가 검사한다고 주장하지 않는다. 오래된 구간 revision은 유효할 수 있지만 미래 root에서 가져온 구간은 섞지 않는다. 저장 root revision은 게임 값과 함께 보존하고 무음0 재설정하지 않으며, Int64.MaxValue 도달 시 새 전이를 감아 돌려 허용하지 않는다. 명시 이전/세대 설계는2-6/5-2다.

새 실행의 관측 revision/입력 generation/단조 앵커는 새 실행의 값으로 시작한다. 저장 observation/capture 순서는 출처 추적 값이지 새 프로세스의 단조 순서 권한이 아니다. receipt/HeadConsumed/큐의 로컬 관계는 보존하되 실행 간 receipt 키/세대 매핑은5-2에서 결정한다. 미정 세대 없이 pending을 삭제하거나 완료 receipt를 올려 복원을 성공시키지 않는다. 복원 후 이전 pending→승인 Offline→새 Running 순서를 유지하는 실제 수명/정산은4~5/Phase2 책임이다. UTC 미측정 후보의 알려진 진행 보존과 gap 보상 허용을 구분하며 이번 설계만으로 자동 Running/보상/입력을 열지 않는다.

불변 후보 검증 성공·새 실행 결합 성공·메모리 적용·파일 내구 성공은 각각 다른 결과다. 실패한 candidate로 알림/보상/사실 누계·receipt 소비를 발행하지 않는다. 실제 복원 알림 규칙과 파일 회복/마지막 정상본·durable commit 중단점은3/5에서 정한다.

### 종합 정상·거부 기대 사례

아래는 독립 설계 사례이며 제품 테스트 실행이 아니다. InvalidSaveCapture(잘못된 capture 타입/정규형), InconsistentSaveCapture(캡처 값 모순), StaleSaveCapture(봉인 전 holder 변경), StaleRestoreTarget(복원 대상 변경)은 **이번 설계의 예정 진단명**이며 구현된 API가 아니다. 필드 경로/기존 도메인 진단을 함께 유지한다.

|사례|기대 결과|
|---|---|
|정상 전체 후보|같은 owner/출처, State/Facts/Pending revision7, capture.gameplayRevision7, observation/capture 관측12, 원래 구간 revision6/receipt5/Duration1/3과 완료4/HeadConsumed0이면 구간이 과거라는 이유로 거부하지 않음. 나머지 값/호환·수명·서비스까지 성공해야 복원 후보가 됨|
|혼합 게시 revision|State7/Facts6 또는 Pending6을 복사하면 캡처 거부. 공유 revision7 하나로 덮어 통과시키지 않음. 기존 StaleSessionRevision 의미/캡처 불일치로 원본 보존|
|같은 게시 revision의 새 관측|H1 root7/관측12 복사 중 H2 root7/관측13으로 바뀌면 StaleSaveCapture. H1의 UTC에 H2의 pending을 붙이지 않음|
|같은 숫자의 다른 소유|다른 세션/평가 객체·game/slot에서 revision7을 가져와도 거부. 실행 객체는 SessionOwnerMismatch, 영속 owner는 SaveOwnerMismatch, 출처 모순은 InconsistentSaveProvenance로 구분|
|오래된 UTC/정의 조각|같은 root7이라도 다른 관측 경계의 UTC 또는 다른 Applied/정책 Document의 schema/identity 조각을 붙인 후보는 거부. 정확한 대응 불명은 Unmeasured/원인으로만 보존, 현재값 채움 금지|
|필수/중복/null|capture 또는 state/facts/time 등 필수 영역 누락은 MissingField, 알려진 필드 중복은 InvalidShape 의미로 거부. SourceKey 생략과 허용된 nullable null만 정상이며 빈 배열은 누락으로 바꾸지 않음|
|저장 revision 모순|capture 관측12/observation13은 InconsistentSaveCapture. 구간 revision8/root7도 거부. 구간 revision6/root7은 나머지 동일 실행/정의 검증을 계속함|
|스칼라 성공·전체 모순|잔액/누적 식·ID 집합/그룹/공유 진행·HeadConsumed/receipt 중 하나라도 틀리면 R3에서 전체 거부. 정상 수치 parser 성공은 복원 성공 아님|
|불변 후보 후 게임 전진|H1 봉인 완료 후 H2에서 입력/관측이 진행돼도 H1 값은 변하지 않고 해당 시점의 후보로 유지. 최신 쓰기 채택/순서는3에서 판단, 필드 일부만 H2로 갱신 금지|
|읽기 중 대상 변경|대상 T1에 대한 복원 검증 중 T2에서 관측/입력/구성/슬롯 전환이 일어나면 StaleRestoreTarget, 라이브 T2/원본 파일 유지. 같은 게임 revision만 비교해 덮어쓰지 않음|
|새 실행·실패 원자성|새 Scope/평가 결합 후 재검증 실패하면 기존 세션 그대로, 임시 새 문맥만 폐기. 성공해도 이전 token/Anchor 재사용·NewGame 초기 지급·즉시 Offline 보상·파일 commit 성공을 주장하지 않음|

### 단계별 남은 결정

2-5의 호환 판정과2-6의 이전/확장·원본 보존 계약을 유지한다. 3-1은 트리거/주기·예산,3-2는 캡처/동시 요청·입력/복원 입장과 최신 요청 채택,3-3은 요청 결과/재시도·알림,3-4~3-6은 파일 쓰기/충돌·복구/실패를 다룬다. 4는 Offline 승인 값/효과,5-1은 UTC/수명 전이,5-2는 세대/receipt 매핑·영속 commit,6은 최종 DTO/JSON 배치·새 프로필/예산/기계 사례를 확정한다. 기존 스칼라/도메인 큐 한계와 사용자 선택30초는 유지하며 전체 파일/노드 예산·오프라인 배율/상한을 이번에 만들지 않는다. 공개 캡처/UTC 공급·전체 reader/복원 포트 구현은 Phase2다.

# 호환 판정 행렬

Step2-5의 판정 원본이다. 기존 [Identifier](IDENTIFIER_POLICY.md)의 소유/버전·Off/Unknown 보존과 [기능 구성](../03_Features/FeatureConfiguration.md)의 요청값/실제 허용·출처 보존을 따른다. 비교는 저장 S와 검증된 복원 대상 T 사이에서 수행한다. 제작자 파일의 편집 성공·사용자 확인·높은 revision·같은 theme/game 이름은 호환 근거가 아니다. 이번 판정은 설계이며 현재 제품에 진행 저장 reader/복원/오프라인 서비스가 생겼다는 뜻이 아니다.

## 결과와 조합 순서

|설계 결과|읽기/보존|라이브 적용/정산|
|---|---|---|
|거부|확인 가능한 구조/메타데이터까지만 진단, 원본 bytes와 기존 라이브 보존|해당 후보 적용 금지, 정산/초기화/덮어쓰기 금지|
|격리·검토 대기|해석 가능한 부분은 격리된 후보/진단으로만 읽고 나머지 원본 보존. 미지원 payload를 현 DTO로 강제 파싱하지 않음|전체 snapshot 적용 보류. 지원 부분만 추출해 실행하지 않음. 명시 이전/해석 원본 확보 후 전체 재검증 필요|
|후보 검증 계속|소유/출처 호환의 선행 조건만 충족. R3~R5 및 서비스/수명 검사를 계속함|자동 적용/자동 지급 아님. 전체 검증/명시 복원 경계를 통과한 뒤에만 허용 가능한 동작을 실행|
|기능 차단|알려진 구조/출처/값은 유지하고 차단 원인을 별도로 표시|그 기능의 실행·정산 금지. 다른 기능의 허용은 별도 검사하되 원장 순서/전체 적용 원자성을 깨지 않음|

판정 순서는 R1 구조/owner/지원 schema→R2 원래 출처의 유효성/대상 비교→R3 값 검증→R4~R5 새 실행/현재 서비스 허용이다. 잘못된 owner와 미지원 schema가 함께 있으면 owner 실패를 우회해 다른 게임 payload를 해석하지 않는다. 어느 선행 조건이 거부/검토 대기면 전체 적용은 멈춘다. 알려진 기능 차단은 데이터의 불법/Unknown 판정과 다르며, 호환 실패를 기능 차단으로 낮춰 적용하지 않는다. 진단에는 실제 확인한 경로/원인만 남긴다. 기계 결과명·진단 정렬은6에서 연결한다.

## 소유·버전·출처 변경 행렬

아래의 '계속'은 위 **후보 검증 계속**만 뜻한다. 어느 행도 파일 내구 성공을 뜻하지 않는다. S/T가 각각 유효하고 원래 해석 원본을 검증할 수 있는 경우를 기본 전제로 하며, 충돌/불명 조건은 별도 행이 우선한다.

|조건|판정/진단·읽기 범위|적용·정산/보존|
|---|---|---|
|요청·키·봉투·구성 game/slot 모두 일치|계속|동일 소유 선행 조건만 충족|
|game 또는 slot 불일치/다른 종류 ID|거부, SaveOwnerMismatch/InvalidIdentifier|다른 소유로 재해석·현재 슬롯 복사·원본 덮어쓰기 금지|
|필수 봉투/필드 누락·타입/범위 오류|거부, MissingField/InvalidShape/InvalidVersion 등|현재값/0/새 게임으로 대체 금지. 필수 provenance 누락은 아래 별도 규칙|
|지원 save/numeric/time/definition/prototypePolicy schema가 모두 동일|계속|현재 각 schema1, 나머지 출처/도메인 검사 필수|
|어느 schema라도 미지원(높거나 낮음 모두)|격리·검토 대기, 해당 Unsupported 계열. 지원 봉투 수준까지만 읽음|전체 적용 금지. 낮다고 구버전 자동 이전/높다고 무시하지 않음. 저장/대상 지원 schema가 다른 경우도 명시 이전 없이는 진행하지 않음|
|필수 provenance 없음/원래 정의·정책/그래프 원본 불명|격리·검토 대기, CompatibilityReviewRequired 및 누락 경로|알려진 현재값으로 출처 완성 금지. 기존 최소 봉투 fixture 통과를 전체 복원 성공으로 사용하지 않음|
|출처 값의 잘못된 타입/정규형 또는 한 캡처 내부 모순|거부, InvalidSaveProvenance/InconsistentSaveProvenance|현재 identity/revision으로 수리·부분 적용 금지|
|contentRevision·configurationIdentity 동일|계속|이것만으로 graph/support/정책·원장 호환 생략 금지|
|contentRevision 다름(증가/감소), 의미는 같다고 주장|격리·검토 대기, CompatibilityReviewRequired|revision 차이만으로 자동 승인/초기화 금지. 하락에 대한 기존 StaleConfigurationRevision 원인도 유지|
|같은 contentRevision인데 configurationIdentity/definitionIdentity가 다름|거부/격리, ConfigurationRevisionConflict 및 출처 충돌 경로|동일 버전의 상충 의미를 정상 업데이트로 승인하지 않음. 원본 보존/명시 교정 후 재검증|
|graphRevision 또는 graphIdentity 변경|격리·검토 대기, CompatibilityReviewRequired. 같은 revision의 의미 충돌은 ConfigurationRevisionConflict|동작 결과가 현재 같아 보여도 전체 graph 변화 검토. pending 대상/의존 참조를 새 graph로 무음 재해석 금지|
|supportRevision 또는 supportIdentity 변경|격리·검토 대기, CompatibilityReviewRequired. 같은 revision/다른 실제 등록은 ConfigurationRevisionConflict|등록 추가/제거·Product/Test 분류/implementationKey 교체도 포함. 새 지원이 생겼다고 과거 보상 자동 허용 금지|
|identifierPolicyRevision 또는 featurePolicyIdentity 변경|격리·검토 대기, CompatibilityReviewRequired. 같은 revision 의미 충돌은 ConfigurationRevisionConflict|ID 규칙/기반·선택 분류·기능 목록 변화 검토. 같은 ID 문자열만으로 승인 금지|
|registryRevision 변경, game은 계속 product/active|격리·검토 대기, CompatibilityReviewRequired|현재 바인딩의 진행 비교도 registryRevision 동일을 요구. 다른 게임 항목만 변경됐다고 자동 예외를 만들지 않음|
|현재 game 미등록/reserved/inactive 또는 Test 지원|거부/격리, UnregisteredProductGame/TestFeatureSupportNotAllowed 등 실제 검사 원인|제품 복원/실행 금지. 테스트 대역/예시 등록을 실제 지원으로 승격하지 않음|
|prototypePolicyRevision 변경, 수치 의미 동일|격리·검토 대기, CompatibilityReviewRequired|밸런스 의미가 같아도 revision 차이를 무시하지 않음. 하락의 StalePrototypePolicyRevision 원인 보존|
|같은 prototypePolicyRevision인데 policyIdentity 변경|거부/격리, PrototypePolicyRevisionConflict|이름/입력/레이아웃도 기존 policyIdentity에 포함. 가격/생산값만 비교해 같다고 승인하지 않음|
|정책/정의 의미 변경, 적절한 revision도 증가|격리·검토 대기, CompatibilityReviewRequired|정당한 새 콘텐츠여도 과거 주기/기록/가격을 현재 정책으로 재검산해 덮어쓰지 않음. 이전 계약은2-6|
|모든 의미/버전 동일, policySourceVersion(bytes hash)만 다름|양쪽 원본을 각각 검증해 실제 바이트 차이·동일 의미가 확인됐을 때 계속, 출처 차이 기록|공백/BOM/줄 끝 차이만으로 동작 변경 판정 금지. 원래 hash를 현재 hash로 덮어쓰지 않음. 원본 확보 불가/해시 주장 불일치는 출처 검토/모순 행 적용|
|선택 policySourceKey만 다르거나 생략|계속, 원래 값/생략 보존|IO 권한/owner가 아니며 현재 경로 채움 금지. 필수 출처 검사는 그대로|
|Theme 선택/표현만 변경, 위 동작 버전/의미는 동일|계속, 새 표현 자원/선택의 별도 유효성 검사|theme를 owner로 사용하지 않음. 정책 내부 이름/레이아웃 변경을 '테마만'이라고 우회하지 않음|
|위 선행 조건 정상이나 상태/사실/시간·capture 모순|R3 거부, 기존 도메인/캡처 진단|소유/호환 정상만으로 일부 정상 필드를 적용하지 않음|

위 표는 제품 저장의 보존/적용 결과다. 현재 [Workspace.Compare](../../Assets/MorakMorak/Runtime/Application/FeatureConfigurationWorkspace.cs)는 환경 revision 하락/같은 revision 의미 충돌을 먼저 거부하고 진행이 있으면 다른 묶음을 CompatibilityReviewRequired로 처리한다. [PrototypeGameDefinitionValidator](../../Assets/MorakMorak/Runtime/Core/PrototypeGameDefinitionValidator.cs)도 정책/registry·환경 revision과 정책 의미를 비교한다. 이 하위 원인을 단순 호환 성공으로 지우지 않는다. 표의 '거부/격리'는 유효 실행 후보가 아니며 원본을 보존해 교정/이전 검토 대상으로 둔다는 뜻이다. 실제 파일 격리/복구 후보·백업 채택은3-4~3-6 책임이며 이번에 파일을 이동하지 않는다. 새 저장 출처 전체를 검증하는 API가 현재 구현됐다고 주장하지 않는다.

## 기능 요청·실제 지원·Off/Unknown 행렬

각 행은 앞 소유/출처 호환과 도메인 검증을 통과했을 때만 독립적으로 적용한다. S/T의 체크값·명시/기본 출처가 달라지면 먼저 위 변경 행렬에서 보류하며, 아래의 Off는 **같은 검증된 문맥 안에서 해석 가능한 기능**을 뜻한다. 미설정 선택 기능의 기본 Off와 미등록 Unknown은 다르다.

|조건|읽기/전체 복원 후보|실행·정산/데이터 보존|
|---|---|---|
|LocalSave 자체 Off/의존성 차단/실서비스 미등록|제품 저장·복원 요청은 FeatureUnavailable/MissingFeatureHandler 등 실제 가용성 원인으로 차단. 이미 읽은 bytes/후보는 보존|자동 읽기/쓰기/복원 경로를 diagnostic 우회로 실행하지 않음. 내부 순수 검사 가능성과 제품 서비스 허용은 별개. 로컬 저장 Off만으로 독립 탭 등 다른 기능을 차단하지 않음|
|LocalSave 사용 가능, 해석 가능한 다른 기능 Off|같은 문맥의 전체 데이터 검증/복원 후보는 가능. Off 부분도 DTO/범위/원본 정책으로 검증, 일부 필드 생략 금지|해당 입력/구매/생산/지급 금지, 보유/누적 사실·구매 인덱스·공유 진행/해당 pending 보존. 전체 적용은 R4~R5/수명 검사 필요|
|요청 On이나 상위 Off/추가 의존 항목 차단|요청 On·원래 출처 유지, 실상태는 차단 원인으로 표시|FeatureUnavailable/FeatureItemUnavailable. 보유 아이템 소비·해당 생산 금지. On을 Off로 재작성하지 않음|
|요청 On이나 실제 구현/핸들러 미지원|메타데이터/알려진 구조 진단 가능, 그 서비스의 실행 허가는 없음|실제 지원/핸들러 검사를 통과하기 전 실행 금지. 미지원 기능의 해석 불가 payload가 포함되면 다음 Unknown 행으로 전체 적용 보류|
|Unknown 콘텐츠/미지원 payload/해석할 수 없는 확장|전체 후보 격리·검토 대기. 인식한 형제 필드가 정상이어도 runnable snapshot으로 추출하지 않음|UnknownContentReference/UnknownFeature 등 확인된 원인과 원본 bytes 보존. 필터/기본0/빈 목록으로 Core 검사를 통과시키지 않음. 확장 허용/이전 경로는2-6|
|차단 기능/항목을 대상에 포함한 pending|구간 ID·원래 Context/Duration/HeadConsumed/receipt 모두 보존|현재 허용 재검사 실패 시 그 prefix 정산 보류, 선두를 건너뛰어 뒤 구간 지급/완료 receipt 증가 금지. 유효 과거 시간을0 대상 구간으로 바꾸지 않음|
|원래부터 대상이 빈 Running 구간|전체 도메인/큐 검증 후 시간 전용 후보 가능|원래 캡처된 빈 대상만 유지, 현재 Off 대상을 지워 빈 대상으로 만드는 것과 구별. 실제 전이는 현재 세션/수명·정책 검사 필요|
|Purchase Off, 기존 자동 생산은 허용|같은 문맥의 보유/구매 인덱스·기존 주기와 사실 모두 보존|새 구매 금지, 기존 보유 생산은 별도 허용 검사 가능. Owned를 Index로 치환하지 않음. 선행 pending 순서를 우회하지 않음|
|AutomaticProduction Off 또는 그 의존 차단|알려진 보유/공유 진행/기록/미처리 구간 보존|생산 및 이를 요구하는 Offline 정산 금지. 나중에 On이 됐다고 과거 차단 구간을 자동 소급 지급/폐기하지 않음|
|OfflineProduction Off/미등록, 다른 기능은 허용|정상 게임 진행 보존과 실행 간 raw gap 승인을 구분|Offline 보상 금지. 이미 유효하게 캡처된 Running pending을 Offline 구간으로 바꾸거나 삭제하지 않음. 원시 gap의 닫기/제외는4~5의 명시 정책|
|LocalSave/AutomaticProduction/OfflineProduction 모두 실제 허용|전체 검증/수명/원장·구간 정책 검사를 계속함|이 조합만으로 승인 시간·배율/상한/효과/receipt commit이 정해지지 않음.4~5 및 Phase2 구현 전 새 Offline 지급을 승인하지 않음|
|Off→On 또는 지원 복구/구성 변경 후 재시도|새 T와 원래 S를 다시 전체 비교, 변경이면 호환 검토부터|단순 확인/체크 복구로 과거 구간 재해석 금지. 기존 실패의 원본/기록/pending 보존, 명시 이전/구간 기여 정책 필요|

현재 제품 등록에는 LocalSave/OfflineProduction이 없고 지원 서비스가 실제로 조립되지 않았다. 이 행렬을 작성했다고 제품 가용성/체크값을 바꾸지 않는다. 현재 Core가 Off를 이유로 유효 데이터 생략을 허용하는 것도 아니다. 선택적으로 알려진 비활성 데이터를 보존하는 것과, 해석할 수 없는 파일의 일부를 적용하는 것을 혼동하지 않는다. 차단된 prefix가 있으면 다른 독립 입력도 세션의 선행 정산 규칙 때문에 지연될 수 있으며 '다른 기능 허용'을 큐 건너뛰기 허가로 읽지 않는다.

## 정상·예외 조합 기대 사례

설계 사례이며 새 제품 테스트 실행 결과가 아니다. 이 표의 후보 가능은 나머지 정상 값/실제 지원·수명 전제를 갖춘 **후속 구현의 기대값**이다.

|고정 조건/변경|기대 결과|
|---|---|
|game-0003/명시 slot 동일, 모든 출처/버전/값 동일|후보 검증 계속. 현재 LocalSave 미등록이면 실제 제품 요청은 여전히 차단|
|같은 game/다른 slot + 나머지 정상|SaveOwnerMismatch, payload 적용/원본 교체0. 사용자 확인으로 다른 슬롯 소유를 재작성하지 않음|
|saveSchema2 또는 알 수 없는 필수 payload + 알려진 잔액10|격리/적용 보류, 잔액10만 추출해 새 게임에 주입하지 않음|
|contentRevision1→2, 모든 수치 동일|CompatibilityReviewRequired. 반대2→1도 자동 승인 금지, 하위 stale 원인 유지|
|같은 supportRevision2에서 implementationKey만 교체|ConfigurationRevisionConflict, 원본 보존. supportRevision3으로 올려도 명시 호환 검토 필요|
|동일 버전/의미, 검증된 정책 원문의 줄 끝만 변경|SourceVersion 차이 기록 후 검증 계속. 원본 미확보라면 같은 의미를 추정하지 않고 검토 대기|
|Purchase Off/Production On, Owned3/Index1/Progress2/Period5|값 관계/출처가 유효하면 기존 보유는 보존, 구매 차단·생산은 별도 검사. Off 전환 자체가 새 구성 변경이면 먼저 호환 검토|
|receipt5가 현재 차단된 대상 A를 포함, receipt6은 허용 B만 포함|원래 두 구간/HeadConsumed 유지, receipt5를 지우고6을 지급하지 않음. 해결 전 해당 prefix 정산 보류|
|Unknown 항목과 Off인 알려진 항목이 함께 있음|Unknown으로 전체 적용 보류, Off 항목을 유지한다는 이유로 Unknown을 삭제하지 않음|
|동일 조건으로 반복 판정/실패|동일 결과·원본 bytes/라이브·누적 사실/구매 인덱스/공유 진행/pending 불변. 실패를 새 게임/0 성공으로 바꾸지 않음|

## Roadmap 04 저장 버전과 구성 변경의 복원 호환

[진행 저장 v2 형식](#roadmap-04-진행-저장-v2-형식)의 호환 판정은 원래 저장 출처 S와 복원 대상 T를 각각 확보해 적용한다. 현재 제품의 지원 형식은 v1이다. 아래의 v2 판정은 전용 판독·검증과 지원 등록이 마련된 뒤 적용한다. 문서의 판정만으로 현재 원본을 변환하거나 복원 권한을 부여하지 않는다.

|원래 저장과 대상 조건|복원 호환 판정|
|---|---|
|지원 버전의 저장에서 같은 소유·계보·확정 세대, 원래 출처와 대상의 버전·동작 의미 일치|일반 복원 후보 검증을 계속한다. v1은 원래 기본 생산 계약에서, 지원되는 v2는 강화·회차·효과·원장 계약에서 검증한다. 양쪽 원본의 의미와 버전이 같고 확인된 차이가 파일 표현이나 별도 테마 선택에만 있으면 차이 근거를 기록하고 기본 호환 검사를 계속한다.|
|v1에서 특정 강화·회차 전환·기간제 효과가 적용되지 않았음을 원래 지원 목록·구성·정의와 저장 상태·시간·원장에서 확인|기존 값은 v1의 기본 경로로 검증한다. 지원되는 새 실행에서 새 강화의 단계·누계를 0으로 시작하려면 해당 상품의 과거 미적용을 확인한 별도의 승인된 이전 후보가 필요하다. 대상 지원의 추가, 현재 Off 및 v1에 확장 필드가 없다는 사실만으로 그 근거를 대신하지 않는다.|
|같은 대상 키의 한도 하향·상향·Off/On 등 향후 구매 판단만 달라지는 변경|기존 비교에서 변경 검토를 시작한다. 원래 저장 검증을 통해 소유·키·단계·누계·실제 소비, 생산·효과·과거 구간의 의미를 보존함을 확인하고 해당 변경을 허용하는 호환 근거가 등록돼 있으면 전체 후보 검증을 계속한다. 채택한 뒤 새 구매에만 T의 한도를 적용한다. 한도보다 기존 누계가 크면 남은 한도는 0이며, Off이면 한도 미적용이다.|
|지원·요청·가용성이 바뀌어도 기존 데이터를 해석하고 보존할 수 있는 변경|먼저 S/T의 변경과 승인 근거를 확인한다. 호환 검증을 통과하면 현재 가용성에 따라 구매·생산·저장 서비스의 실행을 판정한다. 차단된 강화의 단계·누계와 실제 소비를 유지하고, 과거 승인 경과의 당시 정책과 순서를 보존한다. 현재 차단으로 미처리 경과를 처리할 수 없다면 그 정산을 보류한다. LocalSave 자체의 현재 입장 실패가 있는 경우 제품 복원 경로를 열지 않는다.|
|v1에서 v2로 전환하거나 상품 키·단계 의미·정산 참조 등 저장한 값의 표현을 바꿔야 하는 변경|명시 이전이 필요하다. 버전 차이, 높은 리비전이나 현재 정책의 값만으로 자동 이전하지 않는다. 원래 저장 후보를 먼저 검증하고 승인된 변환 계획과 변환 후 전체 검증을 요구한다. [승인 이전과 참조 변환](#roadmap-04-승인된-저장-이전과-강화-참조-변환)을 적용한다.|
|변경이 확인됐지만 호환 또는 이전 근거 없음, 원래 정의·지원·효과·출처 불명, 지원하지 않는 스키마나 확장|`CompatibilityReviewRequired` 또는 구체적인 미지원·출처 진단으로 적용을 보류한다. 호환으로 확인되지 않은 구성은 현재 값이나 0을 채워 적용하지 않는다. 알려진 필드를 따로 적용하거나 과거 경과를 현재 정책으로 다시 승인하지 않는다.|
|소유 불일치, 동일 버전의 의미 충돌, 출처 주장이나 저장 상태·사실·정산 기록의 모순|`SaveOwnerMismatch`, `ConfigurationRevisionConflict`, `PrototypePolicyRevisionConflict`, `InconsistentSaveProvenance` 등 확인한 경계의 기존 진단으로 거절한다. 리비전 역행의 기존 진단도 보존한다. 원본과 기존 게시 상태에서 부분 채택·재계산·초기화를 수행하지 않는다.|

입장 순서는 기존 복원 경계를 따른다. R1에서 요청 소유와 파일 키·봉투, 지원 형식·구조를 확인한다. 선택한 확정 세대는 같은 계보의 파일 관계와 원장 근거를 확인해 단일 원본으로 읽는다. R2에서는 S의 출처를 기록과 대조하고 S/T 호환이나 필요한 이전을 판정한다. R3에서는 해당 버전의 상태·사실·시간·캡처·원장을 하나의 후보로 검증한다. R4~R5에서는 현재 실행 소유·적용 평가와 서비스 및 수명 조건으로 다시 검사한 후 전체 후보만 채택한다. 숫자 리비전의 일치나 읽힌 파일 하나만으로 세대 또는 사용 권한을 승인하지 않는다. [복원 후보 검증 순서](#복원-후보-검증-순서와-적용-경계)

저장 후보의 호환 확인, 현재 기능 실행 가능 여부, 오프라인 승인·소비 확인은 각각의 판정이다. 데이터가 가용해도 과거 승인 범위의 소비 여부가 불명확하면 해당 지급을 보류한다. 아직 처리할 수 없는 앞선 구간의 길이·근거·영수증·소비 위치를 유지하고 뒤 구간을 앞질러 지급하지 않는다. 거절·검토 대기에서는 원본 bytes와 기존 정상본·게시 상태·확정 영수증을 보존한다. [과거 구간의 정책 출처](../03_Features/OfflineProduction.md#과거-구간의-상태구성정책-출처) · [중단 후 복구](#오프라인-정산-중단-후-복구와-재시도)

# 명시 이전·확장·실패 보존

## 지원 범위와 승인 근거

Step2-6의 계약이다. **현재 제품 진행 이전 경로/등록된 변환기는 없다.** 이 문서는 Phase2에서 구현할 명시 후보의 허용 조건을 정의하며 실제 저장 파일/콘텐츠 ID/버전을 발급하거나 변환하지 않는다. 원래 S와 대상 T가 다르면2-5의 검토 대기에서 시작하고, 다음 조건을 만족하는 명시 계획/전용 변환기/검증 근거가 있을 때만 별도의 이전 후보를 만들 수 있다. 확인 버튼·NewGame·revision 숫자 증가만으로 기존 Compare/바인딩 거부를 해제하지 않는다.

|범위|이전/거부 계약|
|---|---|
|같은 지원 schema/출처·동일 의미|이전할 내용이 없으면2-4~2-5의 일반 복원 후보 검증. 파일을 새 버전처럼 재발급하지 않음|
|ID만 바뀌는 일대일 무손실 rename|아래 엄격한 의미 동등성·전체 참조 매핑·검증을 갖춘 명시 후보만 설계상 허용. 기존 ValidateRename 성공만으로 적용 불가. 실제 변환기/등록은 Phase2|
|다른 game/slot, 콘텐츠 종류 전환, 병합/분할·삭제|이번 공통 이전 범위에서 거부. 소유 이동·초기화·합산/환불·0행 삭제를 rename으로 포장하지 않음|
|contentRevision만 증가/같은 의미라 주장|자동 이전 없음. 정확한 S/T 출처와 동등성/변환·검산을 정의한 전용 경로가 필요. 그 경로가 없으면 검토 대기|
|schema/numeric/time/definition/prototypePolicy schema 변경|현재는 각 지원1만 사용. 구버전/미지원 bytes를 현 DTO로 읽거나 가상의 v0/scale 이전을 만들지 않음. 명시 reader/변환/왕복/실패 검증과 버전 등록 전까지 격리·보존|
|가격/초기 보유·탭량/생산량·주기/효과/누적 사실 의미 변경|현재 범위에서 거부·검토 대기. 과거 사실을 새 공식으로 다시 쓰거나 Progress를 비례 환산/0으로 만들지 않음. 전용 게임 규칙·버전/검증이 필요한 별도 확장|
|graph/support/식별자 정책/registry·기능 요청/명시·기본 출처 변경|현재 일반 rename으로 승인하지 않음. 추가/제거/Off→On을 무손실 ID 교체라고 주장하지 않음. 구간 기여/권한·호환 계약을 갖춘 전용 경로 전까지 보류|
|Unknown 원본·미지원 확장/내용 누락|전체 후보 격리·원본 bytes 보존, 지원 부분만 변환/적용하지 않음. 아래 확장 경계 적용|

ID rename 계획의 gameId/sourceRevision/targetRevision/renames 및 동일 contentKind·일대일/끝점/연쇄 금지는 [식별자 정책](IDENTIFIER_POLICY.md)와 [IdentifierPolicy.ValidateRename](../../Assets/MorakMorak/Runtime/Core/IdentifierPolicy.cs)을 재사용한다. T.contentRevision>S.contentRevision이고 양쪽 실제 정의에 계획의 revision이 정확히 대응해야 한다. 같은 source/target 중복, 자기 매핑, 연쇄/순환, 이미 존재하는 target 충돌, 원본에 없는 끝점은 거부한다. 매핑하지 않은 ID는 그대로 존속해야 하며, 전체 S의 콘텐츠 집합을 매핑한 결과가 T와 완전히 같아야 한다. 기존 helper는 이 마지막 **전체 집합 동등성/전체 진행 변환**까지 검사하지 않으므로 새 이전 검증의 추가 조건이다.

순수 rename의 의미 동등성은 매핑 후 정책 자원/자동화 집합과 InitialAmount/TapAmount, 종류별 InitialCount/BasePrice/GrowthRatio/Period/Production, 기능 요청/명시·기본 출처/실제 구현·의존 구조 및 이름/입력/레이아웃 등 기존 정책의 비ID 의미가 모두 같음을 뜻한다. 보유가0이라는 이유로 비교를 생략하지 않는다. ID 교체가 정책 의미 identity를 바꾸면 대상 정책 revision도 적절히 증가하고 contentRevision과 함께 검증돼야 한다. ID만 교체했어도 기존 hash 문자열은 달라질 수 있으므로 'hash를 같게 유지'하는 조건으로 위장하지 않는다. schema/graph/support/식별자 정책/registry는 같은 검증 문맥을 유지한다. 이름 변경 등 별도 변경을 동반하면 이번 순수 rename 경로가 아니다.

## 이전 요청·불변 후보·전체 참조 변환

이전 요청은 같은 명시 owner, 원본 bytes의 지문/읽기 version, S의 전체 출처와 실제 정의/정책 원본, T의 전체 출처/실제 정의, 정확한 계획과 검증한 변환기 식별/버전·지원 범위를 결합해야 한다. 계획 식별/버전/원본 지문·S/T 출처·결과/실패 경로는 **이전 결과/감사 후보**에 남긴다. 새 payload 필드를 임의로 추가하지 않으며 기계 형식/보존 예산은6, 파일 원본/결과본 보관과 commit은3-4~3-6/5-2에서 정한다. policySourceVersion은 정책 원본 bytes 지문이며 진행 파일 읽기 version/계획 ID를 대신하지 않는다.

1. 원본 bytes를 변경하지 않고 S reader/원래 정책으로 전체 원본 후보를 먼저 검증한다. 출처 불명/원본 도메인 모순을 이전 과정의 기본값으로 고치지 않는다. T/계획/변환기 지원 범위가 맞는지 검사하고 결과 후보를 별도 불변 값으로 만든다.
2. 구조화된 ID 필드만 명시 map으로 한 번 변환한다. ID 문자열 전체 치환·부분 문자열 치환·SourceKey/표시 이름·hash 안의 검색/치환을 하지 않는다. 아래 전체 참조를 같은 후보에서 변환하고 미매핑/중복/Unknown이 남으면 전체 실패한다.
3. 모든 정확 수치·진행·누적 사실·큐 순서/소비 위치의 무손실 보존을 독립 비교한다. T의 검증된 실제 원본에서 새 출처/identity를 산출하고, 새 의미에 결합할 그룹/구간 정의 identity도 일괄 갱신한다. 이 변경은 증명한 ID 대응의 결과이며 **일반 복원에서 현재 메타데이터를 채우는 보정과 다르다**. S 출처/원본을 감사 후보와 원본 bytes로 계속 보존한다.
4. T로 전체 도메인/ID 집합·잔액/사실·주기·시간·capture를 검증한 뒤2-4의 R4~R5로 새 실행에 결합/재검증한다. 현재 ConfigurationRestoreContext.Existing(S)를 T에 억지로 통과시키거나 NewGame으로 우회하지 않는다. 검증된 변환 결과와 대상 출처를 결합할 별도 Phase2 경계가 필요하다.
5. 원본 읽기 version/owner·계획·T 출처·복원 대상 holder가 여전히 같은지 확인하고 적용 후보를 반환한다. 순수 후보 성공은 메모리 게시/파일 쓰기·원본 교체 성공이 아니다. 실제 적용·영속 순서/중단점은3/5의 프로토콜을 따른다.

|필드/참조군|동시에 변환·재검증할 내용|무손실 유지|
|---|---|---|
|봉투/출처|gameId/slotId 동일, T contentRevision·정책 revision/정의 출처로 결합. 각 identity는 실제 T에서 생성|저장 schema·numeric/time schema는 이번 rename에서 변경 없음. S 원본/출처는 별도 보존|
|state/facts 자원/자동화 키|ResourceId, AutomationState.ContentId, AutomationFacts.ContentId를 같은 map으로 변경|Balance, Owned/PurchaseIndex/Purchases·TapCount/원인별/전체 합계·Spent/Produced/CompletedUnitCycles 정확 동일|
|ProductionGroup|AutomationId/ResourceId·검증된 T DefinitionIdentity를 함께 결합|그룹 수/Quantity/Period/Production/Progress 정확 동일, 독립 타이머 분리 금지|
|pending/시간|ProductionIds를 같은 map으로 변경, 구간 Context.DefinitionIdentity를 T와 결합 후 전체 큐 검사|Duration/HeadConsumed/receipt/순서·ActivePlay/Simulation/마지막 완료·Context.Revision/capture/관측 값 그대로. 빈 대상 추가/삭제 금지|
|조건/한도/효과 등 참조|원래 해석된 스키마의 모든 콘텐츠 참조 목록에 대응해야 함. 현재 payload에 없는 가상 필드/이력은 생성하지 않음|현재 reader가 해석할 수 없는 실제 데이터가 발견되면 이 경로로 이전하지 않고 전체 보류|
|UTC/수명/권한|기존 UTC status/null·경계/진단/제외량과 수명 문맥 유지, 새 실행 Scope/평가·앵커는 별도 검증|단조 앵커 재사용/새 gap 생성·과거 권한 승격/receipt 세대 재발급/보상 지급을 이전에 끼워 넣지 않음|

## Roadmap 04 승인된 저장 이전과 강화 참조 변환

이전은 [복원 호환 판정](#roadmap-04-저장-버전과-구성-변경의-복원-호환)에서 명시적인 변환이 필요한 후보에 사용한다. 같은 게임·슬롯·계보의 원래 파일 세대와 읽기 버전, 원본 지문, 검증한 원래 출처 S와 대상 T, 계획 식별·버전과 지원 변환기, 적용 승인 근거를 결합한다. 계획에는 허용하는 버전 경로와 정확한 키·단계 변환, 전후 비교를 포함한다. 원래 판독기·정책으로 전체 S를 검증한 뒤 별도 불변 T 후보를 만든다. 변환기 등록, 제품 적용, 파일 쓰기는 Phase 2 구현 범위다.

|변환 경로|승인 조건과 출력 계약|
|---|---|
|v1에서 v2로 형식 확장|v1에서 검증한 기존 잔액·보유·구매 순번·생산 사실과 시간·원장을 그대로 옮긴다. 원래 지원·정의·진행으로 신규 강화 상품의 미적용을 확인하고 T에서 새 초기 상태가 승인된 경우에만 그 상품의 단계·누계·소비를 0으로 시작한다. 기본 탭만 적용된 v1 획득은 검증한 원래 출처와 `appliedLevel: null`에 횟수와 획득을 그대로 묶고, 횟수 0인 입력은 빈 배열로 옮긴다. 효과·대기 전환의 부재도 원래 자료로 확인한 경우에 `[]`·`null`을 사용한다. 생산 회차와 미처리 범위에는 검증 가능한 원래 출처·적용 근거를 붙인다. 이미 확정한 생산을 요약해야 하면 v1 원장에서 확인한 Running과 Offline 기여를 분리해 유지한다. 원래 시간·사실로 검산할 수 없는 지급이나 세부 근거를 만들어 넣지 않는다. [v2 형식](#roadmap-04-진행-저장-v2-형식)|
|같은 의미의 일대일 대상 키 변경|기존 [전체 참조 변환](#이전-요청불변-후보전체-참조-변환)에 따라 동일한 콘텐츠 종류·구매 소유 기능과 대상의 의미를 확인한다. 자기 매핑·연쇄·순환·같은 대상의 중복·충돌과 미매핑 참조를 거절한다. 강화 상품과 효과 대상의 키를 각각 검증한다. 자동화 키 변경은 그 자동화의 보유 구매와 효과 대상 참조에 적용하고, 같은 자동화에 적용된 강화 상품의 키는 별도 승인 매핑이 있을 때만 바꾼다. 형식 확장과 키 변경을 함께 수행하려면 검증할 순서와 각각의 승인 근거를 계획에 명시한다.|
|강화 단계 표현 변경|같은 상품의 단계 정책과 의미가 같으면 현재 단계 `L`을 그대로 옮긴다. 단계 표현이 달라지는 경우 상품별 원래 단계와 대상 단계의 정확한 대응, T의 단계 범위·효과 계산과 저장된 진행 중 회차 근거를 함께 검증하는 승인 변환이 필요하다. 표현만 바꾸는 변환은 그 단계의 유효 효과를 보존해야 한다. 값이 일치하지 않거나 승인된 대응이 없으면 보류한다. 일반 경로에 비동일 단계 매핑을 기본 등록하지 않는다. `L`이 바뀌어도 성공 누계 `C`·구매 사실 수량·다음 가격 순번·실제 소비는 보존한다. 새 상한을 맞추기 위한 내림·초기화나 `L = C` 강제 보정은 승인 근거로 사용하지 않는다.|

상태·구매와 소비 사실·통합 생산 그룹 및 대기 회차·효과·미처리 구간과 생산 원장의 참조는 한 후보에서 변환한다. 새 실행에서 쓰는 참조와 출처는 확인한 T 결합으로 검증한다. 이미 확정한 지급 및 미처리 승인 구간의 원래 출처·구간 ID·회차 근거는 보존한다. 역사 데이터를 검산할 때는 승인 매핑을 통해 S와 T의 대응을 확인하되, 실제 과거 정책·가용성·승인 범위를 현재 정책으로 다시 해석하지 않는다. 원래 범위·구간 순서·Duration·HeadConsumed·논리 시간·영수증과 보유·잔액·실제 소비의 전후 값을 비교한다. 검산 하나라도 실패하면 기존 이전·출처·도메인 진단을 반환하고 변환 일부를 적용하지 않는다.

파일 게시 전에는 원본 세대·읽기 버전과 승인 계획, T 출처·대상 holder가 여전히 같은지 확인한다. 기존 파일 확정 경계를 사용하고 원본과 이전 검산 근거를 보존한다. 같은 원본 세대·계획 버전·대상 출처에서 만든 후보는 같은 값이어야 한다. 이미 확정한 결과가 해당 이전 근거와 현재 계보의 확정 증거로 확인되면 그 결과를 사용하며 추가 세대·구매·지급을 만들지 않는다. 현재 파일이나 이력 관계가 달라졌거나 교체 결과가 불명이면 추가 쓰기와 적용을 보류하고 확정 근거를 먼저 대조한다. 이미 이전한 T를 다시 S로 간주해 키를 변환하거나 단계를 적용하지 않는다. [오프라인 정산 중단 후 복구 절차](#오프라인-정산-중단-후-복구와-재시도)

## 확장과 Unknown 보존 경계

기계 프로필의 필드 목록 밖에 있는 임의 필드·새 종류·인벤토리/강화/효과 블록은 해석 불가 확장으로 **전체 적용을 보류하고 원본 bytes를 보존**한다. 알려진 필드의 중복 키는 거부한다. 선택 필드·nullable·빈 배열은 선언된 범위에서만 허용한다. 현재 DTO에서 사라지는 Unknown을 다시 serialize해 원본을 덮어쓰지 않는다.

미래 확장은 명시 소유/필요 기능·버전·필수/선택/nullable·정확 수치/예산·원본 참조/변환·Off/Unknown 보존·실행 허용·정상/오류 사례를 계약에 추가하고 대응 reader/validator 및 명시 버전/호환 등록을 갖춰야 한다. 단순히 모르는 블록을 opaque 필드로 실어 나르는 것만으로 전체 진행을 적용할 수는 없다. 미래 optional 확장이라도 어느 구버전이 안전하게 보존/실행할 수 있는지 정의되기 전에는 선택 필드로 추정하지 않는다. 새 필수 카운터/기록을0으로 채우는 이전도 이번에 승인하지 않는다.

## 실패·재시도·원본 유지 기대 사례

아래는 설계 기대값이며 새 제품 실행 테스트가 아니다. MigrationUnsupported/IncompleteMigrationReferences/MigrationInvariantViolation는 **예정 진단명**이며 기존 MigrationOwnerMismatch/MigrationRevisionMismatch·rename 오류와 구분한다. 실제 진단/fixture 연결은6~9, 전체 진행 이전기는 Phase2다.

|사례|기대 결과/보존|
|---|---|
|무손실 rename 후보|같은 owner, S contentRevision1→T2, automation-0002→automation-0004가 기존 끝점/의미 동등성을 충족. Owned3/Index1/Purchases1·공유 Progress2/Period5·Produced2/단위 회차6 등 원래 유효 값은 그대로. State/Facts/Group/Pending의 ID만 함께 대응하고 T identity로 결합. 원본은 그대로이며 후보 성공만 반환|
|끝점/버전/owner 오류|다른 game/slot, T≤S revision, 중복 target/연쇄·순환/종류 변경/이미 존재하는 target은 기존 소유/rename 진단으로 전체 거부. 합산/문자열 치환 금지|
|미매핑 삭제/필드 일부만 변환|State는 새 ID이나 Facts/ProductionIds에 옛 ID가 남거나 매핑된 전체 집합이 T와 다르면 IncompleteMigrationReferences 등으로 실패. 알려진 나머지 필드 적용0|
|수치/주기 의미 변경|새 Period10으로 Progress2를1 또는0으로 바꾸거나 Produced/InitialCount/가격 의미를 새 정책에 맞춰 보정하면 MigrationUnsupported/MigrationInvariantViolation. 원래 진행/사실 보존|
|동일 버전 충돌·불명 출처|기존2-5 판정 유지. 출처 없는 blob/같은 revision 모순을 '이전'으로 수리하지 않음|
|Unknown 확장 또는 future 블록|해석 불가 부분/참조 하나라도 있으면 전체 이전/적용 보류·원본 bytes 보존. empty/default0/재직렬화로 데이터 손실 금지|
|변환·검산/예산 실패|원본 파일·기존 라이브/누적 사실·구매 인덱스·Progress·시간/pending/receipt를 변경하지 않음. 임시 후보/새 실행 문맥만 폐기, 실패를 성공/새 게임으로 반환하지 않음|
|느린 검증 중 원본/대상 변경|원본 읽기 version/계획/T 출처 또는 대상 holder가 바뀌면 이전 후보 채택 중단. 현재 상태를 덮어쓰지 않고 명시 재검토|
|같은 S/계획/T 재시도|입력 불변의 같은 결과/값, 변환 과정에서 생산/보상·receipt 소비/초기 지급 없음. 이미 T인 데이터를 다시 S로 취급해 중복 매핑/지급하지 않음. 요청/파일 세대의 durable 중복 처리는5-2|
|파일/commit 실패|순수 후보 검증 실패와 구분해 원본/이전 결과 및 실제 적용/내구 상태를 명시. 이미 게시한 정상 게임 진행을 임의 원복하거나 파일 성공을 보고하지 않음. 원자 교체/백업·부분 쓰기/전원 차단 보장은3-4~3-6/5-2/Phase3에서 검증|

## Step2 전체 대조와 후속 인계

|Step2 산출물|종합 결론|후속 책임|
|---|---|---|
|2-1 소유/봉투·출처|명시 game/slot·버전/원본/의미 분리, 출처 불명은 보류. 이전 요청도 같은 owner/원래 출처 필수|Phase2 캡처 원본/슬롯 공급|
|2-2 상태/사실·공유 주기|26개 필드와 정확 검산 유지, 이전은 수치·진행/누계를 보정하지 않음|Phase2 전체 codec/정확 왕복|
|2-3 시간/UTC·수명|22개 필드·미측정/0 구별·pending 원래 길이/소비 보존, 이전이 gap/Offline 승인을 생성하지 않음|4~5의 구간 기여·UTC/수명/durable 세대, Phase2 경계 UTC 공급|
|2-4 전체 캡처/복원|7개 영역/66개 논리 항목·동일 holder 봉인/새 실행 결합·대상 재검사 유지|3-1 트리거/주기·예산,3-2 캡처/동시 요청·복원 입력,3-3 알림,6 최종 JSON/예산|
|2-5 호환/Off/Unknown|검토 대기를 사용자 확인/이전명칭으로 우회하지 않음. Off 보존/실행 차단과 Unknown 전체 격리 유지|전용 이전·실제 지원/정산 허용 구현은 Phase2|
|2-6 이전/확장·실패|현재 실제 이전 경로 없음. 허용할 무손실 후보/거부 범위·전체 참조·재검증/실패 보존 및 반복 판정 정의|6~9의 기계 계약/검증·reader, Phase2 전체 변환/복원/IO, Phase3 종료·재시작/중단점 실증|

# 저장 요청 트리거·주기·예산

Step3-1의 설계다. **자동 저장 간격 I=30초(정확한30/1초)**이며2026-12-10 사용자 답변 '30초 권고로 선택함.'으로 확정했다. 아래는 기존 시간/보존 계약에서 정리한 요청 조건이며 실제 scheduler/진행 저장 서비스 구현이나 현재 LocalSave 활성화를 뜻하지 않는다. 요청이 발생하는 조건과 실제 캡처/IO 입장·성공은 각각3-2/3-3에서 구분한다. 제품의 LocalSave 실제 가용성·명시 game/slot·일관 후보 검증이 선행 조건이며, 서비스 Off/미지원 때 저장 포트를 호출하지 않는다.

## 트리거와 생략 조건

|이벤트/상태|요청 생성 기준|중복·차단/보장 경계|
|---|---|---|
|유효 새 게임의 최초 준비|사용자/상위 흐름이 명시 승인한 새 게임·owner/초기 root가 확정된 뒤 최초 저장 요청1건|손상/미지원 파일을 데이터 없음으로 간주해 생성하지 않음. 슬롯/기존 파일 덮어쓰기 입장은3-2/3-5|
|정상 foreground의 주기 도래|사용 가능한 LocalSave·유효 소유/저장 후보를 갖춘 세션에서 간격 I 도래 시 자동 저장 요청|게임 게시 revision이 그대로여도 Pending/관측 UTC/수명이 달라질 수 있음. 잔액/게시 이벤트가 없다는 이유로 주기 요청을 전부 생략하지 않음|
|명시 저장|호출자가 해당 owner에 명시 저장을 요청한 때, 주기 도래를 기다리지 않음|실제 UI/버튼은 이번에 만들지 않음. 권한/후보 오류는 부분 저장으로 바꾸지 않으며 중복 요청 입장은3-2|
|Suspend 진입|실제 foreground→Suspended 또는 Paused→SuspendedPaused 경계가 확정된 뒤 최신 알려진 진행을 보존할 요청|현재 Suspend는 단조/UTC 오류를 반환해도 수명 전환은 성공했을 수 있음. 수명/holder 변화를 확인하며 유효 후보이면 fault/Unmeasured 원인을 보존. 중복 Suspend는 새 요청 이벤트가 아님|
|Resume 완료|Suspended에서 새 foreground 앵커·수명 경계가 확정되고 저장 가능한 후보가 생긴 때 요청|Suspend 없는 Resume/중복 콜백은 요청 없음. ClockRollback 진단이 있어도 확정된 경계/원본 보존과 지급 성공을 구별. Offline 승인/정산 전후의 정확한 캡처 순서는3-2/4~5|
|GameplayPause/해제|실제 Paused bool 전환이 확정된 때 해당 수명 사실을 보존할 요청|같은 값의 반복 호출은 새 이벤트 아님. Pause 시간은 생산/Simulation으로 합치지 않지만 아래 스케줄은 foreground에서 계속 진행|
|Quit/명시 세션 종료|종료 신호를 받은 경우 소유 세션/저장 가능 값이 해제되기 전에 마지막 저장 요청을 최선 노력으로 전달|Quit 콜백 수신·완료/flush·강제 종료 전 저장 성공은 보장하지 않음. 기존 Close/Dispose는 저장 기능이 아님. 종료 대기/시간 제한·IO 취소는3-2~3-3/3-6에서 정하며 임의 대기시간을 추가하지 않음|
|FocusChanged(false/true)|포커스 변화만으로 별도 저장/Offline/Suspend 이벤트를 만들지 않음|기존 입력 취소/세대 처리는 유지. 실제 Pause/Resume/주기/명시 요청은 각 원래 조건을 따름|
|탭/구매/생산 게시|매 입력·매 회차·매 Published 알림마다 추가 파일 저장 요청을 만들지 않음|정상 주기·수명·명시 요청으로 보존. 실패 명령을 재실행하거나 다음 가격 계산을 저장 조건에 넣지 않음|
|Suspended/Closed 동안|주기 타이머가 새 자동 요청을 만들지 않음|이미 만들어진 경계/종료 요청의 처리·IO 수명은3-2. background 콜백으로 주기 backlog나 생산을 만들지 않음|
|복원/이전 성공|기존 원본/새 후보를 검증·명시 적용한 후 정상 세션 스케줄을 시작할 수 있음|읽기/후보 검증 성공만으로 새 게임 저장/현재 파일 덮어쓰기를 생성하지 않음. 이전 결과 채택·보존/첫 쓰기는3-2/3-4~3-5|
|단순 binding 연결/해제·재연결|그 사실만으로 새 게임/복원/별도 저장 요청을 만들지 않음|실제 소유 세션 종료와 비소유 view/binding 해제를 구분. Quit/종료 경계와 같은 신호를 중복 파일 쓰기로 늘리지 않음|

## 스케줄 시간 축과 요청 예산

- I는 사용자 선택으로 확정한 정확한30초다. 이는 정상 foreground에서 자동 저장을 요청하는 간격이며 파일 성공/flush 주기·실시간 성능 보장·강제 종료 시 최대 손실 상한이 아니다. 선택 근거는 Phase 계획/Evidence에 연결하고 정책 JSON의 정확 표현/기계 schema는6에서 정한다.
- 스케줄은 foreground의 유효 단조 경과를 정확하게 누적한다. UTC/벽시계·프레임 수·timeScale·게임 ActivePlay/Simulation을 주기 원본으로 쓰지 않는다. GameplayPause에서도 foreground 단조 스케줄은 진행하므로 두 게임 축이 멈췄다는 이유로 저장 주기를 무기한 멈추지 않는다. Suspended 경과는 제외하고 Resume에서는 새 앵커로 이어간다.
- 간격 도래는 `유효 foreground 누적−마지막 주기 요청 기준≥I`이다. 최초 정상 스케줄 기준은 유효 소유 세션의 시작/복원 완료 시점이다. 경계/명시 요청이 자동 주기를 무음 지연시키지 않도록 주기 기준은 별도로 유지한다. 새 실행은 저장된 Counter/Epoch/스케줄 앵커를 재사용하지 않는다.
- 한 스케줄 평가에서 도래한 주기 요청은 **최대1건**, 자동 저장 필요 표시는 세션 owner별 **단일 pending 표시**로 관리한다. 큰 간격으로 여러 주기가 지났어도 밀린 횟수만큼 요청을 생성하지 않는다. 새 주기 요청을 생성/통합해 전달하면 현재 유효 누적을 다음 기준으로 삼는다. 이 기준은 요청 발생 기준이며 파일 성공 시각/내구 성공 표시가 아니다. 요청 전달이 거부/실패한 뒤 재시도·알림/기준 처리의 상세 상태 전이는3-2~3-3과 연결해 무한 프레임 재시도를 막는다.
- 이1건 예산은 catch-up 요청 폭주 방지용 논리 경계이며 IO 큐의 크기/동시 writer 수·파일 개수·프레임 ms 예산이 아니다. 실제 읽기/쓰기 동시성·최신 요청 채택은3-2, 오류 재시도는3-3/3-6, 파일 byte/depth/node 및 전체 검증 예산은6에서 확정한다. 기존 수치/시간의1024연산/128개 prefix를 파일 IO 횟수나 자동 주기 값으로 전용하지 않는다.
- 중복 수명 이벤트는 실제 전환이 없으면 요청을 추가하지 않고, 같은 평가 시점의 주기/수명/명시 사유는 함께 전달할 수 있다. 요청 병합/별도 처리·우선순위와 어느 불변 캡처에 결합하는지는3-2의 책임이다. 이 단계는 handler 실행/잔액/사실·시간/receipt 소비를 변경하지 않는다.
- 단조 원천 오류/예산 실패로 주기 경과를 확정할 수 없으면 이전 정상 누적/기준·이미 도래한 표시를 보존하고 새 경과를0·UTC 차이로 대체하지 않는다. 유효한 명시/경계 요청은 알려진 진행·Unmeasured 원인을 보존하는 후보를 만들 수 있지만 실제 캡처 검증이 필요하다. 시계 복구/원인별 재시도는 기존 시간 정책/3-3/5-1에 연결한다.

## 트리거 정상·경계·차단 기대 사례

I=30초로 확정한 독립 설계 기대값이며 실제 scheduler/제품 테스트 실행이 아니다.

|사례|기대 결과|
|---|---|
|주기 직전/일치|누적89/3초(30−1/3)에서는 주기 요청0, 정확히30초에서1. 정수 ms/double 반올림으로 조기 요청하지 않음|
|긴 관측 간격|150초(5I)가 한 번에 경과해도 자동 요청은1건/도래 표시1,5건을 반복 생성하지 않음. 게임 pending/유효 생산 경과를150초→30초로 자르는 뜻이 아님|
|게시 revision이 같은 새 관측|Root7 유지·최신 Pending/UTC 경계가 달라진 세션도 도래 시 요청. Root revision만 비교해 변경 없음으로 생략하지 않음|
|Pause와 Suspend|GameplayPause 중 유효 foreground I가 지나면 주기 요청 가능. Suspended 중에는 새 주기 요청0, 실제 Suspend/Resume 경계 요청은 별도|
|중복 수명/Focus|Suspend2번은 실제 전환1번의 요청만, Resume2번도 동일. Focus false/true만으로 요청/Offline 시간 추가0|
|명시·주기/경계 중첩|명시 요청은 도래 전에도 전달. 같은 시점의 사유를 남기되 요청 입장/캡처/IO 개수는3-2에서 정한 정책을 따름. 주기 표시는 파일 성공으로 표시하지 않음|
|LocalSave Off/미지원|제품 포트 호출0, 후보 bytes/라이브 진행 자동 초기화0. 현재 제품 등록은 이 경우이며 이번 설계로 지원이 생기지 않음|
|Suspend 단조/UTC 오류|실제 Suspended로 바뀌고 기존 진행 후보가 유효하면 fault/미측정 이유를 포함한 보존 요청. 잘못된 UTC를 Measured0으로 바꾸지 않음|
|Quit 미수신/중단|마지막 요청 자체가 없거나 완료 전 종료될 수 있음. '항상 종료 저장' 성공을 보고하지 않으며 마지막 정상본/손실 범위는3-4~3-6에서 정의|
|새 게임/복원 구별|명시 새 게임의 검증된 초기 root만 최초 저장 대상. 손상/호환 보류/단순 binding 재연결은 새 초기 저장을 생성하지 않음|

# 캡처 시점·IO 요청/입력·복원 입장

Step3-2의 설계다. 기존 GameSession의 소유 스레드/재진입 가드·불변 holder/단일 게시와 Step2의 전체 캡처/복원 검증을 유지한다. 여기서 정한 요청 조정자·저장 lane·완료 ticket·복원 입장 경계는 **현재 미구현인 Phase2 책임**이다. 기존 Run/Published/Close가 이미 저장 입장/직렬 IO/복원 기능을 제공한다고 주장하지 않는다. 사용자 선택30초 스케줄은 유지하며 새 게임 수치·대기 timeout을 추가하지 않는다.

## 요청 문맥과 슬롯별 직렬 입장

- 모든 진행 저장/읽기 요청은 신뢰된 `(gameId,slotId)`와 실제 LocalSave 가용성을 확인한 뒤 세션 소유 스레드의 직렬 요청 경계에 입장한다. 요청 문맥에는 세션/입장 소유, 적용 정의/출처, 수락 순서와 고유 ticket, 사유·호출자, 대상 키와 읽기 version/예상 파일 기준을 결합한다. 재사용된 슬롯 문자열·게임 revision·입력 sequence만으로 요청을 식별하지 않는다. 이 문맥은 메모리 조정용이며 payload66개 필드에 추가하거나 durable receipt 세대라고 부르지 않는다.
- 같은 물리 저장 키에는 **한 번에1개 storage 작업(읽기 또는 쓰기)**만 입장한다. 다른 GameSession 인스턴스도 같은 키의 lane을 재사용하며, 세션 재생성/슬롯 재연결로 별도 writer를 열지 않는다. 다른 owner의 요청/결과를 한 큐에 병합하지 않는다. 다른 키의 병렬 허용은 독립 포트의 구현 선택이며 이 설계가 전역 병렬 IO를 요구하지 않는다. 외부/비협조 writer의 잠금/CAS 한계는3-4/3-6에서 검증한다.
- 활성 storage 작업 뒤의 **추가 저장 의도는 최대1개**만 유지한다. 이것은 아직 캡처하지 않은 최신 요청 문맥/사유 묶음이며 큰 snapshot/bytes의 무제한 큐가 아니다. 같은 owner·세션/입장 문맥의 새 저장 사유는 이 의도에 통합하고 더 늦은 상태를 캡처하도록 갱신한다. 명시 호출자의 ticket/응답을 버리거나 통합을 파일 성공으로 표시하지 않는다. 응답/취소/대체 상태명은3-3에서 연결한다.
- 활성 읽기 중 같은 문맥의 저장은 위 의도로 대기할 수 있다. 활성 작업 중 새 읽기/복원 요청은 별도 무제한 큐에 넣지 않고 busy/보류로 반환한다. 같은 읽기의 중복 결과를 여러 번 적용하지 않으며 명시 재요청/알림은3-3 책임이다. 다른 owner·새 게임/복원 입장 전환은 일반 저장 의도와 합치지 않고 아래 입장 절차를 따른다.
- lane의 작업 완료 뒤 대기 의도를 처리할 때 소유/실서비스·수명/출처를 다시 검사하고 그때의 최신 holder를 캡처한다. 대기 당시 root/UTC 조각을 유지했다가 새 값과 섞지 않는다. 오래된 대기 snapshot을 그대로 쓰는 재시도나 기본값/다른 슬롯으로의 fallback은 없다.
- 30초 자동 요청이 lane의 저장 의도로 수락/통합되면 해당 스케줄 도래를 전달한 것으로 처리할 수 있으나 파일 성공/최신 상태 보장은 아니다. 수락 거부/IO 실패 시에는 도래/실패 사실을 보존하며 매 프레임 재시도하지 않는다. 재시도/알림은3-3, 원인별 실패는3-6의 정책으로 연결한다.

## 실제 캡처 시점과 관측/정산

|입장/상황|캡처·순서|보존/실패 기준|
|---|---|---|
|일반 주기/명시 저장, Running 또는 GameplayPause|storage 쓰기 입장이 가능해진 시점의 소유 스레드에서 정상 foreground 관측을 먼저 수행하고 그 결과 holder를 고정→출처/최신 Pending/수명·관측 UTC 결합→전체 검증/봉인|새 관측의 실패를0초로 성공 처리하지 않음. 알려진 유효 진행은 fault/Unmeasured 원인을 가진 후보로 보존할 수 있으나 전체 검증 필요|
|저장을 위한 정산 여부|저장만을 위해 pending을 모두 Advance/Settle하거나 tap/purchase를 실행하지 않음. 관측만으로 추가된 시간은 정확한 pending으로 함께 보존|예산128개를 넘는 큐도 삭제/부분 합계로 저장하지 않음. 캡처/검증 예산 실패 시 후보 전체 거부·기존 게임/큐 유지|
|Suspend 경계|실제 Suspend 전이가 안정된 뒤의 같은 holder를 저장. Suspended에서 Observe를 다시 호출해 foreground 차이를 추가하지 않음|WallStart와 마지막 관측 UTC의 역할/미측정 상태 유지. 잠든 동안 시계를 읽어 Running pending을 추가하지 않음|
|Resume 경계|새 앵커/수명이 안정된 검증 가능한 checkpoint만 봉인. 기존 Running pending을 보존하고 원시 wall interval을 승인 Offline으로 먼저 지급하지 않음|Offline 승인/원장/receipt commit이 아직 결정/진행 중인 중간 상태는 완료 상태로 저장하지 않음. 안정 checkpoint 채택/수명 순서는4~5에 연결|
|GameplayPause 전환|전환 호출이 끝난 동일 holder를 사용. 전환에서 이미 관측한 구간을 다시 캡처/합산하지 않음|Pause 중 게임 축은 멈추고 저장 스케줄만 foreground 단조 경과를 사용|
|Quit/소유 세션 종료|종료 입장에서 허용되는 마지막 foreground 관측/검증을 수행해 소유 세션이 해제되기 전에 불변 종료 요청 값을 봉인. 이후 Close/Dispose가 바꾼 라이브 값을 IO에서 재조회하지 않음|이미 Suspended/Faulted면 마지막 알려진 유효 값/진단을 보존하며 새 정상 관측을 강제하지 않음. 봉인/처리 기회가 없으면 종료 저장 성공을 주장하지 않음|
|관측/검증 중 재진입·holder 변경|현재 GameSession/Binding 가드에 맞춰 중첩 실행을 거부하고 Step2의 같은 holder/Applied/Definition·요청 owner를 봉인 직전에 재검사|같은 게임 revision이라도 관측/수명만 바뀌면 StaleSaveCapture 등으로 거부. 새 요청으로 재평가하며 필드 조각 수선 금지|
|불변 후보 봉인 후|순수 serializer/IO는 봉인 값만 사용하고 라이브 Unity/세션 객체를 다른 스레드에서 읽지 않음. 완료는 소유 요청 경계로 전달|이후 새 입력/관측은 정상 진행 가능. 봉인된 과거 후보가 그 시점의 유효 저장이라는 사실과 최신 상태 저장을 구분|

현재 ObserveValue는 root를 게시하지 않고 최신 Pending/Anchor/관측 순서만 바꿀 수 있다. 공개 Current/Read와 Lifecycle의 여러 조회를 모아 대체하지 않는다. 저장 관측 자체는 holder를 갱신하되 상태/사실의 지급·완료 receipt를 게시하지 않는다. 관측은 성공했지만 이후 저장 검증/IO가 실패했다면 **성공한 관측으로 확보한 pending/앵커를 원복하지 않는다**. 기존 시간 delta를 다시 관측해 중복 합산하지 않으며 실패는 파일/후보 실패로 보고한다.

## IO 중 입력과 최신 결과 채택

|상황|입력/관측·요청 처리|완료 채택 기준|
|---|---|---|
|캡처/봉인 중|소유 스레드에서 현재 요청 하나를 처리. 중첩/다른 스레드 호출은 기존 가드로 거부, 입력을 몰래 재생/재순서화하지 않음|요청이 봉인한 동일 문맥만 다음 IO 단계로 전달|
|일반 저장 IO 중|Running의 정상 입력/Tick/관측 허용. Paused/Suspended/Faulted 등 기존 세션 허용/차단 규칙은 그대로|IO 때문에 전체 게임을 자동 Pause하거나 입력 sequence/토큰을 초기화하지 않음. 성공한 생산 후 구매 실패도 기존 게임 결과 그대로 보존|
|활성 저장 A 뒤 저장 B/C 요청|A는 불변 값으로 유지, 같은 문맥 B/C는 단일 대기 의도에 통합. A 종료 후 최신 holder를 한 번 캡처해 다음 쓰기|게임 revision 크기가 아니라 lane 수락 순서/문맥과 실제 봉인 값으로 대응. 잔액 최대/큰 revision만 선택하지 않음|
|A IO 완료 전 라이브 전진|A 성공은 A 후보의 결과로만 기록. 이후 생긴 관측/입력/대기 의도를 저장 완료/clean으로 지우지 않음|전체 저장 기준은 gameplayRevision뿐 아니라 관측·출처·수명/owner 문맥을 포함. A의 late callback이 새 요청 완료를 대신하지 않음|
|같은 키의 새 세션/새 게임/복원 전환|기존 lane/활성 작업을 잃지 않고 전환 입장에서 드러내 해결. 아직 입장하지 않은 옛 의도는 새 문맥으로 가져가지 않음|이미 시작한 옛 IO는 취소 성공을 가정하지 않음. 완료/취소 확인 전 같은 키의 새 작업을 겹쳐 시작하지 않으므로 새 결과 뒤 옛 작업이 다시 덮어쓰는 역전 금지|
|다른 슬롯으로 이동/소유 해제|옛 ticket/작업 결과는 옛 owner에만 귀속. 유효한 작업은 해당 lane에서 정리하되 새 세션 알림/저장 기준/복원에 적용하지 않음|같은 slot 문자열을 나중에 재사용해도 같은 세션/입장 소유가 아니면 현재 완료로 채택하지 않음. 파일은 원래 키/expected version 경계만 사용|
|중복/역순 callback|이미 처리한 ticket은 메모리 완료를 재적용하지 않고, 활성 작업과 불일치한 callback은 현재 lane을 해제/갱신하지 않음|파일/디스크 상태와 callback 순서의 차이는3-3/3-4~3-6에서 진단. 이 메모리 ticket은 durable exactly-once 증거 아님|
|종료/Dispose와 IO 경합|해제 전에 봉인한 작업은 불변 값/원래 owner로 정리. worker가 이미 해제된 세션/Binding을 다시 호출해 입력/게시하지 않음|종료에서 thread join/flush 성공·고정 대기 timeout을 만들지 않음. 실제 취소·대기/손실 보장·알림은3-3/3-6|

파일 version/교체 전 확인 및 외부 writer 충돌은3-4/3-6의 별도 포트 계약이다. 위 직렬 lane은 협조 요청의 순서를 정하는 것이며 비협조 외부 변경까지 완전한 compare-and-swap으로 보장하지 않는다. 이전 정산의 durable 세대/영수증·commit은5-2 책임이다.

## 읽기·새 게임·복원 입장

1. **초기 진입**은 LocalSave 가용성과 명시 owner를 먼저 확인하고, 읽기/호환/복원 결론 전에는 기존 저장과 같은 슬롯에 초기 root 자동 저장을 허용하지 않는다. 초기화/복원 대상에는 라이브 게임 입력·Tick을 열지 않으며 UI의 취소/진단 처리는 진행 후보를 변경하지 않는다. LocalSave Off의 명시 비저장 새 세션은 독립 경로이며 '읽기 성공/데이터 없음'으로 보고하지 않고 저장 포트를 호출하지 않는다.
2. **이미 플레이 중인 세션의 읽기**는 진단/후보 준비로만 취급할 수 있고 정상 입력/관측은 유지한다. 그동안 대상 holder/소유/Applied가 바뀌면 후보의 자동 적용은 StaleRestoreTarget으로 거부한다. 라이브 값을 읽은 파일로 덮어쓰지 않는다. 실제 새 게임/복원/슬롯 교체는 명시적인 세션 교체 입장에서 시작해야 한다.
3. **명시 세션 교체 입장**은 사용자/상위 흐름이 선택한 owner·복원/새 게임 목적을 고정하고 기존 source holder/입력 수명/저장 의도를 보존한다. 기존의 활성 IO는 같은 키의 lane에서 해결할 때까지 기다리는 보류 상태이며, 취소됐다고 가정하고 새 파일 작업을 앞질러 시작하지 않는다. 후보용 새 workspace는 Initializing에서 준비하고 기존 Running workspace를 Initializing으로 되돌려 Apply 제한을 우회하지 않는다.
4. **교체 준비/읽기 동안** 기존 라이브가 있으면 입장 checkpoint에서 입력/Tick·새 foreground 관측을 잠시 차단하고 source holder를 고정한다. 이 입장 차단은 게임 GameplayPause flag나 생산/receipt를 바꾸는 명령이 아니다. 실제 Suspend/Resume/Close·취소 같은 수명/환경 변경은 처리/기록하고 준비 중 대상이 바뀌면 후보를 무효화한다. 긴 준비 구간의 시간은 상태/원장 없이0으로 버리거나 새 Running에 두 번 합치지 않으며 취소/복원 재앵커·원시 경계 분류는5-1/5-2에서 정의할 경계를 유지한다. 입장 차단을 성공한 저장/시간 정산으로 보고하지 않는다.
5. **데이터 없음**은3-5가 정의하는 복구/원본 확인까지 마친 명시 결과다. 읽기 실패/IO busy/손상·다른 owner/미지원·Unknown/잠금 실패와 다르다. 데이터 없음만으로 자동 생성/덮어쓰기를 하지 않고, 명시 새 게임 승인이 있어야 검증된 초기 root와 최초 저장 요청으로 진행한다. 기존 파일이 있는 새 게임/초기화는 이 단계에서 삭제 권한을 발급하지 않으며3-5의 보존/복구·별도 덮어쓰기 입장을 요구한다.
6. **복원 후보**는 R1~R5와2-5~2-6 전체 검증, 새 실행 Scope/평가·정의/시간 결합 후에만 교체 가능하다. 원본 bytes/version·owner·입장 ticket·source holder/대상 구성·취소/수명 경계가 바뀌지 않았음을 바로 전 확인하고, 게임/사실/시간/pending/출처를 한 번에 새 root로 채택한다. 적용 전 실패는 기존 라이브/파일을 유지하고 임시 후보만 폐기한다. 이전 입력 token/sequence·callback을 새 실행에 재사용하지 않는다.
7. **완료/취소 이후** 새 게임은 검증된 초기 상태, 복원은 검증한 저장 진행에서 시작하고 30초 스케줄은 새 실행 기준으로 시작한다. 읽기/후보 성공만으로 현재 파일을 다시 쓰거나 원본을 '새 게임'으로 바꾸지 않는다. 실패·취소 시 기존 세션을 무음 새 게임으로 대체하지 않고 명시 결과/시간 경계 보존 후 재개 여부를 처리한다. 입력을 여는 정확한 UTC/원장 정산 순서와 재시도/알림은3-3/4~5에 연결한다.

여기서 수명/교체 입장은 계획된 Application 조정자의 계약이다. 현재 GameSession에는 이 입장/복원 API가 없고 Close도 관측/저장/복원을 수행하지 않는다. 현재 기능·물리 환경을 실행 검증한 것으로 기록하지 않는다. 입장/스케줄 요청의 logical busy/보류/대체와 최종 성공 진단·알림은3-3에서 정리하며 이번에 UI·대기 시간·재시도 횟수를 추가하지 않는다.

## 캡처/동시성·입장 기대 사례

독립 설계 기대값이며 새 제품 테스트 실행이 아니다. 기존 StaleSaveCapture/StaleRestoreTarget은 예정 진단명, lane/ticket/입장 결과 역시 아직 제품 API로 구현하지 않았다.

|사례|기대 결과|
|---|---|
|ordinary 저장과 미처리 시간|Root7/논리 축10초/관측 후 pending1/3이 추가되면 Root7+최신 pending1/3+같은 관측 문맥으로 봉인. 저장 때문에 생산/축+1/3·완료 receipt를 먼저 게시하지 않음|
|같은 root의 중간 관측|H1 root7/관측12 복사 중 H2 root7/관측13으로 바뀌면 캡처 실패. H1 UTC와 H2 pending 결합0|
|봉인 뒤 입력 성공|A를 봉인한 뒤 탭/생산으로 H2가 게시돼도 A bytes는 그대로. A 완료는 H2를 저장 완료로 표시하거나 H2 사실/관측을 원복하지 않음|
|A 활성·B/C 대기|같은 키의 활성 IO1개와 저장 의도1개 유지. A 후 최신 C 시점에 캡처하되 B/C 사유·ticket 대응을 유지. A와 C가 동시에 writer가 되지 않음|
|읽기 중 저장/다른 읽기|저장은 단일 의도로 대기 가능. 새 읽기는 busy/보류, 무제한 목록 생성/기존 읽기 중복 적용0|
|새 게임 revision0 대 이전 revision100|같은 슬롯이라도 새 입장 문맥/수락 순서를 따름. 큰 gameplayRevision100이라는 이유로 옛 저장을 새 revision0 뒤에 다시 쓰지 않음|
|Live 읽기 중 관측/입력|기존 플레이 유지, old target 후보는 적용 거부. source holder가 같아 보여도 다른 slot/세션/수명·입장 ticket이면 거부|
|입장 중 Suspend/취소|해당 전이/취소를 반영해 이전 준비 후보 무효화, 잘못된 완료가 입력 차단을 풀거나 다른 owner에 적용하지 않음. 시간/진행의 원본 유지|
|다른 슬롯/Dispose 뒤 late callback|옛 ticket 결과를 새 UI/세션/저장 기준에 적용0. 현재 lane의 작업을 남의 callback으로 완료/해제하지 않음|
|읽기 실패와 새 게임|손상/권한/미지원 결과는 데이터 없음 아님. 초기 자원/빈 사실을 자동 만들거나 원본 덮어쓰기0|
|복원 실패/정상 교체|후보 검증 실패면 기존 라이브/파일/미처리 시간 유지. 전체 정상·대상/입장 일치할 때만 새 실행 root를 한 번 채택하고 옛 입력 token은 거부|
|관측 성공 후 IO 실패|이미 확보한 pending/앵커는 그대로, 파일 실패를 게임 시간 원복/같은 delta 재관측·입력 재실행으로 바꾸지 않음|

# 요청 결과·재시도·알림

Step3-3의 설계다. 이 절의 결과 이름/연결 ticket·실패 분류·알림 상태는 **예정 계약**이며 새 제품 결과 API나 UI를 구현한 것이 아니다. 현재 [GameSessionResult](../../Assets/MorakMorak/Runtime/Contracts/GameSessionResult.cs)의 IsSuccessful은 메모리 요청의 Error 유무만 나타내고, 입력 실패 전에 성공한 생산 정산/NotificationErrors도 따로 표현한다. 이를 전체 저장/읽기/복원 성공으로 재사용하지 않는다. 요청 수락·불변 후보·파일 확인·메모리 적용·알림은 서로 다른 사실로 반환한다.

## 요청 상태와 성공의 의미

각 결과에는 원래 owner/세션·입장/ticket, 작업 종류·사유, 완료 단계, 확인한 캡처/파일 읽기 version 또는 저장 후보 대응, 원인 진단, 현재 대기 의도와의 관계를 포함한다. 반환 객체/기계 형식은6~9 및 Phase2 책임이며 payload66개 항목이나 영속 receipt 세대를 추가하지 않는다. 단계와 별도로 **파일 변경 여부/결과 확인 수준·복원 메모리 적용 여부·알림 전달 오류**를 보존한다. 읽기 성공이나 Error가 없다는 이유로 쓰기/복원을 성공 처리하지 않는다.

|설계 결과|종결/성공의 의미|보존·호출자 처리|
|---|---|---|
|NotAdmitted|소유/서비스/입장 검사에서 요청 미수락. 저장 성공 아님|포트 호출 여부를 실제대로 기록. 자동 초기화/다른 owner fallback 없음|
|Pending|단일 저장 의도로 수락/통합, 아직 봉인/IO 전|호출자 ticket과 사유를 유지. 대기 표시를 '저장 완료'로 바꾸지 않음|
|Captured|한 시점의 전체 불변 후보 검증/봉인 성공|파일/라이브 변경은 아직 별도. 후보 생성만으로 저장됨 알림 금지|
|InFlight|해당 lane에서 IO 진행 중, 결과 미확정|취소 요청/시간 경과/세션 해제로 성공 또는 무변경을 추정하지 않음|
|ReadReady|원본 bytes/owner·후보 검증을 통과한 읽기 후보|복원 적용·파일 재쓰기 성공 아님. R4~R5/입장 가드를 계속 요구|
|NoData|3-5 복구 판정으로 확인된 데이터 부재|새 게임/빈 데이터 자동 저장을 의미하지 않음. 명시 새 게임 입장만 가능|
|WriteConfirmed|아래 Step3-4의 검증/교체 절차와 확인 가능한 포트 결과가 해당 후보/키/예상 version에 대응|해당 시점의 저장 확인. 현재 라이브 전체가 최신 저장됐거나 물리 전원 차단 내구성·정산 exactly-once를 보장하지 않음|
|RestoreApplied|전체 후보/새 실행·대상 가드 검증 후 메모리 root/사실/시간/pending을 한 번 채택|복원 성공만 기록. 이후 새 파일 쓰기·Offline 보상/receipt commit 성공은 별도|
|Deferred|busy/해결되지 않은 호환·수명/원장 등으로 이번 요청 채택 보류|대기 원인과 재평가 조건 명시. 기한 없는 '저장 중'이나 성공으로 숨기지 않음|
|Failed|원인이 확정된 작업 실패, 해당 요청에서 더 진행하지 않음|실패 단계와 확인된 파일/메모리 영향 명시. 기존 정상 진행/원본 보존, 재시도는 아래 분류 적용|
|CanceledBeforeIO|IO 시작 전 명시 취소/소유 해제 등으로 의도/후보 폐기 확정|파일 쓰기 없음이 확인된 경우만 사용. 시작된 IO의 취소 요청을 이 결과로 보고하지 않음|
|Superseded|입장/소유 변경으로 아직 시작하지 않은 옛 요청이 더 이상 실행 대상이 아님|완료/취소 이유를 원래 호출자에 대응하고 새 세션의 성공으로 바꾸지 않음. 동일 문맥의 정상 병합과 구분|
|OutcomeUnknown|쓰기/교체가 시작된 뒤 포트 중단/불명 결과로 파일 상태를 확인하지 못함|실패/무변경/WriteConfirmed 중 하나로 추정하지 않음. 같은 키의 새 자동 쓰기/단순 재전송 보류,3-5의 읽기/복구로 실제 상태를 먼저 확인|

동일 문맥 B/C가 대기 의도에 병합되면 '어느 후속 ticket/불변 후보에 포함되는지'를 연결하고 각 호출자에게 대응 결과를 돌려준다. 더 늦은 후보가 B의 요구 시점 이후 같은 실행 흐름을 포함한다는 관계를 검증한 경우만 그 파일 결과로 B를 충족시킬 수 있다. 옛 활성 A의 성공만으로 뒤의 B/C를 완료시키지 않는다. 최종 파일이 같은 잔액/큰 revision이라는 추정으로 대응하지 않는다. 중복 callback은 같은 ticket 결과를 다시 적용/알림하지 않으며, 결과 전달/정리의 저장 예산과 수명은6/Phase2에서 제한한다.

일반 저장의 Failed/Canceled/OutcomeUnknown은 이미 게시된 정상 게임·관측·사실·소비/생산을 원복할 권한이 아니다. 복원 적용 전 실패는 기존 라이브/원본을 유지하고 후보만 폐기한다. RestoreApplied 뒤 알림 실패/다음 파일 실패가 발생했다고 원래 복원 적용을 실패로 되돌리지 않는다. 물리 파일 영향/메모리 적용과 사용자에게 전달한 결과가 다르면 그 차이를 그대로 남긴다.

## 원인별 재평가와 재시도

재시도는 **새 요청/입장 검증**이며 옛 tap/purchase/production/Offline 지급·receipt 소비의 재실행이 아니다. 같은 key의 lane·현재 owner/실지원·정의/출처·파일 예상 version·최신 holder를 다시 확인한다. 일반 저장 실패의 재시도는 최신 상태를 새로 캡처하고, 수정하지 않은 옛 bytes를 현재 파일에 무조건 재전송하지 않는다. 명시 이전 재시도는2-6의 같은 S/계획/T 불변 조건을 따른다.

|확인된 원인/상태|자동 처리|명시 재시도/사용자 동작·보존|
|---|---|---|
|같은 lane의 저장 대기/병합|활성 작업의 **확정 완료/확정 취소**로 lane이 풀리면 수락된 의도1개를 재검사해 진행. busy polling/worker 추가 없음|사용자는 같은 저장을 반복 눌러 큐를 늘릴 필요 없음. 새 읽기는 busy/보류 결과, 재요청은 명시 흐름|
|봉인 전 stale holder/입장 대상 변경|같은 오래된 후보를 자동 수선/무한 재캡처하지 않음. 일반 자동 저장은 다음30초 기회에 현재 문맥에서 재평가 가능|명시 저장은 새 요청 가능. 복원 대상/소유 변경은 새 명시 입장부터 필요하며 오래된 후보 자동 적용 금지|
|파일 변경 없음이 확인된 일시적 IO 실패|현재 owner/서비스/후보가 유효하면 다음 정상 **30초 자동 저장 기회**에 새 요청 가능. 별도의 즉시 재시도 루프/새 backoff 값 없음|명시 재시도는 lane이 비고 조건이 유효하면 주기를 기다리지 않을 수 있음.3-6이 원인 분류를 확인하기 전 임의 IO 예외를 일시 실패로 취급하지 않음|
|권한/용량·잠금 지속/외부 version 충돌 등 조치 필요|조건 변경·해결 확인 전 반복 자동 쓰기 보류. 외부 파일을 새 expected version으로 무음 승인하지 않음|확인 가능한 원인과 해결/다시 시도 선택 전달. 권한/공간·다른 작성자/파일 충돌 정리 후 새 읽기/입장 검증. 세부 포트 분류/lock 재시도는3-6|
|OutcomeUnknown/교체 후 확인 불가|lane의 불명 상태를 유지하고 다음 주기 쓰기도 보류. 취소 요청/응답 소실만으로 원본 그대로라고 간주하지 않음|원본/임시/현재/정상본을3-4~3-5로 확인한 뒤 실제 결과를 연결. '다시 저장'으로 불명 파일을 즉시 덮지 않음|
|소유/지원 schema·호환/Unknown·도메인 검증 실패|주기 반복으로 승인될 수 없으므로 자동 재시도 보류|올바른 owner/지원 reader/해석 원본·명시 이전·유효 후보를 갖춘 뒤 새 검증. 초기화/필드 삭제/확인 버튼으로 우회 금지|
|LocalSave Off/서비스 미구현|포트 호출0, 자동 재시도 보류|실제 기능/서비스가 검증된 후 새 요청. 다른 독립 플레이는 기존 규칙대로 진행|
|시계/관측·수치 예산 실패|이전 정상 스케줄 누적/기준·도래 및 실패 원인 보존. 잘못된 경과0/UTC 전용·프레임마다 재시도 금지|정상 원천 복구/유효 요청 예산에서 재평가, 알려진 진행/미측정 보존은 기존 캡처 계약 적용. 게임 경과를 삭제해 통과시키지 않음|
|복원/새 게임 입장의 취소/실패|기존 진행을 자동 교체/입력 재생하지 않음. 옛 입장 결과를 후속 복원에 재활용하지 않음|명시 입장/원본·대상 검증부터 다시 시작. 원시 시간/재개 처리 경계는5-1/5-2|
|알림 observer/UI 전달 실패|저장/읽기/복원 원작업을 재실행하지 않음. 원작업 결과와 별도 알림 오류만 기록|현재 유효 문맥에서 상태를 다시 조회/표시할 수 있음. 재화/receipt 지급·파일 재교체/복원 재적용0|

30초는 Step3-1에서 사용자가 선택한 **정상 foreground 주기**를 재사용한다. 예외 처리 전용 간격/횟수·timeout/무제한 즉시 재시도 옵션을 추가하지 않는다. 자동 도래가 수락/통합되면 기존 주기 기준대로 전진한다. 미수락/실패로 도래 표시가 남아도 해당 평가에서 다시 호출하지 않고, 마지막 자동 시도 이후 유효 foreground30초 또는 위 표의 해결 이벤트/명시 요청을 재평가 입장으로 사용한다. 수락된 단일 의도의 lane 해제 처리는 주기 재시도와 다르며, 그 처리도1회 실패하면 같은 stack/프레임에서 반복하지 않는다. 정상 주기와 실패 시도 기준은 메모리 스케줄 문맥이며 새 저장 payload/UTC/게임 시간/receipt 세대가 아니다.

새 자동 시도는 이전 실패를 지우는 성공이 아니다. 같은 원인의 자동 실패가 이어져도 한 번의 작업을 계속 InFlight라고 표시하지 않고 요청별 Failed/Deferred 및 현재 문제 상태를 구분한다. 명시 시도와 자동 기회가 겹치면3-2의 단일 의도/원래 ticket 대응을 유지한다. 하위 포트가 동작 중이거나 결과 불명인 상태에서 다음30초가 지났다는 이유로 두 번째 writer를 만들지 않는다. 강제 종료/앱 미실행 동안의 재시도 실행을 보장하지 않는다.

## 사용자 알림과 진단

|상황|플레이어에게 전달할 의미|중복/실패 처리|
|---|---|---|
|자동 주기 수락/봉인/진행|일상 성공 toast를 매30초 발행하지 않음. 필요 시 현재 요청이 진행 중임을 보여줄 수 있으나 '저장됨'은 아직 아님|상태 표시는 유효한 owner/입장/ticket만 반영. 과거/다른 슬롯 callback으로 현재 표시를 바꾸지 않음|
|명시 저장|각 명시 호출에 수락/대기 또는 차단 이유, 최종 대응 결과를 전달|병합된 호출도 응답을 잃지 않되 실제 파일 성공 전 완료 문구 금지|
|WriteConfirmed|해당 시점의 저장 확인/최근 저장 시점을 표시 가능|더 새로운 미저장 의도/오류를 옛 성공으로 지우지 않음. '항상 안전/강제 종료 보장' 표현 금지|
|자동 실패/조치 필요|처음 확인된 현재 문제를 비차단 상태로 알리고 필요 조치/재시도 가능 여부 표시|같은 owner/입장·작업 종류/원인군의 연속 자동 실패는 같은 문제로 묶어 상태 갱신,매30초 toast/모달 반복 금지|
|실패 후 회복|동일 문제와 관련된 더 늦은 정상 완료가 확인됐을 때 회복 표시/문제 해제|다른 슬롯 성공·옛 A의 늦은 완료로 새 B 실패를 해제하지 않음. 명시 시도는 매 호출의 결과를 한 번 전달|
|읽기 후보/데이터 없음/검토 보류|읽기 후보 준비와 실제 복원/새 게임 가능 여부를 구분해 안내|NoData만 새 게임의 선행 사실이며 손상·Unknown을 '저장 없음'으로 표시해 초기화를 유도하지 않음|
|RestoreApplied|실제로 채택한 진행 복원 완료만 전달|Offline 보상/파일 최신 저장 성공을 함께 암시하지 않음. 동일 ticket 재통지로 root를 다시 적용하지 않음|
|Quit/Closed·소유 해제|살아 있는 요청 문맥에서만 결과 전달. callback 정리는 원래 ticket/lane에 귀속|앱 종료 뒤 toast/복원 UI 호출을 강제하지 않음. 전달 못 한 알림을 저장 실패/새 세션 알림으로 바꾸지 않음|

원인 진단은 단계/실제 검사한 경로·owner와 ticket 대응/확인한 파일·메모리 효과 및 재평가 조건을 구조적으로 유지한다. 현재 GameSession의 NotificationErrors처럼 observer 실패는 별도로 격리한다. 알림 예외가 요청 lane 정리/다른 호출자 결과 전달을 막지 않게 하고, observer가 같은 요청을 재진입시키면 기존 소유 스레드/재진입 가드로 처리한다. 진단은 성공/미확인 사실을 꾸미거나 raw IO 예외를 무조건 retryable로 변환하지 않는다. 상세 경로/hash·stack/구현 key는 플레이어 기본 메시지에 요구하지 않으며 개발 진단과 구분한다. 이번 단계는 UI 생성/Scene 연결·로그 파일/무제한 오류 이력을 추가하지 않는다. 알림 상태/진단 보존 예산·기계 코드/fixture는6~9에서 연결한다.

## 결과·재시도·알림 기대 사례

독립 설계 기대값이며 실제 저장 서비스/제품 테스트 실행이 아니다.

|사례|기대 결과|
|---|---|
|수락/봉인만 성공|Pending/Captured에는 저장 완료/파일 성공0. 읽기 후보 ReadReady도 복원 적용0|
|실제 저장 A와 후속 B|A 파일 확인 뒤 A만 WriteConfirmed, 이후 생긴 B/새 관측은 미저장 상태 유지. 옛 A 성공으로 B의 오류/의도를 지우지 않음|
|병합된 B/C 명시 호출|후속 후보 D에 대응 관계를 남기고 D의 실제 최종 결과를 B/C 각각에 연결. 단순 병합 시 성공 통지0, callback 중복은 추가 적용/알림0|
|일시 실패와30초|파일 무변경이 확인된 실패 직후 같은 프레임 자동 재시도0, 유효 foreground30초가 지난 다음 기회에 최신 holder 재검증/캡처1회 가능. 150초 지연도 catch-up5회가 아님|
|busy 의도 실패|활성 lane 완료 후 의도1개만 입장. 그 작업도 실패하면 즉시 같은 호출 stack 재실행0. 명시·자동 ticket과 실패 원인을 보존|
|권한/소유·호환/Unknown|원인 해결 없이 주기마다 반복 쓰기0. UI 확인만으로 owner/숫자/파일 기본값을 바꾸지 않음|
|교체 결과 불명|OutcomeUnknown을 Failed-no-change/WriteConfirmed로 추정0.30초가 지나도 자동 덮어쓰기0, 읽기/복구가 상태를 확인할 때까지 보류|
|새로운 수명/slot 취소|시작 전 취소는 CanceledBeforeIO, 이미 시작했다면 취소 요청만 기록하고 실제 결과 확인 전 원본 무변경을 주장하지 않음. late callback은 원래 ticket에만 귀속|
|반복 자동 오류/회복|같은 원인 자동 실패는 상태 갱신1개 문제로 묶고 반복 모달0. 더 늦은 관련 정상 결과만 해제. 다른 slot/옛 완료로 현재 오류 해제0|
|알림 callback 예외|원래 WriteConfirmed/RestoreApplied 유지·알림 오류 별도, 원작업 재실행/receipt 지급/새 writer0. 다른 수신자/정리 절차는 계속|
|입력 실패 전 생산 성공|기존 GameSessionResult의 생산 게시/Current는 유지. 저장 실패/재시도에서 탭/구매를 다시 실행하거나 그 생산을 원복하지 않음|
|읽기 실패/복원 적용|손상/IO 오류는 NoData 아님. 복원 적용 전 실패는 이전 root 유지, 정상 RestoreApplied 후 후속 파일/알림 실패는 별도 결과|

# 파일 역할·쓰기 검증/교체와 중단점

Step3-4의 설계다. 아래 C/B/T·저장 포트/검증·교체 계약은 **진행 저장의 예정 구현**이며 현재 파일을 만들거나 교체하지 않는다. 기존 [ConfigurationFileStore](../../Assets/MorakMorak/Runtime/Infrastructure/ConfigurationFileStore.cs)는 제작자 구성 IO다. 같은 디렉터리 임시 파일·Flush(true)/재읽기·읽기 version 비교·Move/Replace와 협조 lock은 구현돼 있지만, Replace의 backup 인자는 null이고 임시 파일 실패 정리도 수행한다. 이를 진행 정상본 보관/복구·Android 내구성 근거로 재사용하지 않는다. 기존 Windows 전용4시도/10·20·40ms 재시도도 진행 포트의 공통 기본값으로 가져오지 않는다.

## 파일 역할과 쓰기 입장 기준

파일 이름은 owner 논리 키의 역할을 식별하는 설계 표기다. 기존 `saves/<gameId>/<slotId>/progress.json` 소유 계약을 유지하고 실제 저장 루트/키 변환·엄격 구문/예산은6/Phase2에서 결합한다. 포트는 game/slot 검증에서 얻은 경로만 사용하며 policySourceKey/표시 이름/외부 입력 절대 경로로 저장하지 않는다.

|역할|논리 표기/수명|검증·보존 책임|
|---|---|---|
|C 현재본|progress.json. 확인된 마지막 게시 파일의 기본 읽기 대상|파일 이름만으로 정상/최신/현재 구성 호환을 보장하지 않음. 원본 bytes·읽기 version과 전체 owner/출처/도메인·저장 형식 검증 필요|
|B 마지막 정상본|progress.last-good.json. 정상 교체가 확인될 때의 **직전 검증된 C 원본 bytes**|현재본이 손상/미지원이면 B를 그 bytes로 덮지 않음. 정상 회전은 검증된 직전 C1개를 보존하는 정책이며 임의 장기 버전 이력/무제한 백업은 만들지 않음|
|T 임시 후보|같은 owner 디렉터리의 progress.<opaque-operation>.tmp. 이번 활성 작업이 CreateNew로 만든 고유 파일|작업별 소유/ticket·예상 bytes에 대응. 존재/시각·유효 JSON만으로 완료본/복구본으로 승격하지 않음. 다른 작업/재시작 잔여 임시본을 재사용/삭제하지 않음|
|협조 lease/lock|같은 물리 키의 작성 조정용 핸들/표식. 진행 후보 파일 아님|3-2 lane과 함께 협조 writer 입장을 직렬화. 오래된 표식 존재와 활성 작성자 소유는 다르며 임의 삭제/강탈 금지. 플랫폼 취득/해제·잔여 처리는3-6/Phase2|

정상 쓰기 분기는 두 가지다. **신규 생성**은3-5의 복구 확인으로 C/B와 미해결 잔여 결과가 없고, 명시 새 게임/생성 입장 및 expected-absent가 유효할 때만 가능하다. C가 없지만 B/T가 남거나 읽기 실패/미지원인 상태는 단순 신규 생성이 아니다. **기존 교체**는 C 원본이 자기 출처로 전체 검증됐고 요청의 기대 읽기 version과 일치하며, B도 검증된 이전 정상본 또는 확인된 부재인 상태에서만 입장한다. C/B/잔여 파일에 손상·다른 owner·Unknown·해석 불가 원본이 있으면 먼저3-5의 복구/보존 판정으로 보내고 무음 덮어쓰기를 하지 않는다.

각 파일은 봉투/필수 payload/수치·시간 schema·필수 provenance/게임·슬롯·상태/사실·그룹·원장/UTC·capture를 자체 원래 출처에서 검증한다. 새 C 후보는 현재 요청의 허용된 대상 정의(또는 검증된 명시 이전 결과)에 결합하고, 옛 C를 B로 보관할 때 현재 정책으로 재해석/다시 serialize하지 않는다. 원본 출처가 검증 가능하지만 현재 대상과의 호환 검토가 필요한 파일도 덮어쓰기 권한을 자동 부여하지 않는다.

## 읽기 version·세대·플랫폼 포트 요구

- 읽기 version은 포트가 실제로 읽은 **원본 bytes의 SHA256 기반 불투명 식별값**으로 추적한다. ConfigurationFileStore가 정책/구성 bytes에 쓰는 방식과 같은 원본 지문 역할이지만, 진행 파일 version은 policySourceVersion/정책 identity와 별개다. C와 B의 존재/기대 지문을 각각 고정해 준비 전과 교체 직전에 재확인한다. null 지문을 읽기 실패/미지원의 센티널로 쓰지 않고 확인된 부재를 별도 상태로 둔다.
- hash는 바이트 변경/후보 대응 검사용이지 시간 순서·소유 권한·서명/외부 변경 불가능성의 증거가 아니다. gameplayRevision/관측 revision/mtime/파일 이름·ticket 정렬로 최신 파일 세대를 추정하지 않는다. 같은 bytes로 되돌아온 외부 변경(ABA) 등 한계도 hash만으로 해결됐다고 보고하지 않는다.
- 쓰기 결과에는 검증한 새 C와 직전 C→B의 대응, 요청 owner/ticket·포트 관측 결과/읽기 version·확인 가능한 내구 단계가 필요하다. 실행 간 영속 파일 세대/선행 정상본 관계와 정산 receipt 세대/commit의 결합은5-2, 저장 metadata/기계 schema는6에서 확정한다. 이번에 payload66개 항목에 새 세대 필드를 발급하거나 메모리 ticket을 영속 세대로 바꾸지 않는다. 이 요구가 실제 포트/스키마에 구현되기 전에는 제품 쓰기가 완성됐다고 선언하지 않는다.
- 물리 포트는 **같은 파일시스템/디렉터리의 임시본→현재본 원자 게시**와 기존 교체 시 **직전 C를 B로 보존하는 기능**을 제공해야 한다. 기본 후보는 신규의 no-overwrite atomic move와 기존의 backup 지원 atomic replacement다. API 이름이 Move/Replace라는 이유만으로 모든 Unity/Android 환경의 동작을 가정하지 않는다. 기능/보존 범위를 충족하지 못하면 미지원/보류로 반환하고 copy→현재본 truncate/delete→rename 식의 비원자 fallback을 하지 않는다.
- C의 이름 교체가 원자적이라는 보장과 C/B/T 전체 파일 집합이 전원 장애에도 한 거래라는 보장은 다르다. backup 생성/기존 B 교체·디렉터리 기록까지의 중단 결과를 별도로 관측한다. 예외가 났다는 이유로 C/B가 전혀 바뀌지 않았다고 추정하지 않는다. 실제 포트 capability/오류 영향은 Phase2, Android 강제 종료/전원 차단 한계는 Phase3 검증 책임이다.

## 정상 쓰기 절차

아래 절차의 게임/도메인 검증은 SaveData 변환과 GameSession/Application·Core가 조정하고, Infrastructure는 Contracts의 bytes/IO 결과 포트로 제공한다. Infrastructure에서 Core를 직접 참조하거나 worker가 라이브 세션/Unity 객체를 재조회하지 않는다.

|단계|작업/선행 검사|허용 결과·실패 보존|
|---|---|---|
|W0 요청/원본 입장|같은 키 lane/협조 lease·요청 owner/ticket·서비스·쓰기 목적/expected version 확인. C/B/잔여의 읽기/복구 상태를 고정|입장 실패는 C/B 수정0. 읽기 실패를 absence로 바꾸지 않음|
|W1 후보 봉인/인코딩|3-2의 전체 불변 후보를 검증/봉인하고 지원 codec으로 bytes 생성. 같은 bytes를 다시 읽을 지원 reader/도메인 계약 확보|라이브 재조회/문자열 부분 치환0. 실패 시 C/B 원본 유지, 성공 관측/정상 게임 게시를 원복하지 않음|
|W2 고유 T 쓰기|같은 디렉터리에서 작업 소유 T를 CreateNew, 전체 bytes 기록·flush 요청/오류 확인 후 쓰기 핸들 닫기|T 생성/쓰기/flush 실패면 부분/잔여 T와 원인·작업 소유 기록, C/B는 아직 교체하지 않음|
|W3 T 재읽기 검증|닫힌 T를 새 읽기 핸들로 전체 재읽기, 기대 bytes/지문 일치·지원 codec/봉투·전체 도메인·출처/owner/capture 동등성 검증|hash/JSON만 맞아도 교차 불변 조건이 틀리면 실패. 실패한 T는 승격 금지, C/B 유지|
|W4 게시 직전 검사|lane의 활성 ticket·쓰기 입장/소유와 C/B expected version/부재·대상 경로·T 소유/검증 결과 재확인|외부 변화/옛 요청이면 게시 중단. 최신 live 입력 때문에 봉인된 A를 B 조각으로 교체하지 않음. 봉인 후 정상 게임 전진만으로 유효 A를 stale로 간주하지 않음|
|W5 원자 게시/정상본 회전|신규: C가 여전히 부재일 때 T→C no-overwrite move. 기존: T→C atomic replacement와 검증된 옛 C→B backup 회전|교체 중/직후 예외·관측 불명은 OutcomeUnknown 후보, 동일 키 새 자동 쓰기 보류. multi-file 원자/전원 안전을 추정하지 않음|
|W6 게시 후 재읽기|C를 다시 읽어 기대 새 bytes/owner/출처·전체 후보 검증. 기존 교체이면 B도 읽어 옛 C의 **정확한 원본 bytes/지문** 및 원래 유효성 확인. 신규이면 예상한 B 부재/잔여 상태 확인|포트가 교체 반환에 성공했어도 재검증/backup 대응 확인 실패면 WriteConfirmed 금지. 확인한 C/B와 불명 부분을 보존하고3-5로 전달, 자동 롤백/재교체 금지|
|W7 결과/정리|확인한 단계/파일 version·owner/ticket으로 결과 반환. lease/핸들 해제와 자신이 소유한 잔여 T의 정리 가능 여부를 분리해 기록|C/B 검증 및 포트가 약속한 단계가 확인돼야 WriteConfirmed. callback/알림/임시 정리 실패만으로 검증된 게시를 없던 일로 바꾸거나 원작업 재실행하지 않음|

T 검증을 통과해도 게시 전에는 파일 성공이 아니다. 기존 B는 검증된 옛 C로 회전할 수 있을 때만 교체하며, '최신 백업을 만든다'는 이유로 B를 먼저 지우거나 C를 먼저 truncate하지 않는다. 현재본이 손상되면 손상 bytes를 backup으로 승격시키지 않는다. 실제 포트가 W5의 C/B 보존 계약을 지원하지 못하면 그 포트를 진행 저장 성공 경로로 채택하지 않는다.

정리 실패의 별도 원인/잔여 파일 경로·ticket은 원래 파일 결과와 함께 유지한다. 이번 작업의 T이고 C/B 영향이 없으며 복구 증거를 잃지 않는다는 사실이 확인된 경우에만 정리할 수 있다. OutcomeUnknown/미확인 잔여/다른 작업 T는 삭제하지 않고3-5의 검사 대상으로 남긴다. 신규 요청마다 잔여 T를 무조건 덮거나 디렉터리를 일괄 정리하지 않는다. 정리 실패로 새 자동 writer가 무제한 임시 파일을 만들지 않도록 같은 키를 보류하고3-5~3-6의 확인/해결을 요구한다.

## 중단점별 남은 파일과 요청 판정

정상 교체 전 C=A/B=P, 새 후보 N을 가정한다. A/P는 각각 검증된 원본이며 P는 확인된 부재일 수도 있다. 다음은 포트가 보장한 원자 게시 범위 안의 정상 상태/중단 결과이며, 외부 작성자·물리 장애/파일 손상까지 없다고 보장하지 않는다. 정상 신규는 C/B 부재가 복구 확인된 별도 분기다.

|중단점|남을 수 있는 파일/확인 범위|이번 쓰기 결과·후속|
|---|---|---|
|입장/후보/bytes 생성 전후, T 생성 전|C=A/B=P, 이번 T 없음|이전 저장 유지, 새 파일 성공0. 원인별 미수락/실패|
|T 쓰기 도중|C=A/B=P, T는 없음/부분 N|C/B 교체 전 실패, 잔여 T 보존/소유 정리 판정. 부분 T를 복구 정상본으로 가정하지 않음|
|T 쓰기/flush 후·재읽기 전|C=A/B=P, T가 N bytes일 수 있으나 미검증|Captured/InFlight 또는 실패, WriteConfirmed0|
|T 재읽기/전체 검증 후·W4 전|C=A/B=P, 검증된 T=N|아직 게시 아님. 재시작해 T가 유효해도 자동 승격하지 않고3-5 판정|
|W4에서 version/owner 충돌|관측된 C/B가 A/P와 달라질 수 있음, T=N|교체하지 않음. 실제 읽은 파일/변경 원인 보존, 새 expected version 자동 수락0|
|W5 호출 중/예외·응답 소실|C는 포트 원자 범위에서 A 또는 N, B는 P/A/그 포트의 미확인 중단 상태, T 존재 여부 불명|OutcomeUnknown/복구 필요. old/new/무변경을 추정하지 않고 C/B/T 검사 전 자동 쓰기 금지|
|W5 반환 후·W6 전|정상 반환 기준 C=N/B=A, T는 이동됨. 아직 재읽기 확인 안 됨|성공 통지 보류. 포트 반환만으로 WriteConfirmed0|
|C 확인 성공·B 대응 확인 실패|C=N은 확인될 수 있으나 B/직전 정상본 보존이 불명|새 C 사실을 숨기지 않고 OutcomeUnknown/보존 계약 실패를 기록. 옛 P/A를 복구한다며 C를 자동 덮어쓰지 않음|
|W6 전체 확인 후·결과 전달 전|C=N/B=A 확인, 신규면 C=N/B 부재 확인|확인된 쓰기 결과는 해당 ticket의 WriteConfirmed 가능. callback 소실 시 호출자는 별도 불명/조회 경로이며 새 쓰기 재생 금지|
|정상 확인 뒤 lease/잔여 정리·알림 실패|확인된 C=N/B=A와 남은 자기 T/해제 오류 등의 별도 사실|확인된 파일 사실·정리/알림 실패를 함께 기록. 현재 live/receipt를 원복하거나 동일 쓰기 재실행하지 않음|
|신규 W5 move 중/결과 불명|C는 부재 또는 N, T는 남음/이동됨. 기존 복구본 없다는 전제가 필요|이 상태를 다시 '저장 없음'으로 단정하지 않음. no-overwrite/owner 검사 및3-5 복구로 확인|

## 확인 수준과 내구성 한계

|증거/보장|뜻하는 것|보장하지 않는 것|
|---|---|---|
|불변 후보/bytes 검증|도메인/owner/출처와 직렬화 값의 일관성|디스크 게시/복원 적용 성공|
|T write/flush 요청·close 성공|해당 포트/API가 보고한 기록 단계 통과|전원 장애 후 저장장치/디렉터리 metadata까지 영구 보존|
|atomic move/replace|포트가 명시한 이름 교체의 관찰 원자성/직전 정상본 보존 조건|C/B/T 전체의 완전한 디스크 거래, 외부 비협조 작성자 CAS|
|C/B 전체 재읽기 확인|새 현재본과 이전 정상본의 실제 관측 값/원본 대응|OS cache를 넘은 물리 내구·다음 기동의 무조건 최신본 채택|
|WriteConfirmed|위 절차와 포트가 보장한 확인 수준의 해당 저장 성공|게임 상태 최신성·강제 종료 최대 손실0·Offline exactly-once/보상 commit|

Flush/fsync·directory sync 등 실제 플랫폼 capability/순서/영속 세대는 Phase2 포트와5-2에서 결합하며 미지원 호출을 성공으로 숨기지 않는다. Phase3는 Android 종료/중단점 및 가능한 물리 보장 범위를 검증한다. 사용자30초는 요청 주기이므로 느린 IO/예산 실패·오류/앱 종료에서는 마지막 확인된 정상 저장 이후 진행이 더 많이 남을 수 있다. 이번 단계에서30초를 최대 손실 상한이라고 약속하거나 새 수명 timeout을 선택하지 않는다.

## 쓰기·정상본·중단 기대 사례

설계 기대값이며 실제 파일 생성/교체·장애 주입/제품 테스트 실행이 아니다.

|사례|기대 결과|
|---|---|
|정상 기존 교체|C=A/B=P→검증된 T=N→원자 게시→재읽기 C=N/B=원본 A 정확 일치일 때만 해당 ticket WriteConfirmed. P의 정상 회전과 Unknown 삭제는 구분|
|정상 최초 생성|복구 확인된 부재/명시 초기 생성/expected-absent에서 no-overwrite T→C, C=N/B 부재 확인. C/B가 새로 나타나면 충돌/복구로 보류|
|T hash만 일치|bytes 지문이 기대와 같아도 DTO/owner·출처/누적 식·pending 검증 실패면 승격0/C/B 유지|
|손상 현재본/유효 B|손상 C를 B로 회전0, 복구 정책3-5로 전달. 유효 B를 먼저 삭제하지 않음|
|현재본 없음·잔여 B/T|NoData/신규 저장으로 가정0, 원본들 보존·3-5 판정|
|게시 직전 외부 변경|C/B 기대 version이 달라지면 덮어쓰기0. 다시 읽은 지문을 자동 expected version으로 사용하지 않음|
|replace 예외/응답 소실|포트가 무변경을 확인하지 못하면 OutcomeUnknown, 다음30초에도 단순 새 writer0. 복구 전 정리/자동 rollback0|
|정상 교체 후 backup 불일치|C=N은 확인돼도 B≠A/확인 불가면 전체 정상본 보존 확인 실패. 성공/무변경 중 하나로 축약하지 않음|
|미지원 atomic/backup capability|copy/delete fallback0·제품 성공 경로0. 원본 유지와 미지원 진단, 플랫폼 포트 검증 전 완료 주장0|
|callback/자기 T 정리 실패|확인된 파일 결과와 별도 실패를 유지, 재화/receipt/게임 게시 원복0·동일 파일 작업 즉시 재생0|

# 읽기·파일 조합별 복구본 채택

Step3-5의 설계다. 이 절은 기존 C/B/T 역할·전체 후보 검증/입장/결과 계약을 결합한다. 현재 ConfigurationFileStore.Read의 단일 구성 파일 NotFound/읽기 결과는 **진행 저장의 NoData/복구 판정이 아니다**. 진행 포트의 후보 파일 관측/원본 보존·복구 채택/수리 API는 Phase2 구현이며 이번에 실제 파일 읽기/이동/복구를 수행하지 않는다.

## 관측과 분류

1. 명시 owner/실제 LocalSave·같은 키의 lane/입장을 확인한다. 활성 작성/결과 불명·협조 lease 상태가 풀리지 않았으면 복구와 새 쓰기를 겹쳐 시작하지 않는다. worker 취소 요청/lock 표식 부재만으로 다른 작성자가 없다고 단정하지 않는다.
2. C/B와 해당 owner의 T/이전 중단 증거를 함께 조사하고 각 존재/읽기 결과·원본 bytes/version·검사 경로를 고정한다. 필요한 전체 파일/개수/byte 예산은6에서 정하며 초과/디렉터리 열거 실패를 파일 없음으로 바꾸지 않는다. 한 파일만 File.Exists=false인 것으로 슬롯 전체 부재를 확정하지 않는다.
3. 각 bytes를 자기 원래 schema/출처에서 검증하고, 대상 T 정의와의 호환/실행 허용은 별도로2-5~2-6/R1~R5에 연결한다. 정상본이라는 이름이나 해시만으로 도메인/시간·receipt·소유를 승인하지 않는다. 원본을 새 codec으로 다시 serialize해 '깨끗한 파일'로 바꾸지 않는다.
4. 후보 선택 직전에 파일 집합/기대 version·입장/owner와 기존 대상 holder가 안정적인지 다시 확인한다. 관측 중 파일 추가/변경·수명/대상 변경이면 결과를 보류하고 명시 재평가한다. mtime/파일 이름 정렬·잔액/구매 수량·gameplayRevision 크기로 더 최근이라고 추정하지 않는다.
5. 아래 행렬로 읽기 후보/복구 후보/NoData/보류를 정한다. 읽기 후보의 준비, 실제 root 복원 적용, 원본 파일 수리는 별도 결과다. 전체 적용은 Step3-2의 명시 입장·새 실행/R5 가드를 거쳐야 한다.

|파일 관측 상태|분류 기준|후보/보존|
|---|---|---|
|확인된 부재|포트가 실제 부재를 확인했고 검사 자체가 실패하지 않음|그 파일만 Absent. NoData는 전체 집합 조건 별도|
|전체 유효/대상 호환|원래 bytes/소유·버전/출처·상태/사실/시간/capture와 대상 호환 통과|해당 역할의 후보 가능. 아직 복원 적용/새 파일 성공 아님|
|확인된 손상/부분 쓰기|확인 가능한 형식/encoding·필수 구조·수치/도메인 불변 조건의 실패 또는 검증된 중단 증거|원본 bytes 보존. B 등 대안 검사는 가능하지만0/새 게임으로 대체하지 않음|
|미지원/Unknown·출처/호환 불명|지원하지 않는 schema/확장·원래 해석 원본 부재/필수 provenance 누락·서로 다른 의미/버전|손상으로 낮춰 자동 rollback하지 않고 격리·검토 대기. 형식손상과 구분할 수 없으면 이 보류 쪽으로 판정|
|다른 owner/종류|확인된 game/slot 불일치·잘못된 ID 종류|적용/덮어쓰기 금지, 원래 bytes 유지. 같은 디렉터리의 B로 소유 실패 우회 금지|
|읽기/열거/권한·포트 실패|파일 내용/존재의 검사 결과를 확보하지 못함|Unavailable/Failed/Deferred. Corrupt/Absent/NoData로 추정하지 않음|
|활성/변경 중 또는 세대 관계 모순|lane/파일 version 변경·서로 다른 origin·게시/정상본 관계를 검증하지 못함|전체 관측/채택 보류, 현재 파일/라이브 보존. 숫자 정렬/다수결로 해결하지 않음|
|T의 유효 bytes|소유·지원 형식/전체 도메인 검증을 통과해도 게시 여부는 별도|미게시 임시 후보로만 보존. 단독 유효성으로 C/B보다 우선하거나 현재본에 자동 쓰지 않음|

## C/B/T 조합별 후보 행렬

여기서 **유효**는 각 원본·소유/도메인과 대상 호환 검사를 통과하고 필요한 세대/선행 관계를 검증한 상태다. '없음'은 읽기/열거 성공으로 확인된 부재다. T는 같은 owner의 임시 파일 집합이며 여러 개·관계 불명은 별도 행이 우선한다. 모든 행에서 파일/원래 진행은 보존하고, 적용 가능한 부분만 추출/합산하지 않는다. 세대/관계의 기계 표현은5-2/6에서 구현하며 누락을 현재 revision/mtime으로 채우지 않는다.

|C/B/T 상태|읽기·복구본 채택|파일/자동 쓰기·알림|
|---|---|---|
|C 유효 / B 없음 / T 없음|C를 기본 ReadReady 후보|전체 복원/입장 검사 계속. 현재본 이름만으로 이미 적용됐다고 알리지 않음|
|C 유효 / B 유효한 직전 정상본 / T 없음|C 우선, B는 검증된 대안으로 유지|B가 더 큰 잔액/revision이라도 자동 선택하지 않음|
|C/B 유효·동일 bytes / T 없음|동일 값 후보를 중복 지급/복원하지 않고 C 역할로1회 대응|같은 bytes hash가 별도 보상/receipt를 만들지 않음|
|C 유효 / B 유효 또는 없음 / T 유효하지만 게시 불명|C를 기본 후보, T는 미게시 증거로 보존|T를 새 진행으로 합치거나 자동 승격하지 않음. 잔여/게시 관계 해결 전 새 자동 쓰기 보류, 현재본 사용과 파일 정리는 별개|
|C 없음 / B 유효 / T 없음|B를 명시 복구 선택이 가능한 후보로 제시|NoData/새 게임 아님. 정상본 복원이 이전 시점일 수 있음을 알리고 채택 전 자동 초기 쓰기 금지|
|C 확인된 손상 / B 유효 / T 없음|원본 C 진단/bytes와 함께 B 복구 후보 제시|조용한 rollback/손상 C→B 회전0. 명시 복구 입장 후 실제 적용 가능 여부 검증|
|C 없음 또는 확인된 손상 / B 유효 / T 유효·미게시|B의 검증된 정상본 역할을 우선 복구 후보로 두고 T는 보존|더 늦어 보이는 T를 B와 섞거나 대신 자동 채택하지 않음. 중단 관계가 모순이면 아래 보류 행 적용|
|C 없음 / B 없음 / T 없음 / 미해결 증거도 없음|전체 관측/원래 요청 결과가 부재를 확인했을 때만 NoData|자동 NewGame 아님. 명시 새 게임/expected-absent 입장만 허용|
|C/B 없음 / T 유효 단독|전체 적용 보류·미게시 후보 보존|NoData/WriteConfirmed0. 명시 복구 검토가 있어도 소유/원본·게시/세대 근거·전용 복구 계약 없이 자동 승격하지 않음|
|C/B 없음 / T 부분·불량 또는 남은 증거 있음|손상/중단 흔적 결과, 복구본 없음 또는 검토 대기|NoData0, 원본 보존/명시 새 게임 경계로 안내. 잔여 삭제로 virgin 슬롯을 만들지 않음|
|C/B 둘 다 확인된 손상 / T 임의|정상 복구본을 확인하지 못한 실패/보류|T가 유효해도 곧바로 정상본으로 사용하지 않음. 기존 파일과 진단 유지|
|C 미지원/Unknown/출처·호환 불명 / B 유효|전체 적용 보류, B는 진단용 대안으로만 검증|미지원 새 저장을 손상으로 취급해 옛 B로 우회하지 않음. 지원 환경/명시 이전으로 원래 C 판정부터 해결|
|C 다른 owner / B 유효|SaveOwnerMismatch 등 소유 실패/보류|같은 슬롯 경로에 있다는 이유로 C를 덮고 B를 자동 적용하지 않음|
|C 유효 / B가 확인된 손상 또는 단순 불량 잔여 T|C의 전체 후보는 준비 가능하되 backup/잔여 문제를 별도 표시|해당 C가 실제 게시/관계 모순이 아님을 검증해야 함. 정상본 보존/정리 해결 전 자동 쓰기/백업 회전 보류. 불량 B/T 삭제0|
|어느 관련 파일이라도 미지원/다른 owner·관계 불명(위 명시 예외 외)|검토/소유/세대 모순을 해결하기 전 전체 채택 보류|정상으로 보이는 형제만 골라 Unknown 원본을 무시하지 않음. 원본별 관측 근거 보존|
|어느 파일/디렉터리라도 읽기·열거 실패/잠금·활성 작업|Failed/Deferred, 신뢰 가능한 전체 집합 없음|부재/손상/최신성을 추정하지 않고 새 자동 쓰기·복구 적용 보류|
|관측 후 C/B/T 또는 대상/입장 변경|이번 후보/복구 선택은 stale로 보류|읽은 version·선택 근거를 새 대상에 재활용하지 않고 재평가. live/원본 불변|

선행 우선순위는 소유/지원·출처/관계 보류→안정 관측→C의 유효 게시 역할→검증된 B의 명시 복구 후보→T/미해결 증거 보존→전체 부재 NoData다. C가 유효하고 T가 부분 쓰기라는 이유만으로 C를 버리지는 않지만, T가 미래 미지원 payload/다른 owner·게시 관계 모순이면 정상 후보와 다른 보류 조건이다. 이전 작업의 OutcomeUnknown을 해소하려면 그 작업이 관측한 기대 C/B bytes·읽기 version/게시·정상본 관계와 현재 관측이 대응해야 한다. 단순히 C가 유효하다는 사실은 **어느 저장 요청이 성공했는지**의 증거가 아니다. 재시작 후 ticket을 재구성하거나 gameplayRevision/mtime으로 쓰기 성공을 추정하지 않는다.

## 명시 복구 선택·원본 보존·수리 경계

- B 복구를 제시할 때 원래 C의 실패/부재와 후보 B의 출처·유효성, 이전 시점으로 돌아갈 수 있는 한계를 전달한다. 사용자가/상위 명시 흐름이 **검증된 이전 정상본 복원**을 선택한 뒤에만3-2의 교체 입장/R1~R5를 수행한다. 플레이어 확인만으로 Unknown/다른 owner/미지원·세대 모순을 승인하지 않으며 별도 지원 reader/이전·정산 계약이 필요하다.
- 복구 후보 채택은 우선 메모리 복원 후보/RestoreApplied 결과이며 C를 자동 수정하는 명령이 아니다. B/원래 C/T bytes·파일 version·선택/입장 근거를 보존한다. 백업의 오래된 receipt/UTC·pending을 최신이라고 위장하거나 복구 과정에서 보상/시간을 재생하지 않는다. 파일 세대/receipt 기준이 불명확하면 위 오프라인 정산 중단 후 복구 절(5-6)에 따라 지급을 보류한다.
- 손상 C·잔여 증거가 있는 상태에서의 후속 첫 쓰기는 일반 W0 신규/정상 회전과 다르다. **명시 복구 수리 입장**을 별도로 요구하고, 덮일 원본 C와 관련 증거를 작업 소유 보존 사본/기록으로 확보·재읽기 지문 검증한 뒤에만 C 게시를 검토한다. 보존할 공간/포트/정합성 확인 실패면 수리/새 쓰기 보류다. 복구를 이유로 손상 C를 B로 회전해 유일한 정상본을 잃지 않는다.
- 이 보존 사본을 Q(복구 증거)로 표기한다. Q는 추가 정상본/최신 후보가 아니며 원래 파일 역할·키·bytes/version/관측·수리 ticket에 대응하는 원본 증거다. 실제 배치/이름·metadata/byte·개수 예산은6, 포트는 Phase2에서 정한다. 현재 payload66개 필드/파일 세대/복구 이력을 새로 구현하지 않는다. Q/미해결 증거가 남은 슬롯도 원래부터 비어 있던 슬롯으로 간주하지 않는다. 자동 일괄 삭제/무제한 보관 구현을 하지 않으며 예산 초과/정리 실패는3-6의 보류 사유다.
- 원본/정상본을 확보한 수리에서 선택한 **유효 후보 bytes를 새 작업 T로 복사·전체 검증**할 수 있으나 B/Q를 직접 C로 Move해서 유일한 증거를 소비하지 않는다. C 부재면 expected-absent atomic create, 확인된 손상 C가 존재하면 그 bytes를 Q로 보존하고 **B를 그대로 유지하는** 명시 atomic recovery replacement를 요구한다. 교체 직전 C/B/Q의 기대 version·복구 owner/입장을 재확인하고 게시 후 C=선택 bytes·B/Q 보존을 재검증한다. 이는 검증된 bytes를 임시본에 준비하는 절차이지 현재본으로 직접 copy/truncate/delete하는 fallback이 아니다. 포트가 이 보존/원자 게시 조건을 지원하지 못하면 수리 성공 경로가 없다.
- 수리 중 실패/응답 소실은 기존 OutcomeUnknown 계약으로 돌아가 C/B/T/Q를 보존하고 새로운 자동 쓰기를 보류한다. 수리의 파일 확인과 RestoreApplied/새 게임 성공·Offline 보상은 별도 결과다. 명시 새 게임을 선택해도 실패를 NoData로 바꾸거나 원본을 자동 삭제하지 않는다. 기존 데이터 보존/다른 슬롯 선택·같은 슬롯의 명시 새 게임 교체 입장/파일 예상 version은3-2/3-4와 이 수리 보존 요구를 함께 따른다.

정상 W0/W5의 'C가 검증된 정상본일 때 직전 C→B 회전'은 그대로 유지하며, 위 **복구 수리 분기만** 손상 원본을 Q로 보존하고 B를 유지한다. 복구 후보가 있다고 지원하지 않는 일반 쓰기 포트를 성공 처리하지 않는다. 실제 원본 보존/수리 포트·복구 UI·세대 검증은 미구현이며3-6의 예외·5-2/6의 영속/schema 계약 및 Phase2/3 검증에 연결한다.

## 읽기/복구 정상·경계·오류 기대 사례

독립 설계 기대값이며 실제 진행 파일의 읽기/수리·제품 테스트 실행이 아니다.

|사례|기대 결과|
|---|---|
|전체 정상|C=A/B=P 유효·관계 정상/T 없음이면 C 후보 우선. B가 더 큰 잔액을 가져도 자동 rollback/합산0|
|확인된 부재|C/B/T/미해결 증거 없음이 모두 확인돼야 NoData. 초기 저장은 별도 명시 새 게임 입장 필요|
|C 없음·유효 B|B를 명시 복구 후보로 제시, NoData/초기 지급0. 원본 B를 소비하지 않음|
|C 손상·유효 B|C bytes/진단 유지, 유효 B의 이전 시점 복원을 명시 선택한 뒤 전체 재검증. 정상 B를 손상 C로 덮어쓰기0|
|C 미지원·유효 B|B가 현재 reader에 맞아도 전체 적용 보류. 새 포맷을 손상으로 낮춰 자동 복원0|
|정상 C·미게시 T|C 선택/원본 T 보존, T의 mtime/높은 gameplayRevision으로 승격0. 잔여 처리 전 자동 쓰기 보류|
|유효 T만 존재|ReadReady 최신 저장/NoData로 추정0, 게시/세대 근거와 전용 계약 확보 전 적용·이동0|
|읽기 실패/잠금|존재/정상 여부를 확인할 수 없으므로 부재/Corrupt 추정0. 기존 live/파일 불변|
|서로 다른 owner/세대 모순|정상으로 보이는 형제 파일만 추출해 적용0, 실제 owner/출처/관계 진단으로 보류|
|후보 선택 뒤 변경|C/B version 또는 source holder/입장 변화 시 stale, 직전 선택/expected version으로 덮어쓰기0|
|명시 복구 수리|손상 C→검증된 Q 보존, B 원본 유지, 선택 bytes→새 T 검증→원자 C 게시·재읽기 확인. Q/B 확인 실패면 수리 성공0|
|반복 복구/결과 불명|같은 원본/조건은 같은 판정·부수효과0. 불명 상태에서 보상/receipt 재생·파일 재교체0, 상태 확인 뒤 명시 재평가|

# 예외·강제 종료·Step3 종합

Step3-6의 설계다. 아래 원인/단계·파일 영향 분류는 진행 포트가 **실제 확인한 사실**에 적용할 계약이며 현 제품의 오류 API/OS 동작 실증 결과가 아니다. ConfigurationFileStore의 Windows HRESULT/재시도 목록을 Android/진행 저장의 분류로 가져오지 않는다. 새 고정 timeout·lock 수명·공간 여유율·내부 재시도 횟수는 선택하지 않으며, 사용자30초/단일 lane·의도/정상본 정책과 기존3-3 재평가 규칙을 유지한다.

## 실패 영향의 확인 수준

|관측한 단계/영향|이번 결과|후속/보존|
|---|---|---|
|입장 전 또는 게시 전, C/B/Q 무변경을 확인|NotAdmitted/Deferred 또는 원인이 확정된 Failed|도메인/원본 유지. 발생 원인에 따라 아래 재평가. 예외가 났다는 사실만으로 무변경이라고 표시하지 않음|
|T/이번 증거 준비만 변경, C/B와 기존 증거의 기대 version 유지 확인|Failed와 임시/증거 잔여·작업 소유 별도 기록|자기 소유/중복/복구 불필요가 증명된 잔여만 정리 가능, 정리/예산 문제는 새 쓰기 보류|
|게시/수리 호출이 시작됐거나 C/B/Q 영향 확인 불가|OutcomeUnknown/복구 필요|원본/관측 bytes·T/Q를 유지, 새 자동 쓰기·재교체/rollback 금지.3-5의 안정 관측으로 확인|
|C 새 bytes·B 원래 C/수리 증거와 포트 단계 확인 완료|WriteConfirmed 사실과 후속 정리/lease/알림 오류를 별도 유지|정상 게임/확인된 파일 사실을 원복/재실행하지 않음. 미해결 정리/lease는 다음 작업 입장에 영향을 줄 수 있음|
|과거 불명 작업을 후속 읽기로 재확인|새 확인 ticket/증거로 확인된 사실과 원래 불명 결과를 연결|어느 원작업의 파일인지 대응될 때만 해소. 재시작 후 메모리 ticket을 추정 복원하거나 단순 유효 C로 모든 요청 성공을 선언하지 않음|

## 충돌·잠금·권한/용량·IO 예외 행렬

각 행의 '다음 주기'는 유효 foreground30초 기회이며 기존3-3의 같은-frame/stack 반복 금지·owner/ticket/실지원 재검사를 포함한다. 명시 재시도도 영향을 확인한 뒤 새 입장부터 시작하고 파일/입력/정산 원작업을 무조건 재생하지 않는다.

|원인/실패 지점|결과·남은 파일/진행|재시도/복구·알림|
|---|---|---|
|같은 키의 이미 활성 storage 요청|lane 입장 busy/보류, 추가 저장 의도1개만 유지|확정 완료/확정 취소 뒤 재검사, 두 번째 writer/새 읽기 무제한 큐0. 대기를 성공으로 알리지 않음|
|C/B/Q 또는 디렉터리 집합의 외부 변경|게시 전이면 version 충돌/보류, 게시 영향 불명 이후면 OutcomeUnknown|새 지문을 expected version으로 무음 승인0. 원본/외부 변경을 안정 관측하고 명시 입장/호환 재평가|
|협조 lease 취득 실패/다른 작성자|취득하지 못했으면 T/게시 시작0. 요청은 Deferred/원인별 실패|다음 주기에 lease 가용성을 다시 확인할 수 있으나 실패 중에는 쓰기/강탈0. 지속 차단은 같은 문제 상태로 표시|
|남은 lock 표식/소유 불명|표식 존재/mtime/앱 재시작만으로 stale 판정 금지|플랫폼의 배타 취득·해제/소유 검증을 통해서만 정리. 다른 작성자의 lock 파일 삭제/강제 만료0|
|저장 루트/경로·기기 저장 연결 미확보|정확한 부재/읽기를 확인하지 못한 실패, 다른 임의 경로/슬롯 생성0|포트/정상 루트가 확보된 뒤 명시 재검증. directory 열거 실패/경로 오류를 NoData로 바꾸지 않음|
|권한 거부/읽기 전용|확인된 단계/파일 영향대로 실패 또는 불명, 기존 bytes/live 유지|권한/환경 해결 확인 전 자동 쓰기 보류. 관리자 실행/권한 확대·플랫폼 설정을 무음 수행하지 않음|
|용량/파일·저장 quota 부족|T/Q 부분 준비가 남을 수 있음. 원본 C/B/Q를 공간 확보용으로 자동 삭제하지 않음|공간 확보·보존 가능 여부 재검사 후 명시 재시도. 정상본/Unknown/증거를 지워 새 저장을 강제하지 않음|
|CreateNew T/Q 이름 충돌|기존 파일을 truncate/재사용하지 않고 입장/준비 실패|충돌 파일/소유 확인, 새 요청의 안전한 이름/경계로 재검토. 무제한 nonce 생성 루프0|
|encode/구조·도메인/호환 검증 실패|게시하지 않고 후보/원본을 구분해 보존|유효 입력/출처·명시 이전 해결 전 반복 저장0. 현재 정책값/0으로 수리하지 않음|
|T write/flush/close 실패, 게시 전|기대 C/B가 그대로임을 확인한 경우에만 무변경 실패, 부분 T/원인 보존|확인된 일시 원인만 다음 정상 주기 재평가. close/flush 오류를 삼키고 W3/W5 진행0|
|T 재읽기/hash/전체 검산 실패|T 승격0. 기대 원본 무변경 확인과 잔여를 따로 기록|지원 codec/원본·검증 문제 해결 후 새 캡처/입장. 단순 hash 일치로 무시0|
|Q 원본 보존/재읽기/예산 실패|수리 시작 전이면 원래 C/B 유지, 보존 불명은 별도 기록|원본 보존이 충족되기 전 수리/기존 파일 폐기0. Q 예산/배치는6, 초과는 해결 필요 상태|
|atomic/backup/수리 보존 capability 미지원|해당 포트를 정상 성공 경로로 사용하지 않음|원본 유지·미지원 표시. copy→현재본 delete/truncate fallback·다른 포트 자동 승격0|
|W5 move/replace·수리 게시 중 예외/응답 소실|원본 무변경이 확인되지 않으면 OutcomeUnknown|C/B/T/Q 검사 전 새 주기 writer/자동 rollback0. 알 수 없는 IO 예외를 모두 일시 실패로 표시하지 않음|
|W6 C 새 값 불일치·B/Q 대응 확인 실패|확인된 새 C/남은 파일과 보존 계약 불명/실패를 함께 기록|전체 쓰기 성공0,3-5 복구 확인. backup을 현재본으로 덮어 '정상 상태'를 무음 만들지 않음|
|lease 해제/핸들 close·자기 잔여 정리 실패|이미 확인된 파일 결과와 housekeeping 오류는 분리. lease 상태/잔여 불명이면 다음 입장 보류|해제됐다고 가정해 별도 lane/worker 시작0. 소유 핸들의 안전한 해제/확인 후 재검토, 정리 실패 알림 중복 억제|
|취소/Dispose/owner·세션 변경|시작 전 취소와 이미 시작한 IO를 구분. live/새 owner에 옛 결과 적용0|취소 요청 자체로 C/B 무변경·lane 유휴를 선언0. 원래 ticket 작업의 결과 확인/정리와 새 입장을 분리|
|callback 소실/중복·알림 예외|확인된 파일/메모리 사실과 호출자 확인 수준·NotificationErrors를 분리|중복 적용/지급/파일 재교체0. 현재 lane을 다른 ticket callback으로 해제0, 필요한 상태 조회/회복만 수행|
|읽기/복구의 손상·미지원/Unknown·다른 owner|3-5의 구분/보류·NoData 금지·원본 유지|3-3/3-5가 허용한 원인 해결·명시 복구/새 게임 입장만 가능. 불량/낮은 버전으로 호환 우회0|

이 행렬은 실패 단계와 확인된 파일 효과를 우선한다. 예를 들어 IOException/같은 HRESULT라도 T 준비 전 실패와 교체 호출 후 실패는 다르다. 플랫폼 포트는 작업/단계·원인 범주/확인된 무변경 여부·실제 관측 version/미확인 영향을 값으로 제공해야 하며, 정확한 플랫폼 매핑/지원 오류 코드·예산/fixture는6~9/Phase2에서 검증한다. 특정 OS의 sharing violation이라도 현재 원본/입장이 바뀌면 옛 작업을 재시도하지 않는다. 진행 포트에는 임의 내부 sleep/다회 retry를 넣지 않고, 명시된 단일 작업 결과를 돌려 Application의30초/명시 재평가와 조정한다. 향후 플랫폼별 내부 재시도가 꼭 필요하면 범위/무변경 증거·제한·예산을 별도 명시/검증한 뒤 도입한다.

## 복구 증거·정리·동시 작성의 보존 경계

- 같은 키는 세션 교체 후에도 기존 lane/작업을 추적한다. 협조 프로세스 간 작성은 포트의 배타 lease로 막고 version을 준비 전/게시 직전 재검사한다. 이 검사는 비협조 외부 변경을 완전히 배제하는 OS compare-and-swap이 아니다. ABA/검사 직후 외부 변경·링크/경로/기기 특성 등 실제 포트 한계는 Phase2/3에서 명시하며 성공/원자성 근거를 확대하지 않는다.
- 취득한 lease의 소유 핸들만 해제하고, 앱 재시작·오래된 timestamp·정상본 존재를 이유로 다른 lock을 삭제하지 않는다. 표식 정리는 배타 취득/소유·원래 bytes 영향 없음과 플랫폼 의미를 확인한 작업만 가능하다. lease 정리에 실패하면 그 사실을 보존하고 같은 키의 다음 작업을 보류한다. 정상 파일 결과를 정리 성공으로 위조하거나 반대로 지우지 않는다.
- 부분/불량 T 또는 B가 있고 C는 독립적으로 유효하면3-5가 허용하는 C 후보와 유지보수 차단을 분리한다. 자동 주기 저장이 문제 파일을 덮거나 버리지 않는다. 명시 수리/정리 입장에서 원래 역할·bytes/version을 검증한 Q로 보존하고 대상의 기대 version/소유·비활성 상태를 재확인해야 한다. **확인된 불량 B를 Q로 보존하고 그 역할을 명시적으로 비운 뒤** 검증된 C에서 정상 B 회전을 다시 시작할 수 있다. 이 부재는 정리 결과이지 원래 빈 슬롯/NoData가 아니다. Unknown/미지원/다른 owner·관계 불명은 확인된 불량으로 낮춰 정리하지 않는다.
- 현재 작업의 중복/불필요 T임을 증명하고 C/B/복구 증거가 안전한 경우에는 소유 T 정리가 가능하다. 재시작 잔여/단독 유효 T·Q·게시 불명 파일은 '파일이 많다'는 이유로 제거하지 않는다. 증거 사본 확보/재읽기 검증 전 원본을 Move/Delete해서 보존을 대신하지 않는다. 자동 일괄 삭제/정상본 감소·무제한 임시/증거 생성은 금지하며,6의 저장 예산에 들어오지 않으면 추가 쓰기/수리 보류다.
- 원본 보존 사본과 기존 파일의 retire/교체도 정상 파일 게시와 같이 owner/ticket·기대 version·명시 목적·확인 수준을 기록하고 도중 결과 불명은 재관측으로 넘긴다. 완전한 Q/C/B 다중 파일 거래를 가정하지 않는다. 실제 원본 보존·정리 포트/capability 및 전원 장애 중단점은 Phase2/3, 영속 세대/증거 관계는5-2/6의 계약을 충족해야 한다.

## 종료/강제 종료의 결과와 손실 가능 범위

마지막 확인된 C=A와 직전 정상본 B=P, 새 봉인 후보 N을 가정한다. 저장 '새 회차'는 여기서 다음 파일 게시 시도를 뜻하고 게임 생산 회차·gameplayRevision·receipt 순서와 다르다. 영속 파일/정산 세대의 실제 표현은5-2/6으로 넘기며 이번에 새 번호를 부여하지 않는다.

|종료/중단 상태|확인 가능한 보장/복구 후보|손실/성공의 한계|
|---|---|---|
|자동 주기 전/요청 미수신·종료 callback 없음|확인된 C=A/B=P만 기존 후보|A 이후 입력·생산·관측/pending은 파일에 없을 수 있음.30초 요청이 최대 손실30초를 보장하지 않음|
|N 수락/봉인 또는 T 준비 중 종료|기존 원본과 부분/검증 여부별 T 관측으로3-5 판정|Captured/flush/T 존재만으로 N 저장 성공/자동 승격0|
|T=N 검증 후·게시 전 종료|C=A/B=P 및 미게시 T의 증거 보존|새 회차 N은 아직 완료본 아님, 최신 시각/큰 revision으로 채택0|
|게시 중/후 확인 전 프로세스 종료|C/B/T/Q를 재관측·owner/출처/세대·관계 검증|N 또는 A가 남았다고 단정0. 유효 C만으로 소실된 ticket/정산 성공을 복원하지 않음|
|C=N/B=A 검증 후·callback 전에 종료|확인된 파일 사실과 호출자 미수신은 다름, 다음 실행은 다시3-5 검증|callback 없었다고 N을 재쓰기/보상을 재생하지 않음. 재시작의 복원/내구 확인은 별도|
|마지막 현재본이 손상되어 B=P를 명시 복구|원본 보존·유효 P·전체 복원 가드 후 이전 시점으로 복귀 가능|P→A 및 A 이후 진행이 복구 결과에 없을 수 있음. backup 복구를 무손실/최신 저장이라고 알리지 않음|
|C/B 모두 불가·원본 미지원/관계 불명|기존 bytes/증거와 진단 유지·보류|자동 빈 데이터/초기 지급/삭제0. 정상 복구본을 보장하지 않음|
|OS/기기 전원·저장장치 장애|포트가 확인한 flush/원자 범위만 근거, 가능하면 재시작 원본 검사|디렉터리/하드웨어 지속성·multi-file 거래·모든 기기 성공은 미검증. 프로세스 강제 종료 실증을 전원 차단 실증으로 확대하지 않음|

Quit/Suspend 요청은 best-effort 경계이며 완료 대기/flush를 항상 실행할 수 있다는 보장이 없다. 종료에서 새 무제한 대기/재시도·busy loop를 만들지 않고, 실제 lifecycle/플랫폼이 허용한 입장/불변 후보/포트 결과만 처리한다. 닫힌 세션/다른 owner에는 늦은 결과/알림을 적용하지 않는다. 저장/복구 오류로 기존 live의 정상 생산/구매·관측을 원복하지 않는다. Offline 원장과 보상/receipt의 중복·손실 방지는 파일 역할만으로 해결되지 않으며5-2의 영속 정산/commit과 Phase3 실증이 필요하다.

## Step3 전체 대조와 후속 인계

|완료 단위|예외와 연결한 결론|남은 책임|
|---|---|---|
|3-1 트리거/30초·예산|foreground 단조 주기·중복 수명 생략/최대1건 도래 유지. 오류/종료 때문에 요청/성공을 보장하지 않음|새 scheduler/수명 조립은 Phase2, UTC/영속 정산5|
|3-2 캡처/입장·lane|단일 활성 IO/대기 의도·불변 봉인·새 게임/복원 입장 및 stale 결과 가드 유지. 게시 전 version 검사와 봉인 후 live 전진을 혼동하지 않음|실제 포트/조정자 Phase2, 기계 예산6|
|3-3 결과/재시도/알림|실패 영향/결과 불명/확인 성공·housekeeping/알림 분리. 무변경 일시 원인만 다음30초 재평가, 조치/Unknown은 해결 전 보류|기계 상태/진단/fixture6~9, 실제 UI/포트 Phase2|
|3-4 파일 쓰기/정상본|C/B/T·W0~W7·같은 키/디렉터리 원자 게시/원본 B 확인 유지. 포트 미지원·불명은 실패/보류, 비원자 fallback 없음|영속 파일/receipt 세대·directory sync capability5-2/Phase2, 물리 실증 Phase3|
|3-5 읽기/복구·증거|부재/손상/미지원/owner/IO 실패 구분·C/B/T17조합과 명시 Q 보존/수리 유지. 잘못된 backup/잔여 정리는 원본 보존 뒤 별도 입장|Q/세대/예산5-2/6, 복구 포트/UI Phase2|
|3-6 예외/종합|충돌/lease·권한/용량/준비/게시/확인/정리·종료별 결과/재평가/보존·손실 한계가 기존 표에 연결됨. 새 횟수/timeout/정책값 없음|4의 Offline 활성/배율·상한/구간 기여,5 UTC/durable,6~9 기계 계약/검증,Phase2/3 구현/실증|

## 예외·보장 종합 기대 사례

독립 설계 기대값이며 실제 포트/기기 장애 주입·제품 테스트 실행이 아니다.

|사례|기대 결과|
|---|---|
|두 세션이 같은 key에 저장 요청|같은 lane/lease로 직렬 입장, 활성 writer2개0. 옛 callback으로 새 요청 완료/해제0|
|게시 직전 외부 bytes 변경|기대 version 불일치로 게시0, 자동 expected 갱신0. 게시 후 영향 불명이라면 OutcomeUnknown으로 보존|
|오래된 lock 표식|mtime/재시작만으로 강탈/삭제0. 배타 취득·소유 확인 없으면 보류, 반복 모달0|
|공간 부족과 유효 정상본|C/B/Q 자동 삭제0, T/Q 준비 실패/부분 증거 유지. 공간/보존 해결 전 추가 writer0|
|권한/읽기 실패|NoData/새 게임0. 실제 실패 단계/확인 수준에 맞춰 처리, 다른 경로 fallback0|
|T flush/검증 실패|게시 전 중단·원본 유지 확인, 부분 T를 정상본으로 승격0. 즉시 동일 stack 재시도0|
|replace 오류 분류 불명|일시 실패로 일괄 처리0, C/B/T/Q 확인 전 자동 쓰기/rollback0|
|확인된 저장 후 알림/정리 오류|원래 WriteConfirmed 사실 유지·별도 오류/다음 입장 보류 여부 기록. 게임/파일 원작업 재실행0|
|불량 B·정상 C의 명시 정리|원래 B→검증된 Q 확보·기대 version/입장 확인 뒤 역할 비움/정리 가능, 이를 NoData로 보고0. Q 확보 실패면 B 삭제0|
|Quit 미수신·150초 지연|종료 성공/최대 손실30초 주장0. 다음 유효 주기에도 도래1건만, 생산/시간 경과를 절삭하지 않음|
|backup P 복구|원래 C 증거 유지·전체 검증/명시 입장, P보다 뒤의 진행이 없을 수 있음을 알림. 과거 receipt/보상 재생0|
|같은 입력/증거 반복 판정|결과/보류 사유 일관·원본/정상 live 유지. 해결 안 된 증거를 삭제해 성공을 만들지 않음|

# 구현과 실증 범위

Step2~6의 저장·복원·오프라인 정산 정책과 기계 프로필·검증 명세를 Step7~9의 호스트 검사기와 순수 reader·validator에 연결했다. 진행 저장·이전·오프라인 정산 서비스는 Phase2, 종료·복귀와 기기 내구성 실증은 Phase3의 범위다.

# 관련 문서

- [Project 문서](README.md)
- [LocalSave](../03_Features/LocalSave.md)
- [SaveData](../02_Systems/SaveData.md)
- [GameSession](../02_Systems/GameSession.md)
- [GameConfiguration](../02_Systems/GameConfiguration.md)
- [Roadmap03](../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_03.md)
- [실행 계획/검증 근거](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase01/20261209_01_Roadmap03Phase01Plan.md)
