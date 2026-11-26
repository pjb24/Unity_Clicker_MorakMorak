# Rules Documents

이 문서는 Rules 영역의 진입 문서이다.

Rules 영역에 존재하는 문서와 각 문서의 책임을 정의한다.

---

# 목적

Rules 영역은 프로젝트 규칙을 관리한다.

Rules 영역은 코드 규칙을 관리한다.

Rules 영역은 구현 규칙을 관리한다.

Rules 영역은 조사 규칙을 관리한다.

Rules 영역은 검증 규칙을 관리한다.

Rules 영역은 프로젝트 정보를 관리하지 않는다.

Rules 영역은 시스템 책임을 관리하지 않는다.

Rules 영역은 기능 규칙을 관리하지 않는다.

Rules 영역은 작업 기록을 관리하지 않는다.

---

# 문서 목록

Rules 영역에는 아래 문서가 존재해야 한다.

아래 파일은 실제 적용 규칙이다. 같은 이름의 `_TEMPLATE.md`는 문서 작성 형식이며 실제 규칙으로 사용하지 않는다.

- [AI 작업 원칙](AI_RULE.md)
- [코드 스타일](CODING_STYLE.md)
- [이벤트 규칙](EVENT_RULE.md)
- [로그 규칙](LOGGING_RULE.md)
- [조사 규칙](INVESTIGATION_RULE.md)
- [구현 규칙](IMPLEMENTATION_RULE.md)
- [검증 규칙](VERIFICATION_RULE.md)

```text
AI_RULE.md

CODING_STYLE.md

EVENT_RULE.md

LOGGING_RULE.md

INVESTIGATION_RULE.md

IMPLEMENTATION_RULE.md

VERIFICATION_RULE.md
```

---

# AI_RULE.md

AI가 작업할 때 따라야 하는 최상위 규칙을 관리한다.

AI가 문서를 확인하는 순서를 관리한다.

AI가 판단할 때 우선해야 하는 기준을 관리한다.

AI가 작업을 수행하는 원칙을 관리한다.

---

# CODING_STYLE.md

코드 작성 규칙을 관리한다.

네이밍 규칙을 관리한다.

파일 구성 규칙을 관리한다.

코드 구조 규칙을 관리한다.

코드 스타일 규칙을 관리한다.

---

# EVENT_RULE.md

이벤트 사용 규칙을 관리한다.

이벤트 사용 기준을 관리한다.

이벤트 등록 규칙을 관리한다.

이벤트 해제 규칙을 관리한다.

이벤트 책임 분리 규칙을 관리한다.

---

# LOGGING_RULE.md

로그 작성 규칙을 관리한다.

로그 사용 기준을 관리한다.

Warning 사용 기준을 관리한다.

Error 사용 기준을 관리한다.

폴백 처리 규칙을 관리한다.

---

# INVESTIGATION_RULE.md

조사 규칙을 관리한다.

문서 조사 방법을 관리한다.

코드 조사 방법을 관리한다.

원인 분석 방법을 관리한다.

증거 수집 기준을 관리한다.

---

# IMPLEMENTATION_RULE.md

구현 규칙을 관리한다.

구현 절차를 관리한다.

구조 변경 기준을 관리한다.

수정 범위 관리 기준을 관리한다.

기존 구조 재사용 기준을 관리한다.

---

# VERIFICATION_RULE.md

검증 규칙을 관리한다.

기능 검증 방법을 관리한다.

예외 상황 검증 방법을 관리한다.

회귀 검증 방법을 관리한다.

작업 완료 기준을 관리한다.

---

# 문서 확인 순서

새로운 작업을 시작하는 경우 아래 순서로 문서를 확인한다.

```text
1. AI_RULE.md

2. 작업과 관련된 규칙 문서
```

---

# 문서 확인 목적

AI_RULE.md를 통해 아래 내용을 확인한다.

```text
어떤 원칙으로 작업해야 하는가?
```

---

각 규칙 문서를 통해 아래 내용을 확인한다.

```text
어떤 규칙을 따라야 하는가?
```

---

# 문서 생성 위치

Rules 문서는 아래 위치에 저장한다.

```text
01_Rules
```

---

# 문서 작성 책임

동일한 규칙을 여러 문서에 중복 작성하지 않는다.

각 문서는 자신의 책임 범위만 관리한다.

---

# 문서 작성 원칙

Rules 영역 문서는 규칙만 관리한다.

프로젝트 정보는 Project 영역에서 관리한다.

시스템 책임은 Systems 영역에서 관리한다.

기능 규칙은 Features 영역에서 관리한다.

작업 기록은 Tasks 영역에서 관리한다.

문서 작성 형식은 Templates 영역에서 관리한다.

문서에 정의된 내용을 우선한다.
