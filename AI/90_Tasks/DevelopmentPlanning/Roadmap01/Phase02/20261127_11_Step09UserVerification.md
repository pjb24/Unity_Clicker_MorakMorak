# 작업 정보

## 작업명

Roadmap 01 · Phase 2 · Step 9 사용자 실행 결과 검토

## 작업 일자

20261127

## 작업 담당자

사용자 — Unity Script Compilation·EditMode·제작자 창·결함 실험 실행/보고. Codex — 결과 대조·정적 검증·필요한 수정/기록.

## 상태

**최신 상태: 20261129 Step 9 완료.** [완료 기록](20261129_01_Step09Completion.md)에 최신 컴파일/782개 성공·잠금 정상·제작자 UI 수용과 이전 결함 3종/복원을 대조했다. 아래 진행 중/대기 설명은 최초 기록과 수정 과정이며 최신 상태는 완료 기록을 따른다. 다음은 Step 10이다.

진행 중 — 기본 컴파일·원래 제작자 창·결함 3종의 의도된 단언 실패/정확 복원·최종 776개 성공과 Unity 6000.3.5f2 사용자 보고를 확인했다. 이후 요청한 [Editor 사용성 개선](20261127_12_Step09EditorUsability.md)을 반영했으므로 최신 변경 후 사용자 확인을 기다린다. Step 9 전체와 Step 10·Phase 2는 아직 완료하지 않는다.

# 작업 목적

Step 1~8의 작성/정적 준비를 실제 사용자 실행 결과와 대조한다. 기본 성공·UI 확인·결함의 기대 실패와 복원 후 성공을 별개 증거로 관리한다.

# 작업 대상

현재 제품/테스트 C# 71개·asmdef 7개·예정 NUnit 776개와 Scene 독립 제작자 창, Phase 2 결함 3종 및 관련 Task/계획/Memory/로드맵 상태.

# 작업 전 상태

Step 1~8 준비 완료. 최신 정적 통합 14종은 신규 발견 0·기존 GUID 6건이었다. 제품 지원은 빈 목록, 작성된 제품 구성 JSON은 0개이다. Step 9 사용자 결과는 대기 상태였다.

# 조사 내용

- Step 8의 소스/도구 SHA256과 현재 파일을 대조했으며 변경이 없다. 결함 Inspect는 None·백업 없음이다. Scene 내용/metadata/빌드 Scene 목록은 조사하지 않았다.
- 프로젝트 설정 버전은 `6000.3.5f2 (3fa8bc678cb0)`이다. 이는 ProjectVersion의 값이며 사용자가 실행한 Editor의 별도 버전 보고로 바꾸어 기록하지 않는다.
- 프로젝트의 일반 파일 목록과 `.utmp`에서 TestResult 명칭/XML 결과 파일을 찾았으나 이번 조사에서 발견하지 못했다. 결과 파일 미발견을 테스트 미실행으로 단정하지 않는다. 사용자가 제공한 아래 상세 보고를 증거로 사용한다.

# 작업 내용

| 세부 Step | 담당/내용 | 현재 상태 |
|---|---|---|
| 9-1 | 사용자 컴파일/전체 EditMode 결과 대조 | 수정 전 기본/복원 후 776개 성공·버전 확인. 최신 Editor 변경 후 결과 대기; 발견/건너뜀 상세 수 미보고 |
| 9-2 | 사용자 제작자 창 편집/적용/재열기·가독성 | 원래 창 확인 보고 확보. 줄바꿈/복사/템플릿 개선 후 확인 대기 |
| 9-3 | 사용자 결함 3종의 지정 단언 실패·복원 후 성공/최종 전체 성공 | 사용자 첨부 보고로 확인. 각 복원 정확 바이트·최종 None/776개 성공 |
| 9-4 | AI 정적 재검증·결과 검토/수정 | 보고 검토 후 Editor 사용성/GUI 개선·정적 검사, 최신 사용자 결과 대기 |

## 받은 사용자 보고

현재 Step 9 작업 중 사용자가 아래 결과를 제공했다.

> 1. Unity Script Compilation 성공함.
> 2. Unity Script Compilation에 대한 예상치 못한 Error와 Warning 없음을 확인함.
> 3. Edit Mode 테스트 776개 시도 및 성공함.
> 4. Edit Mode 테스트 관련한 예상치 못한 Error와 Warning 없음을 확인함.

