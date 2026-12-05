# 목적

현재 유효한 결정과 향후 작업에 필요한 확인 사실의 출처를 유지한다. 상세 작업 과정·검증 로그·과거 상태는 연결된 Task에서 관리한다.

# 프로젝트 결정 사항

## 현재 개발 상태

Roadmap02 Phase1·Phase2 완료. Phase3는 [실행계획](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase03/20261205_07_Roadmap02Phase03Plan.md) 작성 완료·실행 대기이며 다음은Step1-1이다. 현재 제품 기준은 [Phase2 완료/인계](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md), 실제 연결 참조는 [PresentationSetup](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/PresentationSetup.md), 정상2117개·결함8개 및원본/버전은 [Evidence](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Evidence.json)다. 구성revision1/정책47/지원2, Warm/Cool v2 revision4. 기존GUID6개/strict exit1·환경미보고는유지하며Android실기기·Roadmap02전체는미완료다.

작은작업은기존계획/Phase Evidence에누적한다. 일회성보고서는.local/validation, 세부과거기록은.local/task-history에보관하고Git에는계획/완료/필수근거만남긴다. Kenney 두팩은CC0이며 [서드파티출처](../../THIRD_PARTY_NOTICES.md)에라이선스를정리했다.

## 프로젝트 구조

- 공통 게임 로직에 테마와 파생 게임별 기능 구성을 적용하는 방향을 채택했다. 표현 데이터와 게임 동작 설정은 구분한다. 정의의 원본은 [Architecture](ARCHITECTURE.md)이다.
- Roadmap 01은 Phase 1(20261127)·Phase 2(20261129)·[Phase 3/Step 1~10(20261130)](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md) 완료이다. Roadmap 02 Phase 1/Step 1~9 완료이며 Phase 2 실행 계획과 Step 1~8 구현/정적 검증을 완료했고 Step 9 사용자 실행 대조까지 완료했으며 Step 10/T1 사용자 실행까지 완료했고 Step11/T2 및 Step12 설계까지 완료했고 Step13/T3도 사용자1650개 성공·GUI/공급 정상 보고로 완료했다. 정책 값/검증·순수 계산과 불변 상태/사실/조회 모델을 준비했으며 순수 탭/구매/생산·시간 후보는 구현했고 Application 세션 게시/게이트를 구현했고 시계/수명 어댑터와 최소 Bootstrap 호스트를 작성했고 제품 조립/지원 연결을 작성했고 기본 Scene 연결은 사용자 확인 완료, 플레이 UI 코드는 작성했고 실제 연결/입력도 Step 10 사용자 보고로 확인했다.
- Phase 1의 설계·구현·검증 증거 대조와 후속 단계별 미정 정책/시작 조건은 [Step 9 인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_14_Step09Phase01Review.md)를 따른다. 기본 컴파일·389개 성공과 결함 3종 검출·원본 복원 후 389개 성공을 사용자 보고로 확인했다. 다음 단계는 이 인수인계의 시작 조건을 따른다.

## 프로젝트 규칙

- **20261202 사용자 UI 원칙:** 제품 UI는 사전 제작 UXML/USS(또는 명시적으로 선택한 사전 제작 UI 에셋)로 구조/배치/상태별 스타일을 미리 확인할 수 있어야 한다. 런타임 코드 트리/행/버튼 생성과 누락 UI 자동 보충은 거부한다. 현재 Player는 [사전 제작 전환](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)의 PlayerGameplay.uxml/uss를 UIDocument.Source Asset에 연결한다. 코드는 조회/바인딩·상태 클래스·안전 영역 적응만 담당하며 후속 T1~T4에도 적용한다.

- 사용자 선호: 사람이 수행하는 결함 실험·검증 도구는 Unity GUI로 조작할 수 있게 제공하고 CLI 입력을 기본 수동 절차로 요구하지 않는다. 기존 백엔드는 GUI에서 재사용할 수 있다. Step 9 피드백과 현재 구현은 [후속 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_12_Step09EditorUsability.md)을 따른다.

