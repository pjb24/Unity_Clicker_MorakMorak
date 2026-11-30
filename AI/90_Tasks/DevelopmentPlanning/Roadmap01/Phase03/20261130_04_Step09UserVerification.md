# 작업 정보

## 작업명

Roadmap 01 · Phase 3 · Step 9 사용자 실행 확인·결과 대조

## 작업 일자

20261130

## 작업 담당자

Codex — 정적 사전 점검/증거 관리·실행 안내·결과 대조/필요한 수정. 사용자 — Unity 컴파일·EditMode·실제 GUI·결함 기대 실패/복원 확인.

## 상태

**Step 9 완료 — 사용자 실행·핵심 GUI 수정·새 결함 5종 검출·복원 후 전체 테스트 성공 확인. Step 10 대기.**

# 작업 목적

Step 8에서 고정한 실제 입력/코드·전체 예정 사례·새 결함 대응을 사용자의 실제 Unity 결과와 대조한다. 정적/임시 사본 성공을 사용자 실행 증거로 대체하지 않는다.

# 작업 대상

Phase 3 실행 계획/Step 8 감사·정적 결과, 현재 소스/검증 도구·실제 입력/생성 공급·mutation 상태, Runtime Preview/Authoring/Mutation Tools 및 실행 결과 기록.

# 작업 전 상태

Step 1~8 작성/정적 준비 완료, C# 135개·asmdef 7개·예정 NUnit 1,085개/302개 메서드이다. Step 8 통합 16종은 신규 발견 0·기존 Renderer2D GUID 6건이며 임시 host 58/58을 확인했다. 실제 새 Unity/NUnit/GUI·새 5개 결함 기대 단언 실패는 미확인이다. 이전 사용자 782개 성공과 기존 Phase 2/Policy 결함 증거는 과거 증거로 보존한다.

# 조사 내용

[사용자 보고 01](20261130_04_Step09UserReport01.txt)에서 Unity 컴파일 성공과 예상 밖 오류/경고 없음, EditMode 1,085개 시도 및 성공과 예상 밖 오류/경고 없음을 받았다. [보고 수신 후 지문 대조](20261130_04_Step09Report01Audit.json)는 소스/도구·원본/배포 지문 변경 0·pointer/manifest 유지·결함 백업 없음을 확인했다. 실제 Unity 버전·독립 발견/실패/건너뜀 수·XML, 실제 GUI 및 새 결함 검출/복원은 미제공이다. Phase 2 기록은 이전 증거로 보존한다. Scene 내용/메타데이터·빌드 Scene 목록은 조사하지 않는다.

# 작업 내용

## 9-0. AI 정적 사전 점검 — 완료

[사전 점검 스크립트](20261130_04_Step09ReadinessAudit.ps1)는 Step 8 기준 소스/도구·입력/생성 지문을 비교하고 현재 문서/계층/메타데이터·C# 타입·예정 사례·실제 공급·결함 None 상태를 확인한다. 이전 16종 전체 결과는 출처와 시점을 보존하며 변경 없는 host fixture를 이유 없이 반복하지 않는다. 현재 일부 정적 점검과 이전 통합 결과를 구분한다. [현재 점검 결과](20261130_04_Step09ReadinessAudit.json), [사용자 증거 기록](20261130_04_Step09Evidence.json)에 남긴다.

빌드·컴파일러 실행/Emit·Unity Editor·Test Runner·제품 결함 Apply/Restore·Scene 작업은 하지 않는다. 사용자 보고 없이 런타임 코드를 추측 수정하지 않는다.

## 9-1. Unity 컴파일/정상 EditMode — 사용자 성공 보고 수신

컴파일/1,085개 정상 실행 성공과 예상 밖 Error/Warning 없음은 사용자 보고로 확인했다. 아래 정상 실행을 다시 요청하지 않는다. 실제 Unity 버전/XML 등 추가 메타데이터는 후속 결과와 함께 받을 수 있으며, 미제공 항목은 추정해 채우지 않는다.

