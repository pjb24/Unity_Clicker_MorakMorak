# 작업 정보

## 작업명

Roadmap 01 · Phase 1 · Step 7 정적 검증 통합과 검사기 자체 테스트

## 작업 일자

20261126

## 작업 담당자

Codex

## 상태

완료 — 7-1~7-8의 도구·정상/오류 검출·현재 변경 검사·기존 문제 후속 추적 완료. 전체 프로젝트 무오류 상태와 Phase 1 전체 완료를 의미하지 않는다.

# 작업 목적

문서·구성·참조·순수 정책을 반복 검사하고 오류를 재현할 수 있는 비 Unity 검증 진입점을 제공한다. 미구현 영역과 기존 발견을 성공으로 숨기지 않는다.

# 작업 대상

[실행 계획](20261125_13_Roadmap01Phase01Plan.md)의 Step 7, `Tools/Validation`과 관련 Project Memory·진행 문서.

# 작업 전 상태

Step 1~6은 완료했다. 규칙·설계·기준 상태·수치·시간·식별자 검사기는 있었으나 전체 상대 링크·실제 asmdef/C# 검사·통합 실행·검사기 자체 정상/오류 프로젝트 검증은 분리되어 있었다. 제품 C#·실제 asmdef·제품 콘텐츠는 없었다. 기존 Renderer2D 미해석 GUID 6건은 해결하지 않은 상태였다.

# 조사 내용

AI 진입점·Project/작업 규칙·검증 규칙·코딩 스타일·실행 계획과 기존 검사기를 확인했다. 현행 기본 검사를 다시 실행하여 레거시 GUID 6건과 신규 오류를 구분할 기준을 확보했다. 실제 Assets/ProjectSettings 변경이나 Scene 내용·메타데이터·빌드 Scene 목록 조사는 수행하지 않았다. 기존 `기록.txt`는 대상에서 제외했다.

# 작업 내용

| 세부 Step | 산출물과 결과 |
|---|---|
| 7-1 | 기존 도구·현재 제품 미존재·금지 작업과 검사 공백 조사 |
| 7-2 | Test-StaticProject의 필수 문서·Feature 섹션·inline 상대 링크·필수 JSON 검사 |
| 7-3 | Baseline 비 Scene 직렬화 확장자와 GUID 진단 보완, KnownFindings 6건의 정확한 위치·후속 책임 등록 |
| 7-4 | 실제 asmdef/asmref 이름·GUID 참조·순환·방향·Editor/테스트 격리와 제한된 C# 규칙 검사 |
| 7-5 | 생성형 비 Scene fixture 40개, 실패 검출·입력 파일 SHA256 전후 보존 확인 |
| 7-6 | Invoke-Validation에서 8종 검사 계속 실행·정상/기존/신규/도구 오류 구분·엄격한 종료 코드 유지 |
| 7-7 | 실행·출력·정확한 소스 예외·한계·사용자 Scene/컴파일 확인 절차 작성 |
| 7-8 | 통합 결과·Task·Memory·로드맵·실행 계획의 완료/후속 상태 기록 |

현재 소스 예외는 없다. 예외는 정확한 파일·규칙·줄·토큰·사유가 일치해야 하며 사용되지 않는 예외는 오류이다. 실제 C#·asmdef가 없다는 사실은 결과에 따로 표시한다. 제품 콘텐츠는 미구현이며 호스트 정책 fixture를 제품 콘텐츠 검사로 보고하지 않는다.

# 영향 범위

`Tools/Validation`의 새 통합/구조/자체 검사·정책·기존 발견 목록·안내와 Baseline 확장자/진단 보완, Project Memory·Tasks·로드맵. Unity 에셋·설정·패키지·Scene·제품 C#은 변경하지 않았다.

# 검증 내용

