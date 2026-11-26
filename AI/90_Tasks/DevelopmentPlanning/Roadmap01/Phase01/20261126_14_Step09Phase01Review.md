# 작업 정보

20261127 최종 재판정 완료: [완료 기록](20261127_01_Phase01Completion.md)에 따라 Step 8·Step 9·Phase 1을 완료했다. 아래 최초 대조 시점의 미확인·보류 기록과 JSON은 과거 증거로 보존한다.

## 작업명

Roadmap 01 · Phase 1 · Step 9 산출물 대조·인수인계 및 최종 완료 판정 검토

## 작업 일자

20261126

## 작업 담당자

Codex — 문서·소스·증거 대조, 정적 검사, 후속 책임 정리. 사용자 — 남은 Test Runner 결과 제공.

## 상태

완료 — 20261127 사용자 결함 실패/복원 보고와 현재 원본 소스를 최종 대조하여 9-6까지 완료했다. XML 미제공은 명시하고 검증 규칙의 사용자 원문 증거를 채택했다. Phase 1은 완료, Phase 2는 다음 작업으로 대기 중이다.

# 작업 목적

계획에 정의한 완료 조건을 실제 산출물과 사용자 실행 결과에 대조하고, 확인된 사실·미확인 실행·후속 단계의 설계/구현 책임을 구분한다. 아직 없는 증거로 완료를 선언하지 않는다.

# 작업 대상

[Phase 1 실행 계획](20261125_13_Roadmap01Phase01Plan.md), Step 1~8 기록과 산출물, 실제 정책 소스/asmdef·현재 정적 검증 도구·로드맵·Project Memory.

# 작업 전 상태

Step 1~7은 완료했다. Step 8에서 C# 18개·asmdef 7개와 NUnit 389개를 준비한 뒤 사용자가 기본 컴파일 성공·예상치 못한 Error/Warning 없음, EditMode 389개 실행/성공·예상치 못한 Error/Warning 없음을 보고했다. 결함 3종 실패 검출·복원 후 재실행·결과 XML은 보고되지 않았다. 기존 레거시 GUID 6건은 별도 추적 중이었다.

# 조사 내용

AI 진입점·Project/Rules·실행 계획·Step 8 기록·준비 시점 소스 지문·기존 발견 목록·로드맵을 확인했다. 현재 ProjectVersion은 6000.3.5f2이다. 사용자 결과를 찾아볼 수 있는 프로젝트 루트·`.utmp`·TestResults·Library 루트와 test/result 이름의 Library 하위 폴더에서 XML 후보를 확인했으나 없었다. 이 검사 범위 밖에도 XML이 없다고 단정하지 않는다.

현재 정책 C# 18개의 SHA256은 Step 8 준비 지문과 모두 일치한다. `Library/MorakMorakPolicyMutation.json`은 없다. 따라서 현재 활성 결함이 없고 원본 코드임을 확인했지만 과거 결함 테스트 실행/복원 이력까지 확인한 것은 아니다. XML을 만들거나 Test Runner를 실행하여 이력을 대신하지 않았다.

# 작업 내용

## 세부 Step

| Step | 수행 내용 | 결과 |
|---|---|---|
| 9-1 | Step 1~8·필수 체크리스트·사용자 보고 대조 | 완료: 아래 대응표 |
| 9-2 | 현재 코드 지문·활성 결함·결과 파일 확인 | 완료: 18개 일치·활성 백업 없음·검사 범위 내 XML 없음 |
| 9-3 | 현행 정적 검사 9종 실행·기존/신규 구분 | 완료: 통합 JSON과 한계 유지 |
| 9-4 | 후속 미정 정책·담당 문서·시작 조건 정리 | 완료: 인수인계 표 |
| 9-5 | 계획·로드맵·Memory·Task에 완료 보류 판단 반영 | 완료 |
| 9-6 | Step 8 잔여 증거 확보 후 최종 재대조 | 대기: 사용자 결과 필요 |

## 완료 조건과 증거 대응