1. Unity에서 현재 프로젝트를 열고 Script Compilation/import가 끝나면 오류/경고를 확인한다. 현재 프로젝트 기준 버전은 6000.3.5f2이며 **실제 사용한 Unity 버전**을 보고한다. AI 정적 타입 분석은 실제 Unity 컴파일 성공이 아니다.
2. `Window > General > Test Runner`의 **EditMode**에서 정상 상태의 전체 테스트를 실행한다. 현재 정적 예정은 1,085개이지만 실제 발견/실행/통과/실패/건너뜀 수를 따로 보고한다. 0개 발견/컴파일 오류를 테스트 성공으로 처리하지 않는다.
3. Test Runner의 결과 XML을 내보내거나 상세 결과를 전달한다. 실패가 있으면 테스트 전체 이름·기대/실제값·스택/Console 내용을 함께 전달한다. 이미 이번 소스에 대해 실행했다면 그 결과를 사용하며 같은 검사를 다시 요구하지 않는다.

**별도의 빌드나 Scene 설정 변경은 요구하지 않는다.** 사용자가 빌드할 경우 Editor에서 직접 수행한다. 컴파일/정상 테스트에 실패하면 다음 결함 실험은 보류하고 먼저 오류를 전달한다.

## 9-2. 실제 GUI/표현·편집·수명 — 사용자 확인 대기

### A. 실제 공급/공통 표현

[사용자 보고 02](20261130_04_Step09UserReport02.txt)로 구성별 설명·표현 선택에 따른 `실제 공급 읽기 → 초안 적용`의 테마 표시 변경과 모든 구성/선택의 실행 버튼 비활성을 확인했다. 이는 제품 지원/핸들러가 비어 있는 현재 계약과 맞는다. 동일 확인은 다시 요청하지 않는다. 세부 색/글꼴·실행 수명 거부·미지정/실패 보존까지 확인했다는 보고로 확대하지 않는다.

`MorakMorak > Presentation > Runtime Preview`를 연다. `실제 공급 읽기`→`초안 적용` 순서로 사용하고 실행 전 표현 선택을 바꿔 매번 명시적으로 적용한다.

| 구성 | warm/configured | cool | off | 변하지 않아야 할 동작 기준 |
|---|---|---|---|---|
| game-0001 | Warm / 실행 요청 | Cool / 요청 실행 | MorakMorak / 실행 요청 | Resource On·TapResource On, 제품 지원 없음/가용 false |
| game-0002 | Warm / 실행 요청 | Cool / 요청 실행 | MorakMorak / 실행 요청 | Resource Off·TapResource On, 제품 지원 없음/가용 false |

Warm은 연한 베이지/갈색 글자·주황 버튼, Cool은 연한 파랑/짙은 파랑 글자·파랑 버튼, Off는 어두운 중립 표현이다. 실제 문구·색/가독성·화면이 겹치거나 사라지지 않는지 확인한다. 위 표의 상태는 창의 진단 표시로 확인하며 소스 파일을 다시 수동 조사할 필요는 없다.

다른 gameId로 이동할 때는 `종료 / 새 미리보기` 후 선택/공급 읽기를 한다. `실행 시작` 뒤 Apply가 거부되고 기존 화면/요청이 보존되는지, 제품 실행 버튼이 계속 비활성인지 확인한다. 실행 중 A/B 교체를 위해 수명을 되돌리지 않는다.

정상 데모에는 Sprite/AudioClip이 없어 아이콘/소리 없음은 정상이다. 실제 재생 검증을 필수로 추가하지 않는다. Configured는 두 정상 원본에서 Warm이며, `NeutralUnassigned`를 만들기 위해 정상 테마 파일을 삭제하지 않는다. 등록 원본 부재/선언 에셋 오류·타입/파괴 null은 전체 EditMode의 해당 fixture를 확인하고, 실제 데모 화면에서 확인하지 않은 항목을 별도 성공으로 기록하지 않는다.

