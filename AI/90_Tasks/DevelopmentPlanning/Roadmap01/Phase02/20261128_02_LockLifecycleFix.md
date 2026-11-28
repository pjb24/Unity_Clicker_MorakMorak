# 작업 정보

## 작업명

Step 9 후속 — 구성 저장 잠금 핸들·파일 수명 정리

## 작업 일자

20261128

## 작업 담당자

Codex — 수명 정책 수정·회귀 테스트 작성·정적/독립 호스트 검사. 사용자 — 최신 Unity 컴파일·저장/종료·EditMode 실행.

## 상태

최신 결과: 20261129 사용자가 최신 컴파일/782개 성공·잠금 정리 정상·제작자 UI 수용을 보고했다. [Step 9 완료 기록](20261129_01_Step09Completion.md)에 반영했다. 아래 코드 작성 당시의 사용자 대기 설명은 당시 상태이다.

코드/호스트 검사 준비 완료, 최신 Unity 결과 대기. 이전 776개 성공과 이번 예정 782개 미실행을 구분한다. Step 9 전체는 진행 중이다.

# 문제 현상

사용자가 Unity Editor를 종료한 뒤에도 `.lock`이 남으며 핸들 처리 정리가 필요하다고 요청했다. 기존 코드는 using으로 FileStream을 닫되 파일 자체는 보존하는 정책이었다. 파일 잔존을 핸들 누수로 단정하지 않고, 이번 요청에 맞춰 잠금 파일도 소유 핸들과 함께 삭제하도록 변경한다.

# 재현 조건

이전 Commit은 FileMode.OpenOrCreate/FileShare.None으로 `.lock`을 열고 using 종료 시 핸들만 닫았다. DeleteOnClose나 파일 삭제 처리가 없어 정상 저장 후에도 파일이 남고, 이미 닫힌 파일은 이후 Editor 종료와 관계없이 남는다. 코드를 대조한 결과이며 AI가 Unity를 실행한 것은 아니다.

# 원인 조사