| 대상 | 근거 | 현시점 판정 |
|---|---|---|
| Step 1 프로젝트·Android 기준 상태 | [조사](20261125_16_Step01ProjectAudit.md), [사용자 실행 보고](20261126_01_Step01ExecutionVerification.md) | 완료: 기준 APK 빌드/에뮬레이터 실행 확인; 최신 정책을 포함한 새 APK 실행으로 확대하지 않음 |
| Step 2 실제 작업 규칙·Memory | [규칙 정리](20261126_02_Step02ProjectRules.md), 현행 규칙 검사 | 완료 |
| Step 3 System·참조 방향 | [시스템 경계](20261126_04_Step03SystemBoundaries.md), 설계 맵·현행 실제 asmdef 검사 | 완료: 설계 10 System/8 예정 어셈블리, 실제 7개/정책 C# 18개; 전체 게임 기능 구현 아님 |
| Step 4 정확 수치·예산·표시/저장 경계 | [수치 계약](20261126_07_Step04NumericPolicy.md), 현행 정책 코드/검사 | 완료: 4,096자리·요청당 1,024회는 초기 안전 프로필; 성장/모바일 성능 보증 아님 |
| Step 5 시간·주기·실패 보존 | [시간 계약](20261126_08_Step05TimePolicy.md), 현행 코드/검사 | 완료: 순수 정책/후보; 실제 시계·수명 어댑터와 durable 저장은 후속 |
| Step 6 ID·데이터 영역·호환 | [최신 4자리 정책](20261126_11_FourDigitIdentifierPolicy.md), 현행 코드/검사 | 완료: 카테고리 prefix + 0001~9999; 번호 발급 원장은 후속 제작 도구 |
| Step 7 재실행 도구·오류 검출 | [Step 7](20261126_12_Step07StaticValidation.md), 통합 명령과 검사기 테스트 | 완료: 알려진 오류를 실패 상태로 유지하며 별도 추적 |
| Step 8 기본 컴파일·NUnit | [사용자 보고 반영 기록](20261126_13_Step08PolicyTests.md) | 기본 컴파일·389개 실행/성공 인정; 예상치 못한 Error/Warning 없음 |
| Step 8 결함 실패/복원·XML·최종 검토 | 같은 Step 8의 8-7~8-9 및 사용자 절차 | 미확인: 기본 389개 통과와 별도 조건; Step 8 전체 미완료 |

기본 테스트의 잘못된 입력 거부 사례가 성공했다는 사실과, 실제 코드를 일부러 잘못 바꿨을 때 테스트가 실패하는지 확인하는 실험은 다르다. 기본 389개 성공을 무시하거나 미실행으로 표시하지 않으며, 그것만으로 결함 실험까지 수행했다고 보지 않는다.

## 후속 단계 인수인계

| 시작 시점·담당 문서 | 후속 결정/구현 | 보존할 확정 원칙 |
|---|---|---|
| Phase 1 최종 완료 후 [Roadmap 01 · Phase 2](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_01.md) | 체크값 기본값·적용 시점·플레이 중 변경 지원·On/Off 호환·의존성/미구현 판정·제작자 설정 UI | 요청 체크값과 실제 사용 가능 상태 분리, 차단되어도 데이터 삭제 금지 |
| Phase 2 완료 후 같은 문서 Phase 3 | 실제 테마/파생 게임 등록·표현 독립성·콘텐츠 작성 형식과 ID 발급/삭제 이력 도구 | ID·게임/슬롯 키 안정성, 4자리 번호 순환/재사용 금지 |
| 기반 구성 완료 후 [Roadmap 02](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_02.md) | 실제 플레이 입력·게임 상태 게시·생산/구매 공식·검증된 시간 원천과 Unity 수명 연결 | 정확한 유리수·작은 생산량 보존·실패 시 후보/미처리 시간 보존 |
| 플레이 상태/스냅샷 도입 후 [Roadmap 03](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_03.md) | 물리 저장·원자 쓰기·손상 복구·실제 schema/revision 이전·영수증 세대/중복 방지·오프라인 상한/배율/효과 기여 | 원본 저장·잔액/나머지/원장 보존, 실패를 새 게임 성공으로 대체하지 않음 |
| 해당 강화/효과 구현 전 [Roadmap 04](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_04.md)·[Roadmap 06](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_06.md) | 가격 증가·비용 합·일괄 구매량·주기 변경 적용 시점·부스트 중첩/기여 | 정확 비용 재검증, 주기 진행·나머지의 무음 초기화 금지 |
| 조건/보상 구현 전 [Roadmap 05](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_05.md)·[Roadmap 07](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_07.md) | 조건 재평가·효과 중복 지급 방지·통계 질의·자동 구매/환생 전이 | 사실 기록과 화면/쿼리 분리, 비활성 UI 때문에 기록 삭제 금지 |
| 콘텐츠 상한/가격식 작성 시부터, 실기기 단계 [Roadmap 08](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_08.md) | 분모/가격 성장과 안전 프로필 적합성·실기기 단조 시계/성능·Android 패키지/방향/ABI 적합성 | 프로필 초과는 명시적 실패/확대 검토, 정밀도 축소·작은 값 생략으로 해결하지 않음 |
| 기존 발견에 대한 별도 에셋 참조 조사 시작 시 [발견 목록](../../../../../Tools/Validation/KnownFindings.json) | Renderer2D 레거시 GUID 6건과 설치 URP 정의·fileID/타입 대조, 수정 필요 여부 결정 | 미확인을 삭제/치환으로 숨기지 않음; Step 7 기준의 명시적 후속 추적으로 관리 |

위 항목은 후속 단계에서 정하도록 이미 분리한 범위이다. Phase 1의 수치 표현·정밀도·시간 단위/경계·ID/저장 영역·시스템 소유권을 미정으로 되돌리지 않는다. 현재 완료 보류의 직접 사유는 Step 8의 남은 실행 증거이며, 기존 GUID 6건을 새 필수 수동 작업으로 추가한 것이 아니다.

