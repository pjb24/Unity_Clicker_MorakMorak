# 작업 정보

## 작업명

Roadmap 02 · Phase 1 · Step 9 최종 대조 및 Phase 2 인수인계

## 작업 일자

20261130

## 작업 담당자

Codex — 정책/산출물/실행 근거 대조와 인수인계 작성. 사용자 — 기존 Unity 컴파일/전체 EditMode 결과 제공.

## 상태

**9-1~9-3 및 Roadmap 02 Phase 1 완료. 다음은 Roadmap 02 Phase 2 실행 계획 작성이다.** Roadmap 02 전체와 Phase 2~3은 미완료이다. 추가 필수 수동 작업 없음.

# 작업 목적

Phase 1 두 완료 조건을 정책 원본·실제 데이터·검증/사용자 실행 근거로 판정하고, Phase 2가 미정 게임 규칙을 임의로 추가하지 않도록 구현 순서와 수용 사례를 인계한다.

# 작업 대상

[Phase 1 실행 계획](20261130_07_Roadmap02Phase01Plan.md) Step 1~9와 [Roadmap 02](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_02.md), Resource/TapResource/AutomationPurchase/AutomaticProduction, GameConfiguration/GameState/GameSession/ProgressRecords/GamePresentation, 실제 정책 입력/테스트/감사 및 현재 개발 상태 문서.

# 작업 전 상태

- Step 1~8 완료. 실제 정책 원본·불변 값/검증기·순수 가격/주기 계산·읽기 어댑터와 테스트를 준비했다.
- [Step 7](20261130_17_Step07VerificationIntegration.md)은 현재 정적 13종/변경 없는 호스트 5종 증거를 통합했고 신규 오류 0·기존 GUID 6건을 구분했다.
- [Step 8](20261130_18_Step08ExecutionVerification.md)은 수정 후 사용자 컴파일/전체 EditMode 1,198개 성공·예상 밖 Error/Warning 없음, 현재 입력 188개 지문 일치를 확인했다. 추가 필수 결함 실험은 비해당이다.
- 실제 게임 명령/세션·플레이 UI·지원 활성화는 미구현이다. 제품 지원은 revision 1의 빈 목록이다.

# 조사 내용

Step 1의 미정 목록을 Step 2~6의 최종 정의와 대조했다. 게임플레이를 바꾸는 콘텐츠/가격 인덱스·정확 비교·최초/추가 생산·입력 소유권/취소·정지/실패 보존 정책은 확정되었다. 남은 상태 DTO/그룹 자료구조·조립/게시 구현·제작자 UI·표현 확장 schema 세부는 Phase 2의 구현/설계 책임이다. 저장/오프라인 정책은 Roadmap 03의 분리된 범위이며 기본 온라인 구매/생산을 모호하게 하지 않는다.

# 작업 내용

| 세부 Step | 수행/산출물 | 상태 |
|---|---|---|
| 9-1 | 두 완료 조건·원본/데이터/검증·미정 목록 최종 대조 | 완료 |
| 9-2 | 실제 명령/게시·지원/기록/시간·입력·정책 공급/편집·표현 T1~T4 및 수용 사례 인계 | 완료 |
| 9-3 | Phase 1만 완료하고 다음을 Phase 2 실행 계획으로 갱신 | 완료 |

## 9-1. Phase 1 완료 판정

| 완료 조건 | 원본과 근거 | 판정 |
|---|---|---|
| 첫 플레이 검증에 필요한 콘텐츠/수치 정의 | [GameConfiguration](../../../../02_Systems/GameConfiguration.md)의 자원 1종/자동화 3종·초기 상태/수정 가능한 밸런스·성장 목표, [실제 PrototypePolicy.json](../../../../../Assets/MorakMorak/Policies/PrototypePolicy.json), Step 2/6 감사·검증/테스트 | 충족 |
| 미정 정책으로 기본 구매/생산이 모호하지 않음 | [AutomationPurchase](../../../../03_Features/AutomationPurchase.md)의 성공 구매 n·기하식/예산/실패 표, [AutomaticProduction](../../../../03_Features/AutomaticProduction.md)의 개체별 진행·순서/중단/실패 보존, [TapResource](../../../../03_Features/TapResource.md)/[GamePresentation](../../../../02_Systems/GamePresentation.md)의 입력/UI·표현 분리, Step 3~5 독립 예제·Step 7 대응표·Step 8 실행 증거 | 충족 |

