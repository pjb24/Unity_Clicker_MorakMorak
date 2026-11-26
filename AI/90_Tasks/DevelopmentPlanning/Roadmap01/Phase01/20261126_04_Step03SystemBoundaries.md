# 작업 정보

## 작업명

Roadmap 01 · Phase 1 · Step 3 시스템 경계와 공통 계약 구체화

## 작업 일자

20261126

## 작업 담당자

Codex

## 상태

Step 3-1~3-7과 Step 3 전체 완료. 문서 설계 완료이며 제품 구현·테스트 실행 완료를 의미하지 않는다.

# 작업 목적

신규 논리 System을 정의하고 공통 게임 로직·테마·파생 게임 설정의 책임, 상태 소유권과 후속 구현의 검증 경계를 확정한다.

# 작업 대상

Architecture·Project Memory, System 문서 10개와 진입 안내, Feature 30개의 담당 연결, 설계 그래프·검증 도구와 Phase 1 계획·진행 상태.

# 작업 전 상태

Step 1~2는 완료했다. Architecture에는 목표 방향과 기능 의존 관계만 있었으며 구체 System·공통 입출력·초기화·참조 경계가 미정이었다. Systems에는 README만 있었고 Feature의 관련 System도 미정이었다. 제품 코드는 신규 구현하지 않은 상태이다.

# 조사 내용

프로젝트 설계·유효한 작업 규칙·Project Memory, Systems 안내와 System 문서/Task 템플릿을 확인했다. Feature 30개의 정의·의존성·결과를 대조하고 특히 기능 체크값과 실제 상태, 조건 기록과 통계 화면, 자동 생산과 구매, 아이템 소비와 효과 적용의 경계를 검토했다.

# 작업 내용

| 세부 Step | 수행 내용 | 산출물 | 상태 |
|---|---|---|---|
| 3-1 | 기능·독립 책임과 데이터 소유 범위 정리 | System 10개·Feature 담당 30개 연결 | 완료 |
| 3-2 | 세션과 순수 상태·기록·조건·조회 경계 정의 | 단일 게시 루트·후보 전이 계약 | 완료 |
| 3-3 | 설정·테마·입출력·초기화·실패 계약 정의 | Architecture, 각 System 입출력 | 완료 |
| 3-4 | 예정 어셈블리와 포트·참조 방향 정의 | 어셈블리 8개 설계 그래프 | 완료 |
| 3-5 | 순수 정책·외부 대역·테스트 단계 정의 | Architecture 테스트 경계·사례 | 완료 |
| 3-6 | 관련 정의·진입 링크·현재 결정 갱신 | Systems 안내·Feature·Memory | 완료 |
| 3-7 | 그래프·템플릿·링크·범위 정적 검증 | 검사기·결과 JSON·완료 상태 | 완료 |

## 책임과 기존 정의의 대조

| 검토 항목 | 설계에 반영한 근거 |
|---|---|
| 설정/실제 상태/실행 조건 분리 | GameConfiguration, FeatureAvailability와 GameState의 계약 구분 |
| 공통 로직의 테마 독립 | Core·Application에 Unity/표현 참조 금지, GamePresentation의 테마 매핑 |
| 단일 상태 소유권 | GameSession만 라이브 루트 게시; GameState·ProgressRecords는 순수 후보 반환 |
| 자동 생산/자동화 구매 독립 | 별도 전이 진입점; 생산이 구매 핸들러를 호출하지 않음 |
| 조건 기록/통계 화면 독립 | ProgressRecords·ConditionEvaluation을 StatisticsQuery·화면과 분리 |
| 업적/보너스 독립 | 같은 조건 결과를 각 활성 핸들러가 소비; 업적 화면을 보너스 의존성으로 추가하지 않음 |
| 인벤토리/효과 실패 | 소비·효과가 같은 전이 후보에 포함되고 실패 후보는 게시하지 않음 |
| 저장/세션 상태 분리 | SaveData는 복원 후보·내구성 결과만 전달; 라이브 적용은 GameSession |
| 데이터 소유권/참조 방향 구분 | 논리 서비스 포트, 값 스냅샷 전달, 예정 컴파일 참조를 구분 |
| 후속 정책 침범 방지 | 수치·시간·ID, 기본 체크값·라이브 변경·저장 호환·실제 테마 형식은 각 예정 단계에 유지 |

GameState의 범위는 도메인 값과 전이의 논리적 묶음이다. 이를 단일 거대 클래스 구현으로 확정하지 않았다. 각 기능의 내부 핸들러와 실제 타입은 해당 기능의 구현 단계에서 구체화한다. 협력 System의 문서 링크는 상호 참조할 수 있으며 그 자체를 호출 그래프의 순환으로 취급하지 않는다.

