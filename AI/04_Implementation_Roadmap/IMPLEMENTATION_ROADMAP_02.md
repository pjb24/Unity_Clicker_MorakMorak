# 목적

기본 플레이 프로토타입의 개발 순서와 완료 기준을 관리한다.

# 프로젝트 정보

## 프로젝트명

모락모락 / MorakMorak

## 목표

전체 8단계 중 2단계: 탭으로 자원을 모으고 자동화를 구매하여 자동 생산으로 이어지는 흐름을 플레이한다.

## 선행 조건

[이전 단계](IMPLEMENTATION_ROADMAP_01.md)의 완료 조건 충족.

Roadmap 01 Phase 2의 [인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261129_02_Phase02Completion.md)를 따른다. 실제 GameSession/상태·기록·시간의 단일 게시 루트와 명령 핸들러를 도입할 때 현재 Applied 표식의 ExecuteFeature/ExecuteItem을 연결한다. 실제 서비스/실행 연결 없이 제품 지원에 테스트 대역을 등록하지 않는다. Roadmap 01은 [Phase 3 최종 대조/인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md)까지 완료했다. 이 로드맵은 Phase1~3을 완료했다. 최종 범위·근거·남은 책임은 [Phase3 완료·인계](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase03/Completion.md)를 따른다. 구성/테마 Current의 소유·세대·자원 수명과 실행 허용 경계를 인계하고, 테마 실데이터·확장계약·사전제작 UI/Object와효과는Phase2 구현/완료근거를따른다.

# 개발 단계
Phase1~3을 완료했다. [Phase1 완료](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase01/20261130_19_Phase01Completion.md), [Phase2 완료](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md), [Phase3 완료·인계](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase03/Completion.md)를 기준으로 한다. Phase3의 35개 실행 단위와 A/B는 합의된 범위에서 충족했다. 기존 GUID6개/open·strict exit1 및 검증 한계는 그대로 인계한다.

## Phase 1: 프로토타입 범위와 기본 정책

### 목표

프로토타입 범위와 기본 정책를 완료하여 다음 작업의 선행 조건을 충족한다.

### 구현 대상

- 첫 프로토타입의 자동화 수·초기 가격·생산량·쿨타임과 테스트 목표를 정한다.
- 가격 증가 공식, 반올림, 최초 생산 시점과 같은 종류 여러 개의 생산 계산을 결정한다.
- 탭 구역과 초기 UI 배치, 정보 UI와 탭 입력 구분 정책을 정한다.

### 완료 조건

- [x] 첫 플레이 검증에 필요한 콘텐츠와 수치가 관련 문서에 정의되어 있다.
- [x] 미정 정책 때문에 기본 구매·생산 동작이 모호하지 않다.

### 상태

완료 — Step 1~9와 두 완료 조건을 [최종 대조/인수인계](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase01/20261130_19_Phase01Completion.md)로 확인했다. 추가 수동 작업은 없으며 실제 플레이/표현 구현·Android 검증은 후속 Phase이다. 기존 GUID 6건은 별도 추적한다.

## Phase 2: 자원·탭·자동화 구현

### 목표

자원·탭·자동화 구현를 완료하여 다음 작업의 선행 조건을 충족한다.

### 구현 대상

- 자원 1종과 초기 수량 0, 탭당 초기 획득량 1을 구현한다.
- 중앙 탭 구역과 즉각적인 입력 피드백을 제공한다.
- 반복 구매·가격 증가와 종류별 자동 생산을 구현한다.
- 향후 업적·통계·보너스에 필요한 획득 원인과 구매·생산 기록을 수집할 기반을 마련한다.
- [Step 5](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase01/20261130_14_Step05InputPresentation.md)의 T1~T4를 별도 Task로 나누어 공통 Player UI/입력→실제 이미지/음성→확장 schema/역할·타입→이펙트/사전 제작 UI·Object 교체 순서로 준비·구현·검증한다. T3의 세부 계약을 먼저 확정하고 Phase 3 진입 전에 필요한 Editor/사용자 증거를 확보한다.

