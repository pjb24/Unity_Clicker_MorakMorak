# 목적

현재 유효한 결정과 향후 작업에 필요한 확인 사실의 출처를 유지한다. 상세 작업 과정·검증 로그·과거 상태는 연결된 Task에서 관리한다.

# 프로젝트 결정 사항

## 현재 개발 상태

Roadmap01 및 **Roadmap02 Phase1~3 완료(2026-12-09)**. Phase3는 11개 상위 Step/35개 실행 단위와 A/B의 합의된 검증 범위를 완료했다. 현재 기준선·실행 증거·한계·다음 책임은 [Phase3 완료·인계](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase03/Completion.md), 세부 이력은 같은 폴더의 계획/Evidence가 관리한다. Roadmap03 Phase1의 [실행 계획](../90_Tasks/DevelopmentPlanning/Roadmap03/Phase01/20261209_01_Roadmap03Phase01Plan.md)을 작성했다. 12개 상위 Step/18개 실행 단위 모두 대기이며 다음은 Step1이다. 실제 정책 결정·검증 코드/Unit Test 작성·저장/오프라인 구현은 아직 수행하지 않았다.

Unity6000.3.5f2/기본 Android 지원·Android Studio AVD·ARM64/IL2CPP·세로 고정·일반 APK(Development/AppBundle/Export OFF)가 확인 환경이다. 같은 환경을 반복 질문하지 않는다. 사용자 컴파일/복원 후 전체2235개 시도·성공/예상 밖 진단 없음과 Editor 실표시·AVD 기본 플레이/입력·수명/대표 Warm 결과를 수용했다. Logcat·중복 G1~G3 AVD·테마별 APK는 사용자 범위에서 제외했다.

현재 C#336/asmdef8=344파일·865메서드/정적예정2235개(Phase3 118개), 관측 기본OFF·Mode=None/활성 백업 없음이다. 최종24종 정적 검증은 신규0/기존 GUID6개(open), KnownFindingsOnly/strict exit1 및 기존 metadata CS0618 경고4개를 유지한다. 기존 문제를 해결된 것으로 처리하지 않는다. 현재 OFF 소스와 실제 관측ON 빌드 APK의 차이는 진단 전용으로 분류했고 새 OFF APK 실행·정밀 native 원장/시간·Cool/Off APK·모든 기기/성능 성공을 주장하지 않는다.

작은 작업은 기존 계획/Evidence에 누적한다. 일회성 원문은 .local/validation, 세부 과거 기록은 .local/task-history에 보존하며 Git에는 계획·완료·필수 근거만 남긴다. Kenney 두 팩은 CC0이며 [서드파티 출처](../../THIRD_PARTY_NOTICES.md)를 따른다.
## 프로젝트 구조

- 공통 게임 로직에 테마와 파생 게임별 기능 구성을 적용하는 방향을 채택했다. 표현 데이터와 게임 동작 설정은 구분한다. 정의의 원본은 [Architecture](ARCHITECTURE.md)이다.
- Roadmap01 Phase1~3, Roadmap02 Phase1~3 완료. 정책·기본 플레이/정확 계산·세션 게시·작성 UI/테마·Editor/대표 Android 검증의 완료 범위와 다음 저장/오프라인 책임은 [Phase3 인계](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase03/Completion.md)를 따른다.
- Phase 1의 설계·구현·검증 증거 대조와 후속 단계별 미정 정책/시작 조건은 [Step 9 인수인계](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_14_Step09Phase01Review.md)를 따른다. 기본 컴파일·389개 성공과 결함 3종 검출·원본 복원 후 389개 성공을 사용자 보고로 확인했다. 다음 단계는 이 인수인계의 시작 조건을 따른다.

## 프로젝트 규칙

- **20261202 사용자 UI 원칙:** 제품 UI는 사전 제작 UXML/USS(또는 명시적으로 선택한 사전 제작 UI 에셋)로 구조/배치/상태별 스타일을 미리 확인할 수 있어야 한다. 런타임 코드 트리/행/버튼 생성과 누락 UI 자동 보충은 거부한다. 현재 Player는 [사전 제작 전환](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase02/Completion.md)의 PlayerGameplay.uxml/uss를 UIDocument.Source Asset에 연결한다. 코드는 조회/바인딩·상태 클래스·안전 영역 적응만 담당하며 후속 T1~T4에도 적용한다.

