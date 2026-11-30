# Implementation Roadmap Documents

이 문서는 Implementation Roadmap 영역의 진입 문서이다.

Implementation Roadmap 영역에 존재하는 문서의 역할과 책임을 정의한다.

# 개발 로드맵 목록

전체 개발을 8개의 순차 단계로 진행한다. 각 문서는 해당 단계의 작업과 완료 조건만 관리하며, 이전 문서의 완료 조건을 충족한 뒤 다음 문서를 시작한다.

| 순서 | 로드맵 |
|---|---|
| 1 | [공통 기반과 기능 구성](IMPLEMENTATION_ROADMAP_01.md) |
| 2 | [기본 플레이 프로토타입](IMPLEMENTATION_ROADMAP_02.md) |
| 3 | [로컬 저장과 오프라인 생산](IMPLEMENTATION_ROADMAP_03.md) |
| 4 | [강화와 구매 편의](IMPLEMENTATION_ROADMAP_04.md) |
| 5 | [조건·업적·보너스와 해금](IMPLEMENTATION_ROADMAP_05.md) |
| 6 | [탭 확장·부스트와 인벤토리](IMPLEMENTATION_ROADMAP_06.md) |
| 7 | [통계·자동 구매와 환생](IMPLEMENTATION_ROADMAP_07.md) |
| 8 | [파생 게임·가로 화면과 Android 통합 검증](IMPLEMENTATION_ROADMAP_08.md) |

각 문서의 개발 단계는 Phase 1부터 시작하는 내부 작업 순서이다. 전체 단계 번호는 문서 번호 01~08을 따른다.

Roadmap 01은 Phase 1~3의 [최종 대조/인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md)를 마쳐 완료했다. Roadmap 02도 [Phase 1 최종 대조/인수인계](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase01/20261130_19_Phase01Completion.md)에 따라 Step 1~9와 두 완료 조건을 완료했다. 콘텐츠/수치·구매/생산·입력/UI 정책 및 검증과 사용자 컴파일/전체 EditMode 1,198개 성공을 확인했다. [Phase 2 실행 Task 계획](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/20261130_20_Roadmap02Phase02Plan.md)을 작성했고 다음은 Step 1 선행 조사/구현 계약 확정이다. Step 1~18과 T1~T4 별도 계획의 모든 실행 작업은 대기이며 구현과 동시에 Unit Test를 작성하고 정적 검증을 우선한다. 실제 명령/세션/UI·제품 지원 활성화·표현 T1~T4는 Phase 2, Android 검증은 Phase 3, 저장/오프라인은 Roadmap 03에 인계한다. Roadmap 02 전체는 미완료이고 기존 GUID 6건은 열린 조사로 유지한다. 현재 추가 필수 수동 작업은 없다.

개발 인원·투입 시간·목표 일정은 정해지지 않았으므로 날짜와 소요 기간을 확정하지 않는다.

---

# 목적

Implementation Roadmap 영역은 구현 순서를 관리한다.

Implementation Roadmap 영역은 개발 단계를 관리한다.

Implementation Roadmap 영역은 구현 우선순위를 관리한다.

Implementation Roadmap 영역은 현재 개발 진행 상태를 관리한다.

Implementation Roadmap 영역은 다음 작업 대상을 관리한다.

Implementation Roadmap 영역은 1차 프로토타입부터 최종 구현까지의 개발 계획을 관리한다.

Implementation Roadmap 영역은 프로젝트 정보를 관리하지 않는다.

Implementation Roadmap 영역은 프로젝트 규칙을 관리하지 않는다.

Implementation Roadmap 영역은 System의 책임을 관리하지 않는다.

Implementation Roadmap 영역은 Feature의 규칙을 관리하지 않는다.

Implementation Roadmap 영역은 작업 기록을 관리하지 않는다.

---

# Implementation Roadmap 정의

Implementation Roadmap은 프로젝트의 개발 계획을 관리하는 문서이다.

Implementation Roadmap 문서는 어떤 순서로 개발해야 하는지를 설명한다.

Implementation Roadmap 문서는 현재 개발 진행 상태를 설명한다.

Implementation Roadmap 문서는 다음에 구현해야 하는 작업을 설명한다.

Implementation Roadmap 문서는 구현 우선순위를 설명한다.

