# 작업 정보

## 작업명

Roadmap 01 · Phase 2 · Step 1 선행 조사와 기능 구성 정책 결정

## 작업 일자

20261127

## 작업 담당자

Codex — 정적 조사·정책 결정·정의 문서/상태 갱신·검증. 이번 Step에는 사용자 수동 실행이 필요하지 않다.

## 상태

완료 — 1-1~1-6의 조사·정책·검증 기준을 작성하고 정적으로 대조했다. 실제 판정기·새 NUnit·EditorWindow 구현/실행 완료를 뜻하지 않는다. Phase 2 전체는 진행 중이며 다음 작업은 Step 2이다.

# 작업 목적

기능 구성 구현자가 기본값·누락 값·적용 시점·실제 지원·호환 의미를 추정하지 않도록 선행 상태와 계약을 확정한다. 작업 범위는 [실행 계획](20261127_02_Roadmap01Phase02Plan.md)의 Step 1이다.

# 작업 대상

FeatureConfiguration·GameConfiguration·FeatureAvailability·GameSession·Architecture·식별자 정책, Phase 1 완료 증거, 기존 소스/asmdef/기능 ID, 단계별 상태 문서와 정적 검증 도구.

# 작업 전 상태

Phase 1은 완료했고 Step 1~10은 대기였다. 기본값·작성 형식·라이브 적용·변경 호환은 미정이었다. 추적 변경은 없고 기존 미추적 `기록.txt`가 있었다. 해당 파일은 읽거나 수정하지 않았다. 요청 범위에 Scene 조사·빌드·Test Runner는 포함하지 않았다.

# 조사 내용

## 선행 증거와 실제 파일

| 대상 | 확인 사실·근거 |
|---|---|
| Phase 1 | [최종 완료 기록](../Phase01/20261127_01_Phase01Completion.md)과 [증거](../Phase01/20261127_01_Phase01Completion.json): 사용자 컴파일·389개 성공, 결함 3종 실패 검출·None 복원·389개 재성공. XML·개별 발견/건너뜀 수 미제공은 그대로 유지 |
| 소스 | C# 18개 전부 [Phase 1 준비 지문](../Phase01/20261126_13_Step08Preparation.json)과 일치. 활성 정책 결함 백업 없음. 이번 작업 전후 제품 파일 59개의 SHA256/개수 일치 |
| 실제 asmdef | Contracts·Core·Application·Infrastructure·Presentation·Editor·Tests.EditMode 7개. Contracts 무참조, Core→Contracts, Application→Contracts/Core, Infrastructure→Contracts, Presentation→Contracts/Application. Editor/Tests는 Editor 전용이며 Bootstrap 미존재 |
| 실제 기능 | 정확 수치·시간·ID 정책과 저장 숫자/표시·불변 시간 후보만 존재. FeatureAvailability·GameConfiguration·ConditionEvaluation·전체 GameSession·게임 기능 핸들러·제작자 설정 창·실제 지원 등록은 없음 |
| 기능 레지스트리 | 기존 30개 ID와 30개 Feature 문서가 일대일 대응. 28개 선택 기능·2개 기반으로 모두 분류. 기존 ID/프로필 JSON 변경 없음 |
| 의존 관계 | Architecture의 선택 기능 트리 부모 22개·추가 4개·명시화한 조건 기반 4개, 총 30개. 없는 노드/자기/중복 간선/순환 없음. 아래 조사 스크립트는 문서를 검사한 것으로 제품 그래프 검증기 구현이 아님 |
| 항목별 요구 | 탭/자동화 통계, 자동 구매/구매 한도 대상, 개별 업적/보너스/해금, 아이템 효과를 전체 기능 의존성과 구분. 제품 항목 데이터/serializer는 아직 없음 |
| 기존 문제 | Renderer2D GUID 6건은 [발견 목록](../../../../../Tools/Validation/KnownFindings.json)에 후속 책임을 유지. 이번에 해결한 것으로 표시하지 않음 |

현재 소스 목록·ID 대응은 [시작 기준 스냅샷](20261127_03_Step01Baseline.json), 문서 관계와 제품 지문 대조는 [조사 결과](20261127_03_Step01Audit.json)를 따른다. 테스트 대역이나 정책 코드만으로 실제 지원 목록을 채우지 않았다.

