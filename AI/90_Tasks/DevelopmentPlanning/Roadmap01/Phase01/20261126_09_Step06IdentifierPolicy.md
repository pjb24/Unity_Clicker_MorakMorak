# 작업 정보

이 기록과 검증 JSON은 최초 프로필 1의 완료 증거이다. 현재 유효한 식별자는 공통 카테고리 prefix + 0001~9999 고정 4자리 번호이며 [최신 수정 기록](20261126_11_FourDigitIdentifierPolicy.md)을 따른다. 아래의 의미별 개체명 예시와 132개 결과는 과거 이력으로 보존한다.

## 작업명

Roadmap 01 · Phase 1 · Step 6 식별자·게임별 데이터 구분 계약 확정

## 작업 일자

20261126

## 작업 담당자

Codex

## 상태

완료 — 6-1~6-7의 설계·호스트 검증 완료. Phase 1 전체와 제품 NUnit 실행은 미완료.

# 작업 목적

사람이 읽을 수 있는 식별자를 사용하고, 표현 변경과 게임별 데이터 혼용으로 진행 데이터가 손상되는 일을 막을 계약을 정한다.

# 작업 대상

[실행 계획](20261125_13_Roadmap01Phase01Plan.md)의 Step 6, Project 정책·프로필, 관련 System·Feature·네이밍 규칙과 비 Unity 호스트 검증 도구.

# 작업 전 상태

Step 1~5는 완료했다. 식별자 문법·정의 입력·저장 키·schema와 구성 revision의 구분·rename 책임은 후속 결정으로 남아 있었다. 제품 콘텐츠·저장 구현·정책 NUnit 코드는 아직 없었다.

# 조사 내용

AI 진입 문서·Project·Rules·실행 계획, GameConfiguration·SaveData, FeatureConfiguration·LocalSave와 수치/시간 프로필을 확인했다. 기존 논리 System 10개·예정 어셈블리 8개·Feature 30개 경계와 시간 원장/정확 수치 보존 계약을 유지한다. 사용자 요청에 따라 읽기 쉬운 이름을 코드와 데이터 식별자 모두에 적용한다. Scene·사용자 에셋 변경·기존 `기록.txt`는 조사/변경 대상에서 제외했다.

# 작업 내용

| 세부 Step | 결과 |
|---|---|
| 6-1 | 소문자 의미 slug와 `resource.main-currency` 형식, 유일성·대소문자·무음 보정 금지 확정 |
| 6-2 | 정의 필드·bool/정수/배열 타입·중복·expectedKind 참조·기존 30개 Feature의 영구 ID 대응 확정 |
| 6-3 | `(gameId, slotId)` 소유와 고정 접두사 상대 키, 표시 이름·테마 변경 시 키 유지 확정 |
| 6-4 | 최소 저장 봉투·독립 schema·contentRevision와 호환 실패 시 원본 보존 확정 |
| 6-5 | 일대일 rename 계획의 모호성/순환 거부·기능 Off 데이터 보존·후속 이전 책임 구분 |
| 6-6 | 고정 fixture 132개·입력 보존·3개 임시 결함·기존 정책 회귀 검사 |
| 6-7 | 관련 정의·계획·로드맵 동기화와 완료 판정 |

[정책](../../../../00_Project/IDENTIFIER_POLICY.md)과 [프로필](../../../../00_Project/IDENTIFIER_POLICY.json)이 계약 원본이다. 기능 slug는 기존 문서와 명시적으로 대응하며 문서명·System·C# 이름을 일괄 개명하지 않았다. 테마 레지스트리는 검증 예시이며 제품 테마 등록 완료가 아니다. 호스트 모델은 실제 저장·rename 실행이나 완전한 payload 검증을 구현하지 않는다.

# 영향 범위

Project·Coding Style·GameConfiguration/SaveData/GameState·FeatureConfiguration/LocalSave·Roadmap·Tasks와 `Tools/Validation`. Assets·ProjectSettings·Packages·Scene은 수정하지 않았다.

# 검증 내용

Windows PowerShell에서 아래 명령을 실행한다. Bypass는 해당 자식 프로세스의 스크립트 실행에만 적용하며 시스템 정책을 변경하지 않는다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-IdentifierPolicy.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-RuleDocuments.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-Architecture.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-NumericPolicy.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-TimePolicy.ps1
```

식별자 fixture는 정상·문법·길이 경계·공백·Unicode·대소문자·중복·없는 참조·다른 종류 참조·필수 필드/타입·게임/슬롯 분리·경로 탈출·표현 변경 안정성·버전/소유 불일치·rename 오류를 포함한다. 입력 JSON을 전후 비교하여 정상/실패 모두에서 변경하지 않는지 확인한다. 실제 game registry·콘텐츠 에셋은 없으므로 제품 데이터 통과로 보고하지 않는다.

검사기 임시 사본에 게임 ID 누락·대문자 허용·콘텐츠 참조 검사 생략 결함을 각각 넣고 비정상 종료 및 실패 사례를 확인했다. 실제 스크립트는 변경하지 않았으며 검증 뒤 임시 사본을 삭제했다. 추가로 Markdown 상대 링크·문서 상태·Task 필수 섹션·PowerShell 구문·공백을 정적으로 확인했다.

# 검증 결과

- 식별자 132/132 통과, 예상 오류 105개·입력 보존 검사 132개, Feature 대응 30개.
- 임시 결함은 게임 ID 누락 5개·대문자 허용 5개·참조 검사 생략 2개 사례에서 실패했고 각 종료 코드는 1이었다.
- Rules 8문서/85섹션, Architecture 10 System/8 예정 어셈블리/30 Feature/130섹션 검사를 통과했다. 수치 88개·시간 89개 호스트 사례도 통과했다.
- 상세 정적 결과와 범위는 [검증 증거](20261126_09_Step06IdentifierValidation.json)에 기록한다. 호스트 모델 결과는 제품 NUnit·Unity 컴파일·플랫폼 파일 시스템 검증 결과가 아니다.
- 기존 비 Scene 에셋의 미해석 레거시 GUID 6건은 이번 변경 범위 밖이며 해결로 표시하지 않았다. 근거는 [Step 1 기록](20261125_16_Step01ProjectAudit.md)이다.

Step 6 완료 조건인 식별자·데이터 구분·버전·향후 호환 책임 문서화를 충족했다. 필수 수동 작업은 없다. 빌드·Unity Test Runner·Scene 작업은 수행하지 않았다.

# 후속 작업

다음은 Step 7 정적 검증 통합이다. Step 8에서 순수 제품 정책 코드·NUnit 사례를 작성하고 사용자 Test Runner 결과를 확보한다. Phase 2는 구성 적용/On-Off 호환을, Phase 3은 실제 테마·게임 등록을, Roadmap 03은 저장 payload·내구성·복구·이전과 영수증 세대/중복 정산 보장을 구현·검증한다. Phase 1 전체는 Step 7~9 완료 전까지 진행 중이다.

# 관련 문서

- [식별자 정책](../../../../00_Project/IDENTIFIER_POLICY.md)
- [프로젝트 설계](../../../../00_Project/ARCHITECTURE.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [SaveData](../../../../02_Systems/SaveData.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [일반 Task 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Phase 1 실행 계획](20261125_13_Roadmap01Phase01Plan.md)
- [시간 계약](20261126_08_Step05TimePolicy.md)
- [수치 계약](20261126_07_Step04NumericPolicy.md)

# 작성 완료 기준

Step 6의 분할 작업·계약 원본·검증 명령과 실제 결과·후속 책임을 기록했으며 실행하지 않은 Unity 검증은 완료로 계산하지 않는다.
