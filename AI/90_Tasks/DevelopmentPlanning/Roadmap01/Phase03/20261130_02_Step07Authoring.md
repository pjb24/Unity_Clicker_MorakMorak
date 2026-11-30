# 작업 정보

## 작업명

Roadmap 01 · Phase 3 · Step 7 제작자 선택/작성·저장/재열기 UI

## 작업 일자

20261130

## 작업 담당자

Codex — 편집 모델/메모리 공급·GUI·NUnit 작성·정적 검증. 사용자 — Step 9 Unity 컴파일/빌드·Test Runner·실제 GUI 확인.

## 상태

Step 7 완료 — 7-1~7-3 코드/테스트 작성과 정적 준비 완료. 실제 Unity GUI/닫기·재로드/내보내기 조작과 새 NUnit 실행 확인은 Step 9 대기이다. Phase 3 전체는 진행 중이다.

# 작업 목적

실제 구성·테마·표현 선택을 GUI로 편집/검증하고 공통 뷰에 명시적으로 적용하며 원본 저장·안전한 재열기·배포 내보내기를 제공한다.

# 작업 대상

Application의 PresentationDocumentEditorModel, Infrastructure의 PresentationPackageOverlaySource, Editor의 PresentationAuthoringWindow, 새 NUnit suite/목록·정적 감사·현재 상태 문서.

# 작업 전 상태

Step 1~6 완료, C# 130개·asmdef 7개·정적 NUnit 예정 1,060개/288개 메서드이다. 실제 공급/공통 UI Toolkit 뷰와 실행 미리보기는 있었지만 테마/표현 선택의 JSON 편집·저장/재열기 모델·GUI는 없었다. 기존 구성 편집 모델과 파일 저장 보호·공통 조립을 재사용했다. 기존 수정/미추적 파일은 보존한다.

# 조사 내용

FeatureConfigurationEditorModel은 기능 요청/명시·누락 보존·bounded Undo/revision·구성 저장을 제공한다. ConfigurationFileStore는 JSON 종류에 독립적인 엄격 구문/UTF-8·version 비교·명시 대상 교체와 FileShare.None/DeleteOnClose 잠금을 제공한다. 원본 테마/선택은 JSON이므로 ScriptableObject 원본 생성이나 Scene 연결이 필요하지 않다. 편집한 테마도 공통 loader에서 전체 공급/출처를 검증해야 하므로 파일을 덮어쓰지 않는 메모리 overlay를 추가했다.

# 작업 내용

## 7-1. 제작자 선택·진단·공통 미리보기 — 완료

`MorakMorak > Presentation > Authoring` 창을 추가했다. 기존 Runtime Preview/Feature Settings 창은 보존한다. 현재 패키지 manifest의 구성 2·테마 2·선택 4개만 문서 목록으로 제공하고 원본 경로·생성 payload 경로·편집 파일을 구분한다. 미리보기 game/selection도 실제 공급에서 선택한다. 다른 gameId는 미리보기 종료 후 새 소유자로 검증한다. 테마 편집 시 해당 테마를 가리키는 실제 명시 선택을 찾아 미리보기하며, 선택 JSON 편집 시 해당 선택 원본을 사용한다.

PresentationDocumentEditorModel은 등록된 문서의 순수 편집 상태·검증/진단·저장 기준만 소유한다. 구성의 요청/의존 상태·Undo·저장은 기존 FeatureConfigurationEditorModel에 위임한다. 테마/선택은 기존 codec/Core 검증기와 문서 identity·테마 revision/에셋 출처를 확인한다. 제품 지원을 등록하거나 UI용 판정을 재구현하지 않는다.

PresentationPackageOverlaySource는 등록된 configuration/theme/selection payload만 복사해 교체하고 대응 hash의 임시 manifest를 제공한다. 프로필/그래프·에셋 문서 교체와 미등록 경로는 거부한다. 편집/검증 중 원본/생성 파일·pointer는 바꾸지 않는다. 이 manifest는 메모리 미리보기의 출처이며 디스크 원본이 저장됐다는 증거가 아니다. 공통 loader→composition Prepare→기존 Unity 뷰로 이어지고 검증은 숨긴 후보만 준비한다. Apply 버튼은 현재 문서 검증과 같은 준비 후보가 있을 때만 명시 게시한다. 편집/Undo/선택 변경은 후보를 취소하고 현재 적용을 유지한다. Off/미지정과 에셋/검증 실패는 사유로 구별한다.