# 작업 내용

## 세분화한 Step과 상태

| Step | 수행 내용 | 완료 근거 |
|---|---|---|
| 1-1 | Phase 1 증거·현재 소스/asmdef·사용자 변경 대조 | 18개 소스 지문·7개 참조·기존 변경 보존 |
| 1-2 | 선택 기능/필수 기반/Theme 분류와 의존성 대조 | 기존 30개 대응·28/2 분류·문서 그래프 30개 관계 |
| 1-3 | 기본값·누락 값·원본/버전 계약 결정 | FeatureConfiguration·GameConfiguration 갱신 |
| 1-4 | 초기화 적용·라이브 거부·변경/진행 보존 결정 | GameConfiguration·GameSession·식별자 정책 갱신 |
| 1-5 | 실제 지원·결과/진단·revision·검사 한계와 테스트 기대 결과 결정 | FeatureAvailability·아래 검증 대응표 |
| 1-6 | 정적 검사·회귀 영향 분석·기록/현재 상태 대조 | 조사/통합 결과 JSON·상태 문서 갱신 |

모든 세부 Step을 완료했다. 원래 계획의 1-1~1-4를 포함하며, 검사/인수인계 작업을 1-5·1-6으로 분리했다.

## 결정표와 원본 문서

이 표는 결정 이유/위치의 색인이다. 실제 규칙의 원본은 연결된 정의 문서이다.

| 결정 항목 | 채택 내용·이유 | 원본 |
|---|---|---|
| 선택/기반 | FeatureConfiguration·Conditions On 고정, 28개 선택 기능; 기반도 실제 미구현과 구분 | [기능 규칙](../../../../03_Features/FeatureConfiguration.md) |
| Theme | Phase 2 체크박스/새 featureId 제외, Phase 3 표현 선택/Off 정책으로 인수인계 | [Architecture](../../../../00_Project/ARCHITECTURE.md) |
| 기본값/누락 | 새 선택은 Off; sparse v1 허용, 미설정/명시적 Off 출처와 원본을 보존. 빈 배열과 필드 누락을 구분하여 기존 최소 ID 계약 유지 | [기능 규칙](../../../../03_Features/FeatureConfiguration.md) |
| 작성 형식 | 기존 definitionSchema 1의 UTF-8 JSON; 로더가 엄격 파싱 후 순수 값으로 변환. SO 이중 원본을 피하고 기존 필드/ID/schema 유지 | [구성 원본](../../../../02_Systems/GameConfiguration.md) |
| 저장 | 제작자 원본만 명시적 검증/임시 쓰기/재검증/원자 교체; 오류/외부 변경 시 원본 보존. 진행 저장과 분리 | [구성 원본](../../../../02_Systems/GameConfiguration.md) |
| 적용 | 세션 초기화만 허용; 실행/중단/종료 중 거부. 미구현 게임/시간/효과 전환을 라이브 지원으로 오인하지 않도록 제한 | [기능 규칙](../../../../03_Features/FeatureConfiguration.md), [GameSession](../../../../02_Systems/GameSession.md) |
| 변경 호환 | 동작 revision 증가·그래프/지원/정책 변화 시 기존 진행은 호환 검토. 새 진행 없음이 확인된 세션만 신규 초기화. 실패 시 부분 게시/삭제 금지 | [구성 후보](../../../../02_Systems/GameConfiguration.md), [ID 계약](../../../../00_Project/IDENTIFIER_POLICY.md) |
| 시간/진행 보존 | 차단 중 실행/정산 금지, 구간·나머지·기록은 보존. 재활성화 소급 기여와 실제 이전은 Roadmap 03에서 확정 전까지 보류 | [기능 규칙](../../../../03_Features/FeatureConfiguration.md) |
| 실제 지원 | 실제 핸들러/필수 서비스/실행 허용 검사 연결의 명시 등록만 인정; 부분 구현/대역/정책 파일은 지원 아님 | [지원 계약](../../../../02_Systems/FeatureAvailability.md) |
| 결과/진단 | 요청값/출처·지원·실제 상태 분리, Off/미구현 동시 원인·모든 경로·Ordinal 결정성. 오류와 정상적 차단 분리 | [진단 계약](../../../../02_Systems/FeatureAvailability.md) |
| revision/한계 | 구성·그래프·지원·정책·평가 revision/소유 문맥 분리. 256노드/2048간선/4096항목/항목당256요구/총100000경로 토큰 보호 한계; 초과는 전체 평가 실패 | [진단/한계](../../../../02_Systems/FeatureAvailability.md), [구성 후보](../../../../02_Systems/GameConfiguration.md) |

