# 작업 정보

## 작업명

Roadmap 01 · Phase 2 · Step 7 Scene 독립 제작자 기능 설정 창

## 작업 일자

20261127

## 작업 담당자

Codex — Editor 창/순수 모델·NUnit 작성·정적 검증·기록. 사용자 — 계획 Step 9의 Unity 컴파일·전체 EditMode·실제 창 확인.

## 상태

완료 — Step 7의 화면 코드·자동화 가능한 테스트 작성·정적 준비 범위. 실제 Unity 창 열기/클릭/가독성·컴파일·NUnit·물리 파일 IO는 미확인으로 Step 9에 남긴다. Phase 2 전체 완료가 아니다.

# 작업 목적

기존 구성 작업/판정/저장 경계를 제작자 Editor 화면에 연결하고 요청값·구현 지원·실제 상태·모든 차단 원인/경로를 구분한다. 미적용 편집과 적용된 검토 스냅샷, 파일 저장을 분리한다.

# 작업 대상

Application의 FeatureConfigurationEditorModel/FeatureConfigurationRow, Editor의 FeatureConfigurationWindow, EditMode 표시 모델 테스트, 관련 System/계획/Memory/로드맵/Task.

# 작업 전 상태

Step 1~6 구현/정적 준비 완료. C# 67개·실제 asmdef 7개·751개 예정 NUnit. 구성/그래프/지원/항목 판정과 편집/적용/파일 포트는 있으나 제작자 창과 편집 이력은 없었다. 제품 지원 목록은 비어 있으며 실제 GameSession/진행 데이터와 연결된 제작자 적용은 없다.

# 조사 내용

계획 Step 7의 네 작업과 Step 9 수동 확인 경계, GameConfiguration/FeatureAvailability, Step 6 workspace/repository의 현재 후보·revision·저장 충돌 정책을 대조했다. Tests.EditMode는 Editor를 참조하지 않으므로 Unity와 IO가 없는 모델을 Application에 두고 EditorWindow는 파일 선택/표현/플레이 상태 전달만 담당하도록 구성했다. 별도 판정기·테스트 지원 목록·Scene 연결을 추가하지 않았다.

# 작업 내용

| 세부 Step | 내용 | 결과 |
|---|---|---|
| 7-1 | Scene 독립 Editor 창 | `MorakMorak > Configuration > Feature Settings`, 실제 카탈로그 전체 30개 표시, 기존 테스트 결함 메뉴와 분리 |
| 7-2 | 표시 모델과 차단 진단 | ID/이름·필수 기반/선택·요청/출처·구현·실제 상태, 모든 실제 원인/경로. 검증 오류는 별도 배너 |
| 7-3 | 편집/검증/적용 상태 | 차단된 하위 선택 편집, 기반 읽기 전용, 미검증 상태는 미확정 표시, 현재 후보와 Applied 별도 표시 |
| 7-4 | 저장/재열기/Undo/dirty | 명시적 파일 작업, 충돌 보존, 편집 이력/증가 revision, 초안과 저장 기준 복원 |
| 7-5 | 자동화 가능한 테스트 작성 | 순수 모델 신규 NUnit 25개, 원인/경로·보존·왕복·오류·플레이 중 거부 |
| 7-6 | 정적 검사/문서 완료 | 소스 지문·사례 집계·C# 구문/타입·통합 도구와 후속 수동 절차 기록 |

## 코드 경계와 편집 정책

