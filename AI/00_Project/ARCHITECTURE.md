# 프로젝트 구조

Step12의 테마/장식·효과 확장 데이터 계약은 [ThemeSchemaV2](ThemeSchemaV2.md)와 [기계 판독 프로필](THEME_SCHEMA_V2.json)을 따른다. v2 역할·typed 참조/카탈로그·manifest/포트/수명·예산은 확정 설계이며 실제 parser/typed 공급/GUI는 Step13에서 구현하며 사용자 확인 상태는 Task를 따른다. UI 트리/장식 인스턴스·풀은 사전 제작하며 runtime 생성 fallback을 금지한다. Step12 설계 당시에는 어셈블리/제품 코드를 변경하지 않았다. Step13의 EditMode suite는 실제 Editor validator/exporter를 검증하기 위해 Editor 어셈블리 참조를 추가한다.

이 문서는 목표로 하는 프로젝트 구조를 정의한다. 구현 완료 상태를 의미하지 않는다.

- 공통 게임 로직: 테마별 파생 게임에서 재사용하는 클리커 동작을 제공한다.
- 테마: 스킨처럼 교체하는 표현 영역이다.
- 파생 게임 설정: 해당 게임에서 사용할 테마와 기능 구성을 선택한다.

파생 게임은 공통 게임 로직에 테마와 기능 구성을 적용하여 구성한다.

# 시스템 구조

아래는 확정한 논리적 책임 경계이다. 구현 완료 상태나 System별 단일 클래스를 의미하지 않는다. 시스템별 책임·입출력의 원본은 각 System 문서이며, 기능 규칙은 기존 Feature 문서를 따른다.

| System | 독립 책임 | 예정 계층 |
|---|---|---|
| [GameConfiguration](../02_Systems/GameConfiguration.md) | 파생 게임·콘텐츠·밸런스 정의의 검증과 읽기 전용 구성 공급 | Core |
| [FeatureAvailability](../02_Systems/FeatureAvailability.md) | 제작자 체크값과 실제 기능·항목 사용 가능 상태의 분리 | Core |
| [GameSession](../02_Systems/GameSession.md) | 실행 수명·요청 조정·일관된 세션 상태의 게시 | Application |
| [GameState](../02_Systems/GameState.md) | 게임 상태 데이터와 명령별 순수 상태 전이 | Core |
| [ProgressRecords](../02_Systems/ProgressRecords.md) | 조건·집계에 필요한 사실 기록 데이터와 갱신 | Core |
| [ConditionEvaluation](../02_Systems/ConditionEvaluation.md) | 공통 조건의 읽기 전용 판정 | Core |
| [StatisticsQuery](../02_Systems/StatisticsQuery.md) | 통계·목표 안내용 읽기 전용 조회 | Core |
| [SaveData](../02_Systems/SaveData.md) | 세션 스냅샷의 저장 표현 변환·복원 후보 반환 | Infrastructure |
| [PlatformServices](../02_Systems/PlatformServices.md) | 시계·난수·기기 저장·앱 수명 입력의 실제 환경 연결 | Infrastructure |
| [GamePresentation](../02_Systems/GamePresentation.md) | 테마 에셋·입력·플레이 화면·피드백의 표현 | Presentation |

GameState는 거대한 MonoBehaviour나 단일 분기 관리자를 요구하지 않는다. 기능별 순수 전이 핸들러를 책임 내부에 두고 Feature의 독립성을 유지한다. 자동 생산 진행과 자동화 구매 명령은 다른 진입점이며 생산이 구매 핸들러를 호출하지 않는다.

## 참조와 어셈블리 경계

아래 여덟 어셈블리의 asmdef가 있으며, 표는 허용 참조와 namespace 경계를 정의한다. 화살표는 참조하는 쪽에서 참조 대상 쪽으로 향한다. Contracts·Core·Application은 UnityEngine·UnityEditor·테마 에셋·직접 파일/시계 접근에 의존하지 않는 순수 C# 영역이다.

| 예정 어셈블리 | 허용 프로젝트 참조 |
|---|---|
| MorakMorak.Contracts | 없음 |
| MorakMorak.Core | Contracts |
| MorakMorak.Application | Contracts, Core |
| MorakMorak.Infrastructure | Contracts |
| MorakMorak.Presentation | Contracts, Application |
| MorakMorak.Bootstrap | Contracts, Core, Application, Infrastructure, Presentation |
| MorakMorak.Editor | Contracts, Core, Application, Infrastructure, Presentation; Editor 전용 |
| MorakMorak.Tests.EditMode | Contracts, Core, Application, Infrastructure, Presentation, Bootstrap, Editor; 테스트·Editor 전용 |

Contracts에는 값·명령·스냅샷·오류와 외부 포트 인터페이스만 둔다. 기능 구현이나 실제 저장 경로·Unity 객체를 넣지 않는다. Bootstrap은 실제 포트 구현을 조합하는 유일한 조립 지점이며 다른 런타임이 Bootstrap을 역참조하지 않는다.

GameSession이 SaveData·PlatformServices를 사용하는 것은 Contracts의 포트 호출이다. Application이 Infrastructure 구현을 참조하는 것을 뜻하지 않는다. 허용되는 시스템의 논리적 서비스/정의 의존성과 실제 어셈블리 참조는 [설계 맵](ARCHITECTURE_MAP.json)의 별도 그래프로 관리한다. 이미 전달된 값 스냅샷이나 출력 전달은 역방향 호출 간선으로 추가하지 않는다. 이 맵은 설계 검증 자료이며 게임 실행 설정이 아니다.

## 상태 소유권

실행 중 게시된 세션 루트의 소유자는 GameSession 하나이다. 루트에는 구성 revision, 게임 상태, 사실 기록과 상태 revision이 함께 들어간다. GameState와 ProgressRecords는 각 데이터의 의미·불변 조건과 **새 후보를 만드는 전이**를 소유하며 별도의 가변 라이브 상태 저장소를 두지 않는다.