## 후속 Unit Test 준비: 입력과 독립 기대 결과

아래는 작성/실행 전의 검증 기준이다. 실제 지원이 필요한 정상 시나리오는 격리한 지원 대역을 사용한다. 제품 지원 목록과 혼합하지 않는다.

| 계약·후속 Step | 정상/경계/오류·보존 입력 | 고정 기대 결과 |
|---|---|---|
| 기본/누락 · 2 | 빈 featureFlags, 명시적 선택 Off/On, 기반 누락/On/Off | 선택 기본 Off·기반 기본 On; 출처 Default/Explicit 구분; 기반 Off 오류. 요청 필드 누락/null/문자열은 오류 |
| 기존/새 ID · 2 | sparse v1에 기존 명시값; 레지스트리에 새 선택 기능 추가 | 기존 명시값 유지·새 항목 기본 Off, 실제 적용은 policy revision/호환 검사. 미등록 ID를 삭제해 성공시키지 않음 |
| 원본/파서 · 2·6 | 최소/전체 v1, 필수 배열 누락·중복 JSON 키·타입/버전/알 수 없는 속성·공백/대문자/중복 ID | 정상 v1만 값으로 변환, 오류 위치/코드 반환; 원본 불변. 기존 IdentifierPolicy 단위 검증과 상위 기능 검증을 구분 |
| 작성 왕복 · 6·7 | 누락/명시 Off/명시 On 혼합 후 저장·재열기 | 원본 항목 유무·값·ID/참조 보존, 자동 기본값 채움/하위 체크 삭제 없음 |
| 파일 실패 · 6·7 | 읽기 실패·구문 오류·임시 쓰기/교체 실패·외부 변경 | 편집 요청값·이전 파일·적용 후보 유지, 오류 반환. 실제 파일 포트/임시 디렉터리 검증으로 문자열 검사 대체 금지 |
| 지원 · 2·4 | 등록 기능 On인데 제품 지원 없음, 미등록 지원 ID/중복/누락 지원 목록 | 전자는 유효 구성+미구현 차단, 후자는 구성 오류; 가짜 실행 성공 없음 |
| 필수 기반 · 3·4 | Conditions 미구현, 업적/보너스/해금/조건부 확률 보너스 On; 독립 Resource 지원 | 해당 소비 기능은 Conditions 미구현 원인; Resource는 조건 기반 때문에 차단되지 않음 |
| 구조 · 3 | 빈/단일/독립·긴 체인·다이아몬드·복수 요구, Off/미연결 부분에 자기/순환/없는 참조/중복/잘못된 요구 종류 | 정상만 평가기로 전달; 오류는 대상/필드/경로 반환, Off라도 전체 검사; 입력 순서 독립 |
| 상위/추가 차단 · 4 | Resource Off, AutomaticProduction/OfflineProduction On, LocalSave Off | OfflineProduction On 유지; Resource와 LocalSave 원인 경로 모두 보존; 중간 On을 Off로 표시하지 않음 |
| 복원/자체 Off · 4 | 부모 Off→On, 하위 자체 Off·On 혼합 | 하위 선택 유지, 자체 Off는 계속 차단; 상위 복원 후에도 미구현/다른 요구 원인은 남음 |
| 복수 원인/경로 · 4 | 같은 조상이 두 경로에 존재, 자체 Off+미구현, 입력 순서/문화권 변경 | 원인 종류별 한 번·관련 경로 모두 반환, 결정적 순서, 독립 고정 진리표와 일치 |
| 한계 · 3·4·5 | 각 입력 한계와 한계+1, 긴 경로/다수 경로로 토큰 한계 초과 | 한계 이내 정상 입력 수용; 초과는 명시 실패/이전 결과 유지. 일부 경로 잘림을 성공으로 반환하지 않음 |
| 항목 · 5 | TapResource Off·통계 활성; 아이템 효과 Off·보유 수량 있음; 업적 Off·독립 보너스 On | 해당 영역/아이템만 차단, 독립 통계/보너스 보존·아이템 소비 0, 기능 전체 결과에 전파하지 않음 |
| 항목 오류 · 5 | 없는 소유/요구 기능·중복 키·중복 요구·조건/효과 복수 참조 | 참조 오류 진단; 정상 복수 요구는 모두 충족해야 사용 가능, 실제 조건 미달/재화 부족/한도는 판정하지 않음 |
| 적용 수명 · 6 | 초기화/실행/중단/종료에서 Apply, 편집·다음 실행 파일 저장 | 초기화에서만 적용, 나머지는 LiveConfigurationChangeNotSupported; 편집/저장은 현재 루트를 변경하지 않음 |
| revision · 6 | 같거나 오래된 번호의 다른 정의, 이전 평가 문맥 재사용, 최댓값 다음 증가 | 충돌/낡은 결과/고갈 거부, 부분 게시 없음; 새 문맥의 같은 숫자도 이전 평가와 동일하지 않음 |
| 실행 허용 · 6 | Off/의존 차단/미구현/낡은 결과, 정상 대역 | 차단 대역 호출 0·정상 1; 차감/기록/시간 소비 없음. 실제 핸들러는 도입 시 같은 경계 연결 필수 |
| 호환/기존 진행 · 6 | On/Off·지원/의존 변화, 콘텐츠 삭제/rename·지원 버전 불일치·이전 메타데이터 미확인 | CompatibilityReviewRequired 또는 버전/형식 오류로 보류; 원본 요청값/진행/기록/나머지/미처리 시간 유지, 자동 새 게임 없음 |