- [FeatureConfigurationRow](../../../../../Assets/MorakMorak/Runtime/Application/FeatureConfigurationRow.cs)는 카탈로그 정의와 판정기의 FeatureAvailabilityState를 그대로 보유한다. 원인 ID/이름·Off/미구현과 모든 경로를 문자열로 표시하며 별도 가용성 계산을 하지 않는다.
- [FeatureConfigurationEditorModel](../../../../../Assets/MorakMorak/Runtime/Application/FeatureConfigurationEditorModel.cs)은 기존 workspace/repository/codec을 사용한다. 체크 편집은 선택한 기능만 변경하고 콘텐츠 revision을 증가시킨다. 기반 2개는 편집 거부, 선택 28개는 차단 여부와 관계없이 편집 가능하다. 기본값 복원은 명시 flag를 제거하며 선택 기능의 기본 Off로 돌아간다.
- 원문 편집은 즉시 기존 후보를 낡게 만들며 검증 전 상태를 실제 결과처럼 표시하지 않는다. Validate/Save는 Apply하지 않고 실패 후 기존 적용값은 남는다. Apply 성공 때만 이 창의 Applied를 교체한다. 미구현/Off는 정상적인 차단 결과이고 잘못된 구성은 필드/대상/원인/경로를 가진 오류이다.
- 이 창은 **새 게임 구성의 제작 검토 전용**이며 진행 파일/실제 GameSession을 로드하거나 변경하지 않는다. 기존 진행에 대한 호환 승인 버튼도 없다. 현재 새 게임 검토 문맥을 화면에 표시한다. Unity 플레이 중/진입 중에는 모델과 버튼에서 Apply를 거부하며 정지 후 다시 명시적으로 적용한다. 실행 게임의 수명/상태를 편집용 workspace에 가장하지 않는다. 향후 실제 세션 연결 시 기존 진행 출처·수명/호환 어댑터가 필수이다.
- [FeatureConfigurationWindow](../../../../../Assets/MorakMorak/Editor/FeatureConfigurationWindow.cs)는 OnEnable에서 기존 식별자 프로필/그래프 JSON을 Infrastructure 파일/코덱 경계로 읽고 Core로 검증한다. 실패 시 창 초기화 오류이며 가짜 카탈로그/지원 fallback은 없다. 현재 제품 지원은 빈 목록이므로 전부 미구현인 것이 정상이다.
- 새 초안은 빈 JSON 편집 영역이다. ID를 자동 발급하거나 임의 제품 구성을 저장하지 않는다. 제작자는 정책상 발급한 ID의 구성 JSON을 입력/열기 후 검증한다. 콘텐츠 항목 입력 공급은 아직 없어 창에서 이를 명시한다. 실제 콘텐츠 serializer/항목 편집기 구현 완료로 처리하지 않는다.
- 파일 선택은 Editor, 경로/UTF-8/version·교체는 기존 ConfigurationFileStore, 검증/저장은 repository 책임이다. 저장은 현재 유효 후보만 가능하다. 다른 이름 저장은 새 파일 생성이며 기존 대상은 `ConfigurationWriteConflict`로 거부한다. 덮어쓰려면 그 파일을 먼저 열어 version을 확보한다. 실패 시 경로/저장 기준/적용값을 성공 상태로 바꾸지 않는다.
- 로드/새 초안 전 미저장 변경을 버릴지 확인한다. 재열기는 검증된 편집값만 교체하며 자동 적용하지 않는다. Editor 창의 `hasUnsavedChanges`/SaveChanges와 serialized 초안/기준값을 연결했으며 실제 닫기/취소 동작도 Step 9에서 확인한다.
- 창 전용 Undo/Redo 버튼과 Ctrl/Cmd+Z·Shift+Z/Y를 제공한다. 최대 32개·총 4194304문자 이력이며 새 문서/재열기/도메인 재로드에서 이력을 초기화한다. 유효 구성 이력 복원은 요청값을 복원하고 contentRevision은 현재 최고값 다음으로 증가시켜 낡은 revision Apply를 만들지 않는다. 따라서 과거 저장값으로 Undo해도 revision 변경 때문에 다시 저장이 필요하다. 손상 원문 이력도 원문으로 복원 가능하고 자동 적용하지 않는다.
- 도메인 재로드는 초안·저장 기준·파일 version만 복원한다. Applied 실행 표식은 직렬화하지 않으며 창에 재적용 필요를 표시한다. Scene/에셋 dirty가 아니라 창 객체만 dirty로 표시한다.

## NUnit 작성

[표시 모델 테스트](../../../../../Assets/MorakMorak/Tests/EditMode/FeatureConfigurationEditorModelTests.cs)는 일반 23개+매개변수 사례 2개=25개이다. 실제 카탈로그 30개와 판정 결과 객체 대응, 제품 미구현, 하위 편집/부모 왕복, 복수 원인/전체 경로, 기반/미등록 거부, 기본/명시값, 미적용/적용 분리, 손상 원문, 플레이 중 Apply 거부, 증가 revision Undo/Redo·이력 상한/고갈, 저장/재열기/누락 값, 빈 편집 dirty, 쓰기 충돌/잘못된 로드 후 보존, 재로드의 적용 표식 제외를 검사하도록 작성했다.

저장 포트 대역은 모델/파일 version 정책을 검사한다. 실제 파일 IO 테스트는 Step 6의 물리 저장 테스트와 함께 Step 9에서 실행한다. 이 25개를 실행했거나 UI 배치/클릭을 자동 검증했다고 보고하지 않는다.

# 영향 범위

새 C# 4개와 해당 비 Scene metadata. 기존 C# 67개·asmdef 7개·정책/그래프 데이터·테스트·사용자 파일은 보존했다. Scene 내용/metadata/빌드 Scene 목록·패키지·ProjectSettings는 조사/변경하지 않았다. 플레이어 UI나 실제 게임/진행 데이터에는 연결하지 않는다.

