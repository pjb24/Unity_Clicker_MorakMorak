# 작업 정보

## 작업명

Roadmap 01 · Phase 2 · Step 5 전체 기능과 개별 콘텐츠 항목의 차단 분리

## 작업 일자

20261127

## 작업 담당자

Codex — 항목 요구 작성 경계·순수 판정·NUnit 작성·정적 검증·기록. 사용자 — Step 9에서 실제 Unity 컴파일/NUnit 실행.

## 상태

완료 — 항목별 제공 가능성/원인·작성/검증 경계·공유 예산·테스트 작성과 정적 준비 범위. 실제 C#/NUnit 실행·진행 수량/소비 실행·실제 콘텐츠 serializer는 미구현/미확인이며 후속 책임으로 유지한다. Step 6~10과 Phase 2 전체 완료를 뜻하지 않는다.

# 작업 목적

기능 전체 결과와 개별 항목의 추가 요구를 분리하고 항목 하나의 차단이 독립 항목이나 상위 기능으로 전파되지 않도록 한다. 기능상 제공 가능성과 조건 달성·재화 부족·구매 한도·실제 소비 결과를 구분한다.

# 작업 대상

FeatureAvailability의 항목 판정, GameConfiguration의 작성/역할 검증, Contracts/Core·EditMode/비 Scene metadata, 상태/정의/검증 문서.

# 작업 전 상태

Step 1~4 완료·Step 5~10 대기. 기존 C# 44개·asmdef 7개와 전체 기능 판정·640개 예정 NUnit이 있었다. FeatureItemRequirement 값과 기본 구조 검사는 있었으나 실제 항목 결과/기능과의 결합은 없었다. 이전 변경/산출물·미추적 `기록.txt`를 보존했다.

# 조사 내용

- Architecture의 통계 영역·자동 구매/구매 한도 대상·조건/효과·인벤토리 사용 의존성과 계획 Step 5를 대조했다.
- 현재 원본 콘텐츠 serializer는 아직 없다. 이미 있는 schema 1에 미정 직렬화 필드를 추가하지 않고 기존 별도 타입 입력을 작성/검증/판정에 연결했다. NUnit의 샘플 콘텐츠 ID를 실제 제품 콘텐츠로 발급하지 않았다.
- Step 4의 실제 기능 원인과 공유 경로 예산을 재사용하고, 항목 입력 오류는 전체 후보 실패·정상적 차단은 해당 항목만 사용 불가로 구분해야 한다.
- 진행 수량/구매 조건/보상 실행은 이 순수 판정기의 입출력이 아니다. 실제 수량 보존 실행을 검증한 것으로 보고하지 않는다.

# 작업 내용

## 세분화한 Step

| Step | 수행 내용 | 결과 |
|---|---|---|
| 5-1 | 의미별 항목 요구 작성/검증 | FeatureItemRequirementBuilder와 기존 구성 검증기의 필수 역할 요구 검사 |
| 5-2 | 전체 기능과 항목 결과의 분리 | FeatureItemAvailabilityState, 같은 평가 snapshot/stamp의 Items 목록 |
| 5-3 | 소유/추가 요구의 모든 원인과 경로 | 원인 ID/종류 묶음·동일 경로 제거·독립 항목/기능 결과 보존 |
| 5-4 | 기능/항목의 공통 경로 예산·실패 원자성 | 기능 비용에 항목 비용을 누적, 항목 초과/오류 시 전체 후보 null |
| 5-5 | 정상/오류/보존/예산 NUnit 작성 | 11개 Test+32개 TestCase=43개 예정 사례 |
| 5-6 | 회귀 지문·정적 검사·범위/상태 기록 | 기존 소스 41개 불변·3개 의도 확장, 총 47개/asmdef 7개 |

## 산출물과 연결