- 재실행 가능한 정적 검증의 진입점은 [검증 도구 안내](../../Tools/Validation/README.md)를 따른다. 기존 발견이 남으면 통합 종료 코드 1을 유지하고 신규 문제와 구분한다. 제품 코드/정의 미존재를 구현·검증 성공으로 해석하지 않는다.

- AI 작업의 권한·사용자 수동 실행 경계는 [AI Rule](../01_Rules/AI_RULE.md)이 관리한다.
- 코드·구현·이벤트·로그·조사·검증의 실제 규칙은 [Rules 안내](../01_Rules/README.md)의 문서를 따른다. 템플릿 파일과 구분한다.
- Task는 날짜별 폴더 대신 작업 의도·범주로 저장하며 날짜·당일 번호는 파일명에 유지한다. 기준은 [Tasks 안내](../90_Tasks/README.md)에 있다.

## 시스템

- 논리 System 10개·예정 어셈블리 8개, 현재 실제 asmdef 8개·C# 248개이다. Step 2 신규21개에 Step 3 신규16개와 Step 4 신규9개와 Step 5 신규10개와 Step 6 신규10개와 Step 7 신규13개와 Step 8 신규9개와 Step 9 신규3개 테스트 소스를 추가했다. Bootstrap asmdef를 추가해 실제8개가 되었다. Roadmap 01 기준 소스 136개에 정책/테스트 소스 12개를 추가했다. 현재 NUnit 정적 예정은 Roadmap 01의1,089개+Roadmap 02 Phase 1의109개+Phase 2 신규360개=1,558개다. Step 10은 런타임5개/테스트3개 소스를 추가했다. 새296개를 포함한 수정 후 전체1,494개 시도/성공은 Step 9 사용자 보고02로 확인했다. Phase 1 JSON 깊이 수정 후 전체 1,198개 실행/성공을 사용자 보고로 확인했다. 사용자 보고 04의 정상 1,089개 성공·보고 06의 복원 후 전체 성공은 선행 소스의 증거로 구분한다. 기존 GUID 6건은 별도 추적하며 증거/인수인계는 [최종 대조](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md)를 따른다.
- 구현 범위는 카탈로그/구성 검증·단일 의존 그래프·기능/항목 판정·불변 후보/적용·수명/revision/호환·실행 허용과 구성 JSON/파일·Scene 독립 제작자 창이다. GameSession/상태·기록·시간의 단일 게시 루트와 생산/구매 게이트를 구현했고 시계/수명 어댑터·최소 Bootstrap 호스트를 작성했고 제품 조립을 작성했고 기본 Scene 연결/Editor 시작은 Step 9에서 사용자 확인했으며 확장 UI/표현은 후속 Step, 진행 저장/원장/복원/이전·Android 내구성은 Roadmap 03 책임이다. 구성 전용 workspace를 전체 게임 세션으로 바꾸어 보고하지 않는다.
- 제품 지원은 CreateProductSupport revision2의 실제 조립된5개만 등록하고 preview는 CreatePreviewSupport revision1/빈 목록이다. 검사 루트에는 Step 3의 실제 PrototypeGame.json/콘텐츠와 제품 registry가 있으며 테스트/예시와 구분한다. 후속 실제 핸들러/필수 서비스 조립 때 같은 Applied의 ExecuteFeature/ExecuteItem을 연결하고 지원 revision을 증가시킨다. 판정/정책·테스트 코드 존재만으로 지원 등록하지 않는다.
- Phase 3의 테마/선택 계약·실제 공급·두 테마/두 구성·조립/공통 Unity 뷰·제작자 편집과 회귀/결함 대응을 준비하고 사용자 실행/수정 확인과 최종 대조를 마쳤다. [Step 1~10 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md)을 따른다. 기존 ID/schema·제품 지원/대역 격리를 유지한다.

