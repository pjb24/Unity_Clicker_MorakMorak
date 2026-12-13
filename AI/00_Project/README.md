# Project Documents

이 문서는 Project 영역의 진입 문서이다.

Project 영역에 존재하는 문서와 각 문서의 책임을 정의한다.

---

# 목적

Project 영역은 프로젝트 정보를 관리한다.

Project 영역은 프로젝트 목표를 관리한다.

Project 영역은 프로젝트 구조를 관리한다.

Project 영역은 프로젝트 설계를 관리한다.

Project 영역은 프로젝트 규칙을 관리하지 않는다.

Project 영역은 시스템 책임을 관리하지 않는다.

Project 영역은 기능 규칙을 관리하지 않는다.

Project 영역은 작업 기록을 관리하지 않는다.

---

# 문서 목록

Project 영역에는 아래 문서가 존재해야 한다.

```text
PROJECT_OVERVIEW.md

ARCHITECTURE.md

PROJECT_MEMORY.md

NUMERIC_POLICY.md

NUMERIC_POLICY.json

TIME_POLICY.md

TIME_POLICY.json

IDENTIFIER_POLICY.md

IDENTIFIER_POLICY.json

SAVE_POLICY.md
```

---

# PROJECT_OVERVIEW.md

프로젝트의 목표를 설명한다.

프로젝트의 범위를 설명한다.

프로젝트의 핵심 개념을 설명한다.

프로젝트가 제공해야 하는 내용을 설명한다.

프로젝트가 제공하지 않는 내용을 설명한다.

---

# ARCHITECTURE.md

프로젝트의 구조를 설명한다.

프로젝트를 구성하는 주요 요소를 설명한다.

프로젝트 수준의 설계 결정을 설명한다.

프로젝트 전반에 적용되는 구조를 설명한다.

---

# PROJECT_MEMORY.md

프로젝트 진행 과정에서 결정된 사항을 기록한다.

프로젝트 진행 과정에서 변경된 사항을 기록한다.

향후 작업 시 반드시 알아야 하는 사항을 기록한다.

프로젝트 진행 과정에서 확인된 사실을 기록한다.

---

# NUMERIC_POLICY.md / NUMERIC_POLICY.json

[수치 정책](NUMERIC_POLICY.md)은 내부 표현·연산·저장 숫자·표시 경계의 프로젝트 데이터 계약을 관리한다. [정책 JSON](NUMERIC_POLICY.json)은 해당 계약의 기계 판독 프로필을 관리한다. 특정 기능의 밸런스나 작업 결과를 이 문서에 저장하지 않는다.

---

# TIME_POLICY.md / TIME_POLICY.json

[시간 정책](TIME_POLICY.md)은 시간 원천·유리수 초·UTC·수명·주기·원장·실패 계약을 관리한다. [시간 프로필](TIME_POLICY.json)은 해상도·범위·처리 순서·안전 한계를 기계 판독용으로 관리한다. 구체적인 오프라인 배율·보상 상한은 해당 Feature에서 관리한다.

---

# IDENTIFIER_POLICY.md / IDENTIFIER_POLICY.json

[식별자 정책](IDENTIFIER_POLICY.md)과 [프로필](IDENTIFIER_POLICY.json)은 사람이 읽을 수 있는 ID·게임/슬롯 저장 키·버전·호환 및 이전 책임을 관리한다. 정의·저장 구현과 작업 증거는 해당 System·Task에서 관리한다.

---

# 문서 확인 순서

|정책 원본|책임|기계 프로필|
|---|---|---|
|[저장 정책](SAVE_POLICY.md)|진행 봉투·출처·일관 캡처·복원/이전, 요청과 파일 보존, 영속 세대·영수증·정산 확정과 복구|[SAVE_POLICY.json](SAVE_POLICY.json)의 기본 형식을 확정했고 6-4~6-5에서 한도·이력 계약을 반영|
|[시간 정책](TIME_POLICY.md)|시간 원천·정확 초, UTC 관측과 경과, 수명 전이 및 구간 경계|[TIME_POLICY.json](TIME_POLICY.json)의 공통 계약을 참조|
|[오프라인 생산](../03_Features/OfflineProduction.md)|초기 요청·대상·자격, 배율·상한, 생산 주기와 효과의 정산 규칙|[OFFLINE_POLICY.json](OFFLINE_POLICY.json)의 초기 정책과 저장/시간 교차 제약을 6-3에서 확정|
|[수치 정책](NUMERIC_POLICY.md) 및 [식별자 정책](IDENTIFIER_POLICY.md)|정확 수치 표현, 식별자와 최소 저장 소유/버전 공통 규칙|각 기존 프로필의 타입·한도·버전을 참조|

Roadmap03 Phase1의 Step2~5 정책 설계를 완료했다. 기계 프로필은 정책 검증 입력이며 플레이어 진행 파일은 검증 대상이다. 6-2~6-3의 프로필 형식과 교차 제약을 확정했다. 공통 시간 프로필의 `offlineRewardCapSeconds: null`은 공통 시간 계층의 표식이며 실제 오프라인 상한은 OFFLINE_POLICY.json에서 읽는다. 한도·이력·사례 명세는 6-4~6-7에서 확정한다. 실제 진행 저장·복원·오프라인 정산 지원은 Phase2 구현 범위다.

테마/장식·효과 확장 데이터 계약은 [ThemeSchemaV2](ThemeSchemaV2.md)와 [기계 판독 프로필](THEME_SCHEMA_V2.json)을 따른다. Step12 확정 설계이며 Step13에서 reader·작성·typed 공급을 구현한다. 실제 장식/효과 호스트는 Step14~15 범위이고 사용자 검증 상태는 Task에서 확인한다.

새로운 작업을 시작하는 경우 아래 순서로 문서를 확인한다.

```text
1. PROJECT_OVERVIEW.md

2. ARCHITECTURE.md

3. PROJECT_MEMORY.md
```

---

# 문서 확인 목적

PROJECT_OVERVIEW.md를 통해 아래 내용을 확인한다.

```text
무엇을 만드는가?
```

---

ARCHITECTURE.md를 통해 아래 내용을 확인한다.

```text
어떤 구조로 만드는가?
```

---

PROJECT_MEMORY.md를 통해 아래 내용을 확인한다.

```text
현재까지 무엇이 결정되었는가?
```

---

# 문서 생성 위치

Project 문서는 아래 위치에 저장한다.

```text
00_Project
```

---

# 문서 작성 책임

동일한 내용을 여러 문서에 중복 작성하지 않는다.

각 문서는 자신의 책임 범위만 관리한다.

---

# Project 와 다른 영역의 관계

Project 영역은 프로젝트 정보를 관리한다.

Rules 영역은 프로젝트 규칙을 관리한다.

Systems 영역은 시스템 책임을 관리한다.

Features 영역은 기능 규칙을 관리한다.

Tasks 영역은 실제 작업 기록을 관리한다.

Templates 영역은 문서 작성 형식을 관리한다.

동일한 내용을 여러 영역에 중복 저장하지 않는다.

---

# 문서 작성 원칙

Project 영역 문서는 프로젝트 수준의 정보만 관리한다.

시스템 수준 정보는 Systems 영역에서 관리한다.

기능 수준 정보는 Features 영역에서 관리한다.

규칙은 Rules 영역에서 관리한다.

작업 기록은 Tasks 영역에서 관리한다.

문서 작성 형식은 Templates 영역에서 관리한다.

문서에 정의된 내용을 우선한다.