## 기존 389개 사례와 schema 1 영향

- 기존 88개 수치·89개 시간·204개 ID·8개 추가 보존 사례의 소스·입력 fixture·정책 JSON을 수정하지 않았다. 389개는 기존 사용자 실행 증거이며 이번에 재실행한 수가 아니다.
- IdentifierPolicy는 최소 정의·참조·저장 봉투·rename 검사로 재사용한다. sparse featureFlags 허용과 definitionSchema/saveSchema 1은 유지한다. 기반 Off 거부·알 수 없는 JSON 필드/중복 키 거부·사용 가능 판정은 상위 로더/기능 검증의 추가 책임이다.
- saveSchema 1에 새 revision 필드를 넣지 않았다. 저장 구현 시 graph/support/policy 출처를 검증할 메타데이터·schema/이전을 Roadmap 03에서 먼저 정의해야 한다. 출처가 없는데 같은 revision이라고 추정해 진행을 적용하지 않는다.
- 실제 코드 변경은 Step 2 이후다. 그때 기존 정책 호출의 기대값을 깨지 않는지 회귀를 유지하고 새 기능 테스트는 별도 집계한다. 새 NUnit 실행/창 확인은 Step 9 사용자 증거로 완료한다.

# 영향 범위

Project(Architecture/ID 정책/Memory), Systems(구성/판정/세션 경계), FeatureConfiguration, Roadmap·Tasks의 현재 상태와 이번 Task/조사 증거. 제품 코드·asmdef·에셋·Scene·설정·패키지·기존 결과 JSON은 변경하지 않았다.

# 검증 내용