이 보고로 기본 Script Compilation 성공, 예상치 못한 오류/경고 없음과 실행 시도/성공 776개를 확인했다. 기존 Phase 1 389개+Phase 2 387개라는 정적 전체 수와 일치한다. 개별 테스트/XML을 직접 검토한 것이 아니므로 실제 발견/건너뜀 수·개별 suite 결과를 별도 측정값처럼 만들지 않는다. 제작자 창 조작·결함 검출/복원·빌드/Scene 성공도 이 보고에 포함하지 않는다.

## 추가 사용자 보고와 현재 재확인 범위

[사용자 원문 사본](20261127_12_Step09FollowupUserReport.txt)에서 실제 버전 6000.3.5f2, 원래 창의 체크 보존/원인·경로/적용 분리/오류/Undo/저장·재열기/미저장·가독성, 세 지정 결함의 단언 실패와 각 정확 복원·최종 None/776개 성공을 확인했다. 세 번째 결함은 미구현 원인/경로 배열 누락에서 실패했으며 IsAvailable 단언 실패가 아니다. 수정 후 필요한 확인만 [후속 기록](20261127_12_Step09EditorUsability.md)에 정리했다. 아래 초기 수동 절차 전체를 반복할 필요는 없다.

## 초기 수동 확인 방법

아래는 최초 안내를 보존한 것이다. 원래 창/3종 실험 결과를 이미 받았으므로 최신 수동 확인은 [후속 기록](20261127_12_Step09EditorUsability.md)의 수정 부분만 따른다. 결함 작업은 새 Unity GUI를 우선 사용한다.

### 9-2 제작자 창

1. `MorakMorak > Configuration > Feature Settings`를 연다. [Step 7의 입력 예시/전체 절차](20261127_09_Step07FeatureConfigurationEditor.md)를 사용한다. Scene 연결은 필요하지 않다.
2. Resource Off·AutomaticProduction On에서 하위 체크 편집/On 보존, 부모 Off/On 왕복, OfflineProduction의 Resource/LocalSave 원인·전체 경로를 확인한다. 미구현 On이 사용 불가로 남아야 한다. 등록/테스트 대역을 제품 지원으로 바꾸지 않는다.
3. Apply 전 편집/검증과 이전 적용값 분리, 손상 JSON의 검증/적용 거부·오류 위치·이전 적용값 유지, 플레이 중 Apply 거부를 확인한다. 창 Apply는 새 게임 구성 검토용이며 실제 게임/진행 파일을 변경하는 동작이 아니다.
4. 테스트용 새 JSON 파일에서 저장/재열기·하위 On 유지·기본값 복원·Undo/Redo·미저장/닫기 안내·도메인 재로드의 초안 보존/적용값 미복원과 가독성을 확인한다. 현재 콘텐츠 항목 공급이 없다는 안내가 정상이며 존재하지 않는 항목을 수동 생성/연결할 필요는 없다. 항목 역할/독립 판정의 작성된 NUnit도 전체 776개에 포함된다.
5. 성공/실패·불편한 배치나 잘린 경로가 있으면 구체적인 조작과 결과를 알려준다. 호스트 정적 검사·ID/참조/소스 지문은 AI가 처리한다.

### 9-3 결함별 지정 테스트

Unity Play Mode를 정지하고 컴파일/다른 소스 편집과 겹치지 않게 한다. 프로젝트 루트 PowerShell에서 **아래 결함 하나씩 적용 → Unity 지정 테스트의 기대 단언 실패 확인 → 복원 → 지정 테스트 성공 확인**을 반복한다. 도구는 Unity/테스트를 자동 실행하지 않는다. 기존 Policy Tests 메뉴 결함과 동시에 사용하지 않는다.

| Mutation | Test Runner에서 선택할 메서드 | 기대 단언 실패 |
|---|---|---|
| ClearChildRequest | `ParentOffOnRoundTrip_DoesNotRewriteChildSelections` | 부모 Off 직후 하위 Requested가 true여야 함 |
| IgnoreAdditionalDependency | `Evaluation_ActualOfflineDependencies_ReportsResourceAndLocalSaveWithoutRenamingOnIntermediate` | LocalSave 원인/경로를 포함하는 정확한 배열이어야 함 |
| AllowUnimplementedOn | `Evaluation_AllOnWithCurrentEmptyProductSupport_IsValidButEveryFeatureUnavailable` | 미구현 원인/경로의 정확한 배열이어야 함. 실제 사용자 실험에서 해당 배열 누락으로 실패 |

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-FeatureMutation.ps1 -Mode Inspect
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-FeatureMutation.ps1 -Mode Apply -Mutation ClearChildRequest
```

변경 import/컴파일 후 지정 테스트를 사용자가 실행한다. 컴파일 실패·0개 발견·다른 이유의 실패는 결함 검출 성공이 아니다. 다음 명령으로 복원한 후 지정 테스트가 성공하는지 확인한다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-FeatureMutation.ps1 -Mode Restore
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-FeatureMutation.ps1 -Mode Inspect
```