### 완료 조건

- [x] 탭→자원 획득→구매→자동 생산의 흐름을 확인했다.
- [x] 자원 부족 구매와 상하단 정보 UI 입력이 잘못 처리되지 않는다.
- [x] 기능 On/Off에 따라 실제 입력·구매·생산이 제어된다.
- [x] Step 5의 T1~T4에 따른 공통 Player UI·테마 실데이터/확장 계약·이펙트/사전 제작 UI·Object 교체의 필수 구현과 Editor 검증 증거를 확보했다. Android 통합은 Phase 3에서 확인한다.

### 상태

완료 — [18-1 최종수용판정](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)과 [18-2 완료/Phase3 인계](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)로Step1~18/T1~T4 및네조건을대조했다. 최신사용자전체2117개성공과Editor/실험근거를재사용하며추가수동작업은없다. 기존GUID6개는미해결로남기고Android/기기실증은Phase3에서확인한다.

## Phase 3: 플레이와 Android 조기 검증

### 목표

플레이와 Android 조기 검증를 완료하여 다음 작업의 선행 조건을 충족한다.

### 구현 대상

- 보유 자원·생산 정보·가격·구매 수량을 표시한다.
- Android 세로 화면에서 터치와 기본 플레이를 확인한다.
- 탭과 생산의 누적 수치 및 초기 성장 속도를 검증한다.

### 완료 조건

- [x] Android에서 기본 흐름을 플레이할 수 있다.
- [x] 자원·구매 내역·생산 결과가 UI와 일치하며 필수 탭 반응을 확인했다.

### 상태

완료(2026-12-09) — [완료·인계](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase03/Completion.md). 35/35 실행 단위 완료, A/B 모두 SatisfiedWithinPhase3Scope. 사용자 일반 APK/대표 AVD 및 Editor·정확 회귀 근거를 연결했으며 기존 GUID6건과 미측정 한계를 보존한다.

# 현재 개발 진행 상태

## 진행 중인 작업

없음. Roadmap02 Phase1~3 완료.

## 다음 작업

[Roadmap03](IMPLEMENTATION_ROADMAP_03.md)의 상세 계획 및 저장/시간 정책 결정. 선행 조건은 충족했으나 아직 시작하지 않았다. 기존 상태·시간·소유/revision 계약과 남은 책임은 [완료·인계](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase03/Completion.md)를 따른다.

## 보류된 작업

현 범위 완료를 막는 필수 미해결은 없다. 기존 GUID6건/open·strict exit1 및 검증 환경/현재 OFF 소스와 검증 APK 차이 등의 한계를 인계한다. 추가 수동 작업은 없다.

## 완료된 단계

Phase1·Phase2·Phase3. 전체 8개 로드맵의 완료를 뜻하지 않는다.

# 완료 기준

- 이 문서의 모든 Phase 완료 조건을 충족한다.
- 새 기능의 의존성, 설정 체크값 보존과 실제 동작 차단을 검증한다.
- 이 단계에서 결정할 미정 사항이 관련 정의 문서에 반영되어 있다.
- 다음 로드맵을 시작할 수 있는 상태이다.

# 관련 문서

- [로드맵 목록](README.md)
- [프로젝트 개요](../00_Project/PROJECT_OVERVIEW.md)
- [프로젝트 설계](../00_Project/ARCHITECTURE.md)
- [Resource](../03_Features/Resource.md)
- [TapResource](../03_Features/TapResource.md)
- [AutomationPurchase](../03_Features/AutomationPurchase.md)
- [AutomaticProduction](../03_Features/AutomaticProduction.md)
- [이전 로드맵](IMPLEMENTATION_ROADMAP_01.md)
- [다음 로드맵](IMPLEMENTATION_ROADMAP_03.md)