프로젝트 루트에서 실행한다. 첫 명령은 문서/지문 조사이며 제품 그래프나 NUnit 테스트가 아니다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_03_Step01Audit.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_03_Step01StaticValidation.json
git diff --check
```

Task 필수 13개 섹션·링크·문서 책임/상태·ID/의존 관계·소스 보존과 정적 도구 9종을 검사했다. 문서 변경이므로 새 게임 Unit Test를 만들거나 사용자 실행을 요청하지 않는다. AI의 Unity·빌드·Test Runner·Scene 작업은 없다.

# 검증 결과

- [조사 결과](20261127_03_Step01Audit.json): 종료 코드 0, 30개 기능/28개 선택/2개 기반·30개 관계·순환 없음, 제품 파일 59개 불변·Phase 1 소스 18개 지문 일치.
- 통합 정적 결과는 [전체 JSON](20261127_03_Step01StaticValidation.json)을 따른다. 최종 결과와 범위는 아래 실행 증거 요약에 기록한다.
- 새 정책의 제품 코드/직렬화/UI 동작·새 NUnit은 아직 미구현/미실행이다. 이 Step의 완료 조건은 결정과 검증 기준의 확정이며 실제 실행 성공을 선언하지 않는다.

## 실행 증거 요약

- 통합 명령 종료 코드 1, `KnownFindingsOnly`: 검사 9종, 신규 발견 0·기존 GUID 6. 전체 무오류 통과를 선언하지 않는다.
- C# 정적 구문/타입 분석: 18개 소스·7개 어셈블리, 오류/경고 0. DLL 생성·컴파일러·NUnit 실행 없음.
- 기존 검사기 자체 테스트: 40/40 성공·입력 보존 40, 제품 NUnit 실행 수에 더하지 않는다.
- 문서/링크·규칙·설계·수치/시간/ID 검사에 신규 오류 없음. Task 필수 13개 섹션과 Step 상태·공백도 확인했다.
- 최초 통합 검사에서는 아직 생성되지 않은 결과 JSON을 가리키는 자기 링크 1건을 발견했다. 결과 파일 생성 후 재실행하여 신규 오류 0을 확인했다. 최종 JSON에는 재실행 결과를 보관한다.
- 마지막 변경은 검증 결과 문구/완료 표시뿐이므로 문서·규칙·설계 검사와 공백을 다시 확인하고, 제품/정책/호스트 fixture 검사는 통합 결과를 유지한다.

# 후속 작업

다음은 Step 2 기능/지원/구성 값 계약과 입력 검증이다. 별도 실제 지원 목록을 가짜 값으로 채우지 말고 기반 분류·누락 출처·schema 1 상위 검사·revision을 구현한다. Step 3은 Architecture의 관계를 실제 단일 그래프로 옮기며 이번 문서 조사 JSON을 런타임 레지스트리로 사용하지 않는다.

Step 5의 항목 요구는 별도 타입 입력으로 구현하고 실제 콘텐츠 serializer 연결은 Phase 3 이후다. Step 6은 초기화 적용/라이브 거부·저장 실패 원자성·평가 소유권/보존을 연결한다. 향후 GameSession/실제 생산·구매 핸들러 도입 시 실행 허용 경계 연결을 인수 조건으로 유지한다. Phase 3는 Theme/테마·파생 게임의 실제 선택·표현을, Roadmap 03은 진행 저장/이전·보존 구간의 재활성화 기여를 맡는다.

이번 Step의 수동 작업은 없음. 문서만 바뀌었으므로 컴파일·빌드·Test Runner·Scene 확인이 필요하지 않다. 이후 구현 결과에 대한 사용자 컴파일·전체 EditMode·제작자 창 편집/적용/재열기·필요한 결함 실패/복원 절차는 Step 9에서 대상과 기대 결과를 구체적으로 안내한다.

# 관련 문서

- [AI 진입점](../../../../README.md)
- [Architecture](../../../../00_Project/ARCHITECTURE.md)
- [FeatureConfiguration](../../../../03_Features/FeatureConfiguration.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [FeatureAvailability](../../../../02_Systems/FeatureAvailability.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [일반 Task 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md)
- [정적 도구 안내](../../../../../Tools/Validation/README.md)

# 관련 작업 기록

- [Phase 2 실행 계획](20261127_02_Roadmap01Phase02Plan.md)
- [Phase 1 최종 완료](../Phase01/20261127_01_Phase01Completion.md)
- [Phase 1 인수인계](../Phase01/20261126_14_Step09Phase01Review.md)

# 작성 완료 기준

Step 1의 선행 상태·결정 이유/원본·후속 테스트의 입력/기대 결과·정적 검증·미구현/미실행·후속 책임을 구분했다. 이 완료는 Phase 2 구현/실행 완료가 아니다.
