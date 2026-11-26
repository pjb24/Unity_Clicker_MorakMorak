# 작업 정보

## 작업명

Roadmap 01 · Phase 1 · Step 2 작업 규칙과 Project Memory 확정

## 작업 일자

20261126

## 작업 담당자

Codex

## 상태

Step 2-1~2-6과 Step 2 전체 완료. Phase 1 전체는 진행 중이며 다음 작업은 Step 3이다.

# 작업 목적

템플릿만 존재하던 작업 규칙을 실제 적용 문서로 작성하고 현재 유효한 결정·미정 범위를 Project Memory로 연결한다.

# 작업 대상

Rules 7종, Project Memory, Rules 안내, Phase 1 계획·진행 상태와 문서 정적 검증 도구.

# 작업 전 상태

Step 1은 사용자 기본 실행 확인까지 완료되었다. 실제 Rules 7종과 Project Memory는 없었고 대응 템플릿만 존재했다. 기존 에셋·설정의 사용자 변경과 미추적 파일은 이번 작업에서 수정하지 않았다.

# 조사 내용

AI·Project·Rules 진입 문서, 프로젝트 개요·Architecture, 규칙 템플릿 7종과 Project Memory 템플릿, Task·Templates 안내 및 일반 Task 템플릿을 확인했다. Step 1 조사와 사용자 실행 결과, Phase 1의 Step 2 완료 조건을 대조했다. 프로젝트 자체 C#·asmdef가 없어 기존 코드 스타일을 침해하지 않는 기본 작성 기준을 정했다.

# 작업 내용

| 세부 Step | 실제 수행 내용 | 산출물 | 상태 |
|---|---|---|---|
| 2-1 | 필수 문서와 실제 파일 대조, 지시·기존 결정 확인 | 누락 8종과 적용 경계 확인 | 완료 |
| 2-2 | 명명·파일 배치·구현 범위·재사용·참조 방향 확정 | CODING_STYLE, IMPLEMENTATION_RULE | 완료 |
| 2-3 | 이벤트 의미·구독 수명·실패·로그 기준 확정 | EVENT_RULE, LOGGING_RULE | 완료 |
| 2-4 | AI 역할·조사 증거·정적 검증·Unit Test 기준 확정 | AI_RULE, INVESTIGATION_RULE, VERIFICATION_RULE | 완료 |
| 2-5 | 현재 결정과 사실의 원본 연결, 미정 범위 표시 | PROJECT_MEMORY, Rules 안내 | 완료 |
| 2-6 | 문서 구조·링크·안내문 잔존 검사, 의미 충돌 검토 | 검사기·JSON 증거·상태 갱신 | 완료 |

## 확정한 작업 기준

- AI의 빌드·Unity Test Runner·Scene 수행 제한은 AI Rule을 단일 기준으로 삼고 관련 규칙에서 연결했다. 정적 확인 가능한 일을 수동 작업으로 전가하지 않도록 했다.
- C# 명명·서식, Runtime/Editor/Tests 코드 배치 기준, 런타임의 Editor·테스트 역참조와 순환 금지, 교체 가능한 외부 입력 경계를 정했다. 실제 폴더·asmdef·시스템은 생성하지 않았다.
- 이벤트는 결과 알림으로 사용하고 필수 업무 순서를 불명확한 구독 순서에 의존시키지 않도록 했다. 활성 수명·Dispose 등 등록/해제의 짝과 관찰자 실패 계약을 정했다.
- 로그는 원인·대상·처리 결과와 수준을 구분하며 무음 폴백·비밀값 출력·반복 정상 로그를 금지했다.
- Unit Test는 정상·경계·오류·회귀·상태 보존을 독립 기대값으로 검증하도록 했다. 시간·난수·저장 대역과 Scene 없는 순수 로직 검증을 기준으로 삼았다.
- 테스트 작성·정적 검토와 실제 실행 완료를 구분했다. AI는 Unity 테스트 코드를 작성할 수 있지만 Test Runner는 사용자가 실행하며 미실행·0개 발견을 통과로 취급하지 않는다.
- 문서 변경만 있는 작업은 문서 정적 검증으로 완료할 수 있고 게임 Unit Test를 형식적으로 추가하거나 사용자에게 불필요한 실행을 요청하지 않도록 했다.

## 의미와 책임 검토

