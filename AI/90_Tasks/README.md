# Task Documents

이 문서는 Tasks 영역의 진입 문서이다.

Tasks 영역의 역할을 정의한다.

**현재 상태(20261130 Step 10 최종 대조): Roadmap 01 Phase 1~3 완료.** [Phase 3 최종 대조/인수인계](DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md)에 따라 두 테마/두 구성의 실제 공급·공통 표현·제작자 편집과 기능 판정/실행 허용 기반을 확인했다. 정상 1,089개(보고 04)·새 결함 5종 실패(보고 05)·복원 후 전체 성공(보고 06)과 원본 지문/정적 증거를 대조했다. Roadmap 02 [Phase 1 실행 계획](DevelopmentPlanning/Roadmap02/Phase01/20261130_07_Roadmap02Phase01Plan.md)을 작성했고 Step 1~9 수행은 대기이며 실제 게임/진행 저장·이펙트/일반 UI·Object 교체 전체는 미구현이다. 아래 과거 보고의 대기 상태는 이 최종 상태로 대체한다.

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
│  ├─ Roadmap01/
│     ├─ Phase01/
│     ├─ Phase02/
│     └─ Phase03/
│  └─ Roadmap02/
│     └─ Phase01/
└─ Documentation/
```

- 작업의 주요 목적과 변경 대상에 따라 아래 범주 중 하나를 선택한다. 여러 범주에 걸쳐도 주된 목적의 폴더 한 곳에 저장하고 관련 문서를 링크한다.
- 계획과 완료 기록은 같은 주제 폴더에서 관리하며 문서의 유형과 상태로 구분한다. 날짜별 폴더와 공용 Records·Plans 폴더는 사용하지 않는다.
- 로드맵별 실행 작업은 `DevelopmentPlanning/Roadmap<두 자리 번호>/Phase<두 자리 번호>/`로 묶는다. 로드맵 전체 구성 작업은 `DevelopmentPlanning/Roadmaps/`에 저장한다.
- 필요한 하위 폴더는 첫 문서 저장 시 생성한다. Tasks 루트에는 진입 README만 유지한다.
- 계획 문서는 완료 후에도 원래 위치에 유지하고 실제 결과 기록을 연결한다.
- 문서를 이동할 때는 문서 내부와 다른 문서의 참조 링크를 함께 수정한다.

Phase 2는 [20261129 최종 대조/인수인계](DevelopmentPlanning/Roadmap01/Phase02/20261129_02_Phase02Completion.md)에 따라 Step 1~10 완료이다. 최신 컴파일/782개 성공·UI/잠금·기존 3종 결함 실패/복원과 정적 검사를 대조했다. Phase 3 Step 1~8 완료·두 테마/두 구성·정적/회귀/결함 대응 통합 준비·Step 1~10·Phase 3·Roadmap 01 완료(최소 기반 범위), 다음 Roadmap 02 계획이며 실제 게임/진행 저장은 후속 책임이다.

[20261129 Step 9 완료](DevelopmentPlanning/Roadmap01/Phase02/20261129_01_Step09Completion.md): 최신 컴파일/782개 성공·잠금/UI와 기존 3종 결함/복원 확인. 다음은 Step 10 최종 대조이다.

[Roadmap 01 · Phase 3 Step 1~10 완료](DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md): 두 테마/두 구성 실제 공급·공통 뷰/제작자 편집과 판정/실행 허용 기반을 검증했다. 컴파일/정상 1,089개·핵심 GUI 수정·새 5종 기대 실패·복원 후 전체 성공과 현재 지문을 최종 대조했다. Roadmap 01 완료, Roadmap 02 [Phase 1 실행 계획](DevelopmentPlanning/Roadmap02/Phase01/20261130_07_Roadmap02Phase01Plan.md)을 작성했고 Step 1~9 수행은 대기이며 실제 게임/진행 저장·확장 테마 구성요소 구현은 후속 범위이다.

## 범주와 저장 기준

[20261128 잠금 파일 수명 정리](DevelopmentPlanning/Roadmap01/Phase02/20261128_02_LockLifecycleFix.md): DeleteOnClose·using으로 핸들/파일을 함께 정리한다. 수정 당시 예정 782개였으며 최신 사용자 성공은 20261129 Step 9 완료 기록에 반영했다.

[20261128 작업 메시지 복사·기존 대상 다른 이름 저장 수정](DevelopmentPlanning/Roadmap01/Phase02/20261128_01_OperationAndSaveAsFix.md): 일반 저장 성공/다른 이름 저장 충돌 사용자 보고를 반영했다. 수정 당시 예정 779개였으며 추가 수정 후 782개 성공은 20261129 Step 9 완료 기록에 반영했다.

Step 9의 원래 창·세 결함/정확 복원·최종 776개 성공 보고는 확보했다. [사용자 피드백 후속 구현](DevelopmentPlanning/Roadmap01/Phase02/20261127_12_Step09EditorUsability.md)에서 JSON 줄바꿈/진단 복사/시작 템플릿·결함 GUI를 추가했으며 후속 수정/최신 사용자 확인까지 20261129 Step 9에서 완료했다.

| 폴더 | 작업 의도와 대상 |
|---|---|
| [ProjectDefinition](ProjectDefinition/) | 프로젝트 목적·범위·핵심 재미·기반 템플릿 방향 정의와 검토 |
| [FeatureDefinition](FeatureDefinition/) | 기능 요구사항·의존성·확장 범위 정의와 검토 |
| [Architecture](Architecture/) | 시스템 경계·참조 방향·프로젝트 구조와 설계 정리 |
| [DevelopmentPlanning](DevelopmentPlanning/) | 개발 로드맵 수립과 단계별 실행 계획·수행 기록 |
| [Documentation](Documentation/) | README·문서 체계·템플릿·Task 분류 관리 |

향후 구현·버그 수정·검증 작업이 늘어나면 해당 목적의 범주와 기능·시스템별 하위 폴더를 추가하고 이 표에 기준을 등록한다. 템플릿 종류만으로 저장 위치를 결정하지 않는다.

## 실행 계획

- [Roadmap 02 · Phase 1 실행 Task 계획](DevelopmentPlanning/Roadmap02/Phase01/20261130_07_Roadmap02Phase01Plan.md): 계획 작성 완료. Step 1~9는 선행 조사→콘텐츠/수치→가격→생산→입력/UI·표현 확장 순서→정책 검증/Unit Test→정적/회귀 통합→사용자 실행→최종 대조이며 실제 수행은 모두 대기이다.

- [Roadmap 01 · Phase 2 실행 Task 계획](DevelopmentPlanning/Roadmap01/Phase02/20261127_02_Roadmap01Phase02Plan.md): [20261129 Step 1~10·Phase 2 완료](DevelopmentPlanning/Roadmap01/Phase02/20261129_02_Phase02Completion.md). 사용자 최신 컴파일/782개 성공·창/잠금 정상·이전 3종 결함 실패/복원과 현재 소스를 대조했다. 제품 지원은 빈 목록·기존 GUID 6건은 추적 유지. Phase 3 Step 1~8 완료·두 테마/두 구성·정적/회귀/결함 대응 통합 준비·Step 1~10·Phase 3·Roadmap 01 완료(최소 기반 범위), 다음 Roadmap 02 계획.
- [Roadmap 01 · Phase 1 실행 Task 계획](DevelopmentPlanning/Roadmap01/Phase01/20261125_13_Roadmap01Phase01Plan.md): 20261127 Step 1~9·Phase 1 완료. Phase 2는 20261129 Step 1~10 완료이며 Phase 3 Step 1~8 완료·두 테마/두 구성·정적/회귀/결함 대응 통합 준비·Step 1~10·Phase 3·Roadmap 01 완료(최소 기반 범위), 다음 Roadmap 02 계획이다. 기존 GUID 6건은 별도 추적.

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