| 최종 결정 주제 | 대조한 확정 내용/원본 | 미정 잔존 여부 |
|---|---|---|
| 콘텐츠/초기 상태 | resource-0001 자원 0·탭당 1; automation-0001~0003 초기 보유 0; 초기 가격 10/100/1,000·회당 1/10/100·Period 1/2/5초, 전체 처음부터 노출. GameConfiguration/Resource | 기본 규칙 미정 없음 |
| 가격 조정/정확값 | B*r^n, 기본 r=6/5; n은 종류별 성공 게시 구매 누계·초기 0. 초기 가격/계수·생산량/주기는 JSON에서 편집하는 값, 코드 상수/ID 분기 금지. 내부 유리수·표시만 버림. AutomationPurchase/GameConfiguration | 실제 Unity 수치 편집 UI/공급은 Phase 2 |
| 단건 구매/실패 | ExecuteItem/기능·동일 Applied/최신 세션·정확 잔액 검사, 차감/보유/n·진행/구매 사실 동시 후보/게시. 부족·낡음·차단·예산/기록 실패 보존, 후속 가격/피드백 실패가 재구매하지 않음 | 상태/명령/실제 게시 구현은 Phase 2 |
| 최초/추가 생산 | 구매 시 지급 0·새 개체 진행 0, 기존 진행 유지, 구매 전 경과 소급 금지. 정확히 같은 진행/조건만 수량 그룹화, 종류별 독립·완료 몫/나머지 계산 | 실제 그룹/세션 시간 구현은 Phase 2 |
| 순서/중단/실패 | 시간 정책 만료→생산→입력. Off·GameplayPause·OS 중단과 정산 실패를 구분, 유효 미처리 경과/진행/사실 보존, 원시 UTC 생산 없음. AutomaticProduction/TimePolicy/GameSession | 저장/오프라인 승인·내구 원장은 Roadmap 03 |
| 입력/UI | 중앙 시작 후 PointerUp 1회, 이동 12 이하·추가 포인터/유지 반복 없음, 취소 유지·정보/구매/스크롤 입력 중앙 전파 0. 최소 280×384·상/중/하 최소 64/160/160·여유 18/44/38%, 터치 48·행 80. TapResource/GamePresentation | 실제 이벤트/픽킹/Scene 연결/모바일은 Phase 2~3 |
| 표현 확장 | 공통 로직과 테마 분리, T1 공통 UI→T2 두 테마 실제 이미지/음성→T3 v2 역할/타입/호환 계약→T4 효과/UI/Object 교체. v1 보존, 명령/수명·실패 보존 분리 | T3 세부 schema 설계 선행·T4 구현은 Phase 2, 지금 v2 지원 아님 |
| 정책 입력/검증 | prototypePolicySchema 1/policyRevision 1/scope prototype-definition. 기존 제품 definitionSchema/contents 확장 아님. 실제 정책과 테스트 전용 fixture 분리·불변 snapshot/엄격 validator/읽기 전용 어댑터 | 실행 권한/제품 초기화 조립은 Phase 2 |

현재 JSON은 기본 3종 프로필과 일치한다. validator의 정의 수 예산/대체 수치 허용은 유효 입력의 범위이며 기본 프로필을 하드코딩하라는 요구가 아니다. 고정 기본 시나리오와 분수/대규모 회귀 fixture를 구분한다. 정책 변경 시 해당 성장/수용 기대값을 다시 산출한다.

## 9-2. Phase 2 인수인계

아래는 Phase 2 실행 계획에 포함할 작업 묶음/진입 조건이다. 이번 Step에서 Phase 2의 새 실행 계획이나 구현을 완료하지 않는다. 기능 세부 원본은 연결된 Feature/System 문서를 유지한다.