| 검토 대상 | 판정 |
|---|---|
| 기존 사용자 지시와 수행 경계 | 빌드·Test Runner·Scene 작업 제한 유지 |
| 규칙별 책임 | 코드·구현·이벤트·로그·조사·검증 기준을 각각 관리하고 참조로 연결 |
| 미정 정책 침범 | 수치·시간·ID·구체 System·asmdef 계약은 Step 3~6의 결정 대상으로 유지 |
| 현재 사실과 과거 증거 | Project Memory는 원본 Task 링크와 요약만 유지; 과거 설치 미준비 기록을 현재 상태로 복제하지 않음 |
| 구현·검증 상태 | 에뮬레이터 실행 성공을 실기기·Unit Test 성공으로 확대하지 않음 |
| 기존 정적 발견 사항 | 레거시 GUID 6건을 미해결 사실로 유지; 규칙 작성 통과와 분리 |
| 새로운 권한·승인 조건 | 기존 지시 범위에서 완료하며 불필요한 승인 단계를 추가하지 않음 |

## 수동 작업

없음. 이번 Step은 작업 규칙·기억 문서 작성과 문서 정적 검증으로 완료할 수 있다. 사용자에게 Editor·빌드·Test Runner·Scene 확인을 요청하지 않는다.

# 영향 범위

- Project: PROJECT_MEMORY.md 신규 작성.
- Rules: 실제 규칙 7종 작성과 README 연결.
- Tasks·Roadmap: Step 2 세분화·완료, 다음 작업 Step 3 연결.
- Tools: 읽기 전용 문서 검사기와 검증 증거 추가.

제품 코드·에셋·패키지·ProjectSettings와 기존 APK는 수정하지 않는다.

# 검증 내용

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-RuleDocuments.ps1
```

검사기는 실제 문서 8종을 대응 템플릿과 대조하여 필수 섹션·중복·빈 본문·링크·템플릿 안내문 잔존·공백을 확인한다. 구조 검사가 의미 일관성까지 증명하지는 않으므로 위 책임·충돌 검토를 함께 수행했다. 한국어 패턴을 Windows PowerShell 5.1에서도 해석하도록 스크립트는 UTF-8 BOM으로 저장했다. 실행 정책은 해당 프로세스에만 적용하며 시스템 설정은 변경하지 않았다.

독립적인 임시 문서 fixture에 필수 문서 누락·섹션 누락·중복 섹션·깨진 링크·템플릿 안내문을 넣어 각 오류 검출과 종료 코드 1을 확인했다. 정상 실제 문서의 종료 코드 0과 대조했다. fixture는 Scene 없이 구성했고 검사 후 제거했다.

# 검증 결과

- 실제 문서 8종, 템플릿 필수 섹션 85개, 문서 내 상대 링크 54개 검사 통과; 오류 0건·종료 코드 0.
- 오류 fixture에서 다섯 오류 종류 검출과 종료 코드 1 확인.
- [기계 판독 검증 결과](20261126_02_Step02RuleValidation.json)에 명령·범위·결과를 저장했다.
- 전체 문서 상대 링크 382개, Step 2 완료 항목 6개, Step 3 대기 상태와 당일 Task 번호 중복 없음 검사를 통과했다. 새 문서·도구 공백 검사와 `git diff --check -- AI Tools`도 통과했다. 사용자 변경이 있는 제품 설정 파일은 수정하지 않았다.
- 게임 코드·Unit Test는 추가하지 않았다. Unity Editor·빌드·Test Runner·Scene 작업은 수행하지 않았다. 문서 규칙 수립 완료를 게임 동작 검증 완료로 해석하지 않는다.

# 후속 작업

Phase 1 · Step 3에서 System 책임·경계·참조와 입력·출력 계약을 구체화한다. Step 4~6의 수치·시간·식별자 정책과 기존 정적 발견 사항은 별도로 남아 있다.

# 관련 문서

- [Phase 1 실행 계획](20261125_13_Roadmap01Phase01Plan.md)
- [Rules 안내](../../../../01_Rules/README.md)
- [Project Memory](../../../../00_Project/PROJECT_MEMORY.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [정적 검사기](../../../../../Tools/Validation/Test-RuleDocuments.ps1)
- [일반 Task 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Step 1 사용자 실행 결과](20261126_01_Step01ExecutionVerification.md)