### B. 제작자 작성/실패 보존

[보고 03](20261130_04_Step09UserReport03.txt)으로 명시 Apply·잘못된 JSON/현재 보존·오류 원인 복사·부모 Off/자식 On·Undo/dirty/닫기 안내를 확인했다. 저장/다른 JSON 열기의 EndLayoutGroup과 긴 JSON 표시를 [후속 수정](20261130_05_Step09AuthoringFix.md)에서 처리했다. 새 Editor 테스트 4개 및 저장/열기·취소/창 너비별 줄바꿈만 우선 재확인하며, 전체 예정 수는 현재 1,089개/306개 메서드이다. 이전 정상 1,085개 성공을 새 코드의 통과로 확대하지 않는다.

`MorakMorak > Presentation > Authoring`에서 다음을 확인한다.

1. 구성/테마/선택 문서와 원본/생성/편집 경로, 미검증/미적용/미저장·현재 적용 표시를 구별한다. `검증 / 비활성 준비`만으로 화면이 바뀌지 않고 `명시적 Apply`에서만 바뀌어야 한다.
2. 유효 화면을 적용한 뒤 편집 칸에 잘못된 JSON(`{` 등)을 넣고 검증한다. 명확한 오류·Apply/저장 차단·이전 유효 화면 유지가 기대값이다. `취소 (초안/현재 유지)`는 초안/현재를 버리지 않아야 한다. 정상 원본을 저장해서 훼손하지 않는다.
3. JSON 여러 줄과 진단/원인/경로의 선택 복사·전체 복사를 확인한다. 구성 요청 행에서 부모 Resource Off를 선택해도 TapResource 요청 On이 남고, Undo/Redo 후 명시 검증·Apply가 가능해야 한다. 테마 값을 직접 편집할 때는 themeRevision도 증가시킨다.
4. **별도 임시 JSON 사본**으로 다른 이름 저장→재열기를 확인한다. dirty/미저장 닫기 안내·덮어쓰기 동의 취소·편집 보존을 확인한다. 외부 변경 충돌의 파일/잠금 자체 검사는 AI가 이미 정적으로 준비했으므로 수동 파일 경쟁/잠금 삭제를 재현할 필요는 없다. GUI 사용 중 실제 충돌이 나면 메시지를 보고한다.
5. 편집하지 않은 정상 문서를 `원본 열기`→검증한 다음 `저장한 원본 → 배포 내보내기`를 실행해 GUI의 종료 코드/결과를 확인할 수 있다. 정상 원본을 수정하지 않는 동일 입력 재내보내기이며 자동 Apply되면 안 된다. 별도 사본 저장은 자동 원본 등록/내보내기가 아니다.
6. 닫기/재열기·Play Mode 진입/복귀 후 적용/실행이 자동 복원되지 않는지 확인한다. 도메인 재로드가 발생한 경우 편집 초안/저장 기준은 유지되고 검증/적용은 해제되어야 한다. 별도의 Scene 작업·불필요한 전체 재임포트는 요구하지 않는다.

제품 버튼의 클릭 불가를 실제 탭/재화 기능 실패로 보고하지 않는다. 긍정 실행은 격리한 NUnit 지원/콜백이며 실제 게임 핸들러는 구현 범위 밖이다. UI에서 예상과 다른 결과·Console 예외가 있으면 해당 조작 순서와 함께 전달한다.

## 9-3. 새 결함 5종의 기대 단언 실패/정확 복원 — 사용자 확인 대기

`MorakMorak > Presentation > Mutation Tools`를 연다. 기본 상태는 None이다. 같은 창의 Phase 2 항목과 Policy Tests는 이미 받은 증거를 이유 없이 반복하지 않고, 이번 새 항목 5개만 아래 순서로 각각 확인한다.

