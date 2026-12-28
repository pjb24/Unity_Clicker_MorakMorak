# 목적

로컬 저장과 오프라인 생산의 개발 순서와 완료 기준을 관리한다.

# 프로젝트 정보

## 프로젝트명

모락모락 / MorakMorak

## 목표

전체 8단계 중 3단계: 기기에서 진행을 이어가고 앱 종료 중 생산을 정산한다.

## 선행 조건

[이전 단계](IMPLEMENTATION_ROADMAP_02.md)는 2026-12-09 Phase1~3을 완료했다. [Roadmap02 Phase3 완료·인계](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase03/Completion.md)의 최종 기준선과 기존 정확 수치·상태/사실/시간 게시·소유/revision 계약 및 검증 한계를 이어받는다. Phase1 [실행 계획](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase01/20261209_01_Roadmap03Phase01Plan.md)을 작성했다. Phase1에서 저장·복원·오프라인 정산 정책과 순수 검증을 완료했다. Phase2 제품 구현은 이 정책과 검증 근거를 이어받는다.

Roadmap 01 Phase 2의 [저장/호환 인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261129_02_Phase02Completion.md)를 이어받는다. 구성 JSON 저장을 진행 저장으로 간주하지 않으며, 기존 진행의 구성/그래프/지원/정책 출처·호환 검토·무손실 이전과 Android 원장/정산/내구성을 실제로 구현해야 한다. [Phase 3 인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md)의 구성/테마 출처·적용 소유권·실패 보존 경계도 이어받는다. 선행 단계 완료 조건을 충족했다.

# 개발 단계

Phase1 상위 Step1(1-1~1-4)의 조사·검증 재사용/영향 파일 종합을 2026-12-10 완료했다. Step2 전체(2-1~2-6) 소유/출처·상태/사실·시간/관측/수명 설계도 완료했으며 Step3-1 트리거/주기·예산도 사용자 선택30초 간격으로 완료했고 Step3-2 캡처/IO 입장 설계도 완료했다. Step3-3 요청 결과/재시도/알림도 완료했다. Step3-4 파일 역할/쓰기·검증/교체도 완료했다. Step3-5 읽기/복구본 채택도 완료했다. Step3-6 예외/보장·종합도 완료해 상위 Step3을 완료했다. Step4-1 초기 명시 On 사용자 선택·대상/실가용성·차단/보존 설계도 완료했다. 현재 제품 지원/구성은 유지하며 Step4-2 과거 구간 출처·판정 설계도 완료했다. Step4-3은 초기 1배(1/1)와 지급량 적용을 확정했다. Step4-4에서 구간당 초기 24시간 상한을 확정했다. Step4-5에서 공유 주기·정확 나머지·분할 정산 설계를 완료했다. Step4-6에서 기간제 효과·만료와 미지원 효과의 보존을 정리해 상위 Step4 설계를 완료했다. Step5-1의 UTC 기준점과 원시 구간 출처 설계를 완료했다. Step5-2의 UTC 정상·예외 판정 설계를 완료했다. Step5-3의 수명 전이와 UTC 구간 열기·닫기 설계를 완료했다. Step5-4의 영속 구간 식별·세대·소비 위치 설계를 완료했다. Step5-5의 정상 정산·영속 확정과 보상 노출 순서 설계를 완료했다. Step5-6의 복구·재시도 설계와 상위 Step5 종합 검토를 완료했다. Step6은 6-1~6-7로 세분화했고, Step6-1의 정책 원본·지원 상태 정리를 완료했다. Step6-2의 저장 정책 프로필과 진행 데이터 형식 설계를 완료했다. Step6-3의 오프라인 정책 프로필과 공통 시간/저장 연계를 완료했다. Step6-4의 파일·구조와 검증 작업 한도 설계를 완료했다. Step6-5에서 세대·영수증 이력 보존과 요약 계약을 확정했다. Step6-6의 정상·경계·오류 검증 사례를 명세했다. Step6-7에서 문서·프로필·검증 명세를 대조해 상위 Step6 설계를 완료했다. 상위 Step7의 저장·오프라인 정책 검사와 통합 검증을 완료했다. 상위 Step8의 등록·정적 집계·격리 검증 및 통합 회귀를 완료했다. Step9를 9-1~9-7로 나눴으며 9-1~9-3의 저장 프로필 reader와 개별·내부 검증을 완료했다. 9-4~9-5의 오프라인 프로필 reader와 테스트 등록 및 내부 검증을 완료했다. 9-6의 정책과 기능 그래프 교차 검증을 완료했다. 9-7의 호스트 통합 정적 검증과 인계를 마쳐 상위 Step9를 완료했다. Step10-1의 정적 근거 대조를 완료했고 Step10-2에서 사용자 컴파일 및 EditMode 2,490건 성공 보고를 확보했다. Step10-3의 결과 대조로 상위 Step10을 완료했다. Step11-1의 확정 정책과 프로필 대조를 완료했다. Step11-2의 코드 경계와 검증 근거 대조를 완료했다. Step11-3의 구현·실증 인계를 정리해 상위 Step11을 완료했다. Step12에서 Phase1 완료를 판정하고 Phase2 구현과 Phase3 실증에 인계했다.

