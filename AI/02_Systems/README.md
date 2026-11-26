# System Documents

이 문서는 Systems 영역의 진입 문서이다.

Systems 영역에 존재하는 문서의 역할과 책임을 정의한다.

---

# 시스템 목록

아래 문서는 확정한 책임 경계이며 제품 코드 구현 완료를 의미하지 않는다. 조합·입출력 공통 계약·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md), 기계 검증용 그래프와 Feature 주 담당 연결은 [설계 맵](../00_Project/ARCHITECTURE_MAP.json)을 따른다.

| System | 책임 |
|---|---|
| [GameConfiguration](GameConfiguration.md) | 동작·콘텐츠 정의 검증 |
| [FeatureAvailability](FeatureAvailability.md) | 기능·항목의 실제 사용 가능 판정 |
| [GameSession](GameSession.md) | 세션 수명·요청 조정·일관된 상태 게시 |
| [GameState](GameState.md) | 값 상태와 순수 상태 전이 |
| [ProgressRecords](ProgressRecords.md) | 조건·집계를 위한 사실 기록 |
| [ConditionEvaluation](ConditionEvaluation.md) | 공통 조건 판정 |
| [StatisticsQuery](StatisticsQuery.md) | 통계·목표 읽기 전용 조회 |
| [SaveData](SaveData.md) | 스냅샷 저장 표현·복원 후보 |
| [PlatformServices](PlatformServices.md) | 시계·난수·기기 저장의 실제 환경 연결 |
| [GamePresentation](GamePresentation.md) | 테마·입력·화면·피드백 표현 |

Theme는 GamePresentation이 담당하는 표현 경계이다. 별도 Theme Feature 문서는 현재 없으며 새 기능 동작을 이 목록에서 임의로 추가하지 않는다.

# 목적

Systems 영역은 시스템 책임을 관리한다.

Systems 영역은 시스템 경계를 관리한다.

Systems 영역은 시스템 간 관계를 관리한다.

Systems 영역은 기능 규칙을 관리하지 않는다.

Systems 영역은 프로젝트 규칙을 관리하지 않는다.

Systems 영역은 작업 기록을 관리하지 않는다.

---

# System 정의

System은 특정 책임을 담당하는 구조이다.

System 문서는 시스템이 담당하는 책임을 설명한다.

System 문서는 기능의 동작 규칙을 설명하지 않는다.

System 문서는 구현 방법을 설명하지 않는다.

System 문서는 작업 기록을 저장하지 않는다.

---

# System 문서 생성 기준

아래 조건 중 하나 이상을 만족하는 경우 새로운 System 문서를 생성할 수 있다.

```text
독립적인 책임이 존재한다.

독립적인 입력과 출력이 존재한다.

다른 System과 구분되는 역할이 존재한다.

독립적으로 관리할 필요가 있다.
```

---

# System 문서 작성 형식

새로운 System 문서를 생성하는 경우 아래 템플릿을 사용한다.

```text
99_Templates/SYSTEM_DOCUMENT_TEMPLATE.md
```

System 문서는 템플릿 형식을 따라 작성한다.

System 문서 구조는 Systems 영역에서 정의하지 않는다.

System 문서 구조는 SYSTEM_DOCUMENT_TEMPLATE.md에서 정의한다.

---

# Systems 와 Features

Systems 문서는 책임을 설명한다.

Features 문서는 기능 규칙을 설명한다.

Systems 문서는 아래 질문에 답한다.

```text
누가 담당하는가?
```

Features 문서는 아래 질문에 답한다.

```text
어떻게 동작해야 하는가?
```

동일한 내용을 Systems 와 Features 양쪽에 작성하지 않는다.

---

# 작업 기록

System 관련 작업 기록은 Systems 영역에 저장하지 않는다.

System 관련 작업 기록은 아래 위치에 저장한다.

```text
90_Tasks
```

System 관련 작업 기록을 작성하는 경우 아래 템플릿을 사용한다.

```text
99_Templates/SYSTEM_TASK_TEMPLATE.md
```

---

# 문서 확인 순서

특정 System을 수정하는 경우 아래 순서로 문서를 확인한다.

```text
1. Systems 영역 README

2. 관련 System 문서

3. 관련 Feature 문서
```

---

# 문서 작성 원칙

System 하나당 문서 하나를 사용한다.

하나의 System 문서에 여러 System을 정의하지 않는다.

System 문서는 책임만 설명한다.

기능 규칙은 Features 영역에서 관리한다.

프로젝트 규칙은 Rules 영역에서 관리한다.

작업 기록은 Tasks 영역에서 관리한다.

문서 작성 형식은 Templates 영역에서 관리한다.

동일한 내용을 여러 문서에 중복 작성하지 않는다.

각 문서는 자신의 책임 범위만 관리한다.
