# 작업 정보

## 작업명

Roadmap 01 · Phase 3 · Step 3 실제 원본 codec/배포 공급·Unity 에셋 해석 경계

## 작업 일자

20261129

## 작업 담당자

Codex — 비 Scene 코드/데이터·NUnit 작성·호스트 검증. 사용자 — 후속 Unity 컴파일·Test Runner·실제 표시 확인.

## 상태

Step 3 완료 — 3-1~3-4 코드/데이터/테스트 작성·정적 준비 완료. 실제 Unity/NUnit/native 에셋 실행은 Step 9 대기이다. Phase 3 전체는 진행 중이다.

# 작업 목적

Step 2의 순수 값 검증을 실제 UTF-8 원본/배포 공급에 연결하고, JSON·출처 검증과 Unity 객체 해석을 분리한다. 공급 실패가 이전 유효 묶음을 덮어쓰지 않도록 한다.

# 작업 대상

Contracts·Core·Application·Infrastructure·Presentation·EditMode, 최소 데모 구성과 생성 사본, 입력 분류/내보내기/출처 정적 도구 및 현재 상태 문서.

# 작업 전 상태

Step 1~2 완료, C# 89개·asmdef 7개·정적 NUnit 912개. 이전 대화의 변경/미추적 파일을 보존했다. 실제 테마/구성 공급은 아직 없고 Presentation은 Unity 참조가 꺼져 있었다. 제품 지원은 빈 목록이며 기존 Renderer2D GUID 6건이 남아 있었다.

# 조사 내용

- ConfigurationJsonCodec의 Reader/Quote는 중복 키·정확 숫자 토큰·Unicode 검사를 제공했다. 이를 공통 StrictJson으로 추출하고 구성 Parse/Encode의 기존 의미·오류·legacy 깊이 경계를 유지했다. 테스트 FixtureJson을 제품으로 옮기지 않았다.
- Infrastructure는 Contracts만 참조하므로 JSON/파일 변환을 맡고, Application이 Core validator/catalog/graph와 조정하는 구조를 사용했다. Presentation은 Contracts/Application만 참조한다.
- 기존 FeatureConfiguration 검사는 Configuration 폴더의 그래프 외 JSON을 동작 정의로 해석했다. 새 원본은 Authoring 아래 분류하고 생성 사본은 Generated 아래에 두어 기존 검사를 우회하지 않으면서 별도 검사에 연결했다.
- runtime 공급은 AI 원본을 직접 열 수 없으므로 기존 프로필 전체/그래프를 그대로 복사한 hash manifest를 사용했다. 이는 생성 사본이며 두 번째 수동 registry가 아니다.

# 작업 내용

## 3-1. 공통 엄격 codec/입출력 계약 — 완료

- IPresentationDataCodec/IPresentationPackageSource, immutable PresentationPackageFile/Manifest/Entry와 문서 종류/한계를 작성했다. 바이트는 입출력 양쪽에서 복사한다.
- StrictJson은 기존 parser를 공통 추출했다. PresentationDataCodec은 테마/선택/manifest의 UTF-8·BOM·문자/바이트·컨테이너 깊이 한계·중복 키·정확 숫자/Unicode를 검사한다. 새 원본은 반드시 객체이며 JSON null/배열/스칼라·손상 입력을 선택 파일 부재로 해석하지 않는다.
- 테마/선택의 명시적 인코딩과 재파싱을 제공했다. 실제 저장 전 Core 검증/왕복 비교·관측 version/저장 UI는 후속 작성 경계에서 수행한다. 부재 선택을 파일로 저장하면 명시 Configured 파일이 되며 파일 부재 자체를 JSON 값으로 인코딩하지 않는다.
- ThemeValidationLimits의 I/O 값은 Contracts의 PresentationDataLimits를 참조한다. 기존 순수 문자/노드/깊이 한계는 유지하고 manifest는 별도 32,768노드·파일당 바이너리 16 MiB·전체 64 MiB 보호 한계를 둔다. 이는 초기 안전 제한이며 성능 보증이 아니다.

## 3-2. 실제 원본/생성 공급·출처 검증 — 완료

| 구현 | 역할 |
|---|---|
| PresentationPackageValidator | 엄격 manifest/version/scope/kind/key·경로·중복·대문자 SHA256/원본-사본 hash 대응 |
| PresentationPackageFileSource | 전용 루트·상대 경로·예약 이름/탈출·기존 조상 reparse point 거부·제한된 스트림/IO 실패 |
| PresentationPackageLoader | 실제 payload hash→JSON→프로필/카탈로그/그래프/전체 구성·테마·선택 검증. 전체 성공 뒤에만 Current 교체 |
| PreparedPresentationPackage | 읽기 전용 공급과 같은 문맥의 Resolve/PreparePresentation. workspace Apply나 게임 세션 게시가 아님 |
| PreparedPresentationResources | 순수 계획+opaque 에셋 lease. identity/유효성 확인, 소유 자원 해제 1회 |