GameSession은 같은 입력 revision의 게임 상태 후보·사실 기록 후보·공통 조건 결과를 조정해 하나의 일관된 루트로 게시한다. 실패하거나 revision이 낡은 후보는 게시하지 않는다. 통계·화면·저장은 게시된 동일 스냅샷을 읽으며 직접 상태를 변경하지 않는다. 수량 차감·보상·업적 처리의 상세 동작은 해당 Feature와 후속 구현 단계에서 정의한다.

# 기능 구조

제공되는 기능은 파생 게임별로 활성화·비활성화를 선택할 수 있어야 한다.

각 기능의 동작 규칙은 Features 영역에서 관리한다. 기능 설정의 체크값, 실제 사용 가능 여부와 비활성화 사유는 [기능 구성](../03_Features/FeatureConfiguration.md)에서 정의한다.

아래는 기능 의존성 트리이다. 들여쓰기는 상위 기능을 사용할 수 있어야 하위 기능도 사용할 수 있다는 의미이다. 최상위 항목들은 서로 독립적이다.

```text
자원 (Resource)
├─ 탭 자원 획득 (TapResource)
│  ├─ 탭당 획득량 강화 구매 (TapUpgrade)
│  ├─ 확률 추가 획득 탭 (CriticalTap)
│  │  ├─ 확률 탭 강화 구매 (CriticalTapUpgrade)
│  │  └─ 조건부 확률 탭 보너스 (CriticalTapBonus)
│  └─ 탭 연속 보너스 (TapCombo)
├─ 자동 생산 (AutomaticProduction)
│  ├─ 자동화 구매 (AutomationPurchase)
│  │  ├─ 일괄 구매 (BulkPurchase)
│  │  └─ 다음 목표 안내 (NextGoal)
│  ├─ 자동 생산량 강화 구매 (ProductionUpgrade)
│  ├─ 자동화 종류별 생산 쿨타임 감소 구매 (AutomationCooldownUpgrade)
│  ├─ 전체 생산량 증폭 보상 (ProductionReward)
│  ├─ 전체 쿨타임 감소 보상 (CooldownReward)
│  ├─ 보유 수량 달성 보너스 (MilestoneBonus)
│  ├─ 기간제 생산 부스트 (ProductionBoost)
│  └─ 오프라인 생산 (OfflineProduction)
├─ 성장 통계 (GrowthStatistics)
├─ 자동 구매 (AutoPurchase)
└─ 환생·영구 성장 (Prestige)

로컬 저장 (LocalSave)
업적 (Achievements)
조건부 해금 (ConditionalUnlock)
구매 한도 설정 (PurchaseLimit)
인벤토리 (Inventory)
├─ 기간제 생산 부스트 아이템 (ProductionBoostItem)
└─ 시간분 재화 즉시 획득 아이템 (InstantResourceItem)
테마 적용 (Theme)
```

일부 기능에는 트리의 부모 외에도 필요한 기능이 있다. 아래 추가 의존성도 모두 충족해야 한다. 따라서 전체 의존 관계는 순환이 없는 그래프로 관리한다.

| 기능 | 추가로 필요한 기능 | 이유 |
|---|---|---|
| [오프라인 생산](../03_Features/OfflineProduction.md) | [로컬 저장](../03_Features/LocalSave.md) | 종료 전 진행 상태와 정산 기준을 다음 실행으로 이어야 함 |
| [환생·영구 성장](../03_Features/Prestige.md) | [로컬 저장](../03_Features/LocalSave.md) | 회차 전환과 영구 성장을 유지해야 함 |
| [기간제 생산 부스트 아이템](../03_Features/ProductionBoostItem.md) | [기간제 생산 부스트](../03_Features/ProductionBoost.md) | 사용 시 부스트 효과를 활성화해야 함 |
| [시간분 재화 즉시 획득 아이템](../03_Features/InstantResourceItem.md) | [자동 생산](../03_Features/AutomaticProduction.md) | 설정 시간분의 생산 재화를 계산해야 함 |

다음 관계는 기능 전체를 차단하지 않고 개별 항목을 판정하는 의존성이다. 필요한 기능이 차단된 항목은 설정 체크값을 바꾸지 않고 해당 항목만 사용 불가로 표시한다.

| 항목 | 추가로 필요한 기능 |
|---|---|
| 탭 통계 영역 | 탭 자원 획득 |
| 자동화별 통계 영역 | 자동 생산 |
| 자동 구매 대상 | 해당 대상의 구매 기능 |
| 개별 업적·조건부 보너스·해금 항목 | 해당 조건이 참조하는 기능과 해당 효과의 대상 기능 |
| 구매 한도 설정의 대상 항목 | 해당 대상의 구매 기능 |

통계 메뉴는 전체·자동화별·탭별 영역으로 구성한다. 자동 생산 Off만으로 전체 통계를 차단하지 않는다. 업적·해금도 특정 조건이나 대상이 차단되었다고 모든 항목을 차단하지 않는다.

자동 생산과 자동화 구매는 별도 기능이다. 자동화 구매가 꺼져도 자동 생산은 사용할 수 있으나, 해당 파생 게임이 초기 지급 등 생산 수단을 제공하는 정책은 별도로 정의해야 한다.

업적과 보유 수량 달성 보너스는 서로 독립적으로 사용할 수 있다. 연계 항목은 같은 조건을 참조하여 둘 다 실제 사용 가능하면 같은 달성으로 함께 처리한다. 업적 Off만으로 보너스를 차단하거나 그 반대로 차단하지 않는다.

조건부 확률 탭 보너스도 업적이나 구매 강화에 의존하지 않는다. 공통 조건 판정은 업적·보너스·해금이 공유하는 기반으로 항상 제공한다. 조건 판정에 필요한 기록 수집은 성장 통계 화면의 On/Off와 분리한다. 상세 규칙은 [공통 조건 판정](../03_Features/Conditions.md)을 따른다.

