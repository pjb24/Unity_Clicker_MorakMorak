# 작업 정보

## 작업명

Roadmap 01 · Phase 2 · Step 6 구성 적용·실행 허용·원본 저장/보존 경계

## 작업 일자

20261127

## 작업 담당자

Codex — 계약/조립/코덱/저장 코드·NUnit 작성·정적 검사·기록. 사용자 — 계획 Step 9의 Unity 컴파일·전체 EditMode·화면 확인.

## 상태

완료 — 구성 작업 인스턴스·후보/적용·실행 허용·엄격 JSON/구성 파일 포트와 테스트/정적 준비 범위. 실제 C#/NUnit·물리 구성 파일 IO·Unity 실행은 미확인이다. 전체 GameSession/게임 핸들러·진행 저장·UI·Phase 2 전체 완료를 뜻하지 않는다.

# 작업 목적

편집/검증 후보/적용 상태를 분리하고 초기화 전용 적용·revision/호환 검토·현재 평가의 실행 허용·실패 시 원본 보존을 코드 경계로 연결한다. 구성 원본 저장과 진행 저장을 구분하고 하위 On/명시적 Off/누락 값을 유지한다.

# 작업 대상

Application의 구성 작업/실행 경계, Contracts의 구성 입출력/값, Infrastructure의 JSON/구성 저장, EditMode 테스트와 관련 System·Memory·계획/로드맵/Tasks.

# 작업 전 상태

Step 1~5 완료·Step 6~10 대기. 기존 C# 47개/asmdef 7개·683개 예정 NUnit이 있었다. Core는 구성/그래프/기능/항목 판정을 제공했지만 적용/수명/실행 검사·제품 JSON 코덱/구성 파일 저장 포트는 없었다. 전체 GameSession·실제 생산/구매/소비/진행 저장 핸들러도 없다. 이전 소스/결과·사용자 파일은 보존했다.

# 조사 내용

- Step 1의 초기화 시 적용/라이브 변경 거부·schema 1·진행 호환/보존 정책과 Step 2~5의 입력/평가/Scope를 대조했다.
- Infrastructure는 Contracts만 참조하므로 파일/문자열 경계와 Core 검증을 분리하고 Application이 포트를 조정해야 한다. 기존 실제 asmdef 7개를 유지했다.
- 실제 게임 호출부가 없어 전체 게임을 대역으로 구현 완료 처리하지 않았다. 후보/적용/실행의 인스턴스 경계를 마련하고 이후 GameSession/핸들러가 사용할 인수 조건을 남겼다.
- 모든 실제 Unity/빌드/Test Runner/Scene 작업은 수행하지 않았다. 작성한 실제 파일 IO NUnit도 AI가 호출하지 않았으며 정적 분석과 분리한다.

# 작업 내용

## 세분화한 Step

| Step | 수행 내용 | 결과 |
|---|---|---|
| 6-1 | 편집/후보/적용 값과 소유 경계 | ConfigurationDraft·Prepared/AppliedFeatureConfiguration, 현재 후보/소유자·draft/preview revision 확인 |
| 6-2 | 수명/환경/호환/증가 revision | 초기화 전용 Apply·허용 수명 전이·묶음 identity·기존 진행 Unknown/Existing/NewGame 구분 |
| 6-3 | 같은 적용 결과의 실행 허용 | ExecuteFeature/ExecuteItem·현재 적용 표식·실제 상태·항목 키·재진입 검사, 차단 시 콜백 0회 |
| 6-4 | 엄격 JSON·원본 왕복 계약 | Contracts codec/store, 중복/타입/버전 토큰/Unicode/예산 파서·명시 flag만 인코딩·다시 Core 검증 |
| 6-5 | 구성 전용 파일 저장/재열기·실패 보존 | UTF-8·SHA version·임시 쓰기/검증·Move/Replace·관측된 외부 변경/쓰기 충돌 거부 |
| 6-6 | 정상/오류/보존/대역 NUnit 작성 | JSON 22개·workspace 32개·storage 14개, 총 68개 예정 |
| 6-7 | 회귀 지문·정적 검사·문서/인수인계 | 기존 47개 소스 불변, 현재 C# 67개·asmdef 7개·현재 예상 전체 751개 |