Windows PowerShell 5.1에서 프로젝트 루트 기준으로 실행한다. Bypass는 해당 자식 프로세스의 스크립트 실행에만 적용한다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_12_Step07StaticValidation.json
```

도구별 범위·개별 명령·한계는 [검증 안내](../../../../../Tools/Validation/README.md)를 따른다. 통합 명령의 종료 코드 1도 JSON 결과를 확인해야 하며 성공으로 덮어쓰지 않는다.

자체 테스트는 임시 폴더에 일반 Markdown/JSON/meta/asmdef/asmref/C# 텍스트/비 Scene 에셋 fixture만 생성했다. Scene 파일은 fixture로도 생성하지 않았다. 정상·링크/섹션 오류·JSON 구문/구조·GUID 중복/누락/미해석·manifest/lock 불일치·입력 참조·어셈블리 순환/방향/격리·C# null/시각/수치/테마/플랫폼 규칙·예외를 검사했다. 통합기는 정상/기존 문제/신규 문제/잘못된 도구 출력의 4개 고정 대역 사례로 종료 코드와 8종 계속 실행을 검증했다.

각 fixture 실행 전후 SHA256을 비교하고 정리할 절대 경로가 워크스페이스의 `.utmp` 하위인지 확인한 후 삭제했다. 실제 프로젝트를 결함 상태로 바꾸지 않았다. PowerShell 구문·JSON·새 Task 필수 섹션·링크·공백·Step 상태도 정적으로 확인했다.

# 검증 결과

- 검사기 자체 호스트 테스트 40/40 통과, 입력 파일 보존 40개 확인. Unity 제품 NUnit 결과가 아니다.
- Rules·System 설계 그래프·문서/실제 소스 구조 검사는 오류 0. 실제 제품 C#/asmdef는 0개이며 컴파일을 검증했다고 보고하지 않는다.
- 호스트 수치 88개·시간 89개·식별자 204개 사례 통과. 제품 Unit Test와 분리한다.
- 전체 통합 결과는 **KnownFindingsOnly / 종료 코드 1**, 신규 발견 0·기존 미해석 GUID 6건이다. [통합 JSON](20261126_12_Step07StaticValidation.json)에 각 자식 종료 코드·전체 보고서·기존/신규 분류를 보존한다.
- 기존 6건은 [발견 목록](../../../../../Tools/Validation/KnownFindings.json)의 정확한 Renderer2D 경로·GUID와 후속 책임으로 추적한다. 설치된 URP 정의와 레거시 직렬화 필드/fileID·타입을 정적으로 대조한 후 이전 필요 여부를 결정해야 한다. 단순 삭제·GUID 치환으로 해결 처리하지 않았다. [최초 조사](20261125_16_Step01ProjectAudit.md)와 연결한다.

정상/오류 재현·명령·현재 변경 검사·기존 오류의 명시적 후속 추적이라는 Step 7 조건을 충족했다. 전체 프로젝트 검사의 오류가 0이라는 주장은 하지 않는다. 제품 타입 검토·컴파일·Unity/기기 실행은 미실행이며 어휘 검사가 대체하지 않는다.

# 후속 작업

다음은 Step 8의 최소 순수 정책 코드·EditMode NUnit 작성 및 사용자 실행 결과 확인이다. Step 9에서 전체 완료 조건과 증거를 대조한다. 레거시 GUID 6건은 별도 에셋 참조 조사 대상으로 유지하며 다음 검증에서도 숨기지 않는다.

현재 필수 수동 작업은 없다. 향후 제품 코드 변경의 컴파일·NUnit·빌드와 Scene 작업은 사용자가 수행한다. Scene 변경이 필요한 경우 사용자가 대상 Scene을 열어 Missing Script/참조·표현 연결·Build Profiles Scene 목록을 확인하고 해당 Task에 결과를 제공한다. [절차 안내](../../../../../Tools/Validation/README.md)는 수동 검증 완료를 의미하지 않는다. AI는 Editor·빌드·Test Runner·Scene 관련 실행/검사를 수행하지 않았다.

# 관련 문서

- [검증 안내](../../../../../Tools/Validation/README.md)
- [정적 검사 정책](../../../../../Tools/Validation/ValidationPolicy.json)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [Project Memory](../../../../00_Project/PROJECT_MEMORY.md)
- [일반 Task 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Phase 1 실행 계획](20261125_13_Roadmap01Phase01Plan.md)
- [4자리 식별자 정책](20261126_11_FourDigitIdentifierPolicy.md)
- [최초 프로젝트 조사](20261125_16_Step01ProjectAudit.md)

# 작성 완료 기준

7-1~7-8 산출물·검증 결과·엄격한 실패 상태·기존 문제의 후속 책임·미구현과 사용자 확인 경계를 기록했다. Phase 1 전체는 Step 8~9 완료 전까지 진행 중이다.