기능 On/Off는 제공 여부, 조건부 해금은 콘텐츠 접근 상태, 구매 가능 여부는 자원 등 실행 조건이다. 세 상태를 서로 대체하지 않는다.

탭 피드백은 탭 기능의 필수 동작으로 취급하며 별도 Off 항목으로 분리하지 않는다. 테마 적용은 기능 트리의 별도 항목이며 테마 선택 자체가 자원·생산의 상위 의존성이 되지는 않는다.

기능 구성과 의존성 판정은 구성을 해석하기 위한 기반으로 항상 제공한다.

Phase 2에서는 기존 30개 등록 중 FeatureConfiguration·Conditions를 항상 필요한 기반으로, 나머지 28개를 선택 기능으로 분류한다. 기반의 요청 On 고정은 실제 지원을 의미하지 않는다. Theme는 트리에서 표현 영역의 독립성을 나타내며 기능 ID/체크박스에 추가하지 않는다. Theme의 선택·Off·중립 표현 계약은 [GamePresentation](../02_Systems/GamePresentation.md)을 따른다. 기본값·미설정·초기화 적용은 [FeatureConfiguration](../03_Features/FeatureConfiguration.md)을 따른다.

공통 조건을 사용하는 아래 기능은 부모/추가 의존성과 함께 기반 요구(`Foundation`)도 검사한다. 이 관계는 조건 판정 구현을 추가하는 작업이 아니며 Conditions가 미구현이면 해당 소비 기능을 사용 불가로 판정하기 위한 관계이다. 항목별 조건/효과가 참조하는 추가 기능은 위 항목별 규칙으로 검사한다.

| 기능 | 필요한 기반 |
|---|---|
| [업적](../03_Features/Achievements.md) | [공통 조건 판정](../03_Features/Conditions.md) |
| [보유 수량 달성 보너스](../03_Features/MilestoneBonus.md) | [공통 조건 판정](../03_Features/Conditions.md) |
| [조건부 확률 탭 보너스](../03_Features/CriticalTapBonus.md) | [공통 조건 판정](../03_Features/Conditions.md) |
| [조건부 해금](../03_Features/ConditionalUnlock.md) | [공통 조건 판정](../03_Features/Conditions.md) |

FeatureConfiguration은 판정 서비스 자체의 기반이며 모든 기능에 인위적인 부모 간선을 추가하지 않는다. 기반 서비스가 조립되지 않으면 판정 호출 자체를 제공하지 않는다. 독립 기능의 미구현과 서비스 미존재를 가짜 성공 결과로 대체하지 않는다.

기능 의존성의 제품 데이터 원본은 [FeatureDependencies.json](../../Assets/MorakMorak/Configuration/FeatureDependencies.json)이다. graphSchema 1·graphRevision 1의 간선만 저장하고 노드/ID 대응은 기존 식별자 레지스트리에서 가져온다. 위 트리와 표는 요구사항이며 정적 도구가 원본의 모든 부모/추가/기반 간선과 일치하는지 대조한다. C#에 같은 의존성 표를 별도로 하드코딩하지 않는다. 항목별 요구와 System/asmdef 설계 맵은 이 전체 기능 그래프에 합치지 않는다.

구매 한도는 기능 의존성 차단과 별개의 구매 조건이다. 개별 상품·자동화 종류·강화별로 설정하며 수동·일괄·자동 구매가 같은 한도를 따른다. 구매 한도 기능 Off는 대상 구매 기능을 차단하지 않는다.

인벤토리는 아이템 보관을 담당한다. 아이템별 사용은 해당 효과 기능에도 의존하며 효과가 차단되면 해당 아이템만 사용 불가로 표시하고 차단 원인과 보유 수량을 유지한다. 기간제 부스트는 아이템 없이도 활성화 경로를 제공할 수 있으므로 인벤토리를 상위 의존성으로 두지 않는다.

시간분 재화 아이템은 생산 능력을 기준으로 즉시 재화를 지급하는 기능이며 오프라인 생산에 의존하지 않는다. 실제 플레이 시간이나 다른 기능의 타이머를 진행시키는 기능과 구분한다.

# 데이터 구조

테마 표현과 게임 동작 설정을 구분하여 관리한다. 테마 교체를 위해 공통 게임 로직을 수정하지 않아도 되는 구조를 목표로 한다.

## 데이터 분리

- 수치 축약은 표현 경계에서 내부 값으로부터 표시 문자열을 만드는 단방향 변환이다. 게임 로직·조건·저장은 내부 수치 계약을 사용하며 표시 문자열이나 표시용 반올림 값을 입력으로 되돌리지 않는다. 구체 표시 규칙은 [Resource](../03_Features/Resource.md)를 따른다.
- GameDefinitionSnapshot: 파생 게임 식별자, 콘텐츠·밸런스 정의, 구성 revision. 게임 동작을 정의하며 Unity 객체를 포함하지 않는다.
- FeatureSelectionSnapshot: 제작자 체크값·명시/기본 출처와 의존 정의. FeatureStateSnapshot: 구현 지원 여부·실제 상태·차단 원인/경로·평가 revision. 체크값을 판정 결과로 덮어쓰지 않는다. 구성·그래프·지원·정책 revision과 평가 소유 문맥은 [GameConfiguration](../02_Systems/GameConfiguration.md)·[FeatureAvailability](../02_Systems/FeatureAvailability.md)를 따른다.
- ThemeDefinition: 표시 이름·텍스트·색상·이미지·사운드·피드백 매핑. GamePresentation이 관리하며 선택 키만 파생 게임 구성에서 참조한다. 가격·생산량·확률·저장 키를 테마로 바꾸지 않는다.
- SessionSnapshot: 게시 revision, 구성 revision, GameStateSnapshot, FactSnapshot과 저장 메타데이터. 조회·저장에 전달하는 값이며 가변 내부 컬렉션을 노출하지 않는다.