## 주요 코드와 실제 연결

| 코드 | 책임 |
|---|---|
| [FeatureConfigurationWorkspace](../../../../../Assets/MorakMorak/Runtime/Application/FeatureConfigurationWorkspace.cs) | Edit/Open/Prepare/Apply·수명 전이·현재 후보/적용 표식·기능/항목 실행 진입 검사 |
| [PreparedFeatureConfiguration](../../../../../Assets/MorakMorak/Runtime/Application/PreparedFeatureConfiguration.cs), [AppliedFeatureConfiguration](../../../../../Assets/MorakMorak/Runtime/Application/AppliedFeatureConfiguration.cs) | 내부 생성자의 검증 후보/현재 적용 묶음. 임의 public DTO 생성으로 실행 표식을 만들 수 없음 |
| [ConfigurationBundleIdentity](../../../../../Assets/MorakMorak/Runtime/Application/ConfigurationBundleIdentity.cs), [ConfigurationRevisionRules](../../../../../Assets/MorakMorak/Runtime/Application/ConfigurationRevisionRules.cs), [ConfigurationRestoreContext](../../../../../Assets/MorakMorak/Runtime/Application/ConfigurationRestoreContext.cs) | 정의/그래프/지원/정책의 정렬·길이 구분 identity, 증가/고갈, 새 게임/기존/불명확 복원 구분 |
| [ConfigurationRepository](../../../../../Assets/MorakMorak/Runtime/Application/ConfigurationRepository.cs) | 같은 workspace 후보를 저장·로드와 연결. Encode→Parse→Core 재검증/identity 일치 후 Commit, Load 성공 뒤 편집/후보만 갱신 |
| [ConfigurationJsonCodec](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ConfigurationJsonCodec.cs) | 제품용 엄격 JSON 파서/기존 schema 1 writer. 테스트 FixtureJson을 복사해 제품 serializer로 사용하지 않음 |
| [ConfigurationFileStore](../../../../../Assets/MorakMorak/Runtime/Infrastructure/ConfigurationFileStore.cs) | 구성 전용 루트/상대 JSON 키·UTF-8·파일 content version·임시 파일 검증·원자 교체와 실패 코드 |

Contracts에는 IConfigurationCodec/IConfigurationStore, ConfigurationDraft/FileSnapshot/JsonNumber/Lifetime와 FeatureExecutionReceipt를 추가했다. 새 C# 20개는 제품 16개와 테스트/헬퍼 4개이며 각 비 Scene meta를 작성했다. 기존 source/asmdef·graph/ID/수치/시간 정책·게임 정의/저장 schema를 수정하지 않았다.

## 적용/실행·보존 정책