## Phase 1: 저장과 시간 정책 결정

### 목표

저장과 시간 정책 결정를 완료하여 다음 작업의 선행 조건을 충족한다.

### 구현 대상

- 저장 시점·손상·누락·강제 종료 대응과 저장 형식 변경 정책을 결정한다.
- 파생 게임별 저장 구분과 기능 구성 변경 시 데이터 처리 방침을 확정한다.
- 오프라인 배율·시간 상한·부분 쿨타임·백그라운드 전환·기기 시간 변경 정책을 정한다.

### 완료 조건

- [x] 저장·복원·오프라인 정산의 정상 및 예외 정책이 관련 문서에 정의되어 있다.

### 상태

완료 (2026-12-13). 상위 Step 12개와 실행 단위 60개를 모두 완료했다. 저장·복원·오프라인 정산 정책과 순수 검증 근거를 확정했다. [완료와 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase01/Completion.md)

## Phase 2: 저장·복원과 오프라인 구현

### 목표

저장·복원과 오프라인 구현를 완료하여 다음 작업의 선행 조건을 충족한다.

### 구현 대상

- 자원·자동화 구매 내역과 정산 기준을 로컬에 저장·복원한다.
- 오프라인 생산 On/Off와 배율 변경이 가능한 구성을 제공한다.
- 재실행 및 복귀 시 중복 없이 생산을 정산한다.

### 완료 조건

- [x] 네트워크 없이 재실행하여 진행을 복원한다.
- [x] 자동 생산 또는 로컬 저장 차단 시 오프라인 생산이 실행되지 않는다.
- [x] 반복 복귀로 같은 시간 구간의 재화를 중복 지급하지 않는다.

### 상태

2026-12-20 완료. 상위 Step 10개와 실행 단위 89개를 완료했다. Windows 로컬 NTFS에서 제품 저장·복원을 검증했고, 사용자 Edit Mode 전체 3,598건이 통과했다. [Phase 2 완료와 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase02/Completion.md)

## Phase 3: 종료와 복귀 검증

### 목표

종료와 복귀 검증를 완료하여 다음 작업의 선행 조건을 충족한다.

### 구현 대상

- Android에서 정상 종료·강제 종료·백그라운드·재실행을 검증한다.
- 데이터 없음·손상·시간 역행·상한 초과 사례를 검증한다.
- 후속 단계에서 추가할 데이터와 효과의 저장·정산 연계 점검 항목을 마련한다.

### 완료 조건

- [x] 정책에 따른 복원·예외 처리를 확인했다.
- [x] 후속 기능의 저장 데이터 확장과 시간 효과 연계 검증을 이어갈 기준이 준비되어 있다.

### 상태

완료 (2026-12-28). 상위 Step 24개를 모두 완료했다. 최종 일반 APK의 복귀·재실행, 검증 APK의 중단·복구 및 Edit Mode 4,031건 통과를 근거로 두 완료 조건을 충족했다. 물리 전원 중단, 미실증 Android 시간 경계 및 후속 데이터·효과의 검증 조건을 인계했다. [완료와 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/Completion.md) · [누적 근거](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/Evidence.json)

#### Phase 3 검증 이력

