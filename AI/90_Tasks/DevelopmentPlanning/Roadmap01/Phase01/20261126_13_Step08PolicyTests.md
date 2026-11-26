# 작업 정보

20261127 최종 완료: 결함 3종의 예상 실패·상태 None·복원 후 389개 성공을 사용자 보고로 확인했다. [최종 완료 기록](20261127_01_Phase01Completion.md)을 따른다. 아래 준비/실행 대기 기록은 당시 이력으로 보존한다.

## 작업명

Roadmap 01 · Phase 1 · Step 8 정책 C#·NUnit 작성 및 사용자 실행 대기

## 작업 일자

20261126

## 작업 담당자

Codex — 코드·정적 검사·실행 안내. 사용자 — Unity 컴파일·Test Runner·결함 실패/복원 확인.

## 상태

완료 — 20261127 사용자 상세 로그로 결함 3종의 올바른 실패, 상태 None, 복원 후 전체 389개 성공까지 확인했다. 기존 기본 컴파일/389개 성공 보고와 합쳐 8-8~8-9를 완료했다. XML은 미제공이며 검증 규칙이 허용하는 사용자 원문/환경을 실행 증거로 채택했다. 별도 발견/건너뜀 수는 미보고로 남긴다.

# 작업 목적

별도 검증 스크립트로 확인했던 수치·시간·식별자 규칙을 실제 프로젝트 C#으로 작성하고, 같은 입력과 기대 결과로 NUnit 테스트를 실행할 수 있게 준비한다.

# 작업 대상

[실행 계획](20261125_13_Roadmap01Phase01Plan.md)의 Step 8, `Assets/MorakMorak`의 정책·Editor·EditMode 테스트와 실제 asmdef, `Tools/Validation` 정적 분석과 관련 정의/진행 문서.

# 작업 전 상태

Step 1~7은 완료했다. 실제 제품 C#/asmdef와 NUnit은 없었고 수치 88개·시간 89개·식별자 204개의 고정 입력/기대 결과를 별도 스크립트에서 확인했다. 사용자 Unity 실행을 대신할 수 없는 결과라는 점을 확인했다. 기존 레거시 GUID 6건은 남아 있었다.

# 조사 내용

AI 진입점·Project/Rules·실행 계획·확정 정책·기존 검증기·입력 사례와 설치된 Unity 6000.3.5f2의 참조 DLL/NUnit을 확인했다. 새 패키지를 추가하지 않았다. Scene·빌드 Scene 목록·Scene 메타데이터·기존 `기록.txt`는 읽거나 변경하지 않았다. 기존 사용자 에셋·ProjectSettings 변경도 보존했다.

# 작업 내용

| Step | 산출물과 상태 |
|---|---|
| 8-1 | 예정 8개 중 실제 asmdef 7개·새 파일/폴더 meta 구성; Bootstrap은 미생성 |
| 8-2 | ExactValue·NumericBudget·NumericPolicy·NumericSavePolicy·NumberFormatter 작성 |
| 8-3 | TimePolicy·불변 PendingTimeState·ClockCaptureState 작성 |
| 8-4 | IdentifierCatalog·IdentifierPolicy의 4자리/분류/정의/봉투/rename 검사 작성 |
| 8-5 | 기존 사례 381개와 추가 상태 보존/레지스트리 사례 8개를 실제 NUnit에 연결 |
| 8-6 | 실제 소스 18개·어셈블리 7개의 구문·타입/참조·격리·금지 소스 검사 |
| 8-7 | 결함 3종을 메모리상으로 타입 검사하고 사용자 적용/복원 Editor 메뉴 작성 |
| 8-8 | 사용자 Unity 컴파일·기본/결함/복원 실행 대기 |
| 8-9 | 사용자 XML/로그 검토·필요한 수정·완료 판정 대기 |

실제 런타임 코드는 Contracts·Core·Application·Infrastructure·Presentation에 나눴다. Editor 메뉴와 NUnit은 각각 Editor 전용 어셈블리에 격리했다. 표시 정책 테스트를 위해 Tests.EditMode→Presentation 참조를 설계 맵에도 반영했다. 런타임이 테스트/Editor를 참조하지 않는다.

이는 공통 정책과 불변 후보 계산이다. 전체 GameSession·생산/구매 기능·물리 저장 파일·Unity 시계 어댑터·Scene 연결은 구현하지 않았다. NumericSavePolicy는 숫자 하나의 정확한 표현만 담당하고 저장 내구성을 주장하지 않는다. ID 검사는 정의/헤더/이전 계획의 후보 검사이며 실제 저장 이전은 후속 구현이다.

# 영향 범위