직렬화 원본은 Infrastructure의 정의 로더가 값으로 변환해 GameConfiguration에 전달한다. Phase 2 기능 구성은 기존 definitionSchema 1의 UTF-8 JSON을 원본으로 선택했다. 전체 콘텐츠·테마 에셋 작성 형식은 Phase 3에서 구체화한다. 내부 수치는 [수치 정책](NUMERIC_POLICY.md)의 BigInteger 유리수와 오차 0 계약, 시간은 [시간 정책](TIME_POLICY.md)의 유리수 초·단조 표본·UTC·정산 원장을 따른다. ID·최소 정의 입력·저장 소유 키·버전은 [식별자 정책](IDENTIFIER_POLICY.md)을 따른다. 여기의 계약 이름은 컴파일 가능한 타입 선언이 아니다.

## 공통 입출력 계약

| 계약 | 입력 | 출력과 실패 전달 |
|---|---|---|
| 구성 검증 | DefinitionBundle, 구현된 기능 목록 | 유효 구성 snapshot 또는 필드·대상·원인을 가진 구조화 오류; 실패 구성은 활성화하지 않음 |
| 기능 판정 | 체크값, 의존 정의, 구현 지원 목록, 개별 항목 참조 | FeatureStateSnapshot 또는 구성 오류; 기본값·적용 시점은 FeatureConfiguration 계약 |
| 세션 요청 | GameCommand 또는 Advance 요청, 예상 revision | 성공/거절/오류, 게시 revision, 변화·피드백 데이터; UI 객체를 전달하지 않음 |
| 상태 전이 | 같은 revision의 게임 상태·기록·실제 기능 상태·정의·외부 입력 표본 | 변경 후보와 의미 있는 사실 delta, 또는 실패 사유; 입력 상태를 직접 수정하지 않음 |
| 공통 조건 | 조건 정의, 같은 후보 상태·사실 기록, 실제 기능 상태 | 달성/미달성/차단과 원인; 보상 지급·체크값 변경은 하지 않음 |
| 통계 조회 | 게시된 상태·기록, 조회 범주, 실제 기능 상태 | 읽기 전용 집계·표시 가능 범주·목표 추정 또는 미제공 사유 |
| 시간·난수 공급 | 세션이 요청한 표본 | Epoch/Counter/Frequency와 UTC 순간 또는 공급 오류; 공통 경과는 정확한 유리수 초, 난수 분포는 해당 후속 정책 |
| 저장 포트 | 읽기/쓰기 요청, 저장 식별 정보, 스냅샷 | 데이터 없음/성공/실패 구분, 복원 후보·메타데이터; 라이브 상태를 직접 교체하지 않음 |

구매 명령은 수동·일괄·자동에서 같은 구매 전이 계약을 사용한다. 조회 결과는 명령 시점에 재검증하며 화면에 표시한 구매 가능 수량을 확정 상태로 사용하지 않는다. 아이템 소비와 효과 적용 등 함께 바뀌는 값은 같은 후보 전이에 포함한다.

# 실행 흐름

## 초기화 계약

1. Bootstrap이 실제 시계·난수·저장·정의 로더·표현 포트를 준비하고 GameSession에 전달한다. 구체 Scene 연결 작업은 구현 시 사용자가 수행한다.
2. GameConfiguration이 정의 원본을 검증해 불변 구성 후보를 만든다. 실패 시 초기화를 중단하고 구조화 오류를 호출자에 전달한다.
3. FeatureAvailability가 실제 구현 목록과 체크값·의존성을 판정한다. 미구현 기능은 사용 가능으로 노출하지 않는다.
4. GameSession은 유효 구성·기능 상태로 새 상태 후보 또는 저장 복원 후보를 준비한다. LocalSave가 차단되면 저장 포트를 호출하지 않는다. 저장 기능은 다른 독립 기능의 필수 초기화 의존성이 아니다.
5. 복원 후보는 게임·구성·스키마·상태 검증 후 적용한다. 데이터 없음·손상·버전 불일치 시 새 게임 여부와 복구 정책은 Roadmap 03에서 확정한다. 오류를 조용한 새 게임으로 바꾸지 않는다.
6. GameSession이 준비된 게임 상태·사실 기록을 일관된 세션 루트로 게시한다. 미완성 루트를 화면·저장에 노출하지 않는다.
7. GamePresentation이 읽기 전용 상태와 테마를 연결하고 요청을 전달한다. 테마 실패·Theme Off가 자원·생산의 상위 차단으로 전파되지 않는다. 중립/실패와 초기화 전 교체 계약은 [GamePresentation](../02_Systems/GamePresentation.md)을 따른다.

구성 적용은 세션 초기화 시에만 허용하고 실행·중단·종료 중 변경은 거부한다. 다음 세션용 구성 파일 저장과 현재 라이브 적용을 구분한다. 요청된 구성 후보와 활성 revision을 분리하며 검증 중 상태가 게임 실행에 섞이지 않게 한다. 상세 적용·호환·실패 보존 계약은 GameConfiguration과 FeatureConfiguration을 따른다.

## Phase 3 최소 조립 호스트

Step 3에서 Presentation의 `noEngineReferences`를 false로 바꿔 Unity 참조 카탈로그/실제 타입/파괴 null 및 TextAsset 입력을 구현했다. Step 5에서 Application의 PresentationCompositionWorkspace가 기존 구성 workspace와 공급/테마 해석을 재사용해 Draft/Prepared/Current의 소유/세대·초기화/호환 검사·동기 게시/이전 해제를 조립했다. Contracts의 비활성 뷰 준비/원자 게시 포트를 사용하며 실제 Unity 구현/실행 호스트는 Step 6 책임이다. 순수 Application은 Core·Contracts만 참조하며 새 어셈블리 참조 간선/설계 맵 변경은 없다. 포트 게시/해제·실패 보존 계약은 GamePresentation/GameConfiguration을 따른다. 전체 GameSession·Bootstrap·Scene 구현 완료를 의미하지 않는다.

