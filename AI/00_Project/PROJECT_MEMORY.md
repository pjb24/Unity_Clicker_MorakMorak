# 목적

현재 유효한 결정과 향후 작업에 필요한 확인 사실의 출처를 유지한다. 상세 작업 과정·검증 로그·과거 상태는 연결된 Task에서 관리한다.

# 프로젝트 결정 사항

## 프로젝트 구조

- 공통 게임 로직에 테마와 파생 게임별 기능 구성을 적용하는 방향을 채택했다. 표현 데이터와 게임 동작 설정은 구분한다. 정의의 원본은 [Architecture](ARCHITECTURE.md)이다.
- Roadmap 01 Phase 1은 [20261127 완료](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261127_01_Phase01Completion.md), Phase 2는 [20261129 Step 1~10/최종 대조 완료](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261129_02_Phase02Completion.md)이다. Phase 3는 [실행 계획 작성 완료](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase03/20261129_03_Roadmap01Phase03Plan.md), Step 1 선행 조사/미정 정책 결정 대기이다. Roadmap 01 전체는 진행 중이다.
- Phase 1의 설계·구현·검증 증거 대조와 후속 단계별 미정 정책/시작 조건은 [Step 9 인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_14_Step09Phase01Review.md)를 따른다. 기본 컴파일·389개 성공과 결함 3종 검출·원본 복원 후 389개 성공을 사용자 보고로 확인했다. 다음 단계는 이 인수인계의 시작 조건을 따른다.

## 프로젝트 규칙

- 사용자 선호: 사람이 수행하는 결함 실험·검증 도구는 Unity GUI로 조작할 수 있게 제공하고 CLI 입력을 기본 수동 절차로 요구하지 않는다. 기존 백엔드는 GUI에서 재사용할 수 있다. Step 9 피드백과 현재 구현은 [후속 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_12_Step09EditorUsability.md)을 따른다.

- 재실행 가능한 정적 검증의 진입점은 [검증 도구 안내](../../Tools/Validation/README.md)를 따른다. 기존 발견이 남으면 통합 종료 코드 1을 유지하고 신규 문제와 구분한다. 제품 코드/정의 미존재를 구현·검증 성공으로 해석하지 않는다.

- AI 작업의 권한·사용자 수동 실행 경계는 [AI Rule](../01_Rules/AI_RULE.md)이 관리한다.
- 코드·구현·이벤트·로그·조사·검증의 실제 규칙은 [Rules 안내](../01_Rules/README.md)의 문서를 따른다. 템플릿 파일과 구분한다.
- Task는 날짜별 폴더 대신 작업 의도·범주로 저장하며 날짜·당일 번호는 파일명에 유지한다. 기준은 [Tasks 안내](../90_Tasks/README.md)에 있다.

## 시스템

- 논리 System 10개·예정 어셈블리 8개의 경계는 [Architecture](ARCHITECTURE.md), 실제 제품/Editor/테스트 asmdef는 7개이다. 현재 C# 72개·정적 NUnit 목록 782개(Phase 1 389+Phase 2 393)이며 사용자가 최신 컴파일/782개 시도·성공·예상치 못한 오류/경고 없음·제작자 UI/잠금 정상과 기존 결함 3종/정확 복원을 확인했다. XML/독립 발견·실패·건너뜀 수는 미제공이다. [사용자 증거](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_11_Step09Evidence.json), [최종 인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261129_02_Phase02Completion.md)를 따른다.
- 구현 범위는 카탈로그/구성 검증·단일 의존 그래프·기능/항목 판정·불변 후보/적용·수명/revision/호환·실행 허용과 구성 JSON/파일·Scene 독립 제작자 창이다. 실제 GameSession/상태·기록·시간의 단일 게시 루트·생산/구매 핸들러는 Roadmap 02, 진행 저장/원장/복원/이전·Android 내구성은 Roadmap 03 책임이다. 구성 전용 workspace를 전체 게임 세션으로 바꾸어 보고하지 않는다.
- 제품 지원은 CreateProductSupport의 명시적 빈 목록이다. 검사 루트의 실제 제품 구성/콘텐츠는 없으며 테스트/예시를 제품으로 취급하지 않는다. 후속 실제 핸들러/필수 서비스 조립 때 같은 Applied의 ExecuteFeature/ExecuteItem을 연결하고 지원 revision을 증가시킨다. 판정/정책·테스트 코드 존재만으로 지원 등록하지 않는다.
- Phase 3에서 테마 표현/게임 동작 분리·실제 테스트 구성/배포용 카탈로그·그래프 공급과 에셋 정책을 정한다. 현재 Editor가 읽는 AI 프로필 경로를 런타임 Core에 직접 넣지 않는다. 기존 ID/스키마/정책을 유지하고 테스트 지원 문맥을 제품과 격리한다.

## 기능

- 선택 기능 기본 Off·필수 기반 On 고정·명시/누락 flag 보존·UTF-8 JSON schema 1·초기화 Apply/라이브 변경 거부·Unknown/변경된 진행의 호환 검토/데이터 보존 계약을 유지한다. 원본은 [FeatureConfiguration](../03_Features/FeatureConfiguration.md)·[GameConfiguration](../02_Systems/GameConfiguration.md)·[FeatureAvailability](../02_Systems/FeatureAvailability.md)이다. Theme의 실제 적용/대체 정책은 Phase 3 책임이다.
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
