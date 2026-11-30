# 작업 정보

## 작업명

Phase 3 Step 9 사용자 피드백 — 제작자 자동 줄바꿈·저장/열기 IMGUI 수명 수정

## 작업 일자

20261130

## 작업 담당자

Codex — 코드/테스트 작성·정적 검증·사용자 증거 기록. 사용자 — 실제 GUI 재확인/새 NUnit·결함 실험.

## 상태

수정 후 핵심 GUI/컴파일·정상 1,089개 성공 사용자 확인 완료. 자동 줄바꿈·저장/열기 오류 해소를 보고 04로 확인했다. 새 결함/복원·최종 회귀는 남아 있어 Step 9/10·Phase 3 전체 완료는 아니다.

# 작업 목적

사용자가 보고한 Authoring 저장/다른 JSON 열기의 EndLayoutGroup 오류와 긴 JSON의 가독성을 수정하고 두 창의 역할/LF 정리의 의미를 명확히 한다.

# 작업 대상

Editor의 PresentationAuthoringWindow, 새 PresentationAuthoringWindowTests·suite manifest, Step 9 증거/작업 기록과 현재 상태 문서.

# 작업 전 상태

사용자 컴파일/정상 EditMode 1,085개 성공과 Runtime Preview의 설명/테마 교체·버튼 비활성을 받았다. [보고 03](20261130_04_Step09UserReport03.txt)에서 Authoring의 명시 Apply·잘못된 JSON/이전 화면 보존·오류 원인 복사·부모 Off/자식 On·Undo/dirty/닫기 안내를 확인받았다. 저장·다른 JSON 열기 후 EndLayoutGroup 오류 2건과 자동 줄바꿈 요청이 추가되었다. 기존 원본/사용자 파일·이전 증거를 보존한다.

# 조사 내용

DrawEditor는 ScrollView/DisabledScope/HorizontalScope 안에서 Command의 action을 즉시 실행했다. 이 action은 파일 선택/저장·덮어쓰기 대화상자나 문서/GUI 교체를 수행한다. 사용자의 EndScrollView/Scope.Dispose 스택과 일치하는 경로이며 modal 호출/모델 변경이 열린 IMGUI 레이아웃 수명에 섞인 것이 원인으로 보인다. 실제 Native 재현은 AI가 하지 않았다.

표현 제작의 TextArea/SelectableLabel은 너비/wordWrap을 명시하지 않았다. 기존 Feature Settings의 wrapped GUIStyle과 너비 기반 CalcHeight 방식을 참고했다. 사용자 저장 사본 game-0001.json은 기존 정의 검사기에 명시 경로로 전달한 읽기 전용 검사에서 1개 정상·오류 0을 확인했다. 이를 제품/배포 원본으로 등록하지 않고 수정/삭제하지 않았다.

# 작업 내용

## 9-F1. IMGUI와 작업 실행 경계 분리

Command는 버튼을 그릴 때 작업을 한 번 대기시키고 EditorApplication.delayCall에서 실행한다. 모든 레이아웃 그룹이 닫힌 뒤 파일 대화상자·모델 전환·미리보기 계층 변경을 수행한다. 문서 popup/선택·기능 요청 변경과 재읽기에도 같은 경계를 사용하고, DrawEditor는 파일 작업/모델 교체/Persist를 직접 실행하지 않는다. 기존 GUIUtility.ExitGUI를 통한 중단/계층 교체 경로도 제거했다.

중복 대기/실행 중 재진입을 거부한다. 텍스트는 최신 값을 보관하고 작업 전에 먼저 모델에 반영하며 실패/초과 입력이면 이전 텍스트로 저장 작업을 진행하지 않는다. 검증을 자동 수행하지 않는다. 텍스트/작업 대기·실행 중과 Play Mode/컴파일 중에는 조작을 막는다. 예외는 작업 메시지에 보존하고 실행 가드는 finally로 해제한다.

닫기/비활성화·Play Mode 전환은 delayCall 구독과 대기 작업을 취소한다. 미저장 편집 텍스트는 먼저 모델/직렬화 상태에 반영해 유지한다. 닫힌 창의 대기 저장/열기가 나중에 실행되지 않는다. 저장 자체의 validation/version·동의·DeleteOnClose/임시 교체 backend는 변경하지 않았다.

## 9-F2. 자동 줄바꿈·LF 안내

GUIStyle은 wordWrap=true/richText=false이고 IMGUIContainer의 실제 너비(초기에는 창 너비)를 기준으로 TextArea/진단/경로·차단 원인의 높이를 계산한다. JSON/메시지는 세로 ScrollView에서 창 너비에 맞춰 표시한다. 자동 줄바꿈은 렌더링 설정이며 원문에 줄바꿈/공백을 삽입하거나 JSON을 재직렬화하지 않는다.

`줄바꿈 LF 정리`는 실제 CRLF/CR을 LF로 통일한다. 긴 줄을 나누는 기능이나 JSON 들여쓰기/정렬 기능이 아니며, JSON 문자열 안의 백슬래시로 이스케이프한 텍스트를 해석/재작성하지 않는다. 실제 편집이므로 모델 Undo/dirty·재검증/명시 저장 경계를 따른다. 창에 이 설명과 두 창의 역할 안내도 표시한다.

## 9-F3. 두 창의 역할

| 창 | 편집/확인 대상 | Apply 결과 |
|---|---|---|
| Configuration > Feature Settings | 기능 구성 JSON·명시/누락 요청·의존/차단 원인·구성 저장/재열기 | 해당 창의 구성/가용성 검토 snapshot. 테마 뷰를 만들지 않음 |
| Presentation > Authoring | 실제 공급에 등록된 구성·테마·표현 선택 JSON, 원본/생성 관계·저장/배포 내보내기 | 같은 구성/판정·테마/에셋 묶음을 공통 뷰로 미리보기 |