Step 6의 Scene 독립 PresentationPreviewWindow가 Presentation의 공통 UnityPresentationViewFactory/UI Toolkit 뷰를 호스팅한다. Editor는 실제 생성 File 공급/codec·Core 검증·Application의 PresentationPreviewController/기존 composition Apply·Presentation 어댑터를 조립한다. Application의 순수 PresentationDisplayPlan은 역할/중립 값을 매핑하고 실제 Unity 타입/입력·피드백은 Presentation이 담당한다. 제품 창에는 실제 게임 핸들러/테스트 지원을 주입하지 않는다. 제품 배포 경로는 같은 Contracts 포트를 Bootstrap에서 주입할 수 있도록 하며 이번에 Bootstrap/전체 GameSession을 만들지 않는다. EditorWindow만의 파서·기능 판정·테마 값 원본은 두지 않는다. 작성/저장 GUI는 Step 7, 실제 사용자 화면/입력 확인은 Step 9이다.

순수 테마 값/오류/공급·표현 포트는 Contracts, 값 검증은 Core, 후보/수명/게시 조정은 Application, JSON/파일은 Infrastructure, Unity 참조/뷰는 Presentation 책임이다. 기존 asmdef 참조 방향과 [설계 맵](ARCHITECTURE_MAP.json)은 바뀌지 않는다. 어댑터를 주입하므로 Application은 Presentation을 참조하지 않고 Presentation도 Core/Infrastructure를 직접 참조하지 않는다. System의 GamePresentation→GameSession 논리 의존은 Application 조정 포트를 의미하며 Theme 값 검증을 위해 역방향 System 간선을 추가하지 않는다.

이 미리보기의 지원 목록은 비어 있다. 현재 제품 지원은 [FeatureAvailability](../02_Systems/FeatureAvailability.md)의 실제 지원 경계를 따른다. editor-demo 데이터와 격리 테스트 지원을 제품 지원으로 승격하지 않는다. 실행 전 교체/실행 재시작은 진행 데이터 없는 미리보기의 수명이며 실제 진행 삭제·호환 우회를 뜻하지 않는다. 원본/생성물·버전·묶음 게시 계약은 [GameConfiguration](../02_Systems/GameConfiguration.md), 표현 역할/입력과 실패는 [GamePresentation](../02_Systems/GamePresentation.md)을 따른다. 최소 테마는 문구/색만 사용해 기존 Renderer2D GUID 미해석 6건에 의존하지 않는다. 발견 사항은 해결되지 않은 채 별도 추적한다. 이번 호스트는 Scene 연결을 요구하지 않는다.

## 실행·저장 실패의 구분

Step 7의 PresentationAuthoringWindow는 실제 등록 JSON의 편집/검증·명시 Apply/저장/내보내기·재열기를 호스팅한다. 순수 PresentationDocumentEditorModel은 기존 구성 편집 모델을 재사용하고 Infrastructure의 PresentationPackageOverlaySource는 등록 편집 payload만 메모리 공급으로 대체한다. 임시 manifest와 실제 원본/배포 저장은 분리한다. 적용/실행 표식은 재로드/Play Mode에서 복원하지 않는다. 추가 어셈블리/참조 간선은 없으며 실제 GUI·native 수명/전체 NUnit은 Step 9 사용자 확인 대상이다.

입력·시간 표본은 GameSession을 통해 순수 전이에 전달한다. 확정 상태 변화는 게시 후에 표현 알림과 저장 요청으로 이어진다. 알림 수신 실패나 일반 저장 실패가 이미 게시한 상태를 암묵적으로 되돌리지 않는다. 요청 결과는 게임 전이 결과와 저장 내구성 결과를 구분한다. 환생처럼 내구성 보장이 필요한 전환의 성공 기준은 해당 후속 Feature에서 정한다.

시간 관측과 처리 완료는 다른 커서이다. GameSession은 관측된 미처리 구간을 보존하고, 게임 상태·기록·시간 게시와 해당 구간 차감을 함께 확정한다. 수치 작업 예산 초과는 시간을 소비한 성공으로 처리하지 않는다. Suspended 구간은 UTC 후보로 한 번만 경계화하고 단조 delta와 중복 적용하지 않는다. 상세한 활성/Simulation 시간 축과 실패 보존은 시간 정책을 따른다.

## Roadmap 02 Phase 2 단일 세션 조립 계약

아래는 Step 1에서 확정한 **후속 구현 경계**이며 현재 파일/서비스의 완료 상태가 아니다. 값/수명 계약의 원본은 [GameSession](../02_Systems/GameSession.md), 정책 결합/출처는 [GameConfiguration](../02_Systems/GameConfiguration.md)을 따른다.

| 조립 영역 | 확정 책임 |
|---|---|
| Contracts | 불변 게임/사실/그룹·명령/결과/조회·MonotonicClockSample과 시계/정책/세션 조회·명령 포트. Application/Unity 타입 없음 |
| Core | 상태/사실/정의 결합 검증과 순수 전이/조회. 기존 NumericPolicy/TimePolicy/PrototypePolicyMath와 요청당 같은 NumericBudget 사용 |
| Application | GameSession 단일 SessionSnapshot·Applied/실행 게이트/요청 수명·관측/pending/정산 게시, 제작자 정책 편집 모델. Contracts 값과 Core 서비스만 사용 |
| Infrastructure | 기존 엄격 JSON/원자 구성 파일 store·정책 읽기/쓰기 어댑터, Stopwatch 시계. Contracts 포트 구현으로만 노출 |
| Presentation | UI Toolkit Player 뷰/포인터/피드백·TextAsset 정책 공급 어댑터·기존 테마 해석/자원/뷰 lease. 게임 수치 연산 없음 |
| Bootstrap | Step 8에서 실제 asmdef/호스트 추가. 위 포트/정의/실제 핸들러를 조립하고 Update/앱 수명·세션/뷰의 공동 실행 수명 소유 |
| Editor/Tests | 기존 제작자 창과 격리 테스트 유지. 새 정책 UI/순수 전이·세션·가짜 시계 테스트를 해당 Step에서 추가 |