- Edit는 원문/항목 목록을 별도 복사하고 적용값을 바꾸지 않는다. Prepare/Open은 엄격 파싱→기존 Core 구성/기능/항목 검증 후에만 현재 후보를 만든다. 잘못된 로드/후보는 이전 Draft/Prepared/Applied를 보존한다. 편집 후의 예전 후보와 외부 workspace의 후보는 Apply/Save할 수 없다.
- Editing/Initializing에서만 Apply한다. Running/Suspended/Closing/Closed에서 Apply를 거부하며 초기화로 수명을 되돌리는 전이도 없다. 실행 중에도 다음 실행용 편집/검증/저장은 가능하지만 현재 Applied는 그대로이다.
- 미리보기/적용 평가 Scope와 증가 번호를 분리한다. 적용할 때 다시 같은 후보를 순수 평가하고 모든 검사 성공 후 Applied 하나를 교체한다. revision 하락·같은 번호의 다른 정의/그래프/지원/정책을 거부한다. int.MaxValue 다음 번호는 고갈 오류이고 순환하지 않는다.
- 기존 진행이 있으면 알려진 이전 적용 묶음과 같은 game/schema·revision/의미 값일 때만 초기화 선행 호환을 인정한다. 변경/불명확은 CompatibilityReviewRequired이며 확인 버튼만으로 승인하는 API가 없다. 실제 저장 v1에 없는 환경 출처를 추정하지 않는다. 표시용 themeId 변경은 동작 identity에서 제외한다.
- 실행은 Running 수명·현재 Applied 객체의 표식·실제 기능/항목 상태를 확인한 뒤 콜백 한 번이다. 숫자만 같은 이전/다른 인스턴스의 표식·미구현/Off/상위 차단·없는/차단된 항목에서는 콜백을 호출하지 않는다. 기본 workspace는 테스트 지원의 Apply를 거부한다.
- ExecuteFeature는 기능 명령, ExecuteItem은 항목 명령의 경계이다. 실제 핸들러는 자신의 실제 대상에 맞는 API를 사용해야 한다. 메뉴 기능만 검사해 아이템/상품 동작을 실행하도록 연결해서는 안 된다. 현재 실제 호출부는 없어 연결 완료로 표시하지 않는다.
- 콜백 동안 Edit/Prepare/Apply/수명 변경/재진입 실행을 거부한다. 허용 콜백의 예외는 전파하고 가드를 해제한다. 임의 콜백이 이미 만든 외부 부작용을 이 경계가 rollback하지는 않는다. 실제 GameState는 기존 설계대로 순수 후보 전이와 단일 SessionSnapshot 게시를 사용해야 한다.
- workspace는 구성 전용 인스턴스이지 전체 GameSession/가변 전역 게임 상태 저장소가 아니다. 향후 GameSession이 구성/상태/사실/시간을 같은 루트로 게시하도록 이 경계를 소유/통합해야 하며 두 가변 루트를 독립 게시하지 않는다. UI는 같은 Applied.Availability를 읽어 실행과 revision을 공유한다. 실제 UI 연결은 Step 7이다.

## 구성 파일 정책과 범위

- codec은 중복 키·부정확한 필드명 보정·trailing 자료·잘못된 숫자/escape/Unicode·깊이 64/문자 1048576 초과를 거부한다. 소수/지수/long 밖 숫자는 근사 변환 대신 원문 토큰으로 보존하고 Core의 정수 버전 검사가 거부한다.
- writer는 기존 definitionSchema 1의 6개 필드만 쓰며 IsExplicit인 flag만 저장한다. 기본/명시적 Off와 상위 Off/하위 On·콘텐츠 ID/참조를 유지한다. 별도 항목 입력을 저장 파일의 미정 필드로 추가하지 않는다.
- repository는 writer 결과를 다시 파싱/Core 검증하고 원본 identity·game/revision/theme 일치를 확인한 뒤 저장 포트를 호출한다. Load 성공은 Draft/Prepared와 LastLoadedFile 갱신이며 Apply가 아니다. 저장 성공의 version은 다음 저장에 사용할 읽기 content token이다.
- 파일 저장은 전용 구성 루트의 상대 .json 키만 허용한다. 루트 탈출/절대 경로/Scene·meta 키를 거부한다. 읽기 SHA256 version, 같은 디렉터리 임시 쓰기/flush/재읽기·UTF-8/바이트 검증 후 새 파일 Move 또는 기존 파일 Replace를 사용한다. 대상이 존재하는데 expectedVersion이 없거나 관측 version이 바뀌면 거부한다.
- 협조하는 writer는 전용 lock 파일 핸들을 공유한다. 비협조 외부 프로세스와 최종 확인/교체 사이의 완전한 OS compare-and-swap·링크 경로·전원 장애/플랫폼 내구성을 입증한 것은 아니다. 이 저수준 포트는 Core 검증을 대체하지 않으며 제작자 경로는 repository를 사용한다. 원본/임시 정리 실패를 코드로 보고하고 진행 파일을 새 게임으로 바꾸지 않는다.
- 물리 구성 저장 코드와 테스트를 작성했지만 AI는 이 코드를 실행하거나 실제 구성 파일을 저장하지 않았다. Android 진행 저장/원장/복원/백업/이전은 Roadmap 03, 실제 콘텐츠 schema/공급은 후속 단계 책임이다.