**각 항목: 이 결함 적용 → Unity 소스 반영 대기 → 테스트 이름 복사/선택 실행 → 기대 단언 실패 확인 → 원본으로 복원 → 같은 테스트 성공 확인.** 여러 결함을 동시에 적용하거나 실험 중 소스를 직접 편집하지 않는다.

| 결함 ID | 선택 메서드 (namespace `MorakMorak.Tests.EditMode`) | 기대 실패 |
|---|---|---|
| ThemeOffChangesRequests | Phase03RegressionTests.Off_PreservesReturnedRequestsAndIsolatedCallback | 반환 feature-0006 Requested: 예상 true / 실제 false |
| AllowThemeBehaviorField | ThemeDefinitionValidatorTests.Validate_BehaviorFieldAtRootOrRole_RejectsAndPreservesInput | price 사례에서 UnknownThemeField 거부 대신 성공 |
| AllowMissingThemeRole | ThemeDefinitionValidatorTests.Validate_MissingRequiredRole_ReportsThemeAndRole | title 누락 사례에서 MissingThemeRole 거부 대신 성공 |
| AllowMissingThemeAsset | UnityThemeAssetResolverTests.Prepare_NoOptionalReferences_DoesNotRequireUnityCatalog | 선언 에셋/카탈로그 없음에도 성공하여 거부 기대 실패 |
| AcceptStalePresentationRequest | Phase03RegressionTests.StaleRequest_CannotPublishNewerPreparedView | Apply(A): 예상 IsValid=false / 실제 true, 준비 B가 잘못 게시됨 |

매개변수 테스트 메서드는 다른 사례가 통과할 수 있다. price/title의 지정 사례가 위 이유로 실패하는지 구분한다. 컴파일 오류·0개 발견·다른 원인의 실패는 결함 검출 성공이 아니다. 복원이 거부되면 백업/중간 편집을 그대로 보존하고 메시지를 전달한다. 시간 초과라면 백엔드를 강제로 종료/백업 삭제하지 말고 기존 GUI 안내를 따른다.

마지막 `현재 상태 확인`이 None/백업 없음인 상태에서 전체 EditMode를 다시 실행해 정상 회귀와 XML/상세 결과를 전달한다. 이는 결함/복원으로 소스가 바뀐 뒤의 최종 확인이며, 변경/실험이 없는 동일 상태의 반복 검사는 요구하지 않는다.

## 9-4. 결과 대조·필요한 수정 — 결과 수신 대기

보고 02에서 밝힌 테마 구상은 이미지/사운드/이펙트 등의 역할별 연결 지점에 테마별 사전 제작 구성요소를 매핑하는 방식이다. 현재 Sprite/AudioClip 참조 교체 경계와 정상 문구/색 데모는 그 일부이며, 이펙트·UI/Object 변형 교체 전체는 미구현이다. [GamePresentation의 범위 구분](../../../../02_Systems/GamePresentation.md)을 반영했다. 이 구상 설명을 즉시 런타임/Scene/스키마 변경 요청이나 해당 기능의 실행 성공으로 처리하지 않는다. 최종 대조 시 현재 완료 범위와 추가 작업을 명확히 남긴다.

AI가 사용자 보고/XML·정확한 소스/입력 지문·기존 정적 결과를 대조한다. 실패는 해당 코드/테스트/GUI를 수정하고 영향 범위만 다시 확인한다. 사용자가 이미 성공한 확인은 코드/조건 변경 등 이유가 있을 때만 반복한다. 실제 디스크 원본/내보낸 입력이 바뀌었다면 지문을 새 기준으로 기록하고 과거 원본 불변 증거와 구분한다.

### 결과 전달 양식