- 사용자 선호: 사람이 수행하는 결함 실험·검증 도구는 Unity GUI로 조작할 수 있게 제공하고 CLI 입력을 기본 수동 절차로 요구하지 않는다. 기존 백엔드는 GUI에서 재사용할 수 있다. Step 9 피드백과 현재 구현은 [후속 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_12_Step09EditorUsability.md)을 따른다.

- 재실행 가능한 정적 검증의 진입점은 [검증 도구 안내](../../Tools/Validation/README.md)를 따른다. 기존 발견이 남으면 통합 종료 코드 1을 유지하고 신규 문제와 구분한다. 제품 코드/정의 미존재를 구현·검증 성공으로 해석하지 않는다.

- AI 작업의 권한·사용자 수동 실행 경계는 [AI Rule](../01_Rules/AI_RULE.md)이 관리한다.
- 코드·구현·이벤트·로그·조사·검증의 실제 규칙은 [Rules 안내](../01_Rules/README.md)의 문서를 따른다. 템플릿 파일과 구분한다.
- Task는 날짜별 폴더 대신 작업 의도·범주로 저장하며 날짜·당일 번호는 파일명에 유지한다. 기준은 [Tasks 안내](../90_Tasks/README.md)에 있다.

## 시스템

- 논리 System10개·실제 asmdef8개다. GameSession은 상태·사실·시간·조회 스냅샷을 단일 루트로 게시하고 실행 허용/구성 출처·소유·revision을 유지한다. 구성 제작자 workspace와 실제 게임 세션을 구분한다.
- 제품 지원은 CreateProductSupport revision2의 실제 조립5개만 등록하며 preview는 revision1/빈 목록이다. 테스트 대역을 실제 지원으로 등록하지 않는다. 실제 서비스 추가 시 같은 Applied의 실행 허용 및 지원 revision을 대조한다.
- 사전 제작 PlayerGameplay UXML/USS, 테마 v2 Warm/Cool의 이미지·장식·사운드·파티클 typed 공급/lease·Host 수명은 Roadmap02 Phase2 구현/사용자 근거와 Phase3 조기 검증까지 완료했다. 표현 역할·수명 계약은 [GamePresentation](../02_Systems/GamePresentation.md)을 따른다.
- 진행 저장·원장·복원·이전·오프라인 정산·Android 내구성은 Roadmap03 책임이다. 구성 파일 저장을 진행 저장으로 간주하지 않는다. 기존 단일 게시/시간/소유 경계를 [완료 인계](../90_Tasks/DevelopmentPlanning/Roadmap02/Phase03/Completion.md)에서 연결한다.
- 제작자 창의 IMGUI delayCall 파일 대화상자·재진입/닫기 취소·편집 보존·줄바꿈·명시적 덮어쓰기/외부 변경 거부 및 구성 잠금 소유 핸들 정리 계약을 유지한다. 사용자 파일/다른 소유자의 잠금을 일괄 삭제하지 않는다.
## 기능

- 자동화의 초기 가격·가격 증가 조정값과 생산량/주기는 변경 가능한 제작자 설정 데이터로 관리한다. Step 2의 수치는 기본 프로필이며 코드 상수로 고정하지 않는다. Unity 제작자 UI에서 종류별 값을 편집/검증/저장하고 동일한 설정을 실제 계산에 공급할 요구는 [GameConfiguration](../02_Systems/GameConfiguration.md)에 반영했다. 설정/검증·제작자 편집 UI·실제 계산 공급은 Roadmap02 완료 범위에 포함된다.

- 선택 기능 기본 Off·필수 기반 On·명시/누락 flag 보존·UTF-8 JSON schema1·초기화 Apply/라이브 변경 거부·Unknown/변경된 진행의 호환 검토/데이터 보존 계약을 유지한다. 원본은 [FeatureConfiguration](../03_Features/FeatureConfiguration.md)·[GameConfiguration](../02_Systems/GameConfiguration.md)·[FeatureAvailability](../02_Systems/FeatureAvailability.md)이다. 현재 기본 플레이/표현은 구현됐고 저장·오프라인 등 후속 기능과 구분한다.
- 제작자 창은 JSON 줄바꿈·메시지/원인/경로 선택·전체 복사·예시 시작 템플릿·Undo/dirty·현재 후보/적용 구분을 제공한다. 다른 이름 저장의 기존 대상은 읽기 version과 명시적 덮어쓰기 동의로 저장하고 외부 변경은 거부한다. 구성 잠금은 FileShare.None/DeleteOnClose·using으로 소유 핸들과 파일을 함께 정리한다. 기존 잔여 lock은 해당 JSON의 다음 저장에서 회수하며 다른 소유자의 활성 잠금이나 사용자 파일을 일괄 삭제하지 않는다.
- 확정 기능 범위는 [Project Overview](PROJECT_OVERVIEW.md), 의존성은 [Architecture](ARCHITECTURE.md)를 따른다. 등록/요청값·구현 지원·실제 가용성과 콘텐츠 조건/구매 비용 판정을 구분한다. 기본 콘텐츠 공급/항목 편집기·사전 제작 플레이어 UI는 Roadmap02에서 완료했다. 향후 기능 전체 완료를 뜻하지 않는다.