- 잠금 스트림은 Commit의 지역 변수이고 using 범위 안에서만 소유된다. 성공·버전 충돌의 조기 반환·예외 경로에서 해제하도록 작성되어 있었다.
- 파일을 남긴 직접 원인은 핸들 해제 누락이 아니라 기존 파일 보존 정책이다. 이전 작업은 이 동작을 설명했으며 이번 요청으로 수명을 변경한다.
- 핸들을 닫은 다음 File.Delete하는 방식은 그 사이 잠금을 획득한 다른 writer와 경합할 수 있다. 소유한 핸들에 삭제 수명을 붙이는 방식이 필요하다.
- Microsoft의 [FileOptions 문서](https://learn.microsoft.com/en-us/dotnet/api/system.io.fileoptions?view=netframework-4.8)는 DeleteOnClose를 사용이 끝나면 자동 삭제되는 옵션으로 정의한다. Windows 호스트에서 직접 수명/배타 획득을 확인했다. Unity Mono/Android 실행 성공으로 확대하지 않는다.

# 원인

기존 `.lock`의 잔존은 명시적인 영구 파일 정책 때문이었다. 이번 수정은 using 해제를 유지하면서 OS 핸들의 삭제 옵션을 추가하는 수명 정책 변경이다. 확인되지 않은 핸들 누수를 원인으로 기록하지 않는다.

# 수정 내용

- ConfigurationFileStore가 `.lock`을 FileShare.None + FileOptions.DeleteOnClose로 획득하도록 변경했다. using은 그대로 유지한다. 파일에 payload를 쓰지 않으므로 스트림 버퍼는 1바이트로 지정한다.
- 정상 저장·충돌 조기 반환·쓰기 실패 모두 using 종료 시 소유한 핸들을 해제하고 잠금 파일도 삭제한다. 핸들 해제 후 별도 File.Delete나 Editor 종료 시 전체 lock 파일 검색/삭제를 하지 않는다.
- 기존에 남은 잠금 파일은 해당 JSON의 다음 저장에서 배타적으로 열어 소유한 뒤 종료 시 삭제한다. 아직 다른 writer가 사용 중인 잠금은 획득 실패로 거부하며 삭제하지 않는다. 사용자가 저장하지 않은 다른 경로의 과거 파일을 AI가 일괄 삭제하지 않았다.
- 이전 NUnit 두 개를 새 수명에 맞게 조정했다. 기존 잔여 잠금의 회수/정상 덮어쓰기와 다른 소유자의 잠금을 보존한 뒤 해제 후 회복을 검증한다.
- success/conflict/writeFailure 3개 매개변수 사례를 추가해 정상 성공·조기 반환·실제 파일 이동 오류 뒤 `.lock`/임시 파일 정리를 검증하도록 작성했다. 쓰기 실패는 테스트 대상 JSON 경로에 디렉터리를 만들어 유도하며 기존 디렉터리를 유지해야 한다.

# 영향 범위

Infrastructure ConfigurationFileStore와 EditMode ConfigurationStorageTests, 관련 문서/증거만 변경한다. C# 72개·asmdef 7개 유지. 새 NUnit 사례 3개로 현재 전체 예정 782개(Phase 1 389+Phase 2 393)이다. 기존 JSON/지원/정의/저장 schema·Scene/빌드/패키지는 변경하지 않는다.

# 검증 내용

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261128_02_LockLifecycleAudit.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261128_02_LockLifecycleStaticValidation.json
git diff --check
```

감사는 소스 변경이 허용한 두 파일에 한정되는지와 실제 AST/fixture 테스트 수를 대조한다. 독립적인 `.utmp` Windows/.NET 실험으로 배타 획득 거부, 정상/예외 close의 잔여 파일 삭제, 관리 finally를 실행하지 않는 보조 PowerShell 강제 종료 후 OS 정리를 확인한다. 보조 프로세스는 숨겨 실행하고 직접 생성한 프로세스만 종료하며 임시 경로를 검증 후 정리한다. 제품 C#·Unity·컴파일러·빌드/Test Runner·Scene은 실행하지 않는다.

# 검증 결과

[소스/호스트 감사](20261128_02_LockLifecycleAudit.json)에 현재 지문과 수명 실험을 기록했다. [통합 결과](20261128_02_LockLifecycleStaticValidation.json)는 14종 KnownFindingsOnly·종료 코드 1, 신규 발견 0·기존 GUID 발견 6건이다.

- C# 72개/asmdef 7개 정적 구문·타입 오류/경고 0, 소스 예외 0. 직전 소스 70개를 보존하고 허용한 저장 코드/테스트 2개만 변경했다.
- Windows 호스트 정상 close·예외 close·격리 보조 프로세스 강제 종료 뒤 잠금 파일 삭제를 확인했다. 각 정상/예외 실험에서 동시 배타 획득도 거부되었다. 제품 C# 실행이나 Unity Editor 종료 실험이 아니다.
- 실제 AST/fixture 집계는 782개 예정이다. 그래프 도구 26/26·구성/복원 도구 39/39·기존 검사기 45/45는 호스트 검사 결과이며 NUnit 실행 수에 더하지 않는다.
- 최신 소스 지문 일치·Task 필수 13개 섹션과 공백을 확인했다. 결과 반영 뒤 문서/링크·규칙/설계를 다시 검사한다. 기존 사용자 잠금 파일·실제 JSON을 AI가 삭제/덮어쓰지 않았다.

# 후속 작업

사용자는 최신 Unity 컴파일 후 기존 `.lock`이 남아 있던 JSON을 한 번 저장해 파일 정리를 확인한다. 저장 완료 후 `.lock`은 없어야 하며 JSON의 정상 저장/재열기·기존 파일 덮어쓰기는 유지되어야 한다. Editor 종료 뒤에도 새 잔여 파일이 없어야 한다. 다른 writer가 사용 중인 파일을 수동 삭제할 필요는 없다.

전체 EditMode 예정 **782개**를 실행하고 최신 결과를 제공한다. 기존 3종 결함 실험은 반복할 필요 없다. 아직 저장하지 않은 경로의 오래된 `.lock`은 자동 검색하지 않으며, 해당 JSON의 다음 저장에서 정리된다. 빌드/Scene 작업은 필요하지 않다. 최신 결과를 받기 전 Step 9/Phase 2를 완료하지 않는다.

# 관련 문서

- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [버그 수정 Task 템플릿](../../../../99_Templates/BUGFIX_TASK_TEMPLATE.md)
- [실행 계획](20261127_02_Roadmap01Phase02Plan.md)

# 관련 작업 기록

- [직전 저장/메시지 수정](20261128_01_OperationAndSaveAsFix.md)
- [사용자 결과 증거](20261127_11_Step09Evidence.json)

# 작성 완료 기준

핸들·파일 수명을 함께 관리하고 소유하지 않은 잠금을 삭제하지 않으며 기존 잔여 파일을 다음 저장에서 회수한다. 정적/Windows 호스트 근거와 아직 없는 Unity/NUnit 결과를 구분한다.