```text
Unity 버전:
컴파일: 성공/실패, 예상 밖 오류/경고:
정상 전체 EditMode: 발견 / 실행 / 통과 / 실패 / 건너뜀:
Runtime Preview: 두 구성 × Warm/Cool/Off/Configured, 표시/요청/차단 결과:
Authoring: 검증/Apply/실패 보존·복사·Undo/dirty·사본 저장/재열기·닫기/재로드:
명시 내보내기: 미실행 또는 종료 코드/결과 (정상 원본 변경 여부 포함):
결함별 기대 실패 / 복원 후 성공:
- ThemeOffChangesRequests:
- AllowThemeBehaviorField (price):
- AllowMissingThemeRole (title):
- AllowMissingThemeAsset:
- AcceptStalePresentationRequest:
최종 상태 None / 최종 전체 EditMode 결과:
결과 XML 또는 실패 이름·기대/실제값·스택/Console:
```

# 영향 범위

Step 9의 Task/증거/사전 점검 파일과 현재 상태 문서만 갱신한다. 런타임·Editor·테스트·검증 도구·실제 정상 입력/배포 사본을 변경하지 않는다. 사용자 확인 결과 없이 결함을 추측 수정하거나 제품 소스에 mutation을 적용하지 않는다.

# 검증 내용

Step 8의 소스/도구/입력 지문과 실제 공급·현재 mutation 상태를 대조한다. 현재 필요한 일부 정적 점검의 JSON과 재사용한 Step 8 통합 결과를 구분한다. 문서/링크·규칙/설계·공백 검사는 AI가 처리한다. Unity import/컴파일·NUnit·GUI/픽셀/입력·결함 검출은 사용자만 수행한다.

# 검증 결과

[보고 06](20261130_04_Step09UserReport06.txt)으로 결함 복원 후 모든 테스트 성공을 확인했다. 지정 테스트도 전체 성공 범위로 확인하며 개별 복원 직후 실행 순서는 추정하지 않는다. [최종 읽기 전용 대조](20261130_04_Step09Report06Audit.json)는 현재 소스/도구/입력 지문 일치·Mode None/백업 없음을 확인했다. 보고 01~06의 컴파일·정상 1,089개(보고 04)·핵심 GUI 수정 확인·새 5종 기대 실패·복원 후 전체 성공을 근거로 **Step 9 완료, Step 10 대기**로 처리한다. 최종 실행의 정확한 수/XML/별도 경고 수와 미보고 GUI 세부는 추정하지 않는다. 이미지/사운드/이펙트·일반 구성요소 교체 구상 전체의 구현 완료가 아니며 최소 데모와의 차이는 Step 10에서 대조한다. 아래 과거 대기 기록은 각 보고 시점의 이력이다.

[보고 04](20261130_04_Step09UserReport04.txt)와 [지문 대조](20261130_04_Step09Report04Audit.json)에서 현재 수정 소스/도구·정상 원본/생성 변경 0, 사용자 컴파일/정상 1,089개 실행·성공/예상 밖 오류·경고 없음, 자동 줄바꿈·저장/열기 오류 해소를 확인했다. 아래 이전 미확인 기록은 당시 상태이며 현재는 이 결과로 해소한다. 새 결함/복원·최종 복원 후 전체 결과는 여전히 대기이다.

사용자 보고 03의 확인/오류를 반영하고 [GUI 후속 수정](20261130_05_Step09AuthoringFix.md)을 준비했다. 현재 예정 1,089개 중 새 4개는 미실행이며 실제 modal/자동 줄바꿈 수정 확인도 대기이다. 상세 일부 확인은 증거 JSON에 유지하고 나머지를 성공으로 추정하지 않는다.

[사용자 보고 02](20261130_04_Step09UserReport02.txt)의 Runtime Preview 구성 설명/테마 표시 교체·제품 실행 버튼 비활성을 수락했다. 역할별 이미지/사운드/이펙트 교체는 사용자 의도로 기록했으며 현재 데모에서 실제 그 에셋들을 교체/재생했다고 기록하지 않는다. Authoring/새 결함 실험·최종 회귀는 계속 대기이다.