Bootstrap asmdef는 예정 허용 참조 그대로 Contracts/Core/Application/Infrastructure/Presentation을 참조하고 Unity 연결을 허용한다. 역참조는 없다. Editor/Tests가 Bootstrap 구현을 참조하지 않도록 순수 조립 검증 진입점은 Application에 둔다. Bootstrap의 실제 연결은 별도 정적 참조/등록 대응과 사용자 Editor 증거로 확인한다. 이 절은 Step 8 조립 전의 설계 이력이다. 현재 구성은 뒤의 Roadmap 02 Phase 2 Step 8 구현 기록을 따른다.

구성 Apply의 유일 소유자는 GameSession이다. 제품 표현 경로는 이미 검증된 동일 Applied/테마 plan을 받아 비활성 자원/뷰를 준비하는 포트를 사용한다. 기존 PresentationCompositionWorkspace가 제품 게임에 두 번째 workspace/Applied를 만들게 하지 않는다. 해당 workspace의 공급/테마 revision/소유/lease 검사 로직을 재사용 가능한 준비 서비스로 분리해 제품 경로와 데모가 공유하도록 Step 8/10에서 확장하고, 기존 미리보기의 Apply/회귀는 보존한다. 제품 묶음 게시 전에는 세션 Running/입력/효과를 열지 않는다. 실패 시 후보만 닫고 이전 실행의 Current를 보존한다.

FeatureConfiguration은 판정/적용 서비스가 실제 게임 조립에 연결되면 지원 등록할 수 있다. Step 8의 기본 실제 게임 등록 후보는 FeatureConfiguration·Resource·TapResource·AutomaticProduction·AutomationPurchase이며 **연결 완료 시에만** supportRevision을 증가시킨다. Conditions는 조건 판정 미구현이면 요청 On 고정/NotImplemented로 유지하고 조건 소비 기능을 차단한다. 초기 프로토타입이 사용하지 않는 기반을 가짜 지원으로 등록하지 않는다. 이 절의 제품 revision 1/빈 목록은 조립 전 기준선이다. 현재 상태는 [FeatureAvailability](../02_Systems/FeatureAvailability.md)를 따른다.

입력/시간은 세션을 경유하고 UI/통계/알림은 같은 게시 snapshot만 읽는다. 정산 전 관측과 정산 완료는 별도 커서이되 한 세션이 소유하며, 새 상태·기록·시간·receipt와 pending prefix 차감은 원자 게시한다. 이번 단계의 메모리 안전 한계/진단은 GameState/GameSession 계약을 따르며 내구 저장/오프라인 승인·새 테마 v2는 각각 Roadmap 03/T3 후속 범위다.

## Roadmap 02 Phase 2 Step 2 실제 작성 범위

Contracts에 불변 상태/그룹·실행 문맥·사실/조회 값을, Core에 GameplayStateValidator/ProgressRecordModel/GameplayQuery를 작성했다. GameplaySnapshot은 같은 revision 상태/사실의 순수 후보 묶음이며 실제 Application SessionSnapshot/게시자가 아니다. 제품 소스/테스트21개를 추가해 현재 C#169개·asmdef7개이고 기존 참조 방향/설계 맵은 유지한다. 제품 지원은 revision1/빈 목록이다. Step 2 구현/정적 검증과 새73개 NUnit의 실제 실행 대기는 [작업 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을 따른다. 실제 정책/콘텐츠 결합·핸들러/세션·시계/Bootstrap/Player UI는 후속이다.

## Roadmap 02 Phase 2 Step 3 실제 작성 범위

Contracts의 정책 codec/source·문서/결합 정의, Core의 제품 게임 registry/정규 identity·결합 validator, Application의 초기화용 공급/제작자 편집 모델을 작성했다. Infrastructure는 기존 StrictJson/구성 파일 store를 재사용하고 Presentation은 주입 TextAsset 정책 어댑터, Editor는 지연 IMGUI 수치 창을 소유한다. 현재 C#185개·asmdef7개이며 참조 방향/설계 맵은 유지한다. 공급 Current는 실제 게임 세션/Applied 게시가 아니며 실제 핸들러·시계·Bootstrap/Player UI와 지원 활성화는 후속이다. 작성/정적 근거·새42개 실제 NUnit/GUI 대기는 [Step 3 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을 따른다.

# 저장 구조

초기에는 서버 없이 기기에 진행 상태를 저장한다. 기능별 저장 대상은 관련 Feature 문서에서 관리한다.

SaveData는 값 스냅샷과 저장 표현의 변환·포트 호출을 담당하고 PlatformServices가 실제 기기 경로·읽기/쓰기를 제공한다. 복원 후보의 라이브 적용 권한은 GameSession에만 있다. 저장 포맷·원자적 파일 교체·주기·마이그레이션·오프라인 정산 정책은 Roadmap 03에서 구현한다. 게임/슬롯별 소유 키·최소 봉투 버전·호환 실패 보존은 [식별자 정책](IDENTIFIER_POLICY.md)을 따른다. 저장 데이터가 화면·테마 에셋을 직접 참조하지 않도록 한다.

## 테스트 경계

