# 목적

현재 유효한 결정과 향후 작업에 필요한 확인 사실의 출처를 유지한다. 상세 작업 과정·검증 로그·과거 상태는 연결된 Task에서 관리한다.

# 프로젝트 결정 사항

## 현재 개발 상태

Roadmap 02 [Phase 2 실행 Task 계획](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/20261130_20_Roadmap02Phase02Plan.md)을 작성했다. 상태/정책 공급·탭/구매/생산·세션/시계/제품 지원·UI/표현 확장·정적/회귀/사용자 검증·최종 인수인계를 Step 1~18로 분해했다. T1~T4는 별도 실행 계획이며 모든 구현 Step은 대기이다. 다음은 Step 1 선행 조사/구현 계약 확정이다. 이번에는 계획/문서만 변경했고 새 Unit Test나 실제 Unity 실행을 하지 않았다. 아래 Phase 2 계획 작성 대기 상태는 이 결과로 대체한다.

Roadmap 01 Phase 1~3은 [최종 대조/인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md)까지 완료했다. **Roadmap 02 Phase 1도 [Step 9 최종 대조/인수인계](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase01/20261130_19_Phase01Completion.md)에 따라 Step 1~9와 두 완료 조건을 완료했다.** Phase 2 실행 Task 계획 작성도 완료했고 다음은 그 Step 1이며 Roadmap 02 전체·Phase 2~3은 미완료이다.

콘텐츠/편집 가능한 수치·가격/구매·독립 생산 주기/중단·입력/UI·정책 데이터/검증을 확정했고 실제 정책/순수 계산 테스트를 준비했다. 깊이 경계 테스트 수정 후 사용자 컴파일 성공·전체 EditMode 1,198개 실행/성공과 예상 밖 Error/Warning 없음을 확인했다. 현재 입력 지문 보존으로 같은 실행 증거를 재사용하며 추가 필수 수동 작업은 없다. XML·별도 발견/건너뜀 수·실행 Unity 버전은 미제공으로 유지한다.

실제 제품 명령/원자 게시·지원 등록·상태/사실 기록/시간·정책 공급과 Unity 제작자 수치 UI·표현 T1~T4는 Phase 2 인수 대상이다. 현재 제품 지원은 revision 1/빈 목록이며 실제 게임/진행 저장·전체 테마 교체 구현 완료로 표시하지 않는다. Android 통합은 Phase 3, 저장/오프라인은 Roadmap 03이고 기존 GUID 6건은 열린 조사로 유지한다. 아래 과거 대기 상태는 이 최종 대조 결과로 대체한다.

## 프로젝트 구조

- 공통 게임 로직에 테마와 파생 게임별 기능 구성을 적용하는 방향을 채택했다. 표현 데이터와 게임 동작 설정은 구분한다. 정의의 원본은 [Architecture](ARCHITECTURE.md)이다.
- Roadmap 01은 Phase 1(20261127)·Phase 2(20261129)·[Phase 3/Step 1~10(20261130)](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md) 완료이다. Roadmap 02 Phase 1/Step 1~9 완료이며 Phase 2 실행 계획 작성도 완료했고 다음은 그 Step 1이다. 정책 값/검증·순수 계산을 준비했으며 실제 게임 명령/세션/UI는 미착수이다.
- Phase 1의 설계·구현·검증 증거 대조와 후속 단계별 미정 정책/시작 조건은 [Step 9 인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_14_Step09Phase01Review.md)를 따른다. 기본 컴파일·389개 성공과 결함 3종 검출·원본 복원 후 389개 성공을 사용자 보고로 확인했다. 다음 단계는 이 인수인계의 시작 조건을 따른다.

## 프로젝트 규칙

- 사용자 선호: 사람이 수행하는 결함 실험·검증 도구는 Unity GUI로 조작할 수 있게 제공하고 CLI 입력을 기본 수동 절차로 요구하지 않는다. 기존 백엔드는 GUI에서 재사용할 수 있다. Step 9 피드백과 현재 구현은 [후속 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_12_Step09EditorUsability.md)을 따른다.

- 재실행 가능한 정적 검증의 진입점은 [검증 도구 안내](../../Tools/Validation/README.md)를 따른다. 기존 발견이 남으면 통합 종료 코드 1을 유지하고 신규 문제와 구분한다. 제품 코드/정의 미존재를 구현·검증 성공으로 해석하지 않는다.

- AI 작업의 권한·사용자 수동 실행 경계는 [AI Rule](../01_Rules/AI_RULE.md)이 관리한다.
- 코드·구현·이벤트·로그·조사·검증의 실제 규칙은 [Rules 안내](../01_Rules/README.md)의 문서를 따른다. 템플릿 파일과 구분한다.
- Task는 날짜별 폴더 대신 작업 의도·범주로 저장하며 날짜·당일 번호는 파일명에 유지한다. 기준은 [Tasks 안내](../90_Tasks/README.md)에 있다.

## 시스템

- 논리 System 10개·예정 어셈블리 8개, 현재 실제 asmdef 7개·C# 148개이다. Roadmap 01 기준 소스 136개에 정책/테스트 소스 12개를 추가했다. 현재 NUnit 정적 예정은 기존 1,089개(389+393+307)+Roadmap 02 신규 109개=1,198개이다. 수정 후 전체 1,198개 실행/성공을 사용자 보고로 확인했다. 사용자 보고 04의 정상 1,089개 성공·보고 06의 복원 후 전체 성공은 선행 소스의 증거로 구분한다. 기존 GUID 6건은 별도 추적하며 증거/인수인계는 [최종 대조](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md)를 따른다.
- 구현 범위는 카탈로그/구성 검증·단일 의존 그래프·기능/항목 판정·불변 후보/적용·수명/revision/호환·실행 허용과 구성 JSON/파일·Scene 독립 제작자 창이다. 실제 GameSession/상태·기록·시간의 단일 게시 루트·생산/구매 핸들러는 Roadmap 02, 진행 저장/원장/복원/이전·Android 내구성은 Roadmap 03 책임이다. 구성 전용 workspace를 전체 게임 세션으로 바꾸어 보고하지 않는다.
- 제품 지원은 CreateProductSupport의 명시적 빈 목록이다. 검사 루트의 실제 제품 구성/콘텐츠는 없으며 테스트/예시를 제품으로 취급하지 않는다. 후속 실제 핸들러/필수 서비스 조립 때 같은 Applied의 ExecuteFeature/ExecuteItem을 연결하고 지원 revision을 증가시킨다. 판정/정책·테스트 코드 존재만으로 지원 등록하지 않는다.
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

현재 유효한 결정·확인 사실과 미정 범위를 구분하고 원본 정의·증거 링크가 있어야 한다. 작업 과정·과거 로그·폐기된 결정을 복제하지 않는다.
