# 작업 정보

## 작업명

Step 9 후속 — 작업 메시지 복사 UI·기존 파일 다른 이름 저장 수정

## 작업 일자

20261128

## 작업 담당자

Codex — 원인 조사·수정/테스트 작성·정적 검증. 사용자 — 실제 Unity 컴파일/화면·EditMode 실행.

## 상태

최신 통합 사용자 결과는 [20261129 Step 9 완료](20261129_01_Step09Completion.md)를 따른다. 최신 컴파일·전체 782개 성공·잠금/UI 확인을 받았으며 아래 대기/779개는 수정 당시 기록이다.

후속 변경: 아래의 잠금 파일 보존 정책은 [잠금 수명 수정](20261128_02_LockLifecycleFix.md)으로 대체되었다. 최신 코드는 DeleteOnClose로 파일도 함께 정리하며 현재 예정 테스트 수는 782개이다. 이 문서의 779개/보존 정책은 당시 기록이다.

코드/정적 준비 완료, 사용자 실행 대기. 이전 776개 성공은 수정 전 증거로 유지하고 이번 코드/새 3개 테스트 통과로 사용하지 않는다. Step 9 전체는 진행 중이다.

# 문제 현상

사용자가 제작자 창의 `_operation` 표시를 복사하기 좋은 UI로 변경하도록 요청했다. 저장 후 남은 `.lock` 파일이 원래 JSON 덮어쓰기를 막는 것 같다고 보고했다. 추가 질문에 **일반 저장은 성공하고, 다른 이름 저장에서 기존 파일을 지정할 때 실패**한다고 명확히 답했다.

# 재현 조건

기존 코드에서 다른 이름 저장을 누르고 이미 존재하는 JSON 파일을 선택하면 createNew=true·expectedVersion=null로 Commit한다. 대상이 존재하므로 ConfigurationWriteConflict를 반환한다. 이 분기는 코드로 확인했으며 AI가 Unity 화면에서 재현한 것은 아니다.

# 원인 조사

- 일반 저장은 현재 파일의 관측 version을 사용한다. 다른 이름 저장은 항상 새 생성으로 처리해 기존 파일에 대한 명시적 덮어쓰기 경로가 없었다.
- `.lock`은 별도 경로를 FileShare.None으로 여는 협조 writer 잠금이다. 핸들은 using 종료 시 닫지만 파일 자체는 유지한다. 파일 존재 검사로 JSON 저장을 거부하는 코드는 없다. 잠금 파일을 닫은 뒤 무조건 삭제하면 다른 writer가 획득한 잠금 경로와 경합할 수 있어 삭제 방식으로 바꾸지 않는다.
- 기존 `_operation`은 HelpBox였고 파일 쓰기 실패는 일반 코드만 제공해 실제 잠금/외부 변경/쓰기 실패 구분이 어려웠다.

# 원인

이번에 확인한 기존 파일 ‘다른 이름 저장’ 실패의 원인은 새 파일 생성 전용 경로이다. `.lock`의 존재 자체가 원인이라는 근거는 없다. 일반 저장 성공이라는 사용자 추가 보고도 이 구분과 일치한다.

# 수정 내용

1. 작업 메시지와 상세 오류를 줄바꿈하는 읽기 전용 선택 입력 형태로 표시하고 각각 전체 복사 버튼을 제공했다. 오류의 Error 배너는 유지한다. 원인/경로 복사도 같은 공통 표시 함수를 재사용한다.
2. 새 저장/다른 이름 저장의 대상이 이미 존재하면 먼저 읽어 version을 확보하고 덮어쓰기 확인창을 표시한다. 사용자가 확인하면 SaveTo에 관측한 **대상** version을 전달한다. 기존 파일과 연결된 일반 저장은 기존 FileVersion 검사를 유지한다. 취소/읽기 실패/쓰기 실패 시 경로·저장 기준·적용값을 성공 상태로 바꾸지 않는다.
3. 읽기/확인 이후 외부에서 파일이 바뀌면 version 충돌로 거부한다. 오래된 원래 파일의 token으로 다른 대상 파일을 덮어쓰지 않는다. 새로운 파일 생성의 기존 대상 자동 덮어쓰기 금지도 포트에서 유지한다.
4. FeatureDiagnostic에 선택적 읽기 전용 Details를 추가했다. 실제 잠금 획득 실패는 ConfigurationLockUnavailable, 관측 version 충돌은 ConfigurationWriteConflict, 일반 IO/권한 쓰기 실패는 ConfigurationWriteFailed로 구분하며 복사 가능한 상세 정보를 제공한다.
5. `.lock` 수명/동기화 방식과 임시 파일 검증/원자 교체는 유지했다. 사용자 파일이나 기존 `.lock`을 AI가 삭제/덮어쓰지 않았다.

## 작성한 회귀 테스트

ConfigurationStorageTests에 다음 3개 NUnit을 추가했다.