# 영향 범위

계획·로드맵·Project Memory·Tasks의 대조/판정 문서와 새 정적 결과 파일. 제품 C#·에셋·설정·패키지·기존 결과 스냅샷을 수정하지 않았다. Scene 내용·메타데이터·빌드 Scene 목록도 검사하지 않았다.

# 검증 내용

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261126_14_Step09StaticValidation.json
```

컴파일러 프로세스·DLL 생성 없이 수행하는 C# 구문/타입 분석, 실제 asmdef/금지 소스·문서·설계·별도 수치/시간/ID 검증 스크립트와 검사기 자체 테스트를 재실행한다. AI는 Unity Editor·빌드·Test Runner·기기 실행을 수행하지 않는다. 기본 NUnit 결과는 새로 실행한 것으로 기록하지 않고 기존 사용자 보고를 사용한다.

추가로 소스 지문·활성 결함 상태·XML 후보·Task 필수 섹션·Step/로드맵 상태·상대 링크·공백을 정적으로 확인한다. [대조 증거](20261126_14_Step09Phase01Review.json)와 [전체 정적 결과](20261126_14_Step09StaticValidation.json)를 구분한다.

# 검증 결과

- 기본 사용자 보고: Unity 컴파일 성공, EditMode 389개 실행/성공, 예상치 못한 Error/Warning 없음. 개별 발견/건너뜀 수·결함 3종·복원 후 결과·XML은 미확인이다.
- 현재 소스 18개는 Step 8 지문과 일치하며 활성 결함 백업은 없다. 테스트 실행 이력을 추정할 근거로 사용하지 않는다.
- 현행 정적 결과는 신규 발견 0·기존 GUID 6건의 KnownFindingsOnly/종료 코드 1이다. 전체 무오류 통과를 선언하지 않는다. 검사기 자체 테스트와 별도 정책 스크립트 통과를 제품 NUnit 통과 수에 더하지 않는다.
- Phase 1 필수 설계와 산출물 대조·후속 책임 정리는 수행했다. 미확인 실행을 뒤 단계로 넘겨 Step 8/Phase 1을 완료 처리하지 않았다. Step 9의 최종 재대조도 대기 상태이다.

# 후속 작업

남은 사용자 작업은 [Step 8 사용자 실행 순서](20261126_13_Step08PolicyTests.md)의 결함 3종 선택 테스트 실패 확인·원본 복원 후 전체 실행과 결과 XML/로그 제공이다. 이미 확인한 기본 389개 성공을 무효로 만들거나 정적 검사를 다시 수동 수행하도록 요구하지 않는다. 결과를 이미 실행/저장했다면 기존 결과와 파일 경로를 제공하면 된다.

아직 미실행이라면 Editor의 `MorakMorak > Policy Tests` 메뉴에서 결함을 하나씩 적용하고 해당 선택 테스트가 실패하는지 확인한 다음 `4 Restore original code`로 복원한다. 마지막에 `5 Show mutation status`가 None인 상태에서 전체 테스트를 실행하고 결과를 저장한다. 기본·각 결함·복원 후 XML이 있으면 `.utmp/Step08-*.xml` 등의 경로를 제공한다. 빌드나 Scene 변경은 이 확인을 위해 필요하지 않다.

기본 389개 결과가 Test Runner에 남아 있다면 결과 저장 기능으로 내보내면 되며, 파일을 얻기 위해 기본 실행을 무조건 다시 할 필요는 없다. 각 결함 실험은 Step 8 표의 선택 테스트가 기대값 불일치로 실패하는지 확인한다. 컴파일 오류나 테스트 0개 발견을 결함 검출 성공으로 대신하지 않는다.

결과 확보 후 Step 8-9에서 증거를 검토하고 필요한 오류 수정/재실행을 마친 뒤 Step 9-6에서 최종 대조한다. 그때 모든 필수 조건을 충족한 경우에만 Step 8·Step 9·Phase 1을 완료하고 Phase 2를 다음 작업으로 갱신한다.

# 관련 문서

- [Phase 1 실행 계획](20261125_13_Roadmap01Phase01Plan.md)
- [Roadmap 01](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_01.md)
- [검증 도구 안내](../../../../../Tools/Validation/README.md)
- [Verification Rule](../../../../01_Rules/VERIFICATION_RULE.md)
- [일반 Task 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Step 8 준비와 사용자 기본 실행 보고](20261126_13_Step08PolicyTests.md)
- [Step 7 도구/기존 발견 추적](20261126_12_Step07StaticValidation.md)
- [Step 1 사용자 Android 기준 실행](20261126_01_Step01ExecutionVerification.md)

# 작성 완료 기준

현시점 대조·인수인계·완료 보류 이유와 필요한 증거를 기록했다. 9-1~9-5 문서 작업의 수행을 9-6 최종 판정·Phase 1 완료로 확대하지 않는다.