선언 에셋의 카탈로그/의존 byte provenance 누락도 실패시킨다. 같은 revision의 다른 값/세대·원자 Apply/이전 뷰 교체는 Step 5의 책임이다. 현재 `product` scope는 제품 게임/테마 발급 registry가 없어 명시적으로 거부한다. 예시 ID나 프로필 status 문자열을 제품 승인으로 승격하지 않는다. 실제 기능 지원은 계속 빈 목록이다.

실제 입력 경로를 준비하기 위해 `Authoring/DemoConfigurations/game-0001.json` 한 개를 작성했다. 이는 Step 1에서 정의한 미리보기 1의 Resource/TapResource On·빈 contents·revision 1이다. Step 4의 전체 두 테마/두 구성을 완료한 것으로 취급하지 않는다.

실제 생성 사본은 `Generated/Presentation/current-package.txt`가 선택하는 `package-5ca7844e2bc1e51d/`이며 현재 프로필/그래프/구성 3개 entry·18,035 payload bytes이다. sourcePath는 추적 metadata이고 runtime FileSource는 패키지 루트의 payload만 읽는다. TextAsset 공급은 주입 객체만 읽는다. 테마 원본이 없는 Configured는 정상 NeutralUnassigned이며 실제 테마 표시 완료가 아니다.

## 3-3. Unity 에셋 해석 포트·수명 — 완료

IThemeAssetResolver/IPreparedThemeAssets는 Unity 타입을 순수 계층으로 보내지 않는다. Application은 ID/revision·유효한 lease를 확인하며 오류/다른 identity의 자원은 폐기한다. 중립 표현은 resolver를 호출하지 않는다.

Presentation에 ThemeAssetCatalog ScriptableObject, UnityThemeAssetResolver, PreparedUnityThemeAssets, TextAssetPackageSource를 작성했다. 실제 Unity `== null`/타입·중복 소유/키·선언 참조를 검사하고 매핑을 복사한다. lease는 파괴된 객체/카탈로그를 다시 검사하며 Dispose로 공유 객체를 Destroy하지 않는다. Native 객체를 숨긴 인터페이스의 null 검사만으로 유효성을 판단하지 않는다.

Presentation asmdef의 noEngineReferences만 false로 바꾸고 기존 프로젝트 참조 간선을 유지했다. Core/Infrastructure 직접 참조·Bootstrap·Scene은 추가하지 않았다. 실제 SO/이미지/사운드의 import/fileID 대응·색/글꼴 렌더링은 아직 검증하지 않았고 Step 4/6/9에서 구체 입력과 대조한다. provenance byte 사본은 `.bytes`, native Unity 참조는 별도 주입으로 구분한다.

## 3-4. 입력 분류/내보내기·NUnit·정적 연결 — 완료

PresentationPackage.Validation/Export-PresentationPackage/Test-PresentationPackage를 작성하고 통합 검사와 runner fixture에 연결했다. 기존 14종에서 현재 15종이다.

Authoring의 DemoConfigurations/테마/선택/참조 카탈로그·png/wav를 분류하며 미분류 입력·누락·추가 payload·중복·손상·source/payload hash 불일치를 실패시킨다. 고정 프로필/그래프만 원본으로 사용한다. 불변 새 패키지를 임시 사본에서 검증한 뒤 게시하고 마지막에 pointer 파일을 교체한다. 보관 패키지는 자기 내부 hash/구조를 검사하고 현재 사본만 원본과 대조한다.

재내보내기 실험에서 Windows PowerShell이 File.Replace의 `$null` string 인자를 빈 문자열로 바인딩하는 문제를 검출했다. NullString.Value로 수정하고 pointer 임시 파일의 실패 정리/루트 검사를 추가했다. 같은 입력 재생성은 동일 패키지/manifest를 유지하는 것으로 재확인했다. 실패 실험의 임시 사본은 검증된 .utmp 하위에서만 조작/정리했다. 제품 소스에 변이를 적용하지 않았다.

| 새 NUnit suite | 작성한 주요 계약 |
|---|---|
| PresentationCodecTests | 실제 codec/Core 왕복·명시 모드·중복/escaped 키·손상/미지원·정확 숫자·UTF-8/BOM/hash·문자/바이트/컨테이너 경계 |
| PresentationPackageLoaderTests | 실제 생성 입력 로드·데모/제품 격리·테마/Off의 구성 불변·IO/hash/손상/미래 버전/누락 시 이전 공급 보존·경로·lease 1회 해제 |
| UnityThemeAssetResolverTests | 메모리 SO/Texture/Sprite/AudioClip의 실제 타입·파괴 null·참조 복사/공유 자원 보존·TextAsset 수명/중복 |