| 테스트 | 기대 결과 |
|---|---|
| FileStore_ExistingReleasedLock_AllowsReopenAndVersionedOverwrite | 남아 있는 잠금 파일이 있어도 새 writer가 획득하고 JSON 재열기/정상 덮어쓰기 가능 |
| FileStore_ActivelyHeldLock_RejectsWithoutChangingTarget_ThenRecovers | 다른 핸들이 잠금을 소유하면 명확한 오류·원본 유지, 해제 뒤 저장 성공 |
| EditorSaveTo_ExplicitTargetVersion_RejectsInterveningChangeThenOverwritesObservedTarget | 오래된 대상 token은 거부/원본·dirty·Applied 유지, 최신 관측 token은 덮어쓰기/재열기 성공·자동 Apply 없음 |

실제 Test Runner 실행은 하지 않았다. 테스트 수는 Phase 1 389+Phase 2 390=779개 예정이며 기존 776개와 구분한다.

# 영향 범위

기존 C# 5개(Editor 창·Application 편집 모델·Contracts 진단·Infrastructure 파일 저장·EditMode 저장 테스트)와 관련 문서/증거. 전체 C# 72개/asmdef 7개를 유지한다. 새 소스/메타데이터·Scene·빌드 설정·패키지·제품 지원/데이터 schema는 추가/수정하지 않았다.

# 검증 내용

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261128_01_OperationAndSaveAsAudit.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261128_01_OperationAndSaveAsStaticValidation.json
git diff --check
```

감사는 기존 소스의 변경 범위와 AST 테스트 수를 대조한다. 별도로 검증된 `.utmp` 임시 경로에서 PowerShell/.NET의 파일 공유/교체를 확인한다. 이는 독립 호스트 실험이며 제품 C#·Unity·NUnit 실행이 아니다. Unity/컴파일러/빌드/Test Runner/Scene 작업은 AI가 실행하지 않는다.

# 검증 결과

[감사 결과](20261128_01_OperationAndSaveAsAudit.json)에 현재 코드 지문·새 사례 수·호스트 잠금 실험을 기록했다. [최종 통합 결과](20261128_01_OperationAndSaveAsStaticValidation.json)는 14종 KnownFindingsOnly·종료 코드 1, 신규 발견 0·기존 GUID 발견 6건이다.

- C# 72개/asmdef 7개의 정적 구문·타입 오류/경고 0, 소스 예외 0. 기존 소스 67개 보존·허용한 5개 변경이며 소스 추가는 없다.
- 독립 호스트 실험에서 활성 잠금의 동시 획득 거부·별도 잠금 파일을 유지한 JSON 원자 교체·핸들 해제 후 재획득을 모두 확인했다. 이는 제품 C# 실행 성공이 아니다.
- 실제 AST/fixture 집계는 기존 776+새 3=779개 예정이다. 그래프 도구 26/26·구성/복원 도구 39/39·기존 검사기 45/45는 호스트 검사 성공이며 제품 NUnit 수에 더하지 않는다.
- 사용자 파일 덮어쓰기/잠금 파일 삭제·Unity/빌드/Test Runner·Scene 작업은 수행하지 않았다. 결과 반영 뒤 문서/링크·규칙/설계·공백을 다시 검사한다.

# 후속 작업

사용자는 Unity 컴파일 후 다음만 확인한다.

1. 작업 메시지/오류의 일부 선택·복사와 전체 복사 버튼을 확인한다.
2. 다른 이름 저장에서 기존 테스트용 JSON을 선택해 덮어쓰기 확인 후 재열기한다. 일반 저장도 계속 성공해야 한다.
3. 덮어쓰기 확인의 취소는 파일/현재 경로를 바꾸지 않아야 한다. `.lock` 파일은 남아 있어도 정상이며 삭제할 필요가 없다.
4. 전체 EditMode 예정 779개를 실행하고 실패가 있으면 복사 가능한 오류/테스트 결과를 제공한다. 현재 미실행 결과를 통과로 표시하지 않는다.

기존 3종 결함 실험을 반복할 필요는 없다. 이번 변경 결과와 이전 Editor 후속 확인을 대조한 후에만 Step 9 완료 여부를 판정한다. 빌드/Scene 작업은 필요하지 않다.

# 관련 문서

- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [버그 수정 Task 템플릿](../../../../99_Templates/BUGFIX_TASK_TEMPLATE.md)
- [Phase 2 실행 계획](20261127_02_Roadmap01Phase02Plan.md)

# 관련 작업 기록

- [이전 Editor 사용성 개선](20261127_12_Step09EditorUsability.md)
- [사용자 실행 증거](20261127_11_Step09Evidence.json)

# 작성 완료 기준

작업 메시지 복사와 명시적 대상 version/동의에 의한 기존 파일 저장 경로를 구현하고 잠금 파일 존재·활성 잠금·외부 변경을 구분한다. 원래 문제의 사용자 설명과 정적 근거·독립 호스트 실험·제품 실행 미확인을 분리한다.