## NUnit 준비와 기대 결과

| 영역 | 고정 사례·기대 결과 |
|---|---|
| codec | 중복/중첩 키·구문/배열/숫자/Unicode 오류·깊이/문자 예산 거부, 정확한 토큰/escape/문화권 독립·버전 검사 |
| 원본 왕복 | 상위 Off/하위 On·명시적 Off/누락 유지, 재열기 뒤 값/출처 유지·자동 Apply 없음, 손실 writer는 저장 전 거부 |
| 편집/적용 | Edit/Prepare/Apply 분리, 잘못된 후보/Open 실패·낡은/다른 소유 후보·잘못된 수명·테스트 지원 거부 후 원본/적용 상태 유지 |
| 호환/묶음 | 동일 revision 다른 값·하락 거부, 정의/그래프/지원/정책 변경과 Unknown 진행 보류, 알려진 동일 묶음 허용·다른 게임 자동 합치기 금지 |
| 부모 왕복 | Off→On→Off에서도 하위 요청 On과 과거 적용 snapshot 유지 |
| 실행 대역 | 자체 Off/상위 차단/미구현/낡은 표식/차단 아이템의 콜백 0·수량/기록 대역 유지. 정상 지원 기능/항목 콜백 1회·같은 Applied stamp |
| 재진입/실패 | 핸들러 내부 재진입/편집 거부, 핸들러 예외 전파 후 가드 복구. 게임 트랜잭션 rollback 성공으로 보고하지 않음 |
| 실제 IO 테스트 코드 | 격리된 .utmp 하위 생성/읽기/원자 교체/재열기·version 충돌/기존 파일 생성 덮어쓰기·잘못된 키/UTF-8·읽기/쓰기 실패·원본 보존 |

JSON 22개·workspace 32개·storage 14개=68개를 작성했다. 실제 Test Runner 발견/실행 수가 아니다. 수량/기록 대역은 실행 검사와 콜백의 관계를 검증하는 것으로 실제 생산/구매/인벤토리 핸들러 구현을 뜻하지 않는다. 물리 파일 NUnit은 사용자 실행 시 검증된 프로젝트 .utmp 경로에만 임시 폴더를 만들고 확인 후 정리한다.

# 영향 범위

Application/Contracts/Infrastructure·EditMode와 비 Scene metadata, 관련 System·Memory/진행 상태와 이번 Task/증거. 기존 C# 47개·asmdef·정책/graph JSON·기존 테스트/과거 결과/사용자 파일은 유지했다. Scene 내용/metadata/빌드 Scene 목록·ProjectSettings·패키지는 조사/수정하지 않았다.

