# Task Documents

이 문서는 Tasks 영역의 진입 문서이다.

Tasks 영역의 역할을 정의한다.

**현재 상태(20261130): Roadmap 01 Phase 1~3 및 Roadmap 02 Phase 1 완료.** [Roadmap 01 최종 대조](DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md)와 [Roadmap 02 Phase 1 Step 9 완료/인수인계](DevelopmentPlanning/Roadmap02/Phase01/20261130_19_Phase01Completion.md)를 따른다. Step 1~9/두 완료 조건·사용자 컴파일/전체 EditMode 1,198개 성공을 대조했다. Phase 2 실행 Task 계획도 작성했고 다음은 그 Step 1이며 실제 게임/지원 활성화·진행 저장·확장 테마 전체는 미구현이다. 추가 필수 수동 작업 없음. 아래 과거 대기 상태는 이 최종 상태로 대체한다.

---

# 목적

[Staged 파일/감사 바이트 보존 정리](Documentation/VersionControl/20261130_25_StagedCleanup.md): 필요한 원본은 유지하고 Roadmap 02 이력/정의 지문의 줄바꿈 보존과 staging을 정리한다. 날짜별 Audit 스크립트는 해당 시점의 이력이며 현재 일괄 CI 목록과 구분한다.

[Roadmap 02 Phase 2 실행 계획](DevelopmentPlanning/Roadmap02/Phase02/20261130_20_Roadmap02Phase02Plan.md) 작성 완료. Step 1~18의 구현 대상/의존·정적 검증·Unit Test·필수 사용자 실행/완료 조건을 정리했고 실행은 모두 대기이다. 다음은 Step 1 선행 조사/구현 계약 확정이다. 추가 수동 작업 없음.

- [T1 공통 Player UI/입력](DevelopmentPlanning/Roadmap02/Phase02/Presentation/20261130_21_T1PlayerUIPlan.md): 주 Step 10.
- [T2 이미지/사운드 실데이터](DevelopmentPlanning/Roadmap02/Phase02/Presentation/20261130_22_T2ThemeAssetsPlan.md): 주 Step 11.
- [T3 확장 schema/역할·타입](DevelopmentPlanning/Roadmap02/Phase02/Presentation/20261130_23_T3ThemeSchemaPlan.md): 주 Step 12~13.
- [T4 효과/UI/Object 교체](DevelopmentPlanning/Roadmap02/Phase02/Presentation/20261130_24_T4PresentationReplacementPlan.md): 주 Step 14~15.

[Roadmap 02 · Phase 1 Step 8](DevelopmentPlanning/Roadmap02/Phase01/20261130_18_Step08ExecutionVerification.md): 수정 후 사용자 컴파일/전체 EditMode 1,198개 성공·예상 밖 오류/경고 없음과 현재 지문 대조 완료. 추가 필수 결함 실험 비해당, 수동 작업 없음. 다음은 Step 9이며 아래 과거 Step 8 대기를 대체한다.

[Roadmap 02 · Phase 1 Step 7](DevelopmentPlanning/Roadmap02/Phase01/20261130_17_Step07VerificationIntegration.md): 7-1~7-3 완료. 현재 검사 13종·변경 없는 호스트 5종 증거 재사용, 신규 오류 0·기존 GUID 6건, 예정/사용자 성공 1,198개 대조. 추가 필수 수동 작업 없음. Step 8도 완료했고 다음은 Step 9이며 아래 과거 Step 7 대기를 대체한다.

[Roadmap 02 JSON 깊이 경계 테스트 수정](DevelopmentPlanning/Roadmap02/Phase01/20261130_16_JsonDepthBoundaryTestFix.md): 수정 후 사용자 컴파일 성공·EditMode 1,198개 시도/성공과 예상 밖 Error/Warning 없음을 확인했다. 버그 수정 검증 완료이며 Step 7 통합 대조도 완료했고 Step 8 증거 대조도 완료했고 다음은 Step 9이다. Phase 1 전체 완료와 구분한다.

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
│     ├─ Phase01/
│     └─ Phase02/
│        └─ Presentation/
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