## 7-2. 편집·복사·Undo/dirty·취소/재로드 — 완료

현재 생성 입력을 복사하는 실제 템플릿/새 초안, 원본/다른 JSON 열기, 다중 행 편집·명시적 LF 정리, JSON 전체 복사, 선택 가능한 작업/오류/파일 경로/기능 차단 원인과 전체 진단 복사를 제공한다. 오류를 정상 중립 테마로 숨기거나 검증 전 자동 저장/적용하지 않는다. 구성 요청 행은 기존 모델을 사용하고 부모 Off로 자식 On을 지우지 않는다.

구성 Undo/Redo는 기존 증가 revision 정책을 유지한다. 테마 Undo/Redo도 이미 관측한 최댓값보다 큰 themeRevision으로 복원하고 int.MaxValue에서는 이력/본문을 소비하지 않고 거부한다. 같은 revision의 역할 변경·revision 하향은 현재 문서의 수락 기준/공급 기준과 비교해 거부한다. 선택 원본은 schema/명시 모드/ID를 보존한다. 텍스트 이력은 기존 모델과 같은 32개/총 4,194,304자 한계를 사용한다. Undo는 JSON 편집 모델의 GUI 버튼이며 실제 에셋 Undo 대역을 만들지 않았다.

미저장 상태와 저장 기준/version을 분리하고 문서 전환/새 초안/다시 읽기에 버리기 확인을 둔다. hasUnsavedChanges/SaveChanges로 닫기 안내를 연결한다. 준비 취소는 초안/현재 적용을 유지하고 미리보기 종료는 적용 소유자만 해제한다. 도메인 재로드는 편집 텍스트·저장 기준/version만 복원하고 검증/적용·실행 표식은 복원하지 않는다. Play Mode에서는 조작을 막고 진입/복귀 시 미리보기 소유자를 종료한다.

## 7-3. 원본 저장·명시 내보내기·재열기 — 완료

원본 저장/다른 이름 저장은 검증된 문서만 ConfigurationFileStore로 전달한다. 현재 파일은 관측 version을 사용해 외부 변경을 거부하고, 다른 기존 대상은 읽은 version과 명시적 덮어쓰기 동의를 받은 뒤 저장한다. 기존 DeleteOnClose 잠금/임시 파일 검증/교체 계약을 재사용하며 임의 lock 삭제 코드를 추가하지 않았다. 생성 사본 직접 저장과 다른 종류/ID의 등록 원본 덮어쓰기는 거부한다. 실패/취소는 본문/dirty/저장 기준을 유지한다.

등록 원본 경로에 검증/저장한 문서만 `저장한 원본 → 배포 내보내기` GUI 동작으로 기존 Export-PresentationPackage.ps1을 호출할 수 있다. 숨긴 PowerShell 프로세스는 정적 JSON 공급 내보내기 도구만 호출하고 종료 코드/표준 출력/오류를 표시한다. Unity/컴파일러/빌드/Test Runner를 호출하지 않는다. 시간 초과는 오류이며, 도구 자체의 기존 검증/원자 pointer 계약을 사용한다. 다른 이름 저장한 별도 사본은 자동 등록/제품 발급되지 않고 명시 등록 원본 저장이 필요하다고 안내한다.

내보내기는 자동 Apply하지 않는다. `공급 다시 읽기`로 새 생성 공급을 명시적으로 받아 새 미저장 템플릿으로 열 수 있으며, 원본/다른 JSON 재열기는 검증에 성공했을 때만 현재 편집 문서를 교체한다. AI는 이번 작업에서 이 GUI나 원본 저장/내보내기를 실행하지 않았다. 정상 원본과 배포 사본은 그대로다.

# 영향 범위

새 C# 4개(Application/Infrastructure/Editor/테스트 각 1)와 비 Scene meta, suite 목록·System/Memory/계획/로드맵/Tasks 현재 상태와 이번 증거이다. 기존 C# 130개·실제 입력/생성 공급/pointer·제품 지원·asmdef/참조 방향은 보존한다. 새 영구 ID·제품/Scene·실제 게임/진행 저장 구현은 추가하지 않았다.

# 검증 내용

새 NUnit 23개 사례/12개 메서드를 작성했다. 세 종류 실제 템플릿의 미검증 저장 거부·저장/재열기·명시/누락 값·외부 version 충돌·실패 입력 보존·구성/테마 Undo/revision·저장 기준을 가진 dirty 재로드·A/B/Off 선택 overlay·공통 Unity 뷰 Apply/취소/Undo와 원본 불변·overlay 복사/권한·명시 오류/에셋 출처·revision 상한을 다룬다. 파일 저장 backend의 실제 잠금/교체 NUnit과 정적 exporter 검사는 기존 공통 증거/도구를 재사용한다. 새 테스트는 실행하지 않았다.