## Unit Test 준비 범위

순수 판정·전이·기록·조건·조회에는 값 입력을, 세션에는 clock/random/save 대역을 전달할 경계를 정했다. 구성 오류·순환·체크값 보존·실패 후보 미게시·기록/통계 분리 등 테스트 사례와 작성·실행 단계를 Architecture에 연결했다. 실제 수치 기대값과 시간 단위는 Step 4~6에서 확정한다. 이번 문서 작업에 형식적인 게임 Unit Test를 추가하지 않았다.

## 수동 작업

없음. 현재 작업은 책임·계약 문서와 설계 그래프의 정적 검증으로 완료할 수 있다. 실제 포트·화면·Bootstrap의 Scene 연결은 제품 구현 후 사용자 작업 절차로 안내할 대상이며 이번 Step에서 수행하거나 요구하지 않는다.

# 영향 범위

Project·Systems·Features의 책임 연결, Tasks·Roadmap의 상태와 검증 도구. Feature 동작 규칙 자체는 바꾸지 않고 관련 System 절만 갱신했다. 실제 C#·asmdef·Scene·Assets·Packages·ProjectSettings·APK는 수정하지 않았다.

# 검증 내용

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-Architecture.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-RuleDocuments.ps1
```

설계 검사기는 System 문서의 템플릿 섹션, 실제 Feature의 주 담당 1개 배정과 링크, 미지정/중복 대상, 시스템·어셈블리 그래프의 미지 참조·자기 참조·순환, Runtime의 Editor/Test 참조와 순수 계층의 플랫폼 참조를 검사한다. actual asmdef 검사가 아닌 예정 설계 그래프 검사이다.

별도 임시 JSON에 시스템 순환·어셈블리 순환·알 수 없는 참조·Runtime→Editor/Test·순수→플랫폼·Feature 중복 담당의 결함을 넣어 여섯 오류 종류의 실패 검출을 확인했다. 실제 설계 맵은 손대지 않았으며 임시 fixture는 제거했다.

# 검증 결과

- System 10개·예정 어셈블리 8개·Feature 주 담당 30개·System 템플릿 섹션 130개 검사 통과, 오류 0건·종료 코드 0.
- 여섯 오류 종류의 임시 fixture는 종료 코드 1로 검출했다. [기계 판독 결과](20261126_04_Step03ArchitectureValidation.json)를 저장했다.
- 전체 상대 링크 515개, Step 3 완료 항목 7개와 Step 4 대기 상태 검사를 통과했다. 기존 규칙 문서 8종·필수 섹션 85개·링크 57개 회귀 검사도 통과했다. 변경 문서 공백 검사와 `git diff --check -- AI Tools`를 통과했다.
- 책임·미정 정책·기존 Feature와의 의미 대조는 위 검토 표로 기록했다. 그래프 검사만으로 동작 정합성을 증명했다고 판단하지 않는다.
- Unity Editor·빌드·Test Runner·Scene 작업은 수행하지 않았다. 게임 Unit Test는 테스트 경계 설계 상태이며 실행 결과가 아니다.

# 후속 작업

Step 4의 수치 범위·정밀도·연산 계약을 결정한다. Step 5~6 공통 정책, Step 7~8 검증 확장, Phase 2~3 기능 구성·테마 구현과 후속 게임 기능 구현이 남아 있다. 기존 레거시 GUID와 화면 방향·식별자 정책 항목도 유지한다.

# 관련 문서

- [Phase 1 실행 계획](20261125_13_Roadmap01Phase01Plan.md)
- [Architecture](../../../../00_Project/ARCHITECTURE.md)
- [설계 맵](../../../../00_Project/ARCHITECTURE_MAP.json)
- [Systems 안내](../../../../02_Systems/README.md)
- [Project Memory](../../../../00_Project/PROJECT_MEMORY.md)
- [구조 검사기](../../../../../Tools/Validation/Test-Architecture.ps1)
- [System 문서 템플릿](../../../../99_Templates/SYSTEM_DOCUMENT_TEMPLATE.md)
- [System Task 템플릿](../../../../99_Templates/SYSTEM_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Step 2 작업 규칙 확정](20261126_02_Step02ProjectRules.md)

# 작성 완료 기준

요청한 Step의 설계 산출물과 검증 증거를 기록하고 미구현·미검증 범위를 명시한다. System 자체의 책임 정의는 System 문서에서 관리한다.