- [FeatureItemRequirementBuilder](../../../../../Assets/MorakMorak/Runtime/Core/FeatureItemRequirementBuilder.cs)는 기존 FeatureCatalog의 ID/문서 대응을 사용한다. Statistics는 전체/탭/자동화 영역, PurchaseTarget은 AutoPurchase/PurchaseLimit의 특정 구매 기능, Conditional은 조건이 참조하는 기능과 효과 대상 기능의 별도 목록, InventoryItem은 인벤토리와 해당 아이템 사용 기능을 연결한다. 영구 ID를 새로 만들거나 대응표를 중복 하드코딩하지 않는다.
- 탭/자동화 통계의 필수 요구와 구매/아이템 사용 대상 요구가 없으면 기존 [구성 검증기](../../../../../Assets/MorakMorak/Runtime/Core/FeatureConfigurationValidator.cs)가 MissingItemFeatureRequirement로 거부한다. 인벤토리 항목의 콘텐츠 종류도 item이어야 한다. 조건/효과 목록은 각각 검증하며 둘에 같은 기능이 있으면 하나의 요구로 합친다. 조건부 ProductionReward/CooldownReward에는 Conditions도 요구한다.
- [판정기](../../../../../Assets/MorakMorak/Runtime/Core/FeatureAvailabilityEvaluator.cs)는 항목의 소유 기능과 모든 추가 요구 결과를 합친다. 기능/항목 모두 같은 호출에서 평가해 revision이 다른 결과를 결합하지 않는다. 출력 [FeatureAvailabilitySnapshot](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureAvailabilitySnapshot.cs)에 Items를 추가했고 기존 4인자 생성 소스 호출은 유지한다.
- [FeatureItemAvailabilityState](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureItemAvailabilityState.cs)는 요구 원본·IsAvailable·모든 원인/경로를 읽기 전용으로 가진다. 이 IsAvailable은 기능상 제공 여부이며 잠금 해제/조건 달성·지불 가능·한도 잔여·효과 실행 성공이 아니다.
- 항목 키는 소유 featureId와 contentId 또는 areaKey이다. 출력은 해당 키의 Ordinal 순서이고 진단 위치는 원본 배열 위치를 유지한다. 원인 경로에는 소유/추가 요구 기능에서 원인으로 가는 실제 featureId 경로를 보존하고, 항목 키는 별도 요구 원본에 둔다. 존재하지 않는 가상 featureId를 경로에 붙이지 않는다.
- 항목의 같은 원인·같은 경로만 제거하고 소유 경로/추가 요구 경로가 다르면 모두 남긴다. 기능 자체 결과를 수정하지 않는다. 원본 선택값·정의/참조·이전 결과를 변경하지 않으며 가변 라이브 상태를 소유하지 않는다.
- 기능 원인 경로와 항목 원인 경로의 전체 ID 토큰 100000 한계를 같은 예산으로 검사한다. 출력 확장 전에 검사하고 오류/초과 시 중간 기능 결과만 성공으로 반환하지 않는다. 항목 오류에는 items 원본 위치/대상·원인/revision을 제공한다.

## 검증 사례

[신규 NUnit](../../../../../Assets/MorakMorak/Tests/EditMode/FeatureItemAvailabilityTests.cs)은 아래를 고정 기대값으로 검사하도록 작성했다. 아직 실행하지 않았다.

| 계약 | 기대 결과 |
|---|---|
| TapResource Off | 탭 영역만 차단, 전체/자동화 통계와 메뉴 기능 유지 |
| AutomaticProduction Off | 자동화 영역만 차단, 전체/탭 통계 유지 |
| 특정 구매 기능 Off | 해당 자동 구매 대상만 차단, 다른 대상/AutoPurchase 기능 유지 |
| PurchaseLimit Off | 한도 항목은 사용 불가, 해당 구매 기능 자체는 사용 가능 |
| 부스트 효과/아이템 사용 기능 Off | 해당 부스트 아이템만 차단, 인벤토리/시간분 아이템 유지·정의/선택값 보존 |
| 업적 Off | 업적 항목만 차단, 독립 보유 수량 보너스 유지 |
| 조건/효과 복수 참조 | 양쪽 기능을 각각 검사하고 모든 원인 표시, 목록 겹침은 하나의 요구로 결합·입력 목록 변경과 격리 |
| 공통 원인/두 경로 | 같은 원인은 한 번, 소유 기능/추가 요구를 거친 다른 경로는 모두 보존·기능 원인 목록은 변함 없음 |
| 미구현과 Off | 같은 기능의 두 원인을 각각 보존, 정상적 사용 불가와 잘못된 입력 오류 구분 |
| 오류 | null·없는 소유/콘텐츠/요구·중복 키/요구·잘못된 키/역할/콘텐츠 종류·필수 요구 누락·조건/효과 목록 null을 후보 없는 오류로 반환 |
| 순서/불변 | 역순 입력·Turkish 문화권에서도 Ordinal 결과, 반환 컬렉션 쓰기 거부·원본 불변 |
| 공유 예산 | 체인 25개에서 기능 원인 비용 325 + 항목 3987개의 25토큰=100000 허용. 다음 항목은 items[3987].paths 오류·후보 null. 항목 비용만 따로 계산해 한도를 우회하지 않음 |

실제 보유 수량과 소비 포트는 입력받지 않는다. 이번에는 진행 수량을 삭제/차감하는 코드가 없고 정의/선택값을 보존함을 정적으로 확인했다. 관계없는 수량 맵을 테스트에 두고 값이 안 바뀌었다는 이유로 실제 수량 보존 실행을 통과 처리하지 않았다. 차단된 아이템의 실제 차감/효과 호출 0회는 Step 6 실행 허용 경계와 이후 실제 GameState/인벤토리 핸들러 도입 시 검증해야 한다.

# 영향 범위