- 사용자 테마 구상은 UI/Object의 공통 역할별 연결 지점에 테마별 사전 제작 이미지·사운드·이펙트 등 표현 구성요소를 매핑/교체하는 방식이다. 현재 문구/색 데모와 선택 Sprite/AudioClip 연결 경계는 일부 범위이며 이펙트/일반 UI·Object 변형 교체는 미구현이다. 구체 교체 단위·타입/수명·스키마 확장은 추가 대조 대상이다. 계약/범위는 [GamePresentation](../02_Systems/GamePresentation.md)을 따른다.

- [Step 9 제작자 후속 수정](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_05_Step09AuthoringFix.md): 파일 대화상자/문서 작업을 IMGUI 종료 후 delayCall로 실행하고 대기 중복/재진입·닫기 취소/편집 보존을 처리한다. JSON/진단은 화면 너비로 자동 줄바꿈하며 LF 정리는 원문의 줄 끝 형식만 바꾼다. 사용자 1,085개 성공은 수정 전 기준이고 [보고 04](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_04_Step09UserReport04.txt)로 수정 후 컴파일/1,089개 성공·예상 밖 오류/경고 없음과 저장/열기·wrap 해소를 확인했다. 새 결함 5종 검출과 복원 후 전체 성공도 보고 05~06으로 확인했다. 이미 성공한 검증은 반복 요구하지 않는다.

## 기능

- 자동화의 초기 가격·가격 증가 조정값과 생산량/주기는 변경 가능한 제작자 설정 데이터로 관리한다. Step 2의 수치는 기본 프로필이며 코드 상수로 고정하지 않는다. Unity 제작자 UI에서 종류별 값을 편집/검증/저장하고 동일한 설정을 실제 계산에 공급할 요구는 [GameConfiguration](../02_Systems/GameConfiguration.md)에 반영했다. 설정/검증은 Phase 1 Step 3·6, 편집 UI/실제 소비 구현은 Phase 2에 인계한다.

- 선택 기능 기본 Off·필수 기반 On 고정·명시/누락 flag 보존·UTF-8 JSON schema 1·초기화 Apply/라이브 변경 거부·Unknown/변경된 진행의 호환 검토/데이터 보존 계약을 유지한다. 원본은 [FeatureConfiguration](../03_Features/FeatureConfiguration.md)·[GameConfiguration](../02_Systems/GameConfiguration.md)·[FeatureAvailability](../02_Systems/FeatureAvailability.md)이다. Theme의 선택/중립/오류 정책은 GamePresentation에 확정했으며 실제 공급은 Step 3, Apply 조립은 Phase 3 Step 5, 공통 Unity 뷰/호스트 코드는 Step 6에서 준비했다. 최소 호스트의 사용자 실행/회귀는 Step 9에서 확인했고 실제 게임 구현은 후속 로드맵 책임이다.
- 제작자 창은 JSON 줄바꿈·메시지/원인/경로 선택·전체 복사·예시 시작 템플릿·Undo/dirty·현재 후보/적용 구분을 제공한다. 다른 이름 저장의 기존 대상은 읽기 version과 명시적 덮어쓰기 동의로 저장하고 외부 변경은 거부한다. 구성 잠금은 FileShare.None/DeleteOnClose·using으로 소유 핸들과 파일을 함께 정리한다. 기존 잔여 lock은 해당 JSON의 다음 저장에서 회수하며 다른 소유자의 활성 잠금이나 사용자 파일을 일괄 삭제하지 않는다.
- 확정 기능 범위는 [Project Overview](PROJECT_OVERVIEW.md), 의존성은 [Architecture](ARCHITECTURE.md)를 따른다. 등록/요청값·구현 지원·실제 가용성과 콘텐츠 조건/구매 비용 판정을 구분한다. 실제 콘텐츠 공급/항목 편집기·실제 플레이어 UI는 완료 범위가 아니다.