나머지 두 Mutation도 Apply의 이름만 바꿔 순서대로 수행한다. 마지막 복원 뒤 상태 None·전체 Run All 성공을 보고한다. 복원이 중간 편집 때문에 거부되면 편집/백업을 보존하고 오류를 알려준다. 백업을 삭제하거나 사용자 편집을 강제로 덮어쓰지 않는다. AI는 실제 제품 파일에 결함 Apply를 하지 않는다.

## 결과 전달 양식

```text
실제 Unity 버전:
전체 발견 / 실행 / 통과 / 실패 / 건너뜀:
제작자 창 확인: 완료/미완료, 문제 내용
ClearChildRequest: 지정 테스트 예상 실패 / 복원 후 성공
IgnoreAdditionalDependency: 지정 테스트 예상 실패 / 복원 후 성공
AllowUnimplementedOn: 지정 테스트 예상 실패 / 복원 후 성공
최종 결함 상태 None / 복원 후 전체 Run All 결과:
```

이미 보고한 기본 컴파일/776개 성공은 반복해서 증명할 필요 없다. XML이 있으면 경로/파일로 검토할 수 있으며 없으면 위 상세 보고도 받는다. 실제 버전·발견/건너뜀 수는 현재 미보고 필드이다.

# 영향 범위

이번 사용자 결과 기록/증거와 최신 진행 상태 문서만 수정한다. 제품 C#·asmdef·테스트·구성/지원·Scene·ProjectSettings·패키지·사용자 파일은 변경하지 않는다.

# 검증 내용

Step 8 소스/도구 지문 대조·결함 상태 Inspect와 기존 14종 통합 정적 검사를 AI가 수행했다. 결과는 [정적 검증 JSON](20261127_11_Step09StaticValidation.json)에 기록했다. 실제 Unity/빌드/Test Runner·제품 소스 결함 적용은 AI가 실행하지 않았다.

# 검증 결과

- [실행 증거/미확인 항목](20261127_11_Step09Evidence.json): 수정 전 기본 컴파일/원래 창/3종 결함·복원/776개 성공은 사용자 보고로 확인했다. 최신 Editor 변경의 실행 결과는 미확인이다.
- 초기 정적 검증에서는 C# 71개·Step 8 도구 지문 불변과 제품 결함 상태 None·백업 없음을 확인했다. 이후 Editor 개선으로 C# 72개가 되었으며 최신 지문/실행 대기는 후속 기록에서 관리한다. 실제 실행 버전 6000.3.5f2도 사용자 보고로 확인했다.
- 최종 통합 정적 14종은 KnownFindingsOnly·종료 코드 1, 신규 발견 0·기존 Renderer2D GUID 발견 6건이다. C# 71개/asmdef 7개의 정적 구문·타입 오류/경고 0이며 소스 예외 0이다. 그래프 도구 26/26·구성/복원 도구 39/39·기존 검사기 45/45는 호스트 fixture 성공으로 제품 NUnit 776개에 더하지 않는다.
- 결과 반영 뒤 문서/링크·규칙/설계·공백을 다시 검사했다. 제품/도구 지문은 Step 8과 같고 수정할 실행 실패는 아직 보고되지 않았다. 정적 성공은 실제 UI/결함 실험 성공을 대체하지 않는다.

# 후속 작업

원래 창/3종 결함 결과는 수령했고 [후속 개선](20261127_12_Step09EditorUsability.md)을 진행했다. 최신 컴파일/변경 UI·새 GUI/최종 전체 테스트 결과를 받은 뒤 Step 9 완료 여부를 판정한다. 버전은 확인했으며 발견/실패/건너뜀의 독립 수치는 아직 미보고이다. 기본 성공이나 과거 3종 실험을 전부 반복하도록 요구하지 않는다. 빌드/Scene 작업은 필요하지 않다.

# 관련 문서

- [실행 계획](20261127_02_Roadmap01Phase02Plan.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [일반 Task 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md)
- [검증 도구](../../../../../Tools/Validation/README.md)

# 관련 작업 기록

- [Step 7 창/수동 절차](20261127_09_Step07FeatureConfigurationEditor.md)
- [Step 8 정적/결함 준비](20261127_10_Step08VerificationIntegration.md)

# 작성 완료 기준

실제 사용자 보고와 정적 근거·미보고 수치·남은 창/결함 실험을 구분하고 진행 상태를 유지한다. 기록 작성/기본 성공만으로 Step 9·Phase 2를 완료하지 않는다.