Core의 판정·상태 전이·기록·조건·조회는 값과 고정 입력만으로 EditMode Unit Test할 수 있게 한다. Application은 가짜 clock/random/save 포트를 주입해 초기화 실패·revision 충돌·후보 미게시·중복 요청 계약을 검증한다. 실제 Unity 시각이나 Scene은 테스트 입력의 원천이 아니다.

| 경계 | 예정 사례 | 실행 단계 |
|---|---|---|
| 구성·기능 판정 | 잘못된 참조·순환·미구현·체크값 보존 | Phase 2 |
| 수치·시간·ID | 경계·오류 표본·독립 기대값·저장 키 안정성 | Phase 1 정책 C#·NUnit 389개 사용자 성공 확인; 후속 변경은 별도 검증 |
| 상태·기록 게시 | 실패 시 기존 루트 보존, 같은 revision의 조회·기록 | 해당 게임 기능 구현 단계 |
| 생산/구매 분리 | 구매 차단 상태에서도 주어진 생산 수단의 전이가 구매 핸들러 없이 계산됨 | Roadmap 02 |
| 기록/통계 분리 | 통계 화면이 꺼져도 활성 조건에 필요한 기록은 유지됨 | Roadmap 05·07 |
| 저장·표현 포트 | 실패·미제공·테마 변경이 순수 계산 계약을 바꾸지 않음 | Roadmap 03·Phase 3 |

이는 테스트 설계이며 테스트 코드·실행 통과를 의미하지 않는다. AI는 코드와 정적 검토를 준비하고 Unity Test Runner는 사용자가 실행한다.

Step 8에서 예정 8개 중 Contracts·Core·Application·Infrastructure·Presentation·Editor·Tests.EditMode의 실제 asmdef 7개와 공통 정책 코드를 작성했다. Bootstrap과 전체 게임 시스템은 후속 구현이다. Tests.EditMode는 표시 정책 검증을 위해 Presentation도 참조하며 런타임 역참조는 없다. NUnit 작성·정적 타입 분석과 실제 실행 통과는 구분하고 [Step 8 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_13_Step08PolicyTests.md)에 사용자 결과를 남긴다.

# 외부 시스템

이 구조를 위해 추가할 외부 라이브러리나 서비스는 미정이다.

# 구조 제약 사항

- 테마는 공통 게임 로직과 분리하여 쉽게 교체할 수 있어야 한다.
- 특정 테마를 전제로 공통 게임 로직을 구성하지 않는다.
- 파생 게임별로 제공 기능의 사용 여부를 설정할 수 있어야 한다.
- Phase 2 기능 설정은 제작자용이며 플레이 도중 변경을 지원하지 않는다. 플레이어용 설정 화면은 이번 범위에 포함하지 않는다.

# 관련 문서

- [프로젝트 개요](PROJECT_OVERVIEW.md)
- [Features 안내](../03_Features/README.md)
- [Systems 안내](../02_Systems/README.md)
- [공통 조건 판정](../03_Features/Conditions.md)
- [업적](../03_Features/Achievements.md)
- [보유 수량 달성 보너스](../03_Features/MilestoneBonus.md)

## Roadmap 02 Phase 2 Step 4 실제 작성 범위

Contracts에 TapCommand/PurchaseAutomationCommand/GameTransitionCandidate를, Core에 TapResourceTransition/AutomationPurchaseTransition과 내부 공통 검사를 추가했다. 기존 GameplayStateValidator/ProgressRecordModel/PrototypePolicyMath를 같은 예산으로 소비한다. 현재 C#194개·asmdef7개이며 새 참조 간선은 없다. 실제 GameSession/지원 등록은 후속이다. [Step 4 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)의 신규36개 NUnit은 작성/정적 분석만 완료했다.
## Roadmap 02 Phase 2 Step 5 실제 작성 범위

Contracts에 GameplayTimeRoute/GameplayTimeSegment/SessionTimeState/ProductionAdvanceCommand/ProductionTransitionCandidate, Core에 SessionTimeModel/AutomaticProductionTransition을 추가했다. 기존 정확 TimePolicy/PrototypePolicyMath·상태/기록 검증을 재사용하며 Application의 기존 단일 축 시간 값을 역참조하지 않는다. 신규10개 소스를 포함해 현재 C#204개·asmdef7개이며 새 참조 간선은 없다. 실제 시계/게시/제품 지원은 Step 6~8이다. [Step 5 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)의 신규42개 NUnit은 작성/정적 분석만 완료했다.
## Roadmap 02 Phase 2 Step 6 실제 작성 범위

Application에 GameSession/SessionSnapshot, Contracts에 읽기 전용 세션/요청 결과·최소 단조 시계 포트/표본을 추가했다. private 구성 workspace의 공통 admission/final Execute와 기존 Core 전이/기록/시간 모델을 조립한다. 기존 결합 정의의 재검사와 최종 시간 값 검증 진입점만 Core에 보완했다. holder 참조 하나가 게임 root·관측/pending·sequence/수명을 소유한다. 현재 C#214개·asmdef7개이며 참조 방향/설계 맵의 간선은 유지한다. 실제 시계/Unity 수명은 Step 7, 제품 Bootstrap/지원 등록은 Step 8이다. [Step 6 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)의 신규36개 NUnit은 미실행이다.
## Roadmap 02 Phase 2 Step 7 실제 작성 범위

Contracts의 UTC 확장 시계/입력 토큰/수명 읽기 값, Infrastructure의 StopwatchClockSource, Application의 수명·복구/바인딩과 Bootstrap의 최소 SessionLifecycleHost를 작성했다. 신규13개 소스로 현재 C#227개·asmdef8개다. 처음 구현한 Bootstrap asmdef는 기존 설계 맵의 Contracts/Application 간선만 사용하고 이후 제품 조립에 필요한 참조는 Step 8에서 명시 추가한다. 기존 Runtime 계층이 Bootstrap을 역참조하지 않으며 Tests/Editor도 새 참조를 추가하지 않았다.