Step 1~5 완료 (2026-12-21). Phase 2 기준선과 기존 Renderer2D 지적 6건을 인계하고 Android의 신규 생성·정상 회전·명시 수리, 중단 시 판정과 차단 조건을 설계했다. Phase 3 테스트 등록·집계 도구, Android 게시 경계 및 빈 슬롯 신규 생성 구현을 완료했다. [Step 1 검증과 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-1-5-결과-2026-12-21) · [Step 2 설계와 구현 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-2-8-결과-2026-12-21) · [Step 3 최종 대조와 등록 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-3-5-결과-2026-12-21) · [Step 4 검증과 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-4-8-결과-2026-12-21) · [Step 5 통합 검증과 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-5-5-결과-2026-12-21)

Step 4에서 Android 게시 경계의 예정 사례 50건을 정적으로 확인했고 Step 5에서 빈 슬롯 신규 생성의 통합 회귀 예정 사례 50건을 대조했다. Step 6에서 정상 회전의 예정 사례 100건을 정적으로 대조했다. Step 7에서 기본 Android 어댑터에 현재본 부재 수리와 손상 현재본 교체를 연결하고, 분기별 보장과 제품의 별도 수리 승인을 포함한 예정 사례 130건을 정적으로 대조했다. Step 8에서 정산 게시 근거의 동기화·검증·보존과 재시작·재지급 방지를 연결하고 예정 사례 56건을 정적으로 대조했다. Step 9에서 Android 저장소 조립, 새 게임 승인과 게시 보장, 일시정지와 복귀의 예정 사례 20건을 정적으로 대조했다. Step 10-1에서 기기 검증용 격리 환경과 초기 저장 상태를 정했다. Step 10-2에서 중단 전후의 파일 수집과 대조 절차를 정했다. Step 10-3에서 실패 주입의 중단 위치와 관측 신호를 정했다. Step 10-4에서 검증 APK의 중단 지점을 연결하고 배포 조건의 코드 제외를 확인했다. Step 10-5에서 기기 실증 절차와 결과 양식을 통합해 Step 10을 완료했다. Step 11은 최종 정적 검사, Editor 컴파일, Edit Mode XML, Android 검증 APK, Step 12 인계로 나눴다. Step 11-1에서 정적 검사와 예정 사례 기준선을 기록했다. Step 11-2에서 사용자 컴파일 성공과 임포트를 확인했다. Step 11-3에서 전체 Edit Mode 4,018건과 Roadmap 03 Phase 3 407건의 성공을 XML로 확인했다. Step 11-4에서 검증 APK의 생성과 패키지 정보, 검증 기호를 확인했다. Step 11-5에서 정적 검사, Editor 컴파일, Edit Mode XML과 검증 APK를 대조해 Step 11을 완료했다. Step 12는 일반 APK 확보부터 빈 슬롯 시작·저장·정상 재실행까지 5개 실행 단위로 나눴다. Step 12-1에서 일반 APK를 확보하고 패키지 설정을 대조했다. Step 12-2에서 수정 APK의 AVD 설치와 빈 슬롯 안내를 확인했다. Step 12-3에서 새 게임 승인, 초기 세션 진입과 새 프로세스의 자원 복원을 확인했다. Step 12-4에서 자동화 구매와 생산을 확인하고 세대 5·6의 정상 저장 회전을 대조했다. Step 12-5에서 정상 종료 후 기존 슬롯 복원, 오프라인 생산 지급과 후속 자동 저장을 확인해 Step 12를 완료했다. 이전 설치의 오프라인 정산 보류는 미확인 사안으로 Step 13에 넘겼다. [Step 7 실행 결과](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-7-8-결과-2026-12-22) · [Step 8 통합 검증과 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-8-7-결과-2026-12-23) · [Step 9 통합 검증과 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-9-4-결과-2026-12-24) · [격리 환경과 초기 상태](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-10-1-결과-2026-12-24) · [파일 수집과 대조 기준](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-10-2-결과-2026-12-24) · [중단 위치와 판정 기준](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-10-3-결과-2026-12-24) · [검증 전용 주입점](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-10-4-결과-2026-12-24) · [통합 절차와 기기 검증 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-10-5-결과-2026-12-24) · [Step 11 실행 단위](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-11-실행-단위) · [Step 11-1 검사 결과](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-11-1-결과-2026-12-24) · [Edit Mode 최종 실행 결과](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-11-3-최종-실행-결과-2026-12-24) · [검증 APK 결과](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-11-4-결과-2026-12-24) · [Step 12 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-11-5-결과-2026-12-24) · [Step 12 실행 단위](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-12-실행-단위) · [일반 APK 결과](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-12-1-결과-2026-12-24)