Implementation Roadmap 문서는 개발 단계를 설명한다.

Implementation Roadmap 문서는 구현 방법을 설명하지 않는다.

Implementation Roadmap 문서는 System의 책임을 설명하지 않는다.

Implementation Roadmap 문서는 Feature의 규칙을 설명하지 않는다.

Implementation Roadmap 문서는 작업 기록을 저장하지 않는다.

---

# 문서 생성 기준

아래 조건 중 하나 이상을 만족하는 경우 새로운 Roadmap 문서를 생성할 수 있다.

```text
프로토타입 구현 순서를 정의해야 한다.

개발 단계를 구분하여 관리해야 한다.

구현 우선순위를 변경해야 한다.

대규모 기능 추가에 따른 개발 계획이 필요하다.
```

Roadmap 문서는 프로젝트 전체에서 필요한 최소 개수만 생성한다.

단계별 문서는 위 목록의 독립적인 완료 목표를 기준으로 구분하고 같은 작업을 여러 문서에 중복 관리하지 않는다.

기존 Roadmap으로 관리 가능한 경우 새로운 Roadmap 문서를 생성하지 않는다.

---

# 문서 작성 형식

새로운 Roadmap 문서를 생성하는 경우 아래 템플릿을 사용한다.

```text
99_Templates/IMPLEMENTATION_ROADMAP_TEMPLATE.md
```

Roadmap 문서는 템플릿 형식을 따라 작성한다.

Roadmap 문서 구조는 Templates 영역에서 관리한다.

---

# 관리 대상

Implementation Roadmap에서는 아래 내용을 관리한다.

```text
개발 단계

현재 개발 진행 상태

다음 작업 대상

구현 우선순위

구현 순서

진행 중인 작업

완료된 작업

보류된 작업

각 단계의 목표

단계 완료 기준
```

---

Implementation Roadmap에서는 아래 내용을 관리하지 않는다.

```text
프로젝트 정보

프로젝트 규칙

System 책임

Feature 규칙

구현 방법

작업 기록

버그 수정 내역
```

---

# 상태 변경 기준

다음 작업을 시작하면 해당 작업을 진행 중인 작업으로 변경한다.

작업이 완료되면 진행 중인 작업에서 완료된 작업으로 변경한다.

작업이 중단되면 해당 작업을 보류된 작업으로 변경한다.

보류된 작업을 다시 시작하면 진행 중인 작업으로 변경한다.

구현 우선순위가 변경되면 Roadmap 문서를 먼저 수정한다.

작업 기록은 Roadmap에 작성하지 않는다.

작업 완료 후 Tasks 영역에 작업 기록을 작성한다.

---

# 문서 작성 원칙

Roadmap 하나당 하나의 개발 계획만 관리한다.

Roadmap은 구현 계획과 개발 진행 상태만 관리한다.

Roadmap은 구현 방법을 관리하지 않는다.

System 책임은 Systems 영역에서 관리한다.

Feature 규칙은 Features 영역에서 관리한다.

프로젝트 정보는 Project 영역에서 관리한다.

프로젝트 규칙은 Rules 영역에서 관리한다.

작업 기록은 Tasks 영역에서 관리한다.

문서 작성 형식은 Templates 영역에서 관리한다.

동일한 내용을 여러 문서에 중복 작성하지 않는다.

각 문서는 자신의 책임 범위만 관리한다.

---

# 작업 기록

Roadmap 관련 작업 기록은 Roadmap 영역에 저장하지 않는다.

Roadmap 관련 작업 기록은 아래 위치에 저장한다.

```text
90_Tasks
```

작업 기록은 적절한 Task Template을 사용하여 작성한다.

---

# 관련 문서

Project 영역은 프로젝트 정보를 관리한다.

Rules 영역은 프로젝트 규칙을 관리한다.

Systems 영역은 시스템 책임을 관리한다.

Features 영역은 기능 규칙을 관리한다.

Implementation Roadmap 영역은 개발 계획과 개발 진행 상태를 관리한다.

Tasks 영역은 실제 작업 기록을 관리한다.

Templates 영역은 문서 작성 형식을 관리한다.

동일한 내용을 여러 영역에 중복 저장하지 않는다.

현재 상세 상태와 후속 책임은 [Phase 2 최종 인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261129_02_Phase02Completion.md)를 따른다.