# 검증 내용

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_09_Step07Audit.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_09_Step07StaticValidation.json
git diff --check
```

정적 C# 파싱/타입 진단만 수행하며 Emit/컴파일러/Unity/빌드/NUnit은 호출하지 않는다. 기존 도구의 PowerShell fixture와 제품 NUnit 수를 구분한다. 문자열/정적 검사로 시각 배치/실제 동작 성공을 대신하지 않는다.

# 검증 결과

- [Step 7 지문/집계](20261127_09_Step07Audit.json): 이전 C# 67개 불변, 신규 4개·현재 71개/asmdef 7개. 신규 예정 NUnit 25개·전체 예정 776개. 실제 발견/실행/통과/실패/건너뜀은 미확인이다.
- C# 정적 구문/타입 진단 오류/경고 0. 통합 결과와 기존 발견은 [정적 검증 JSON](20261127_09_Step07StaticValidation.json)에 기록한다.
- 최종 통합 결과는 아래 최종 대조에 기록한다. 물리 구성 IO/제품 NUnit·Unity 창·실제 게임/진행 데이터 성공을 뜻하지 않는다.

## 최종 대조

- 통합 11종 결과는 KnownFindingsOnly·종료 코드 1이다. 신규 발견 0·기존 Renderer2D GUID 발견 6건이며 전체 무오류 통과로 표시하지 않는다.
- C# 71개/실제 asmdef 7개의 정적 구문·타입 진단 오류/경고 0. 기존 그래프 도구 fixture 26/26·기존 검사기 fixture 40/40 성공이며 제품 NUnit 실행 수와 구분한다.
- 이전 C# 67개 SHA256 일치·새 4개와 비 Scene metadata, 문서/링크/필수 섹션·참조/Editor 격리·정책/그래프 입력·공백/진행 상태를 대조했다.
- 신규 25개/전체 예정 776개 NUnit과 물리 IO/실제 창 확인은 미실행이다. 결과 기록 뒤 문서/규칙/설계·공백 검사를 다시 수행한다.

# 후속 작업

다음은 Step 8 통합 정적 검사·테스트 계약/회귀/결함 검출 대응이다. Step 9 사용자 실행 결과를 받기 전에는 실제 컴파일·NUnit·창 확인을 완료로 바꾸지 않는다.

이번 Step에 즉시 필요한 수동 작업은 없다. Step 9에서 다음을 확인한다.

1. Unity import/컴파일 오류 여부와 현재 전체 EditMode 결과를 제공한다. 현재 776개는 소스 기준 예상이며 실제 발견 수는 실행 결과를 따른다.
2. `MorakMorak > Configuration > Feature Settings`를 연다. 새 초안에 아래 **테스트 입력 예시**를 붙여 넣고 검증한다. 예시 ID는 새 제품 발급을 뜻하지 않는다.

```json
{"definitionSchema":1,"gameId":"game-0001","contentRevision":1,"themeId":"theme-0001","featureFlags":[{"id":"feature-0005","requested":false},{"id":"feature-0007","requested":true},{"id":"feature-0003","requested":true},{"id":"feature-0030","requested":false}],"contents":[]}
```

3. Resource Off/AutomaticProduction On에서 하위 On 유지·편집 가능, OfflineProduction의 Resource/LocalSave 차단 원인과 전체 경로를 확인한다. 제품 지원은 비어 있으므로 미구현 원인도 남아야 한다. 상위 On/Off 왕복·기본값 복원·Undo/Redo와 JSON/표시의 가독성을 확인한다.
4. Apply 후 체크 변경/손상 JSON/검증 실패에도 적용된 스냅샷이 남는지 확인한다. 플레이 중 Apply 비활성·정지 후 명시적 적용을 확인한다. 이것은 실제 플레이 게임 변경 검사가 아니라 창의 편집 정책 확인이다.
5. 테스트 전용 새 `.json` 파일에 저장/재열기하고 하위 On·누락 기본값·저장/적용 분리를 확인한다. 외부 변경 뒤 저장 충돌·기존 대상에 다른 이름 저장 거부·취소/닫기 미저장 안내·도메인 재로드의 초안 보존/적용 표식 미복원을 확인한다. 실제 게임 구성/진행 파일을 실험 대상으로 사용하지 않는다.

빌드·Scene 연결은 이 작업에 필요하지 않다. 실제 창 클릭/가독성·컴파일/Test Runner 결과는 Step 9에서 기록하며 지금 실행을 요구하지 않는다.

# 관련 문서

- [실행 계획](20261127_02_Roadmap01Phase02Plan.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [FeatureAvailability](../../../../02_Systems/FeatureAvailability.md)
- [구현 규칙](../../../../01_Rules/IMPLEMENTATION_RULE.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [System Task 템플릿](../../../../99_Templates/SYSTEM_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Step 6 구성/파일 경계](20261127_08_Step06ConfigurationBoundary.md)
- [Step 4 기능 판정](20261127_06_Step04FeatureAvailability.md)
- [Step 5 항목 판정](20261127_07_Step05ItemAvailability.md)

# 작성 완료 기준

Step 7의 Scene 독립 창·분리된 표시/편집 모델·요청값 보존/원인 표시·검증/적용/저장/Undo 경계와 자동화 가능한 테스트가 준비됐다. 실제 창/클릭/가독성·Unity/NUnit은 Step 9 미확인으로 남겼다.