| 작업 묶음 | 구현/설계 인수 조건 | 완료 시 필요한 검증 |
|---|---|---|
| 상태/사실/조회 | [GameState](../../../../02_Systems/GameState.md)·[ProgressRecords](../../../../02_Systems/ProgressRecords.md)에 따라 자원/종류별 보유·성공 n·생산 그룹 진행·획득 원인 Tap/AutomaticProduction·구매/생산 사실·동일 root/revision의 불변 후보 정의. 통계 기능 Off와 원인 기록을 분리 | 불변/동일 revision·그룹 수량 합=보유 수·작은 획득/정확 값 보존, 실패 시 이전 root 유지 |
| 정책 공급/제작자 편집 | 실제 PrototypePolicy 입력을 같은 validator로 읽고 조립. 별도 schema/revision/호환 경계를 유지하고 기존 editor-demo/빈 contents 보존. Unity UI에서 종류별 이름과 B/r/생산/주기 필드 편집·검증/저장·재열기, 오류 시 기존 유효 원본 보존 | 기본/변경된 분수 값이 가격·비교/차감·표시·생산에 동일 반영. 값 변경에 C# 수정 불필요. 같은 원본의 저장/실행 대조 |
| 세션/명령/게시 | [GameSession](../../../../02_Systems/GameSession.md)의 단일 root/게시·소유/세대/최신 revision 경계에서 탭/단건 구매/생산 핸들러 조립. 상태·시간·사실을 함께 확정하고 재진입/낡은 요청 거부 | 성공 1회·거절 0회, 차감 후보 후 기록/게시 실패·중복 요청·다른 게임/세션·부족/범위 실패 보존 |
| 실행 지원/기능 차단 | 기존 Applied의 ExecuteFeature/ExecuteItem 사용, 실제 핸들러/서비스/공급과 함께 제품 지원/지원 revision 등록. 테스트 지원을 제품으로 승격하지 않음. 초기화 전 Apply·실행 중 flag 변경 불가 유지 | Off/미구현/항목 차단 시 실제 콜백/지급/차감 0, 필수 의존·낡은 Applied·설정 보존. AutomationPurchase Off여도 유효 기존 생산은 지속 |
| 시간/생산 | NumericPolicy/TimePolicy/PrototypePolicyMath 재사용, 같은 요청 예산 공유. 관측 앵커/pending 유효 경과와 정산 커서 분리, 만료→생산→입력·새 구매 구간 분할·정지/실패 보존 | 경계/분할·독립 종류/동종 진행·대량 회차·뒤 그룹 실패·예산 소진·재시도 중복 0. 프레임당 누락/회차별 무한 루프 방지 |
| T1 공통 UI/입력 | 실제 세션 명령/조회와 정책을 공통 UI에 연결. 상/중/하·하단 스크롤·중앙 Pointer 소유/취소·수명/구독·필수 피드백. 화면 수치/테마를 도메인 분기에 넣지 않음 | Step 5 I01~I18 순수 입력/어댑터 테스트, 정보/구매 중복 지급 0·Off/낡음·피드백 실패 재지급 0. 실제 Editor UI/필요 Scene 작업은 사용자 |
| T2 테마 실데이터 | 공통 역할 action-icon/action-sound에 두 테마의 실제 출처 확인 Sprite/AudioClip 공급. 공유 자원·누락/파괴/선택 허용 처리 | 실제 이미지/성공 사운드 차이, 차단 시 재생 0·타입/원본 소유 보존·중복 해제 방지 |
| T3 확장 계약 | T1/T2 이후 새 themeSchema 2·카탈로그/manifest/역할/허용 타입·효과 수명/입출력/개수 예산·v1 호환/명시 내보내기를 먼저 별도 설계 Task로 확정한 후 parser/validator/포트 확장 | v1 원형 보존·미지원/미래 버전 진단·제작자 저장/재열기. 현 v1에 새 필드를 임의 삽입하지 않음 |
| T4 효과/UI/Object 교체 | T3 reader/검증·소유/공통 호스트 포트 이후 비활성 후보 준비→게시/취소/해제·동일 역할 두 테마 매핑, 장식 슬롯과 게임 명령 분리 | 준비 실패/낡은 세대 Current 보존·공유 lease/정확 해제·실제 재생/종료/반복 교체 사용자 확인. Phase 3 진입 전 필수 구현/Editor 근거 확보 |