# 검증 내용

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_08_Step06Audit.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_08_Step06StaticValidation.json
git diff --check
```

지문/예정 테스트 개수·문서/섹션/링크·참조/순환/Editor 격리·소스 규칙·실제 C# 구문/타입·기존 정책/실제 그래프/CLI fixture를 정적으로 검사한다. Roslyn은 파싱/진단만 수행하며 DLL 생성/컴파일러·Unity·빌드·NUnit은 실행하지 않는다. 실제 파일 저장/실행 대역을 포함한 새 C# 테스트도 실행하지 않았다.

# 검증 결과

- [소스/사례 집계](20261127_08_Step06Audit.json): 기존 47개 소스 불변, 새 20개·현재 67개/asmdef 7개. 새 68개/현재 전체 751개 예정 NUnit이며 발견/실행/통과/실패/건너뜀은 미확인이다.
- C# 정적 구문/타입 분석 오류/경고 0. 최종 통합 결과는 [정적 결과 JSON](20261127_08_Step06StaticValidation.json)에 기록했다.
- 실제 GameSession/게임/진행 저장 구현·Unity/NUnit/물리 구성 IO 성공으로 확대하지 않는다. 기존 GUID 6건은 별도 추적한다.

## 최종 대조

- 최종 통합 11종: KnownFindingsOnly·종료 코드 1, 신규 발견 0·기존 GUID 발견 6. 전체 무오류 통과로 표시하지 않는다.
- 실제 C# 67개/asmdef 7개 정적 구문·타입 분석 오류/경고 0. 기존 그래프 도구 fixture 26/26·기존 검사기 fixture 40/40 성공이며 제품 NUnit 실행 수에 더하지 않는다.
- 이전 C# 47개 SHA256 일치·새 20개/비 Scene metadata, 참조/Editor 격리·기존 정책/graph·문서/링크/Task 필수 13개 섹션·공백/상태를 확인했다.
- 신규 JSON 22개+workspace 32개+storage 14개=68개·현재 전체 751개는 소스 기준 예상이다. 실제 발견/실행/통과/실패/건너뜀은 미확인이다.
- 물리 구성 파일 IO/콜백 대역/전체 GameSession/실제 게임·진행 저장/Unity·NUnit 실행 성공으로 확대하지 않는다. 마지막 결과 기록 뒤 문서/규칙/설계와 공백을 다시 검사한다.

# 후속 작업

다음은 Step 7 Scene 독립 제작자 EditorWindow이다. 편집/미적용/적용 상태와 로드/검증/호환/저장 실패를 이 workspace/repository 결과로 표시한다. Undo/dirty와 체크 편집 시 contentRevision 갱신을 연결하고 Applied.Availability를 실행 검사와 공유한다. 플레이 수명 변경도 workspace 수명에 전달하며 UI에 별도 적용/판정 소유자를 만들지 않는다.

실제 Bootstrap/프로필 공급·GameSession 루트·명령 핸들러가 도입될 때 이 실행/게시 경계를 필수 연결한다. 진행 데이터가 있는 경우 실제 출처/호환을 검사하는 어댑터 없이 NewGame을 사용하지 않는다. durable 진행 저장·복원/이전은 Roadmap 03 책임이다. 아직 없는 플레이 시스템을 대역 성공으로 완료 처리하지 않는다.

이번 Step에 수동 작업은 없다. 실제 Unity 컴파일·NUnit 전체·제작자 화면 확인은 계획 Step 9에서 사용자가 수행한다. 현재 751개는 소스 기준 예상 수이며 지금 실행을 요청하지 않는다. 빌드·Scene 작업도 이번에는 필요하지 않다.

# 관련 문서

- [실행 계획](20261127_02_Roadmap01Phase02Plan.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [GameSession](../../../../02_Systems/GameSession.md)
- [FeatureAvailability](../../../../02_Systems/FeatureAvailability.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [System Task 템플릿](../../../../99_Templates/SYSTEM_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Step 1 정책](20261127_03_Step01ConfigurationPolicy.md)
- [Step 4 기능 판정](20261127_06_Step04FeatureAvailability.md)
- [Step 5 항목 판정](20261127_07_Step05ItemAvailability.md)

# 작성 완료 기준

초기화 적용·revision/소유권·검증/실행/저장 실패 보존·같은 적용 상태의 UI/실행 경계·정적/미실행/후속 책임을 연결했다. 코드 준비 완료를 물리 저장·대역/제품 NUnit·전체 GameSession·Phase 2 실행 완료로 처리하지 않는다.
