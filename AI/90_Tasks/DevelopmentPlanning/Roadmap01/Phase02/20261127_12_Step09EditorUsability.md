# 작업 정보

## 작업명

Roadmap 01 · Phase 2 · Step 9 사용자 결과 반영·제작자 창 사용성 개선

## 작업 일자

20261127

## 작업 담당자

사용자 — 원래 창/결함 3종/최종 776개 실행 보고와 사용성 요청. Codex — 보고 검토·Editor 수정·정적 검증·후속 확인 안내.

## 상태

최신 통합 사용자 결과는 [20261129 Step 9 완료](20261129_01_Step09Completion.md)를 따른다. 수정 후 컴파일·전체 782개 성공·제작자 UI 수용을 받았으며 아래 대기 설명은 당시 기록이다. 새 GUI의 모든 버튼을 개별 실행 보고받았다고 확대하지 않는다.

개선 코드/정적 준비 완료, 수정 후 사용자 확인 대기. 원래 창 확인·세 결함의 의도된 실패/정확 복원·최종 776개 성공/Unity 버전 보고는 확보했다. 이번 Editor 변경 이후 컴파일/화면 결과를 받기 전까지 Step 9 전체를 완료하지 않는다.

# 작업 목적

사용자 실행 증거를 보존하고 JSON 편집/진단 복사/시작 템플릿을 개선한다. 이후 결함 실험은 사람이 CLI를 직접 입력할 필요 없이 Unity GUI로 수행할 수 있게 한다.

# 작업 대상

FeatureConfigurationWindow·새 Editor-only FeatureMutationWindow·기존 명시적 결함 백엔드의 UTF-8 출력 옵션·진단 기대 설명과 관련 System/Task/진행 문서.

# 작업 전 상태

원래 C# 71개·asmdef 7개·NUnit 776개에서 사용자가 기본 컴파일/전체 테스트를 성공 보고했다. 창은 동작했으나 JSON 자동 줄바꿈·진단 복사·시작 템플릿과 GUI 결함 조작이 필요했다. 현재 기존 제품 기능/지원/항목 콘텐츠는 추가하지 않는다.

# 조사 내용

- [사용자 원문 사본](20261127_12_Step09FollowupUserReport.txt)을 검토하고 [Step 9 증거 JSON](20261127_11_Step09Evidence.json)에 반영했다. 실제 Unity 버전은 6000.3.5f2이다.
- 원래 창의 하위 On 유지·부모 왕복·Resource/LocalSave의 Off/미구현 원인과 전체 경로·적용/편집 분리·잘못된 정의·Undo/Redo·저장/재열기·미저장 안내·가독성을 사용자 보고로 확인했다.
- 세 결함은 모두 컴파일 오류가 아닌 지정 단언에서 실패했다. 각각 Restore의 RestoredExactBytes=true, 마지막 Inspect None/백업 없음과 최종 EditMode 776개 성공을 보고받았다. 각 복원 직후 개별 성공을 따로 보고한 것은 아니며 최종 전체 성공이 복원된 세 테스트를 포함한다.
- ClearChildRequest는 하위 요청 True/False, IgnoreAdditionalDependency는 LocalSave 원인 배열 누락에서 실패했다. **세 번째는 원인/경로 4개가 누락된 배열 단언에서 실패했다.** FeatureAvailabilityState는 요청/지원 여부도 별도 검사하므로 해당 변형만으로 실제 IsAvailable이 true가 되지는 않는다. 기존 예상 설명을 이 실제 동작에 맞게 바로잡았으며, 이전 실패를 IsAvailable 단언 실패라고 기록하지 않는다. 변형 코드/지정 테스트는 변경하지 않았다.
- 같은 이름 저장 실패 보고는 새 파일 생성/다른 이름 저장의 기존 대상 충돌인지, 이미 연 파일의 일반 저장도 실패하는지 추가로 구분 요청했다. 새 파일 생성의 덮어쓰기 거부/관측 version 충돌 정책은 유지한다.

# 작업 내용