인수 시 기존 제품 지원은 [ImplementedFeatureRegistry](../../../../../Assets/MorakMorak/Runtime/Core/ImplementedFeatureRegistry.cs)의 revision 1/빈 목록이다. 정책 테스트 성공만으로 등록하지 않는다. 새 코드와 함께 실제 전이 테스트를 추가하고 사용자 컴파일/전체 EditMode 및 필요한 결함 실험 범위를 정한다. 기존 1,198개 성공은 이후 추가 구현의 성공 증거로 확대하지 않는다.

### 독립 수용 시나리오와 검증 시점

| 시나리오 | 고정 기대값/규칙 | 구현과 함께 확인할 시점 |
|---|---|---|
| 초기→탭→첫 구매 | 잔액 0, 9탭=9로 구매 거부/변경 0, 10탭=10으로 첫 종류 구매 후 잔액 0·보유/n=1·진행 0·즉시 생산 0 | Phase 2 도메인 전이/원자 게시 |
| 반복/분수 가격 | 기본 n=0/1/2/3→10/12/72/5/432/25. B=3/2,r=5/4,n=2→75/32. 정확 부족/일치/초과와 표시 1.15 일치에도 1/500 부족 거부 | Phase 2 실제 구매/차감/조회·설정 변경 |
| 독립 생산/추가 구매 | t=0과2/5 구매: t=1에 기존만1 지급·새 개체 진행3/5, t=7/5 새 개체 첫1. t=1 생산 직후 추가 구매면 같은 진행0으로 묶을 수 있음 | Phase 2 실제 그룹 생성/시간 순서 |
| 고정 10초 생산 | 종류별 단독1개·진행0·추가 탭/구매 없음: 완료/지급 (10/10),(5/50),(2/200), 나머지0 | Phase 2 순수/세션 통합 |
| 기본 성장 경로 | 0.5초마다 유효1탭·첫 t=0.5·각 종류 첫1개만 구매·구매 조작 추가시간0: 첫 구매 t=5, 첫 생산 t=6, 다음 종류 t=38.5, 마지막 종류 t=164.5·직후 잔액8 | Phase 2 결정적 시뮬레이션, Phase 3 실제 관찰 목표와 구분 |
| 실패/중단/기능 Off | Step 3 실패 표·Step 4 보존 행렬: 뒤 그룹/기록/예산 실패에도 지갑/진행/유효 pending/사실 부분 게시0, 명시 재시도 중복0, Off/GameplayPause/OS 중단을 구분 | Phase 2 실제 시간/명령 NUnit, Phase 3 모바일 수명 |
| 터치/화면/테마 실데이터 | 정보/스크롤/모달/멀티포인터·드래그 취소·유지·중복 이벤트 지급0, 유효 중앙 Up 최대1. 화면 안전영역/사운드/효과·교체 수명 | Phase 2 T1~T4 Editor 근거 후 Phase 3 사용자 Android |

위 성장 시간선은 기본 설정의 계산상 기준이며 실제 재미/속도/기기 성능 측정이나 입력 속도 제한이 아니다. 상세 분수/대규모 수치·한계·구매 보존 사례는 Step 3~5와 Step 7 표를 인수한다. 나중에 Scene 작업이 필요하면 사용자에게 목적·오브젝트/컴포넌트 연결 방법과 기대 결과를 안내하고 AI가 Scene을 조사/수정하지 않는다.

### 후속 범위/미해결 항목

- Phase 3: T1~T4 완료 후 Android 세로/안전 영역·터치·중단/재개·성장/표현 통합 확인. 빌드/기기 실행은 사용자 수행.
- Roadmap 03: LocalSave/OfflineProduction·영속 schema/호환·내구 저장/시간 원장/영수증·오프라인 승인/상한. 이번에는 원시 UTC 생산이나 진행 저장을 구현하지 않는다.
- Roadmap 04 이후: 강화/구매 편의·조건/업적/보너스·인벤토리/통계/환생 등 기존 로드맵 책임을 유지한다.
- 기존 Renderer2D GUID 6건은 [KnownFindings](../../../../../Tools/Validation/KnownFindings.json)의 열린 조사로 유지한다. 정책/컴파일/테스트 성공만으로 해결하지 않는다.
- 실제 실행 Unity 버전·별도 발견/건너뜀 수·XML은 미제공이다. 사용자 원문으로 실행 성공을 확인하고 다른 버전/기기의 검증으로 확대하지 않는다.

