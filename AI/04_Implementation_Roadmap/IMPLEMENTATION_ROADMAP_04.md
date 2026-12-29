# 목적

강화와 구매 편의의 개발 순서와 완료 기준을 관리한다.

# 프로젝트 정보

## 프로젝트명

모락모락 / MorakMorak

## 목표

전체 8단계 중 4단계: 강화·구매 한도·일괄 구매와 목표 안내를 통해 성장 흐름을 확장한다.

## 선행 조건

[이전 단계](IMPLEMENTATION_ROADMAP_03.md)의 완료 조건 충족.

# 개발 단계

아래 순서로 정책 결정, 구현과 검증을 진행한다. 세부 규칙은 관련 Project·Feature·Rules·System 문서에 반영한다.

## Phase 1: 강화와 구매 정책 구체화

### 목표

강화와 구매 정책 구체화를 완료하여 다음 작업의 선행 조건을 충족한다.

### 구현 대상

- 탭 강화·생산량 강화·종류별 쿨타임 강화의 대상·가격·반복 구매·효과를 정한다.
- 최소 쿨타임과 진행 중 생산에 대한 적용 시점을 결정한다.
- 구매 한도의 기본값·집계 기준·향후 환생 연계를 정한다.
- 일괄 구매 모드·부분 구매와 다음 목표 선택·예상 시간 계산 방식을 결정한다.

### 완료 조건

- [x] 이 단계의 기능을 구현·검증할 정책이 관련 Feature 문서에 정의되어 있다. [Phase 1 완료 근거](../90_Tasks/DevelopmentPlanning/20261228_02_Roadmap04Phase01Plan.md#step-11-완료-판정과-구현-인계)

### 상태

완료

## Phase 2: 강화와 구매 한도 구현

### 목표

강화와 구매 한도 구현를 완료하여 다음 작업의 선행 조건을 충족한다.

### 구현 대상

- 탭당 획득량·자동 생산량·종류별 쿨타임 감소 구매를 구현한다.
- 구매 대상별 최대 수량 설정과 남은 한도 판정을 구현한다.
- 신규 강화·누적 구매 수량의 저장과 오프라인 생산 반영을 연계한다. [Phase 2 구현 인계](../90_Tasks/DevelopmentPlanning/20261228_02_Roadmap04Phase01Plan.md#phase-2와-phase-3-구현-인계)

### 완료 조건

- [ ] 비용 차감과 효과 반영이 일치한다.
- [ ] 대상별 한도·한도 0·무제한·한도 감소 상황을 검증했다.
- [ ] 종류별 쿨타임 강화가 다른 종류를 변경하지 않으며 재실행 후 상태가 일치한다.

### 상태

대기

## Phase 3: 일괄 구매와 목표 안내

### 목표

일괄 구매와 목표 안내를 완료하여 다음 작업의 선행 조건을 충족한다.

### 구현 대상

- 가격 상승과 남은 구매 한도를 함께 반영한 일괄 구매를 구현한다.
- 다음 목표·부족 자원·산출 가능한 예상 시간을 표시한다. [조회·표시 계약과 제품 검증 인계](../90_Tasks/DevelopmentPlanning/20261228_02_Roadmap04Phase01Plan.md#후속-작업-인계)
- 강화·일괄 구매 후 성장 속도와 정산 결과를 검증한다.

### 완료 조건

- [ ] 재화와 한도를 초과하지 않고 최대 구매 수량을 산정한다.
- [ ] 생산량 0·구매 불가 상태의 목표 안내가 오해를 유발하지 않는다.
- [ ] 강화 On/Off와 구매 조건 불충족이 구분되어 표시된다.

### 상태

대기

# 현재 개발 진행 상태

## 진행 중인 작업

Phase 2 착수 대기.

## 다음 작업

Phase 2의 강화·구매 한도 구현과 저장 v2·오프라인 정산 연계를 시작한다. [Phase 2 실행 계획](../90_Tasks/DevelopmentPlanning/20261229_01_Roadmap04Phase02Plan.md#실행-순서) · [Phase 2·3 인계](../90_Tasks/DevelopmentPlanning/20261228_02_Roadmap04Phase01Plan.md#phase-2와-phase-3-구현-인계)

## 보류된 작업

없음.

## 완료된 단계

Phase 1 강화와 구매 정책 구체화. [완료 판정과 구현 인계](../90_Tasks/DevelopmentPlanning/20261228_02_Roadmap04Phase01Plan.md#step-11-완료-판정과-구현-인계)

# 구현 우선순위

1. 강화와 구매 정책 구체화
2. 강화와 구매 한도 구현
3. 일괄 구매와 목표 안내

# 완료 기준

- 이 문서의 모든 Phase 완료 조건을 충족한다.
- 새 기능의 의존성, 설정 체크값 보존과 실제 동작 차단을 검증한다.
- 이 단계에서 결정할 미정 사항이 관련 정의 문서에 반영되어 있다.
- 새로 추가한 상태와 효과의 저장·복원 및 오프라인 연계를 검증한다.
- 다음 로드맵을 시작할 수 있는 상태이다.

# 관련 문서

- [로드맵 목록](README.md)
- [프로젝트 개요](../00_Project/PROJECT_OVERVIEW.md)
- [프로젝트 설계](../00_Project/ARCHITECTURE.md)
- [TapUpgrade](../03_Features/TapUpgrade.md)
- [ProductionUpgrade](../03_Features/ProductionUpgrade.md)
- [AutomationCooldownUpgrade](../03_Features/AutomationCooldownUpgrade.md)
- [PurchaseLimit](../03_Features/PurchaseLimit.md)
- [BulkPurchase](../03_Features/BulkPurchase.md)
- [NextGoal](../03_Features/NextGoal.md)
- [이전 로드맵](IMPLEMENTATION_ROADMAP_03.md)
- [다음 로드맵](IMPLEMENTATION_ROADMAP_05.md)