현재 사전 점검 7종은 기대 결과를 확인했다. Step 8 대비 C# 135개·검증 도구·실제 입력/생성물 지문 변경 0개, 현재 C# 구문/타입 오류/경고 0·예정 NUnit 1,085개/302개 메서드·결함 None/백업 없음이다. 현재 ProjectBaseline은 기존 GUID 6건만 보고하고 신규 오류는 없다. 변경 없는 host fixture는 반복하지 않았으며 Step 8 통합 16종/신규 0·기존 6건 결과를 해당 보고서 지문과 함께 참조했다. 이는 이번 턴에 통합 16종 전체나 NUnit을 실행했다는 뜻이 아니다.

[사용자 보고 01](20261130_04_Step09UserReport01.txt)의 컴파일 성공·정상 EditMode 실행/통과 1,085개·예상 밖 오류/경고 없음은 현재 소스/입력 지문과 대조해 수락했다. AI는 Unity/테스트를 실행하지 않았고 실제 발견/실패/건너뜀·Unity 버전/XML은 추정하지 않는다. [증거 JSON](20261130_04_Step09Evidence.json)에 보고 원문/지문 출처와 실제 보고값을 반영했다. Authoring/미보고 GUI 세부·새 결함 5종의 기대 실패/복원·최종 복원 후 전체 회귀는 여전히 미확인이다. 기존 GUID 6건은 사용자 컴파일 성공만으로 해결 처리하지 않는다.

# 후속 작업

보고 06으로 남은 복원 후 정상 회귀 확인을 마쳤다. 다음은 Step 10 최종 범위/완료 조건 대조이며, 이미 성공한 테스트나 결함 실험을 반복 요구하지 않는다. 아래 이전 요청은 이력이다.

다음은 9-2 GUI와 9-3 새 결함 5종의 기대 실패/복원, 최종 복원 후 전체 회귀 결과이다. 이미 성공한 정상 실행은 반복 요구하지 않는다. 결함/복원으로 소스가 바뀐 뒤의 최종 전체 검사는 별도로 기록한다. 필수 확인이 미확인/실패이면 Step 9/10·Phase 3는 완료하지 않는다. Scene 작업은 필요하지 않다. 빌드는 사용자 선택이며 AI는 수행하지 않는다.

# 관련 문서

- [Phase 3 실행 계획](20261129_03_Roadmap01Phase03Plan.md)
- [검증 도구 안내](../../../../../Tools/Validation/README.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)

# 관련 작업 기록

- [Step 8 통합/결함 기준](20261130_03_Step08Validation.md)
- [Step 6 공통 뷰/호스트](20261130_01_Step06PresentationPreview.md)
- [Step 7 제작자 GUI](20261130_02_Step07Authoring.md)
- [Phase 2 과거 사용자 증거](../Phase02/20261129_02_Phase02Completion.md)

# 작성 완료 기준

이번 문서는 실행 준비/수신 상태를 기록한다. Step 9 완료에는 실제 Unity/전체 NUnit·필수 GUI·새 결함 기대 실패/복원·최종 정상 회귀와 소스/입력 대조 증거가 필요하다.


[보고 05](20261130_04_Step09UserReport05.txt)에서 새 결함 5종 모두 계획한 단언 실패를 확인했고 기존 Phase 2 결함 3종도 같은 기대 실패를 보고받았다. 마지막 중복 제목은 Mode/test에 따라 AcceptStalePresentationRequest로 식별한다. [현재 읽기 전용 대조](20261130_04_Step09Report05Audit.json)는 원본 소스/도구/입력 지문 일치·None/백업 없음을 확인했다. 각 복원 직후 선택 테스트 성공과 최종 전체 정상 회귀는 미보고이며, 처음의 사용자 None 출력은 최종 출력으로 간주하지 않는다. 이미 확인한 결함 실패를 반복할 필요는 없고 복원 후 성공 여부와 최종 전체 결과를 받는다. Step 9는 진행 중이다.