| 세부 작업 | 변경 | 결과 |
|---|---|---|
| 9-4-1 | 사용자 증거 검토/기록 | 원문 보존·원래 창/3종 실패/정확 복원/최종 776개·실제 버전 반영 |
| 9-4-2 | JSON 자동 줄바꿈 | EditorStyles.textArea에서 파생한 wordWrap=true 스타일 사용 |
| 9-4-3 | 진단 선택/복사 | 미리보기/적용 상태의 원인·전체 경로를 읽기 전용 입력 모양으로 선택 가능하게 표시, 전체 복사 버튼 |
| 9-4-4 | 새 초안 템플릿 | schema 1의 들여쓴 시작 JSON·예시 ID 안내·명시적 검증/저장/적용 유지 |
| 9-4-5 | 결함 GUI | 별도 창에서 3종 선택 적용·원본 복원·상태/테스트 이름·결과 복사 |
| 9-4-6 | 정적 확인/최신 증거 분리 | 기존 Runtime/모델/테스트 불변·템플릿 검사·새 창 타입/격리·통합 검사와 재확인 범위 |

## 제작자 창 변경

[FeatureConfigurationWindow](../../../../../Assets/MorakMorak/Editor/FeatureConfigurationWindow.cs)의 JSON 편집은 창 너비에 맞춰 줄바꿈한다. 원인/경로는 SelectableLabel에 입력란 스타일과 필요한 높이를 적용해 선택/복사할 수 있으며, 전체 복사 버튼도 제공한다. 판정 결과를 편집하는 입력이 아니며 결과 값은 바뀌지 않는다.

새 초안은 game-0001/theme-0001 **예시 ID**, contentRevision 1·빈 featureFlags/contents의 시작 템플릿을 넣는다. ID 발급·제품 구성 파일 생성이 아니다. 실제 발급 ID로 교체하라는 안내를 표시하며, 이 초안은 dirty/미검증 상태이고 자동 저장/Apply하지 않는다. featureFlags가 비어 있으면 기존 정책의 선택 기능 Off·필수 기반 On으로 검증된다. 새 문서 전 미저장 확인은 유지한다.

## 결함 GUI와 경계

[FeatureMutationWindow](../../../../../Assets/MorakMorak/Editor/FeatureMutationWindow.cs)는 `MorakMorak > Feature Tests > Mutation Tools`에서 연다. 사용자가 상태 확인/각 결함 적용/원본 복원을 클릭하며 테스트 실행은 자동화하지 않는다. 적용 확인창과 지정 테스트 이름/기대 실패·복사 버튼, 결과 텍스트를 제공한다. 기존 Policy Tests 메뉴와 제품 제작자 창을 구분한다.

백업/변형/복원 로직을 복제하지 않고 기존 Invoke-FeatureMutation.ps1을 숨겨진 PowerShell 프로세스로 호출한다. 고정 모드/허용 결함 ID와 따옴표 처리한 File/ProjectRoot 인수만 사용하며 ShellExecute=false이다. GUI에는 CLI 입력을 요구하지 않는다. UTF-8 출력 옵션/스트림을 맞춰 한글 결과를 전달한다. 기존 CLI 사용은 계속 가능하다.

Play 진입/실행·컴파일·에셋 갱신 중 조작을 막고 활성 백업이 있으면 추가 적용을 막는다. stdout/stderr를 함께 비동기 읽기 시작한 뒤 프로세스 대기는 10초로 제한한다. 시간 초과 시 백엔드를 강제 종료하거나 백업을 지우지 않고 변경 버튼을 잠그며, 프로세스 종료를 확인하고 창을 다시 열어 상태 확인하도록 알린다. 성공한 Apply/Restore 후 AssetDatabase.Refresh만 요청한다. 결과 텍스트는 도메인 재로드에도 직렬화해 유지한다.

AI는 이 GUI를 실행하거나 실제 제품에 결함을 적용하지 않았다. 프로세스/클립보드·줄바꿈/클릭은 실제 사용자 UI 확인 대상이다. 소스의 단순 UI 변경이므로 형식적인 NUnit을 추가하지 않았으며 기존 모델/판정 테스트 776개를 유지한다.

# 영향 범위

기존 Editor 창 1개 수정·새 Editor 창 1개/비 Scene meta 추가. 기존 Runtime/모델/테스트·PolicyMutationMenu·실제 asmdef는 유지한다. 결함 백엔드는 출력 옵션만 추가하고 Apply/Restore 로직은 유지한다. 결함 manifest는 기대 설명만 수정한다. Scene/빌드/패키지·게임 데이터/지원 목록을 변경하지 않는다. 수동 결함 작업은 GUI 우선이라는 사용자 선호를 Memory에 기록한다.