새 정책/Editor/테스트 C# 18개·asmdef 7개와 메타데이터, 정적 분석 도구, 정책의 구현 상태와 Memory/Architecture/실행 계획/로드맵. 기존 에셋·패키지·ProjectSettings·Scene은 변경하지 않았다.

# 검증 내용

정적 검증은 Windows PowerShell에서 실행한다. Bypass는 자식 프로세스에만 적용한다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_13_Step08StaticValidation.json
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-CSharpAnalysis.ps1
```

새 분석기는 설치된 Roslyn의 구문·타입 분석 API와 Unity/.NET 4.8 API·netstandard facade·설치된 NUnit의 메타데이터를 읽는다. 어셈블리별 실제 참조와 noEngineReferences·테스트 격리를 반영한다. 컴파일러 실행 파일·DLL 출력·Unity·테스트 메서드를 실행하지 않는다. 분석 라이브러리용 Visual Studio Vectors DLL 경로는 [도구 안내](../../../../../Tools/Validation/README.md)에 명시한다. 실제 Unity 컴파일/실행은 별도 확인 대상이다.

NUnit은 `Tools/Validation/Fixtures`의 기존 입력과 독립 기대값을 그대로 읽으며 새 C# 정책을 호출한다. 테스트 전후 입력 문서·값을 비교하고 오류 코드도 검사한다. 별도 스크립트를 다시 실행하여 C# 테스트의 기대값을 만들지 않는다. 테스트 데이터 JSON 독서는 테스트 어셈블리에만 있으며 제품 저장 파서로 사용하지 않는다.

AI는 아래 결함을 소스 파일 변경 없이 분석기 메모리상에 적용하여 구문·타입 오류가 없는지 확인했다. 이 결과는 NUnit 실패 검출을 확인한 결과가 아니다. 실제 검출·원복은 아래 사용자 절차로 확인해야 한다.

| 결함 | 실제 변경 예 | 실패해야 하는 선택 테스트 |
|---|---|---|
| 작은 덧셈 누락 | 덧셈의 오른쪽 항을 생략 | `Numeric_huge_plus_one_ExpectedValue` |
| 만료가 한 박자 늦음 | 만료 비교 `>= 0`을 `> 0`으로 변경 | `Time_timer_at_end_ExpectedValue` |
| 게임별 저장 키 혼합 | gameId 대신 고정 shared 경로 사용 | `Identifier_Save_key_morakmorak_main_ExpectedValue` |

이 3종은 `Test-CSharpAnalysis.ps1 -Mutation DropSmallAddition`, `-Mutation LateExpiry`, `-Mutation SharedGameKey`로 정적 형태만 재확인할 수 있다. 원본 C#을 쓰거나 테스트를 실행하지 않는다. Editor 메뉴의 결함 문자열도 같은 코드에 대응한다.

## 사용자 실행 순서

1. Unity 6000.3.5f2에서 프로젝트를 열고 import/컴파일이 끝날 때까지 기다린다. Console의 컴파일 오류 유무를 확인한다. Scene을 수정하거나 빌드할 필요는 없다.
2. `Window > General > Test Runner`의 **EditMode**에서 `MorakMorak.Tests.EditMode`를 대상으로 전체 실행한다. 예상은 **389개**(수치 88 + 시간 89 + ID 204 + 추가 8)이며 실제 발견 수를 기록한다. 0개 발견·컴파일 오류·실패·건너뜀은 통과로 보지 않는다. 결과 XML을 `.utmp/Step08-Baseline.xml` 등에 저장한다.
3. 아래 메뉴를 한 번에 하나씩 적용한다. 각 적용 후 자동 컴파일이 끝나면 위 표의 해당 테스트 **하나만** 선택 실행한다. 세 경우 모두 **실패해야 정상적으로 결함을 검출한 것**이다. 각각 결과 XML과 실패 이름을 남긴다.
   - `MorakMorak > Policy Tests > 1 Apply - Drop small addition`
   - `MorakMorak > Policy Tests > 2 Apply - Late expiry`
   - `MorakMorak > Policy Tests > 3 Apply - Shared game key`
4. 매 결함 검사 뒤 `MorakMorak > Policy Tests > 4 Restore original code`를 실행한다. 다음 결함 적용도 기존 결함을 먼저 복원하지만, 각 단계에서 명시적으로 복원하고 컴파일을 기다리는 절차를 권장한다. 적용 중에는 원본이 `Library/MorakMorakPolicyMutation.json`에 보존된다. 중간에 다른 소스 편집이 있으면 덮어쓰지 않고 중단하므로 안내된 원본/변경 내용을 보존하여 병합해야 한다.
5. 모두 끝나면 `5 Show mutation status`가 **None**인지 확인하고 전체 EditMode를 다시 실행한다. 예상 389개가 모두 통과하고 실패·건너뜀이 없어야 한다. 최종 XML을 `.utmp/Step08-Restored.xml` 등에 저장한다. 기본/결함/복원 결과를 아래 형식으로 제공한다.

```text
Unity Editor: 6000.3.5f2
컴파일: 성공 또는 Console 오류
기본 EditMode: 발견 / 실행 / 통과 / 실패 / 건너뜀
기본 XML:
Drop small addition: 선택 테스트 이름 / 실패 여부 / XML
Late expiry: 선택 테스트 이름 / 실패 여부 / XML
Shared game key: 선택 테스트 이름 / 실패 여부 / XML
Mutation status: None
복원 후 EditMode: 발견 / 실행 / 통과 / 실패 / 건너뜀
복원 후 XML:
Console 로그 또는 오류:
```

결함 적용은 사용자 메뉴 선택으로만 시작한다. import/build/test 콜백에서 자동 적용하지 않으며 Scene에 접근하지 않는다. AI는 이 메뉴를 실행하지 않았다.

# 검증 결과

## 20261126 사용자 기본 실행 보고

- Unity Script Compilation: 성공, 예상치 못한 Error/Warning 없음.
- EditMode: 사용자 보고상 389개 시도 및 389개 성공, 예상치 못한 Error/Warning 없음.
- 근거: 사용자 제공 실행 보고. 결과 XML·별도 발견/건너뜀 수·결함 3종 실패 검출·복원 후 재실행은 이번 보고에 포함되지 않았다. 추가 결과로 확대하지 않는다.

아래 정적 검사와 준비 상태는 최초 작성 시점의 기록이며, 현재 기본 컴파일·389개 실행은 위 사용자 보고로 확인했다.

- 실제 C#의 어셈블리별 정적 구문·타입 분석: 어셈블리 7개·소스 18개, 오류/경고 0. Unity 컴파일 성공을 뜻하지 않는다.
- 실제 asmdef 참조·Editor/테스트 격리·금지 소스 검사: 통과. 사용자 요청의 `?.` null 체크를 사용하지 않았다.
- 결함 3종의 메모리상 구문/타입 분석: 오류/경고 0, 파일 변경·NUnit 실행 없음. 실제 실패 검출/복원은 미확인이다.
- 통합 실행은 [정적 결과 JSON](20261126_13_Step08StaticValidation.json)을 따른다. 기존 미해석 GUID 6건을 별도 추적하며 무오류 전체 통과로 숨기지 않는다. 별도 검증 스크립트의 사례와 검사기 자체 테스트 통과를 제품 NUnit 통과로 기록하지 않는다.
- NUnit 예상 389개를 작성했다. **실제 발견·실행·통과 수는 미확인**이며 사용자 결과 XML을 아직 받지 않았다. Unity Editor·빌드·Test Runner·Scene 작업을 AI가 실행하지 않았다.
- [준비 상태와 소스 SHA256](20261126_13_Step08Preparation.json)에 예상 사례 수·사용자 결과 미확인·원본 소스 지문을 기록했다. 테스트 이름 381개의 중복 없음과 결함 선택 테스트 3개의 존재도 정적으로 확인했다.

# 후속 작업

기본 컴파일·389개 통과 보고를 반영했다. 남은 8-8의 결함 실패/복원 결과와 XML을 확보한 뒤 8-9에서 최종 검토한다. 정상·결함 실패·복원 증거를 확보해야 Step 8 완료를 판정할 수 있다. 이후 Step 9에서 Phase 1 최종 조건을 대조한다. 기존 GUID 6건과 전체 게임/저장/플랫폼 구현은 별도 후속 책임을 유지한다.

# 관련 문서

- [Architecture](../../../../00_Project/ARCHITECTURE.md)
- [수치 정책](../../../../00_Project/NUMERIC_POLICY.md)
- [시간 정책](../../../../00_Project/TIME_POLICY.md)
- [식별자 정책](../../../../00_Project/IDENTIFIER_POLICY.md)
- [검증 도구 안내](../../../../../Tools/Validation/README.md)
- [일반 Task 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Phase 1 계획](20261125_13_Roadmap01Phase01Plan.md)
- [Step 7 검사 도구](20261126_12_Step07StaticValidation.md)

# 작성 완료 기준

현재 수행한 코드/정적 검사와 남은 사용자 실행을 구분하여 기록한다. 이 기록의 작성과 코드 준비를 Step 8 전체 완료·NUnit 통과로 계산하지 않는다.
