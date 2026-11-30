# 목적

기본 플레이 프로토타입의 개발 순서와 완료 기준을 관리한다.

# 프로젝트 정보

## 프로젝트명

모락모락 / MorakMorak

## 목표

전체 8단계 중 2단계: 탭으로 자원을 모으고 자동화를 구매하여 자동 생산으로 이어지는 흐름을 플레이한다.

## 선행 조건

[이전 단계](IMPLEMENTATION_ROADMAP_01.md)의 완료 조건 충족.

Roadmap 01 Phase 2의 [인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261129_02_Phase02Completion.md)를 따른다. 실제 GameSession/상태·기록·시간의 단일 게시 루트와 명령 핸들러를 도입할 때 현재 Applied 표식의 ExecuteFeature/ExecuteItem을 연결한다. 실제 서비스/실행 연결 없이 제품 지원에 테스트 대역을 등록하지 않는다. Roadmap 01은 [Phase 3 최종 대조/인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md)까지 완료했다. 이제 이 로드맵의 계획을 작성할 수 있으며 실제 구현은 아직 시작하지 않았다. 구성/테마 Current의 소유·세대·자원 수명과 실행 허용 경계를 인계하고, 테마별 이미지/사운드 실데이터·이펙트/사전 제작 UI·Object 교체의 추가 설계·작업 순서를 계획에서 정한다.

# 개발 단계

Phase 1의 [실행 Task 계획](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase01/20261130_07_Roadmap02Phase01Plan.md) 작성을 마쳤다. Step 1~9의 실제 수행과 Phase 1~3 구현/검증은 대기이다. 아래 순서로 정책 결정, 구현과 검증을 진행한다. 세부 규칙은 관련 Project·Feature·Rules·System 문서에 반영한다.

## Phase 1: 프로토타입 범위와 기본 정책

### 목표

프로토타입 범위와 기본 정책를 완료하여 다음 작업의 선행 조건을 충족한다.

### 구현 대상

- 첫 프로토타입의 자동화 수·초기 가격·생산량·쿨타임과 테스트 목표를 정한다.
- 가격 증가 공식, 반올림, 최초 생산 시점과 같은 종류 여러 개의 생산 계산을 결정한다.
- 탭 구역과 초기 UI 배치, 정보 UI와 탭 입력 구분 정책을 정한다.

### 완료 조건

- [ ] 첫 플레이 검증에 필요한 콘텐츠와 수치가 관련 문서에 정의되어 있다.
- [ ] 미정 정책 때문에 기본 구매·생산 동작이 모호하지 않다.

### 상태

실행 계획 작성 완료·실제 수행 대기 — [Step 1~9 계획](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase01/20261130_07_Roadmap02Phase01Plan.md). 정책 결정·검증 코드/Unit Test 준비와 사용자 실행·최종 대조를 구분한다.

## Phase 2: 자원·탭·자동화 구현

### 목표

자원·탭·자동화 구현를 완료하여 다음 작업의 선행 조건을 충족한다.

### 구현 대상

- 자원 1종과 초기 수량 0, 탭당 초기 획득량 1을 구현한다.
- 중앙 탭 구역과 즉각적인 입력 피드백을 제공한다.
- 반복 구매·가격 증가와 종류별 자동 생산을 구현한다.
- 향후 업적·통계·보너스에 필요한 획득 원인과 구매·생산 기록을 수집할 기반을 마련한다.

### 완료 조건

- [ ] 탭→자원 획득→구매→자동 생산의 흐름을 확인했다.
- [ ] 자원 부족 구매와 상하단 정보 UI 입력이 잘못 처리되지 않는다.
- [ ] 기능 On/Off에 따라 실제 입력·구매·생산이 제어된다.

### 상태

대기

## Phase 3: 플레이와 Android 조기 검증

### 목표

플레이와 Android 조기 검증를 완료하여 다음 작업의 선행 조건을 충족한다.

### 구현 대상

- 보유 자원·생산 정보·가격·구매 수량을 표시한다.
- Android 세로 화면에서 터치와 기본 플레이를 확인한다.
- 탭과 생산의 누적 수치 및 초기 성장 속도를 검증한다.

### 완료 조건

- [ ] Android에서 기본 흐름을 플레이할 수 있다.
- [ ] 자원·구매 내역·생산 결과가 UI와 일치하며 필수 탭 반응을 확인했다.

### 상태

대기

# 현재 개발 진행 상태

## 진행 중인 작업

없음.

## 다음 작업

[Phase 1 실행 Task 계획](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase01/20261130_07_Roadmap02Phase01Plan.md)의 Step 1 선행 조사/범위·미정 목록 정리. 이번 계획 작성만으로 실제 수행을 시작하거나 Phase 1을 완료하지 않는다.

## 보류된 작업

없음.

## 완료된 단계

없음. 로드맵 문서 작성은 구현 단계 완료로 계산하지 않는다.

# 구현 우선순위

1. 프로토타입 범위와 기본 정책
2. 자원·탭·자동화 구현
3. 플레이와 Android 조기 검증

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