Phase 3의 Step 1~22를 완료했다. Android 정상 복귀·재실행에서 영수증 복원과 중복 지급 방지를 확인했다. 자동 생산 차단 시 오프라인 지급과 승인 소비가 0이었고, 로컬 저장 차단 시에는 시작이 거절됐다. 게시 전 중단에서 현재본·백업본 보존과 임시 후보 미지급을 확인했다. W5 중단에서는 결과 불명 상태의 복원·쓰기·지급 보류를, W6 파일 확정 후 중단에서는 확정 영수증 복원과 중복 지급 방지를 확인했다. 빈 슬롯, 부분 임시본만 있는 슬롯, 정상 현재본과 부분 임시본이 함께 있는 슬롯에서 각각 명시 새 게임, 시작 보류, 복원 후 쓰기 보류를 확인했다. 손상된 현재본에서 유효한 백업을 세션에 복원한 뒤 별도 승인을 받아 현재본을 수리했고, 손상 원본이 격리본에 보존됐다. 수리 후 재실행과 계보·정책 지문 불일치, 게시 근거 누락 사례에서는 입장 보류와 파일 보존을 확인했다. 고정 입력에서 UTC 네 상태와 24시간 상한 경계, 승인 범위의 정확 생산·지급을 검증했다. Android 정상 복귀·재실행의 UTC 경과와 영수증 소비 위치를 대조했고 다른 UTC 상태와 정확한 상한 경계는 기기 미실증으로 기록했다. W6 확정 및 W5 부분 변경 파일이 Android OS 재부팅을 거쳐 보존됐다. 첫 실행에서 W6 영수증의 복원과 중복 지급 부재, W5의 복원·쓰기·지급 보류를 확인했다. 물리 전원 중단은 미실증으로 기록했다. 저장 스키마·이전·정책 출처·기간제 효과 정산 확인표를 작성했다. 콘텐츠 ID 이전 적용, 과거 정책 보관본을 사용하는 정산, 효과가 포함된 저장·복원은 Android 미실증으로 기록했다. [Step 13 완료 판정과 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-13-6-완료-판정과-인계-2026-12-25) · [Step 14 완료 판정](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-14-4-완료-판정-2026-12-25) · [Step 15 완료 판정](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-15-4-완료-판정-2026-12-26) · [Step 16 완료 판정과 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-16-5-완료-판정과-인계-2026-12-26) · [Step 17 완료 판정과 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-17-8-완료-판정과-인계-2026-12-26) · [Step 18 완료 판정과 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-18-5-완료-판정과-인계-2026-12-26) · [Step 19 완료 판정과 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-19-9-완료-판정과-인계-2026-12-27) · [Step 20 완료 판정과 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-20-6-완료-판정과-인계-2026-12-27) · [Step 21 보장 판정과 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-21-9-보장-판정과-인계-2026-12-27) · [Step 22 최종 확인표와 인계](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md#step-22-7-확인표-완료-판정과-step-23-인계-2026-12-27)

# 현재 개발 진행 상태

## 진행 중인 작업

Roadmap03의 Phase 1~3을 모두 완료했다.

## 다음 작업

[Roadmap04 Phase 1 강화와 구매 정책 구체화](IMPLEMENTATION_ROADMAP_04.md#phase-1-강화와-구매-정책-구체화).

## 보류된 작업

없음.

## 완료된 단계

Phase1 저장과 시간 정책 결정 (2026-12-13). [완료 근거](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase01/Completion.md)

Phase 2 저장·복원과 오프라인 구현 (2026-12-20). [완료 근거](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase02/Completion.md)

Phase 3 종료와 복귀 검증 (2026-12-28). [완료 근거](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase03/Completion.md)

# 구현 우선순위

1. 저장과 시간 정책 결정
2. 저장·복원과 오프라인 구현
3. 종료와 복귀 검증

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
- [LocalSave](../03_Features/LocalSave.md)
- [OfflineProduction](../03_Features/OfflineProduction.md)
- [이전 로드맵](IMPLEMENTATION_ROADMAP_02.md)
- [다음 로드맵](IMPLEMENTATION_ROADMAP_04.md)