[Roadmap 01 · Phase 3 Step 1~10 완료](DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md): 두 테마/두 구성 실제 공급·공통 뷰/제작자 편집과 판정/실행 허용 기반을 검증했다. 컴파일/정상 1,089개·핵심 GUI 수정·새 5종 기대 실패·복원 후 전체 성공과 현재 지문을 최종 대조했다. Roadmap 01 완료, Roadmap 02 [Phase 1 실행 계획](DevelopmentPlanning/Roadmap02/Phase01/20261130_07_Roadmap02Phase01Plan.md)을 작성했고 Step 1~8 완료·Step 9 대기이며 실제 게임/진행 저장·확장 테마 구성요소 구현은 후속 범위이다.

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

## 현재 실행 결과

- [Roadmap 02 · Phase 1 Step 6](DevelopmentPlanning/Roadmap02/Phase01/20261130_15_Step06PolicyValidation.md): 6-1~6-5 실제 정책 데이터·불변 값/validator·순수 가격/주기 계산과 Unit Test/호스트 검증 준비 완료. C# 148개/asmdef 7개이며 수정 후 사용자 컴파일/EditMode 1,198개 성공을 확인했다. Step 8도 완료했고 다음은 Step 9이며 Phase 1은 미완료이다.

- [Roadmap 02 · Phase 1 Step 5](DevelopmentPlanning/Roadmap02/Phase01/20261130_14_Step05InputPresentation.md): 5-1~5-3 안전 영역/레이아웃·포인터/취소/피드백과 테마 T1~T4/Phase 2 구현 순서 정의 완료. 다음은 Step 6이며 필수 수동 작업은 없다.

- [Roadmap 02 · Phase 1 Step 4](DevelopmentPlanning/Roadmap02/Phase01/20261130_13_Step04ProductionPolicy.md): 4-1~4-3 개체별 주기·추가 구매/동종 진행·정확 합산과 차단/중단·실패 보존 정의 완료. 다음은 Step 5이며 필수 수동 작업은 없다.

- [Roadmap 02 · Phase 1 Step 3](DevelopmentPlanning/Roadmap02/Phase01/20261130_12_Step03PurchasePolicy.md): 3-1~3-3 변경 가능한 기하 가격·정확 비교/표시·단건 구매 실패/게시 규칙과 독립 기대값 정의 완료. 다음은 Step 4이며 필수 수동 작업은 없다.

- [Roadmap 02 · Phase 1 Step 2](DevelopmentPlanning/Roadmap02/Phase01/20261130_11_Step02Content.md): 2-1~2-3 콘텐츠/초기 수치·ID/참조·성장 목표와 독립 산술 시나리오 정의 완료. 필수 수동 작업 없음. Step 3~9/Phase 1 완료는 대기이다.

- [Roadmap 02 · Phase 1 Step 1](DevelopmentPlanning/Roadmap02/Phase01/20261130_10_Step01Scope.md): 1-1~1-3 선행 조사·재사용/변경 표·정책 목록·포함/후속 범위 정리 완료. 제품 구현/지원 활성화 없이 정적 대조했으며 필수 수동 작업은 없다. Phase 1은 미완료이다.

## 실행 계획

- [Roadmap 02 · Phase 1 실행 Task 계획](DevelopmentPlanning/Roadmap02/Phase01/20261130_07_Roadmap02Phase01Plan.md): 계획 작성 완료. Step 1~9는 선행 조사→콘텐츠/수치→가격→생산→입력/UI·표현 확장 순서→정책 검증/Unit Test→정적/회귀 통합→사용자 실행→최종 대조이며 현재 Step 1~8 완료·Step 9 대기이며 Step 6 준비도 완료했고 Step 7 통합 대조도 완료했고 다음은 Step 9 최종 대조이다. 수정 후 컴파일/EditMode 1,198개 성공 증거를 받았고 Step 8 전체 대조도 완료했다.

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