실제 시계 읽기는 Infrastructure의 정적 예외 세 지점에 한정한다. NUnit은 고정 reader만 주입하며 벽시계 대기·실제 UTC/Counter 읽기·MonoBehaviour/Scene 생성에 의존하지 않는다. 호스트는 코드만 작성했고 Scene 작업과 Unity 실행은 사용자 영역이다. [Step 7 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)을 따르며 제품 지원은 여전히 빈 목록이다.
## Roadmap 02 Phase 2 Step 8 실제 작성 범위

Bootstrap의 PrototypeProductComposition/Controller/PrototypeGameBootstrap이 기존 Infrastructure codec·시계, Core catalog/graph/registry/정의 validator, Application 세션, Presentation TextAsset 정책 어댑터를 조립한다. Bootstrap asmdef에 기존 설계 맵의 Core/Infrastructure/Presentation 간선을 실제 추가했다. Tests만 Bootstrap 참조를 추가하고 설계 맵의 Test→Bootstrap도 반영했다. 기존 Runtime이 Bootstrap을 역참조하지 않는다. 현재 C#236개·asmdef8개다.

Contracts의 IGameplayQuerySource는 Application 타입을 역참조하지 않는다. ISessionBindingHost는 Application의 binding 설치 계약이며 실제 MonoBehaviour는 Bootstrap이 구현한다. 실패에는 기존 binding 보존, 성공에는 후보 lifetime 이전을 보장한다. 실행 중 Current 재적용/호스트 무단 교체는 거부한다.

제품 지원은 revision2의5개 실제 경로이며 Conditions/선택 기능을 올리지 않는다. 데모 package/제작자 preview는 별도 빈 revision1 지원으로 고정했다. 새 식별자 TextAsset 사본은 canonical profile에서 생성하며 데이터 의미/패키지 hash를 변경하지 않는다. [Step 8 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)의 신규26개 NUnit·현재 전체 실제 회귀와 Scene 연결은 미확인이다.
## Roadmap 02 Phase 2 Step 9 준비 범위

현재 Step 10의 PlayerPointerModel/PlayerLayout/PlayerGameplayController/PlayerGameplayView는 Presentation, PlayerGameplayHost는 Bootstrap에 배치했다. 기존 Application binding이 세션 명령 번호/게시·입력 취소 lease를 제공하고 Bootstrap이 같은 제품의 정책/조회/binding과 UIDocument를 주입한다. Core 또는 Application이 Unity/뷰를 역참조하지 않는다. 새 런타임5개/테스트3개로 C#247개·asmdef8개, 참조 간선은 유지한다. Step 9의 사용자1,494개 성공은 이전 소스 근거이고 [Step 10](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)의 신규45개·실제 UI/회귀 실행은 대기이다. 아래 Step 9 작성 시점의 개수와 실행 대기는 이력이다.

새 제품 통합 NUnit suite2개·도우미1개로 현재 C#239개·asmdef8개다. 런타임 변경은 기존 binding에 정확 prefix Advance 진입을 전달하는 한 메서드이며 조립/정책/지원/참조 간선은 유지한다. actual 제품 지원2/5, preview1/0, 실제 데이터·패키지를 보존했다. [Step 9 기록](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)의 9-1/9-2는 작성/정적 준비이고 실제 컴파일/전체 NUnit·GUI는 9-3 사용자 실행 대기다.

## 20261202 사전 제작 Player UI

제품 UI 구조/스타일은 Assets/MorakMorak/UI/PlayerGameplay.uxml 및 PlayerGameplay.uss로 사전 제작한다. UIDocument가 원본을 인스턴스화하고 기존 PlayerGameplayView는 필수 요소를 조회/검증/바인딩한다. 런타임 시각 요소 생성/누락 UI 보충/트리 삭제 경로는 제거했다. 새 C#/어셈블리/참조 간선 없이 C#247개·asmdef8개를 유지하며 전체 예정1,544개와 실제 사용자 실행 대기를 구분한다. 후속 Player/테마도 같은 사용자 원칙을 따른다.

## 20261202 purchase-budget validation reuse

Core keeps successful immutable-pair validation proofs per validator and request-budget reference using a bounded weak-key table. NumericPolicy exposes its existing budget internally; no new public service or assembly edge is required. GameplayValidationMemoTests adds one C# test source, bringing the current total to248/asmdef8. The fixed1024-operation policy, runtime authored UI and Scene boundaries remain unchanged. Actual user Play/NUnit verification is pending.

## 20261202 unified automation cycle

Each owned automation kind now has exactly one ProductionGroup with Quantity=Owned. The first purchase starts Progress=0; additional purchases retain that progress and increase quantity for the next shared completion. Core rejects multiple cycles for one kind without implicit conversion. No new assembly/service or UI asset is required. [Current contract and pending verification](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md).

## 20261202 T2 actual theme media

Bootstrap PlayerThemeMediaLoader uses the product's existing FeatureCatalog with the established selection/definition validators and UnityThemeAssetResolver. Optional presentation selection does not change gameplay configuration or policy. Presentation PlayerThemeMedia owns only prepared asset/feedback leases and consumes published tap stamps before external audio. The caller supplies a preplaced dedicated AudioSource. PlayerGameplayView binds a preauthored Image; it creates no visual tree or Scene object. Shared originals are borrowed and never destroyed. C#251/asmdef8 and authored12 new tests; [actual user import/output verification remains pending](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md).

PlayerGameplayHostEditor adds an Editor-only Inspector theme dropdown over the existing serialized selection TextAsset. Editor now references Bootstrap for the CustomEditor target, with matching asmdef/design-map edges. Runtime selection and media are unchanged; C#252/asmdef8. User compile/EditMode1576 and two-theme image/audio results precede this Inspector-only followup. [Evidence and pending GUI confirmation](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md).