# 검증 내용

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_12_Step09FollowupAudit.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_12_Step09FollowupStaticValidation.json
git diff --check
```

감사는 Editor 소스의 실제 템플릿 리터럴을 추출해 임시 JSON으로 정적 구성 검사한다. 예시를 제품 파일로 저장하지 않으며 임시 파일만 정리한다. 이전 소스 변경은 기존 Editor 창 하나, 새 소스는 결함 GUI 하나인지 대조한다. C# 정적 진단은 Emit·Unity·컴파일러·Test Runner 실행이 아니다.

# 검증 결과

[소스/템플릿 감사](20261127_12_Step09FollowupAudit.json)에 최신 코드 지문과 수정 전 사용자 성공의 범위를 분리했다. 최종 통합 결과는 [정적 결과 JSON](20261127_12_Step09FollowupStaticValidation.json)에 기록했다.

- 통합 14종 결과 KnownFindingsOnly·종료 코드 1. 신규 발견 0·기존 Renderer2D GUID 발견 6건이며 기존 문제를 해결한 것으로 표시하지 않는다.
- C# 72개/asmdef 7개 정적 구문/타입 오류·경고 0, 소스 예외 0. 기존 71개 중 Editor 창 하나만 변경하고 70개를 보존했으며 새 Editor GUI 하나를 추가했다. 기존 Runtime/모델/테스트는 불변이다.
- 실제 코드의 시작 템플릿 리터럴을 추출한 JSON은 schema/필드/ID/참조 검사 성공, 명시 flag 0개이다. 예시 ID를 발급하거나 제품 구성 파일을 만들지 않았다.
- 그래프 도구 26/26·구성/복원 도구 39/39·기존 검사기 45/45 성공. UTF-8 옵션의 실제 Inspect도 읽기 전용으로 None/백업 없음을 확인했다. 제품 소스에 Apply하거나 GUI를 실행하지 않았다.
- 최신 소스/도구 지문과 감사 JSON 일치, 예정 NUnit 776개 유지. 결과 기록 뒤 문서/링크·규칙/설계·공백을 다시 검사한다. 기존 776개 성공/원래 창/기존 CLI 실험 성공을 이번 새 GUI/화면 실행 성공으로 확대하지 않는다.

# 후속 작업

**수정 후에는 다음만 사용자 확인한다.** 기존 세 결함 실험을 전부 반복할 필요는 없다.

1. Unity import/Script Compilation에 오류/경고가 없는지 확인한다.
2. 제작자 창에서 새 초안의 시작 템플릿/예시 안내 → 검증, JSON 줄바꿈, 원인/경로의 부분 선택·복사/전체 복사를 확인한다.
3. `MorakMorak > Feature Tests > Mutation Tools`에서 상태 확인 결과 None·한글 출력/테스트 이름 복사를 확인한다. 첫 결함 하나를 GUI로 적용 → 원본 복원 → 상태 None까지 확인하면 새 GUI 조작 경로도 검증할 수 있다. 지정 테스트의 세 가지 예상 실패는 이미 확보했으므로 전부 다시 수행하지 않는다.
4. 복원 후 전체 EditMode 776개 성공을 한 번 보고한다. GUI 복원 실패 시 백업/편집을 보존하고 오류를 알려준다.
5. 이전에 확인하지 않았다면 플레이 중 Apply 거부와 도메인 재로드 후 초안 보존/적용값 미복원도 확인 여부를 알려준다. 발견/실패/건너뜀 수는 실제 결과에 있으면 함께 제공하며 보고되지 않은 수치는 만들지 않는다.

원래 창의 Save/다른 이름 저장 실패 범위에 대한 답변도 반영한다. 실제 열린 파일의 일반 저장이 실패한다면 오류 코드로 추가 조사/수정한다. 빌드/Scene 작업은 필요하지 않다. 최신 결과를 확보한 후 Step 9 완료 여부를 판정하며 Step 10은 아직 수행하지 않는다.

# 관련 문서

- [실행 계획](20261127_02_Roadmap01Phase02Plan.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [검증 도구 안내](../../../../../Tools/Validation/README.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [System Task 템플릿](../../../../99_Templates/SYSTEM_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Step 9 결과 기록](20261127_11_Step09UserVerification.md)
- [Step 8 준비](20261127_10_Step08VerificationIntegration.md)
- [사용자 원문](20261127_12_Step09FollowupUserReport.txt)

# 작성 완료 기준

요청한 편집/복사/템플릿·GUI 경로를 구현하고 기존 지원/판정/저장 정책을 유지한다. 사용자 원문/실패 단언/복원·과거 성공과 최신 미검증 코드를 구분하며 수동 재확인 범위를 한정한다.
