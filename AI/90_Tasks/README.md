# Task Documents

이 문서는 Tasks 영역의 진입 문서이다.

Tasks 영역의 역할을 정의한다.

---

# 목적

Tasks 영역은 실제 작업 기록을 관리한다.

Tasks 영역은 작업 수행 결과를 관리한다.

Tasks 영역은 작업 이력을 관리한다.

Tasks 영역은 문서 작성 형식을 관리하지 않는다.

Tasks 영역은 프로젝트 정보를 관리하지 않는다.

Tasks 영역은 프로젝트 규칙을 관리하지 않는다.

Tasks 영역은 System의 책임을 관리하지 않는다.

Tasks 영역은 Feature의 규칙을 관리하지 않는다.

---

# 저장 대상

Tasks 영역에는 기본적으로 작업 기록을 저장한다.

작업 기록은 작업 완료 후 생성한다.

작업 기록은 Templates 영역의 Task Template을 사용하여 작성한다.

사용자가 실행 전 Task 계획을 요청한 경우에는 같은 파일명 규칙으로 계획 문서를 저장할 수 있다. 문서 유형과 실행 상태를 명시하고 예정 작업을 완료 기록과 구분한다. 실제 수행 결과는 완료 후 작업 기록으로 작성한다.

# 폴더 구조

```text
90_Tasks/
├─ README.md
├─ ProjectDefinition/
├─ FeatureDefinition/
├─ Architecture/
├─ DevelopmentPlanning/
│  ├─ Roadmaps/
│  └─ Roadmap01/
│     ├─ Phase01/
│     └─ Phase02/
└─ Documentation/
```

- 작업의 주요 목적과 변경 대상에 따라 아래 범주 중 하나를 선택한다. 여러 범주에 걸쳐도 주된 목적의 폴더 한 곳에 저장하고 관련 문서를 링크한다.
- 계획과 완료 기록은 같은 주제 폴더에서 관리하며 문서의 유형과 상태로 구분한다. 날짜별 폴더와 공용 Records·Plans 폴더는 사용하지 않는다.
- 로드맵별 실행 작업은 `DevelopmentPlanning/Roadmap<두 자리 번호>/Phase<두 자리 번호>/`로 묶는다. 로드맵 전체 구성 작업은 `DevelopmentPlanning/Roadmaps/`에 저장한다.
- 필요한 하위 폴더는 첫 문서 저장 시 생성한다. Tasks 루트에는 진입 README만 유지한다.
- 계획 문서는 완료 후에도 원래 위치에 유지하고 실제 결과 기록을 연결한다.
- 문서를 이동할 때는 문서 내부와 다른 문서의 참조 링크를 함께 수정한다.

## 범주와 저장 기준

| 폴더 | 작업 의도와 대상 |
|---|---|
| [ProjectDefinition](ProjectDefinition/) | 프로젝트 목적·범위·핵심 재미·기반 템플릿 방향 정의와 검토 |
| [FeatureDefinition](FeatureDefinition/) | 기능 요구사항·의존성·확장 범위 정의와 검토 |
| [Architecture](Architecture/) | 시스템 경계·참조 방향·프로젝트 구조와 설계 정리 |
| [DevelopmentPlanning](DevelopmentPlanning/) | 개발 로드맵 수립과 단계별 실행 계획·수행 기록 |
| [Documentation](Documentation/) | README·문서 체계·템플릿·Task 분류 관리 |

향후 구현·버그 수정·검증 작업이 늘어나면 해당 목적의 범주와 기능·시스템별 하위 폴더를 추가하고 이 표에 기준을 등록한다. 템플릿 종류만으로 저장 위치를 결정하지 않는다.

## 실행 계획

- [Roadmap 01 · Phase 2 실행 Task 계획](DevelopmentPlanning/Roadmap01/Phase02/20261127_02_Roadmap01Phase02Plan.md): 계획 작성 완료; Step 1~10 대기. 다음은 Step 1 선행 조사·기본값/적용/호환 정책 결정.
- [Roadmap 01 · Phase 1 실행 Task 계획](DevelopmentPlanning/Roadmap01/Phase01/20261125_13_Roadmap01Phase01Plan.md): 20261127 Step 1~9·Phase 1 완료. 다음은 Phase 2 기능 구성·의존성 판정이며 아직 시작하지 않았다. 기존 GUID 6건은 별도 추적.

---

# 파일명 규칙

모든 작업 기록은 아래 형식을 사용한다.

```text
YYYYMMDD_<그 날 작업 번호>_작업명.md
```

예시

```text
20260706_01_PlayerMovementRefactor.md

20260706_02_WallRunImplementation.md

20260706_03_DocumentStructureUpdate.md
```

그 날 작업 번호는 해당 날짜에 생성된 작업 기록의 순서를 의미한다.

그 날 작업 번호는 01부터 시작한다.

그 날 작업 번호는 같은 날짜 내에서 중복될 수 없다. 모든 범주의 하위 폴더를 확인하여 다음 번호를 정한다. 기존 파일명과 번호는 폴더 이동으로 변경하지 않는다. 날짜는 파일명에만 사용하고 저장 폴더는 작업 의도와 범주로 결정한다.

---

# 작업 기록 생성 기준

System 작업은 `SYSTEM_TASK_TEMPLATE.md`를 사용한다.

Feature 작업은 `FEATURE_TASK_TEMPLATE.md`를 사용한다.

버그 수정 작업은 `BUGFIX_TASK_TEMPLATE.md`를 사용한다.

그 외 작업은 `GENERAL_TASK_TEMPLATE.md`를 사용한다.

---

# 문서 작성 원칙

작업이 완료된 후 작업 기록을 작성한다.

현재 수행한 작업만 기록한다.

확인되지 않은 내용을 기록하지 않는다.

추측을 기록하지 않는다.

동일한 내용을 여러 작업 기록에 중복 작성하지 않는다.