새 사례는 정적 51개이며 Phase 3 누계 181개이다. 실제 발견/실행/통과 수가 아니다. FixtureJson을 제품 codec으로 사용하지 않았고 정상 실제 패키지 테스트는 공급 root만 열어 원본 AI 파일을 읽지 않는다.

# 영향 범위

새 C# 25개와 비 Scene meta, 기존 ConfigurationJsonCodec/ThemeValidationLimits/ThemeValueReader 3개, Presentation asmdef, 실제 데모 원본·생성 사본, 검증 도구·manifest/안내, System/Architecture/Memory/계획/로드맵/Tasks 상태와 이번 수행/증거 파일이다. 기존 나머지 C#·ID/수치/시간 프로필·기능 그래프·지원·이전 사용자 변경을 보존했다.

# 검증 내용

[공급 감사 스크립트](20261129_06_Step03SupplyAudit.ps1)는 기존 소스 지문/의도한 변경, 재내보내기 hash 일치·현재 실제 공급, 임시 정상/오류 입력 8종과 NUnit 정적 목록을 확인한다. 실제 source path/분류와 SHA256을 기록한다.

기존 통합 검사에 PresentationPackage를 추가해 15종을 실행한다. C# 구문/타입은 설치된 참조 metadata를 사용하는 Roslyn 분석으로 확인하며 Emit/컴파일러 실행/DLL 생성은 하지 않는다. 새로운 소스의 공백 정리도 구문 trivia 정규화만 수행했다. 최종 상태/문서/링크·규칙/설계와 `git diff --check`를 다시 확인한다.

# 검증 결과

[공급 감사](20261129_06_Step03SupplyAudit.json)는 종료 코드 0·오류 0, 정상/오류 fixture 8/8 기대 결과, 결정적 재내보내기를 확인했다. payload 손상·원본 변경 미반영·파일 누락·미분류 원본·미등록 산출물·미래 manifest·직렬화 문자 한계 초과를 올바르게 거부했다.

[통합 정적 결과 요약](20261129_06_Step03StaticValidationSummary.json)는 **15종 KnownFindingsOnly·종료 코드 1, 신규 발견 0·기존 Renderer2D GUID 6건**이다. 무오류 전체 통과나 기존 문제 해결을 뜻하지 않는다. 현재 C# 114개·asmdef 7개·정적 구문/타입 오류·경고 0이다. NUnit 정적 목록은 389+393+181=963개·244개 메서드이며 실제 새 테스트는 실행하지 않았다. 기존 사용자 782개 성공을 현재 변경의 통과로 사용하지 않는다.

Step 3의 코드/실제 입력·생성 공급/테스트 작성·정적 준비 조건을 충족해 완료 처리한다. 전체 Unity import/컴파일·native 에셋/NUnit/화면 실행 통과는 Step 9 대기이다.

# 후속 작업

다음은 Step 4의 실제 두 테마/두 구성과 중립 표현 입력 준비이다. 현재 구성 1은 재사용하고 테마/구성 2를 추가한 뒤 같은 exporter/loader로 검증한다. 이후 Step 5 후보/Apply·실패 보존, Step 6 실제 공통 표현 호스트, Step 7 제작자 저장/내보내기 GUI를 연결한다.

현재 요청할 필수 수동 작업은 없다. 정적 검사는 AI가 수행했으므로 같은 검사를 반복 요청하지 않는다. Step 9에서 사용자가 Unity import/컴파일·전체 EditMode와 실제 화면을 검증하고 발견/실행/통과/실패/건너뜀·XML 또는 상세 보고를 제공한다. 이번 Step은 Scene 작업이 필요하지 않으며 AI가 Unity/빌드/Test Runner/Scene을 실행하지 않았다.

# 관련 문서

- [AI 진입점](../../../../README.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [GamePresentation](../../../../02_Systems/GamePresentation.md)
- [Architecture](../../../../00_Project/ARCHITECTURE.md)
- [식별자 정책](../../../../00_Project/IDENTIFIER_POLICY.md)
- [AI Rule](../../../../01_Rules/AI_RULE.md)
- [구현 규칙](../../../../01_Rules/IMPLEMENTATION_RULE.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [검증 도구](../../../../../Tools/Validation/README.md)
- [System Task 템플릿](../../../../99_Templates/SYSTEM_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Phase 3 계획](20261129_03_Roadmap01Phase03Plan.md)
- [Step 1 정책](20261129_04_Step01ThemePolicy.md)
- [Step 2 계약/검증기](20261129_05_Step02ThemeContracts.md)

# 작성 완료 기준

3-1~3-4가 실제 원본/공급/엄격 변환/Unity 해석 포트·테스트/정적 검사에 대응한다. 공급 준비와 실제 Apply/렌더링·게임 구현을 구분하고 Step 4~10과 실제 사용자 검증은 대기로 유지한다.