## 9-3. 완료 상태 갱신

실행 계획 Step 1~9/Phase 1 완료, Roadmap 02 Phase 1 두 완료 조건 체크 및 상태 완료, 다음 작업을 Phase 2 실행 계획 작성으로 갱신한다. Phase 2~3과 Roadmap 02 전체 완료 조건은 체크하지 않는다. Roadmap 목록·Tasks 안내·Project Memory도 같은 현재 상태로 갱신한다.

# 영향 범위

새 Step 9 Task/감사 ps1/json과 계획·Roadmap 02/로드맵 목록·Tasks 안내·Project Memory만 갱신한다. 정책 원본·C#/asmdef·기존 도구/fixture·과거 실행 보고·감사·Scene은 보존한다.

# 검증 내용

[감사 스크립트](20261130_19_Phase01CompletionAudit.ps1)가 Step 8 완료/사용자 근거 지문·Step 7 입력 지문/추가 소스 여부·현재 정책 검증·Task 13개 섹션/Step 1~9 완료·Phase 1 체크 2개/Phase 2~3 미완료 경계·문서 정적 검사 3종을 확인한다. 변경 없는 C# 분석/1,198개 회귀/호스트 fixture는 기존 증거를 재사용한다. Unity/컴파일러·Test Runner·Scene·빌드는 실행하지 않는다.

# 검증 결과

최종 결과는 [감사 JSON](20261130_19_Phase01CompletionAudit.json)에 기록한다. 현재 소스/입력과 실행 근거가 대응하고, 기본 플레이 정책의 미해결 모순/필수 실행 대기는 없다. **Phase 1 두 완료 조건 충족으로 완료 처리한다.** 제품 구매/생산/UI·T1~T4/Android 통합·저장 구현 완료를 뜻하지 않는다.

# 후속 작업

추가 필수 수동 작업 없음. 다음은 **Roadmap 02 Phase 2 실행 Task 계획 작성**이다. 위 구현 묶음과 수용 시나리오·T1~T4를 실제 의존 순서로 분해하고, 코드 추가와 함께 Unit Test/필수 사용자 검증을 계획한다. 이번에는 동일 소스의 컴파일/EditMode·Scene 연결·Play·빌드·Android 실행을 반복 요청하지 않는다.

# 관련 문서

- [Phase 1 실행 계획](20261130_07_Roadmap02Phase01Plan.md) · [Roadmap 02](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_02.md)
- [수치 정책](../../../../00_Project/NUMERIC_POLICY.md) · [시간 정책](../../../../00_Project/TIME_POLICY.md) · [식별자 정책](../../../../00_Project/IDENTIFIER_POLICY.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md) · [일반 Task 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Step 1 범위/미정 목록](20261130_10_Step01Scope.md) · [Step 2 콘텐츠](20261130_11_Step02Content.md)
- [Step 3 가격/구매](20261130_12_Step03PurchasePolicy.md) · [Step 4 생산](20261130_13_Step04ProductionPolicy.md) · [Step 5 입력/표현](20261130_14_Step05InputPresentation.md)
- [Step 6 코드/테스트 준비](20261130_15_Step06PolicyValidation.md) · [실패 수정](20261130_16_JsonDepthBoundaryTestFix.md) · [Step 7 통합](20261130_17_Step07VerificationIntegration.md) · [Step 8 실행 확인](20261130_18_Step08ExecutionVerification.md)

# 작성 완료 기준

두 완료 조건·정책 원본/검증·실행 증거가 연결되고 실제 구현/수동 역할·미제공 정보·기존 발견을 구분했다. Phase 1만 완료하고 Phase 2 계획을 다음 작업으로 명시했다.
