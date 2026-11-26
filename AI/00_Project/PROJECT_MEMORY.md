# 목적

현재 유효한 결정과 향후 작업에 필요한 확인 사실의 출처를 유지한다. 상세 작업 과정·검증 로그·과거 상태는 연결된 Task에서 관리한다.

# 프로젝트 결정 사항

## 프로젝트 구조

- 공통 게임 로직에 테마와 파생 게임별 기능 구성을 적용하는 방향을 채택했다. 표현 데이터와 게임 동작 설정은 구분한다. 정의의 원본은 [Architecture](ARCHITECTURE.md)이다.
- Roadmap 01 Phase 1은 20261127 완료했다. 근거는 [완료 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261127_01_Phase01Completion.md)이다. 다음 Phase 2 기능 구성·의존성 판정은 [실행 계획](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_02_Roadmap01Phase02Plan.md)을 작성했으며 Step 1~10과 실제 구현은 아직 대기 중이다.
- Phase 1의 설계·구현·검증 증거 대조와 후속 단계별 미정 정책/시작 조건은 [Step 9 인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_14_Step09Phase01Review.md)를 따른다. 기본 컴파일·389개 성공과 결함 3종 검출·원본 복원 후 389개 성공을 사용자 보고로 확인했다. 다음 단계는 이 인수인계의 시작 조건을 따른다.

## 프로젝트 규칙

- 재실행 가능한 정적 검증의 진입점은 [검증 도구 안내](../../Tools/Validation/README.md)를 따른다. 기존 발견이 남으면 통합 종료 코드 1을 유지하고 신규 문제와 구분한다. 제품 코드/정의 미존재를 구현·검증 성공으로 해석하지 않는다.

- AI 작업의 권한·사용자 수동 실행 경계는 [AI Rule](../01_Rules/AI_RULE.md)이 관리한다.
- 코드·구현·이벤트·로그·조사·검증의 실제 규칙은 [Rules 안내](../01_Rules/README.md)의 문서를 따른다. 템플릿 파일과 구분한다.
- Task는 날짜별 폴더 대신 작업 의도·범주로 저장하며 날짜·당일 번호는 파일명에 유지한다. 기준은 [Tasks 안내](../90_Tasks/README.md)에 있다.

## 시스템

- 논리 System 10개와 공통 입출력·초기화·실패·상태 소유권, 예정 어셈블리 8개의 경계를 확정했다. 원본은 [Architecture](ARCHITECTURE.md)와 [Systems 안내](../02_Systems/README.md)이다. 설계 확정은 구현 완료를 의미하지 않는다.
- GameSession이 유일한 라이브 세션 루트를 게시하며 상태·기록의 순수 후보 계산과 조건·통계 조회를 분리한다. Step 8에서 공통 정책·불변 시간 후보 C#과 실제 asmdef 7개를 작성했다. 전체 GameSession·게임 기능·저장 파일·Unity 시간 어댑터 구현 완료가 아니다. NUnit과 Editor 결함 도구의 사용자 실행은 [Step 8 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_13_Step08PolicyTests.md)을 따른다.

## 기능

확정 기능 범위의 원본은 [Project Overview](PROJECT_OVERVIEW.md), 동작·의존성의 원본은 [Architecture](ARCHITECTURE.md)와 [FeatureConfiguration](../03_Features/FeatureConfiguration.md)이다. 정의된 기능 범위와 실제 구현·검증 완료 상태를 구분한다.

공통 수치 표시의 K→M→B→a와 영문 접미사 확장, 1,000배 단위 전환·최대 4문자/소수 2자리 규칙은 [Resource](../03_Features/Resource.md)에서 관리한다. 이는 표시 전용이며 내부 계산·비교·저장은 [수치 정책](NUMERIC_POLICY.md)을 사용한다. 표시 버림은 내부 값을 변경하지 않는다.

잔액이 커졌다는 이유로 작은 생산량을 무시하지 않는다. 구체적인 잔액·미지급 나머지·저장 보존 계약은 [Resource](../03_Features/Resource.md)와 관련 생산·저장 Feature를 따른다. 이는 내부 수치 방식 선택의 필수 요구이며 단순 표시 정밀도와 구분한다.

## 기타

- 최초 지원은 Android, 세로 기본, 기기 내 저장이다. 상세 범위는 Project Overview를 따른다.
- Unity 기준 버전은 `6000.3.5f2`이다. 20261126 사용자 보고로 프로젝트 로드·컴파일·SampleScene Android 빌드·에뮬레이터 앱 실행 성공을 확인했다. 근거와 검증 한계는 [실행 결과 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_01_Step01ExecutionVerification.md)에 있다. 실기기·Unit Test 통과로 확대하지 않는다.
- 최초 정적 조사에서 Renderer2D의 레거시 GUID 6건이 미해석으로 보고되었다. 해결 확인 없이 사라진 문제로 취급하지 않는다. 원본은 [조사 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261125_16_Step01ProjectAudit.md)이다.
- Step 4에서 BigInteger 기반 정확한 유리수와 수치 프로필 v1을 확정했다. 고정 소수 최소 단위 없이 지원 범위 내 오차 0을 유지하며 분자·분모 4,096자리와 요청당 수치 연산 1,024회는 초기 계산 안전 한계이다. 상세 계약은 수치 정책을 따른다. 제품 코드와 Android 성능 검증 완료를 의미하지 않는다.
- Step 5에서 [시간 정책](TIME_POLICY.md)을 확정했다. 단조 카운터 기반 실행 경과와 UTC 실행 간 구간을 분리하고, 정확한 유리수 초·활성/Simulation 시간·실패 시 미처리 구간 보존을 사용한다. 제품 코드·실제 모바일 수명 검증을 완료한 것은 아니다.
- 콘텐츠 ID·게임/슬롯 저장 키·버전과 이전 책임은 [식별자 정책](IDENTIFIER_POLICY.md)을 따른다. 같은 부류는 공통 카테고리 prefix와 고정 4자리 `0001`~`9999` 번호를 사용한다. 예: `resource-0001`, `resource-0002`, `upgrade-tap-0001`. `0000`/`10000`/다른 자릿수는 거부하고 삭제·정렬 시 번호를 재사용·재부여하지 않는다. 표시 이름·테마 변경으로 ID를 바꾸지 않는다. 호환 실패와 기능 Off로 기존 데이터를 삭제하지 않는다. 실제 저장/이전은 Roadmap 03, 제품 NUnit 검증은 Step 8의 후속 작업이다. 현재 화면 회전 설정과 목표의 차이, Android 패키지 식별자 정책은 후속 처리 항목이다. Android applicationId는 gameId와 별개이다.

# 관련 문서

- [Project 안내](README.md)
- [AI Rule](../01_Rules/AI_RULE.md)
- [Verification Rule](../01_Rules/VERIFICATION_RULE.md)
- [Roadmap 01](../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_01.md)

# 작성 완료 기준

현재 유효한 결정·확인 사실과 미정 범위를 구분하고 원본 정의·증거 링크가 있어야 한다. 작업 과정·과거 로그·폐기된 결정을 복제하지 않는다.