공통 수치 표시의 K→M→B→a와 영문 접미사 확장, 1,000배 단위 전환·최대 4문자/소수 2자리 규칙은 [Resource](../03_Features/Resource.md)에서 관리한다. 이는 표시 전용이며 내부 계산·비교·저장은 [수치 정책](NUMERIC_POLICY.md)을 사용한다. 표시 버림은 내부 값을 변경하지 않는다.

잔액이 커졌다는 이유로 작은 생산량을 무시하지 않는다. 구체적인 잔액·미지급 나머지·저장 보존 계약은 [Resource](../03_Features/Resource.md)와 관련 생산·저장 Feature를 따른다. 이는 내부 수치 방식 선택의 필수 요구이며 단순 표시 정밀도와 구분한다.

## 기타

- 최초 지원은 Android, 세로 기본, 기기 내 저장이다. 상세 범위는 Project Overview를 따른다.
- Unity 기준 버전은 `6000.3.5f2`이다. 20261126 사용자 보고로 프로젝트 로드·컴파일·SampleScene Android 빌드·에뮬레이터 앱 실행 성공을 확인했다. 근거와 검증 한계는 [실행 결과 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_01_Step01ExecutionVerification.md)에 있다. 실기기·Unit Test 통과로 확대하지 않는다.
- 최초 정적 조사에서 Renderer2D의 레거시 GUID 6건이 미해석으로 보고되었다. 해결 확인 없이 사라진 문제로 취급하지 않는다. 원본은 [조사 기록](../90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261125_16_Step01ProjectAudit.md)이다.
- Step 4에서 BigInteger 기반 정확한 유리수와 수치 프로필 v1을 확정했다. 고정 소수 최소 단위 없이 지원 범위 내 오차 0을 유지하며 분자·분모 4,096자리와 요청당 수치 연산 1,024회는 초기 계산 안전 한계이다. 상세 계약은 수치 정책을 따른다. 정책 결정 자체를 Android 성능 검증으로 확대하지 않는다.
- Step 5에서 [시간 정책](TIME_POLICY.md)을 확정했다. 단조 카운터 기반 실행 경과와 UTC 실행 간 구간을 분리하고, 정확한 유리수 초·활성/Simulation 시간·실패 시 미처리 구간 보존을 사용한다. 실행 중 모바일 시간/수명 어댑터와 대표 AVD 복귀는 Roadmap02에서 확인했다. 영속 시간/오프라인 정산은 Roadmap03 책임이다.
- 콘텐츠 ID·게임/슬롯 저장 키·버전과 이전 책임은 [식별자 정책](IDENTIFIER_POLICY.md)을 따른다. 같은 부류는 공통 카테고리 prefix와 고정 4자리 `0001`~`9999` 번호를 사용한다. 예: `resource-0001`, `resource-0002`, `upgrade-tap-0001`. `0000`/`10000`/다른 자릿수는 거부하고 삭제·정렬 시 번호를 재사용·재부여하지 않는다. 표시 이름·테마 변경으로 ID를 바꾸지 않는다. 호환 실패와 기능 Off로 기존 데이터를 삭제하지 않는다. 실제 저장/이전은 Roadmap 03, 현재 정책/구성 NUnit 실행 근거는 Phase 2 완료 기록을 따른다. 현재 세로 고정·Android applicationId com.morakmorak.prototype.game0003을 사용하며 gameId와 별개이다.

# 관련 문서

- [Project 안내](README.md)
- [AI Rule](../01_Rules/AI_RULE.md)
- [Verification Rule](../01_Rules/VERIFICATION_RULE.md)
- [Roadmap 01](../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_01.md)

# 작성 완료 기준

현재 유효한 결정·확인 사실과 미정 범위를 구분하고 원본 정의·필수 증거 링크를 유지한다. 작업 과정·과거 로그·폐기된 결정은 누적 요약/로컬 기록으로 분리한다.