Authoring의 구성 편집 내부는 같은 FeatureConfigurationEditorModel/validator/evaluator/파일 보호를 재사용한다. 두 창은 독립된 편집/적용 상태를 가지며 한 창의 Apply가 다른 창이나 실제 게임에 자동 반영되지 않는다. 공통 파일을 저장한 경우 다른 창은 명시적으로 재열기/검증해야 한다. 기존 Feature Settings를 제거/대체하거나 실제 GameSession에 연결하지 않았다.

## 9-F4. 회귀 테스트/증거 범위

새 EditMode 4개는 실제 EditorWindow를 표시하지 않고 생성해 지연 dispatch를 반사 호출한다. 대기 중 action 미실행/직렬화·중복/재진입 방지, 예외 후 재사용, 최신 raw CRLF 텍스트의 먼저 반영/검증 부재·초과 입력의 대기 저장 거부, 비활성화 시 대기 작업 취소/dirty 텍스트 보존을 검사하도록 작성했다. teardown은 자기 테스트 창/구독을 정리한다. asmdef에 Editor 참조 간선을 추가하지 않고 타입 이름/반사를 사용한다.

이 테스트는 실제 file panel·IMGUI pixel/resize·저장/열기 modal의 재현 증거가 아니다. Unity Test Runner를 AI가 실행하지 않았다. 최종 GUI 해소는 사용자의 제한된 재확인으로 받는다.

# 영향 범위

기존 Editor 파일 1개 수정·새 NUnit C# 1개/비 Scene meta·suite 등록·문서/증거이다. 런타임 구성/표현·원본/생성 공급·기능 지원·기존 저장 backend·asmdef 참조는 보존한다. 사용자 game-0001.json 사본도 보존한다. Scene/빌드/Test Runner를 실행하지 않는다.

# 검증 내용

[감사](20261130_05_Step09AuthoringFixAudit.json)와 [재실행 스크립트](20261130_05_Step09AuthoringFixAudit.ps1)는 수정 전 Step 9 기준과 기존 Source/Tool/입력·생성 hash를 대조한다. 허용한 Editor 1개/manifest·새 테스트 1개 외 변경과 사용자 저장 사본의 의도치 않은 변경을 검사한다. metadata C# 구문/타입·전체 예정 목록·[통합 16종](20261130_05_Step09AuthoringFixStaticValidationSummary.json)·기존 발견 분리를 확인한다. 사용자 원문/이전 성공은 과거 기준 증거로 보존한다.

# 검증 결과

정적 C# 136개·asmdef 7개, 구문/타입 오류/경고 0이다. 예정 NUnit은 기존 1,085+새 4=1,089개·306개 메서드(Phase 1 389+Phase 2 393+Phase 3 307)이다. 사용자 1,085개 성공은 수정 전 기준의 성공이며 수정 후 1,089개 실행/통과로 확대하지 않는다.

통합 정적 16종은 KnownFindingsOnly·종료 코드 1·신규 발견 0·기존 Renderer2D GUID 6건이다. 감사 오류 0, 기존 런타임 변경 0·원본/생성 공급/사용자 사본 보존이다. [보고 04](20261130_04_Step09UserReport04.txt)로 수정 후 GUI 줄바꿈/저장/열기 오류 해소와 컴파일/1,089개 성공·예상 밖 오류/경고 없음을 확인했다. [지문 대조](20261130_04_Step09Report04Audit.json)는 현재 수정 기준의 변경 0을 확인했다. 취소/세부 라운드트립·XML 분해는 개별 보고가 없으며 새 결함 실험/복원 전후 결과도 추정하지 않는다. Step 9는 진행 중으로 유지한다.

# 후속 작업

보고 04로 창 너비별 줄바꿈·저장/열기 오류 해소와 최신 정상 전체 성공을 확인했다. 아래 수정 직후 재확인 요청은 수행된 범위에서 해소되었으며 같은 확인을 반복 요구하지 않는다. 남은 우선 작업은 새 결함 5종의 기대 실패/복원과 그 후 최종 전체 회귀이다.

보고 04로 창 크기에 따른 긴 JSON 줄바꿈과 저장/다른 JSON 열기의 오류 해소를 확인했다. 취소·세부 라운드트립은 별도 보고가 없어 성공으로 추정하지 않는다. 이미 확인한 GUI와 정상 테스트의 즉시 반복은 요구하지 않는다.

새 PresentationAuthoringWindowTests 4개를 포함한 정상 1,089개 성공을 보고받았다. 남은 새 결함 5종 실험/복원과 최종 전체 EditMode에서는 최신 1,089개 예정 목록을 기준으로 실제 결과를 기록한다. 결함·최종 회귀의 필수 증거 전에는 Step 9/10을 완료하지 않는다. Scene 작업이나 별도 빌드를 추가 요구하지 않는다.

# 관련 문서

- [Step 9 수행/절차](20261130_04_Step09UserVerification.md)
- [증거 기록](20261130_04_Step09Evidence.json)
- [GamePresentation](../../../../02_Systems/GamePresentation.md)
- [검증 도구](../../../../../Tools/Validation/README.md)

# 관련 작업 기록

- [사용자 보고 03](20261130_04_Step09UserReport03.txt)
- [Step 7 작성 모델/GUI](20261130_02_Step07Authoring.md)

# 작성 완료 기준

레이아웃과 modal/문서 변경의 실행 경계·원문을 바꾸지 않는 자동 줄바꿈·닫기/예외/dirty 보존을 코드와 정적/작성 테스트로 대응시키고 실제 수정 후 사용자 확인을 별도로 받는다.