공통 수치 표시의 K→M→B→a와 영문 접미사 확장, 1,000배 단위 전환·최대 4문자/소수 2자리 규칙은 [Resource](../03_Features/Resource.md)에서 관리한다. 이는 표시 전용이며 내부 계산·비교·저장은 [수치 정책](NUMERIC_POLICY.md)을 사용한다. 표시 버림은 내부 값을 변경하지 않는다.

잔액이 커졌다는 이유로 작은 생산량을 무시하지 않는다. 구체적인 잔액·미지급 나머지·저장 보존 계약은 [Resource](../03_Features/Resource.md)와 관련 생산·저장 Feature를 따른다. 이는 내부 수치 방식 선택의 필수 요구이며 단순 표시 정밀도와 구분한다.

## 기타

- 최초 지원은 Android, 세로 기본, 기기 내 저장이다. 상세 범위는 Project Overview를 따른다.
- Unity 기준 버전은 `6000.3.5f2`이다. 20261126 사용자 보고로 프로젝트 로드·컴파일·SampleScene Android 빌드·에뮬레이터 앱 실행 성공을 확인했다. 근거와 검증 한계는 [실행 결과 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_01_Step01ExecutionVerification.md)에 있다. 실기기·Unit Test 통과로 확대하지 않는다.
- 최초 정적 조사에서 Renderer2D의 레거시 GUID 6건이 미해석으로 보고되었다. 해결 확인 없이 사라진 문제로 취급하지 않는다. 원본은 [조사 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261125_16_Step01ProjectAudit.md)이다.
- Step 4에서 BigInteger 기반 정확한 유리수와 수치 프로필 v1을 확정했다. 고정 소수 최소 단위 없이 지원 범위 내 오차 0을 유지하며 분자·분모 4,096자리와 요청당 수치 연산 1,024회는 초기 계산 안전 한계이다. 상세 계약은 수치 정책을 따른다. 정책 결정 자체를 Android 성능 검증으로 확대하지 않는다.
- Step 5에서 [시간 정책](TIME_POLICY.md)을 확정했다. 단조 카운터 기반 실행 경과와 UTC 실행 간 구간을 분리하고, 정확한 유리수 초·활성/Simulation 시간·실패 시 미처리 구간 보존을 사용한다. 실제 모바일 시간 어댑터/수명 검증은 후속 책임이다.
- 콘텐츠 ID·게임/슬롯 저장 키·버전과 이전 책임은 [식별자 정책](IDENTIFIER_POLICY.md)을 따른다. 같은 부류는 공통 카테고리 prefix와 고정 4자리 `0001`~`9999` 번호를 사용한다. 예: `resource-0001`, `resource-0002`, `upgrade-tap-0001`. `0000`/`10000`/다른 자릿수는 거부하고 삭제·정렬 시 번호를 재사용·재부여하지 않는다. 표시 이름·테마 변경으로 ID를 바꾸지 않는다. 호환 실패와 기능 Off로 기존 데이터를 삭제하지 않는다. 실제 저장/이전은 Roadmap 03, 현재 정책/구성 NUnit 실행 근거는 Phase 2 완료 기록을 따른다. 현재 화면 회전 설정과 목표의 차이, Android 패키지 식별자 정책은 후속 처리 항목이다. Android applicationId는 gameId와 별개이다.

# 관련 문서

- [Project 안내](README.md)
- [AI Rule](../01_Rules/AI_RULE.md)
- [Verification Rule](../01_Rules/VERIFICATION_RULE.md)
- [Roadmap 01](../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_01.md)

# 작성 완료 기준

현재 유효한 결정·확인 사실과 미정 범위를 구분하고 원본 정의·필수 증거 링크를 유지한다. 작업 과정·과거 로그·폐기된 결정은 누적 요약/로컬 기록으로 분리한다.