[감사 스크립트](20261130_02_Step07AuthoringAudit.ps1)는 Step 6 기준 소스/실제 입력·생성 지문, 신규 파일/meta·C# metadata 구문/타입 분석·suite 예정 목록·통합 15종을 대조한다. 컴파일러 실행/Emit/DLL 생성·Unity/Test Runner·Scene 작업은 하지 않는다.

# 검증 결과

[정적 결과 요약](20261130_02_Step07StaticValidationSummary.json): 15종 KnownFindingsOnly·종료 코드 1, 신규 발견 0·기존 Renderer2D GUID 6건이다. [편집/공급 감사](20261130_02_Step07AuthoringAudit.json): 오류 0, 기존 C# 변경 0개·신규 4개와 실제 데모 공급 지문 보존이다. C# 134개·asmdef 7개, 구문/타입 오류/경고 0이다.

정적 NUnit 예정 목록은 Phase 1 389+Phase 2 393+Phase 3 301=1,083개·300개 메서드이다. 실제 새 발견/실행/통과와 GUI 조작/배포 내보내기 성공은 미확인이다. 이전 사용자 782개 성공은 Phase 2 증거이다. Step 7의 GUI 코드·자동화 가능한 테스트/정적 준비를 완료 처리하며 실제 Unity/Phase 3 전체 완료로 확대하지 않는다.

# 후속 작업

다음은 Step 8 실제 입력 정적 검사·전체 회귀/결함 대응 통합이다. 이번 편집 모델/overlay/공통 Apply/저장과 기존 제작자 GUI 도구의 핵심 오구현을 결함/기대 단언에 대응시키고, 실제 실행은 Step 9에서 사용자 증거로 확인한다.

현재 필요한 수동 작업은 없다. 후속 Step 9의 GUI 확인은 다음과 같다.

1. Unity 컴파일 후 `MorakMorak > Presentation > Authoring`을 연다. 실제 문서를 선택하고 원본/생성 경로·초안/검증/미저장·현재 적용을 구분한다. 검증 전 Apply/저장을 할 수 없어야 한다.
2. 텍스트/기능 요청을 편집하고 `검증 / 비활성 준비`→`명시적 Apply`를 누른다. 테마 변경은 revision을 증가시킨다. Undo/Redo·A/B/Off·취소·진단 선택/전체 복사를 확인한다. 다른 구성은 미리보기 종료 후 연다. 제품 지원/실행은 계속 차단이다.
3. 먼저 별도 JSON 사본으로 저장/재열기·dirty/닫기 안내를 확인한다. 기존 대상 동의 취소·외부 변경 시 충돌 보존, 도메인 재로드/Play Mode 후 자동 적용 부재를 확인한다. 정상 데모 원본을 오류 실험용으로 훼손하지 않는다.
4. 배포 갱신이 필요한 정상 편집만 등록 원본 경로에 저장하고 명시 내보내기를 실행한다. 결과/종료 코드 확인 후 공급 다시 읽기를 사용한다. 등록 원본을 변경했다면 Task 증거와 정적 검사를 새 입력에 맞춰 갱신해야 한다.
5. EditMode 전체 NUnit의 발견/실행/실패/건너뜀·XML/상세 결과와 GUI/Console 결과를 전달한다. AI는 이 실행을 하지 않았다.

Scene 연결은 필요하지 않다. 이 절차는 정적 검사를 사용자에게 다시 맡기는 지시가 아니라 native GUI/수명 실행을 확인하기 위한 후속 절차이다.

# 관련 문서

- [Phase 3 실행 계획](20261129_03_Roadmap01Phase03Plan.md)
- [GamePresentation](../../../../02_Systems/GamePresentation.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [Architecture](../../../../00_Project/ARCHITECTURE.md)

# 관련 작업 기록

- [Step 6 공통 뷰/호스트 인수인계](20261130_01_Step06PresentationPreview.md)
- [Step 5 조립 경계](20261129_08_Step05Composition.md)

# 작성 완료 기준

제작자의 선택/작성/검증/적용/저장/재열기를 공통 코드·예정 테스트와 연결하고 실제 GUI/Unity/NUnit 실행과 원본/배포 변경의 증거를 구분하여 인계한다.