제품 C# 2개·NUnit 1개/각 meta 추가, 기존 snapshot·evaluator·구성 검증기 3개 확장과 System/진행 문서. 기존 소스 41개·asmdef·ID/그래프/정책 JSON·기존 테스트/fixture·과거 증거·사용자 파일은 보존했다. Scene·패키지·ProjectSettings를 조사/수정하지 않았다.

# 검증 내용

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_07_Step05Audit.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_07_Step05StaticValidation.json
git diff --check
```

프로젝트 루트에서 위 지문/사례 집계와 통합 11종을 실행한다. 실제 C# 구문/타입·참조/격리·금지 소스·문서/설계/링크·기존 정책/실제 그래프·검사기 자체 fixture를 확인한다. Roslyn은 파싱/정규화/진단만 수행하며 DLL 생성·컴파일러·Unity·Test Runner·빌드를 실행하지 않는다.

# 검증 결과

- [지문/사례 집계](20261127_07_Step05Audit.json): 기존 C# 41개 동일·3개 의도 변경, 현재 C# 47개/asmdef 7개, 신규 43개/전체 683개 예정 NUnit. 실제 발견/실행/통과/실패/건너뜀 수는 미확인이다.
- C# 정적 구문/타입 분석 오류/경고 0. 최종 통합 결과는 [정적 결과 JSON](20261127_07_Step05StaticValidation.json)에 기록했다.
- 실제 제품 콘텐츠 serializer/게임 조건/구매/아이템 소비·진행 저장은 구현하지 않았다. 기존 GUID 6건은 후속 추적을 유지한다.

## 최종 대조

- 통합 11종: KnownFindingsOnly·종료 코드 1, 신규 발견 0·기존 GUID 발견 6. 기존 문제를 무시한 전체 통과로 표시하지 않는다.
- C# 47개/asmdef 7개 정적 구문·타입 분석 오류/경고 0. 기존 그래프 CLI fixture 26/26·도구 자체 fixture 40/40 성공이며 제품 NUnit 실행 수에 더하지 않는다.
- 이전 소스 41개 동일·snapshot/evaluator/구성 검증기 3개 의도 확장, 신규 C# 3개/비 Scene meta·지문 확인. 기존 정책/그래프·참조/격리·문서 검사에 신규 오류 없음.
- Task 필수 13개 섹션·Step 1~5 구현/정적 준비 완료/Step 6~10 대기·링크/공백을 대조한다. 마지막 결과 기록 후 문서/규칙/설계 검사를 다시 확인한다.
- 신규 43개/전체 683개는 작성 소스 기준 예상이며 실제 발견/실행/통과/실패/건너뜀 수는 미확인이다. 실제 C# 항목 동작은 Step 9 NUnit 결과로 확인한다.
- 실제 수량/소비·게임 조건/구매 실행 및 실제 콘텐츠 serializer/진행 저장은 구현·검증 완료로 보고하지 않는다.

# 후속 작업

다음은 Step 6의 편집/검증 후보/적용 구분·revision/평가 문맥·실행 허용·실패/원본 보존 연결이다. 실제 요청은 기능뿐 아니라 해당 항목 결과도 같은 평가에서 검사해야 한다. Step 7 UI는 기능/항목 결과를 구분해 표시하고 별도 판정 로직을 만들지 않는다.

실제 콘텐츠 작성/직렬화는 Phase 3 이후 해당 정의 schema에서 조건/효과 요구를 공급해야 한다. 지금 연결한 타입 작성 경계와 fixture를 실제 제작자 데이터 로드 완료로 보고하지 않는다. 실제 소비/구매/조건/인벤토리 실행·진행 수량 보존은 해당 핸들러/후속 로드맵 책임이다.

이번 Step에 필요한 수동 작업은 없다. 실제 Unity 컴파일·전체 EditMode·화면 실행은 계획 Step 9에서 사용자가 진행한다. 현재 683개는 소스 기준 예상 수이며 지금 실행을 요청하지 않는다. 빌드·Scene 작업도 필요하지 않다.

# 관련 문서

- [실행 계획](20261127_02_Roadmap01Phase02Plan.md)
- [FeatureAvailability](../../../../02_Systems/FeatureAvailability.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [FeatureConfiguration](../../../../03_Features/FeatureConfiguration.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [System Task 템플릿](../../../../99_Templates/SYSTEM_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Step 2 입력 계약](20261127_04_Step02FeatureContracts.md)
- [Step 4 기능 판정](20261127_06_Step04FeatureAvailability.md)

# 작성 완료 기준

기능/항목 차단의 분리·모든 요구/원인·실행 조건과의 경계·원본/공유 예산·검증 준비와 미실행/후속 책임을 연결했다. 이번 완료를 실제 수량/소비·Unity/NUnit 실행·Phase 2 전체 완료로 확대하지 않는다.
