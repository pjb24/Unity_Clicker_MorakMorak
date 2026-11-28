# 작업 정보

## 작업명

Roadmap 01 · Phase 2 · Step 4 실제 기능 상태와 모든 차단 원인/경로

## 작업 일자

20261127

## 작업 담당자

Codex — 순수 판정·불변 결과·NUnit 작성·정적 검증·기록. 실제 Unity 컴파일/NUnit 실행은 계획 Step 9에서 사용자 수행.

## 상태

완료 — Step 4의 기능 판정 구현·정상/경계/오류 NUnit 작성·정적 준비 범위. 실제 C# 실행/NUnit·Unity 컴파일은 미확인이며 Step 5~10/Phase 2 전체 완료를 뜻하지 않는다.

# 작업 목적

제작자의 요청값과 실제 지원을 보존하면서 모든 부모/추가/기반 요구를 반영한 실제 상태를 계산한다. 자체 Off/미구현과 모든 상위 원인·복수 경로를 함께 반환하고 정상적 사용 불가와 입력 오류를 구분한다.

# 작업 대상

FeatureAvailability의 전체 기능 판정, Contracts/Core·EditMode 테스트/비 Scene metadata와 관련 시스템/진행 상태 문서. 항목 판정·실제 요청 실행·구성 게시·Editor UI는 후속 Step 범위이다.

# 작업 전 상태

Step 1~3 완료·Step 4~10 대기. C# 38개·asmdef 7개, 기존 544개 예정 NUnit이 있었다. 기존 선택/지원 입력과 검증된 그래프/관계 경로는 준비됐지만 실제 상태·차단 원인 판정기는 없었다. 이전 모든 코드/문서/검증 결과와 미추적 `기록.txt`를 보존했다.

# 조사 내용

- 계획 Step 4와 FeatureConfiguration·FeatureAvailability·GameConfiguration, 기존 불변 구성/진단/평가 stamp와 비공개 생성자의 그래프를 대조했다.
- 그래프는 전체 30개 기능·30개 간선을 검증하지만 실제 Off/미구현 원인 계산과 별개다. 구조 비용 100000 이내라도 두 종류 원인 출력이 합쳐 한계를 넘을 수 있어 실제 평가 공유 예산이 필요하다.
- 입력 구성/평가 결과 DTO는 실행 권한의 증명이 아니다. 기존 구성 검증기의 역할과 이후 적용/실행 경계를 유지하고 실제 지원 목록은 그대로 비워 두었다.
- 사용자 확인은 Step 9에 모으며 이번 작업에서 Unity·빌드·Test Runner·Scene을 실행/조사하지 않았다.

# 작업 내용

## 세분화한 Step

| Step | 수행 내용 | 결과 |
|---|---|---|
| 4-1 | 불변 원인·기능 상태·평가 결과 계약 | Contracts 4개: 종류/원인·모든 경로·요청/출처/구현/실제 상태·전체 평가 stamp |
| 4-2 | 입력/그래프·지원 일치와 순수 기능 판정 | Core FeatureAvailabilityEvaluator, 정상적 차단은 성공 결과·불일치는 후보 없는 오류 |
| 4-3 | 모든 자체/상위 원인·중복 제거·결정적 경로 | 요청 On 유지, 원인 ID/종류별 묶음·모든 고유 경로·Ordinal 순서 |
| 4-4 | 실제 원인 출력의 공유 예산/실패 보존 | 모든 기능의 경로 ID 토큰 100000까지 허용, 확장 전 검사·실패 시 부분 결과 없음 |
| 4-5 | 독립 진리표·정상/오류/복원/보존 NUnit 작성 | 14개 Test+18개 TestCase+64개 고정 진리표=96개 예정 사례 |
| 4-6 | 회귀 지문·통합 정적 검사·완료/후속 기록 | 기존 C# 38개 불변, 현재 44개/asmdef 7개, 상태 문서 갱신 |

## 코드와 계약

| 코드 | 책임 |
|---|---|
| [FeatureAvailabilityEvaluator](../../../../../Assets/MorakMorak/Runtime/Core/FeatureAvailabilityEvaluator.cs) | 검증된 구성/그래프 결합·모든 기능의 실제 상태·원인 경로·공유 예산 판정. Unity·파일·시계·전역 상태 없음 |
| [FeatureBlockReasonKind](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureBlockReasonKind.cs), [FeatureBlockReason](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureBlockReason.cs) | RequestedOff/NotImplemented를 구분하고 원인 ID와 모든 관련 경로를 읽기 전용으로 보존 |
| [FeatureAvailabilityState](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureAvailabilityState.cs) | 원래 FeatureSelection의 요청값/출처/지원과 실제 IsAvailable·원인 목록을 별도로 표현 |
| [FeatureAvailabilitySnapshot](../../../../../Assets/MorakMorak/Runtime/Contracts/FeatureAvailabilitySnapshot.cs) | 구성/평가 stamp·제품/테스트 지원 문맥·Ordinal 대상 맵·최종 경로 토큰 비용 |
| [FeatureAvailabilityEvaluatorTests](../../../../../Assets/MorakMorak/Tests/EditMode/FeatureAvailabilityEvaluatorTests.cs) | 고정 진리표·실제 그래프·복수 경로·오류/복원/불변·실제 예산 경계 NUnit 작성 |

새 C# 6개(제품 5개/테스트 1개)와 각 비 Scene meta를 추가했다. 기존 38개 소스·asmdef·그래프/프로필 JSON·제품 지원 출처는 수정하지 않았다.

## 판정 흐름과 보존

1. 필수 구성/검증된 그래프·평가 Scope/양수 번호를 확인한다. 게임/schema, 그래프 revision·전체 노드 집합, 선택 ID와 명시적 지원 목록의 일치도 검사한다. 전체 콘텐츠/필수 기반 의미 검증은 Step 2에서 검증한 구성의 선행 계약이다.
2. 요구 기능 우선 순서로 계산한다. 자체 Off와 자체 미구현을 각각 추가하고, 자체가 막혔어도 모든 요구의 모든 원인을 대상 경로에 접두 연결한다. 중간 On 기능이 차단됐다는 사실을 그 기능의 Off 원인으로 바꾸지 않는다.
3. (causeFeatureId, kind)별로 묶고 동일 경로만 제거한다. 대상/원인은 ID Ordinal·같은 ID의 RequestedOff→NotImplemented, 경로는 ID 사전순이다. 같은 조상에 도달하는 다이아몬드의 다른 경로도 남는다.
4. 자체 요청/지원과 모든 의존 요구가 충족되어 원인이 없을 때 실제 사용 가능이다. 정상적인 Off/미구현/상위 차단은 유효한 평가 결과이며 잘못된 구성·지원/노드/revision 불일치와 구분한다.
5. 전체 기능의 실제 원인 경로 토큰을 공유해 확장 전에 검사한다. 같은 ID의 Off·미구현은 서로 다른 출력 원인이므로 경로 비용도 각각 센다. 초과는 FeatureEvaluationBudgetExceeded·evaluation.paths 오류와 후보 null이며 이전 결과/입력은 변경하지 않는다.
6. 결과 stamp는 입력 게임/schema·구성/그래프/지원/정책 revision과 평가 owner/번호를 보존한다. 순수 판정기는 번호를 발급하거나 최신 적용값을 게시하지 않는다. 단조 증가/고갈·낡은 결과 거부와 실제 실행 연결은 Step 6에서 수행한다.

입력 선택값과 이력/재화/미처리 시간은 변경하지 않는다. 항목은 이번에 평가하지 않으며 Step 5에서 기능 결과와 PathTokens 사용량을 받아 같은 전체 평가 예산을 이어서 적용해야 한다. IsAvailable 결과 DTO만으로 실제 실행이 허용되는 것은 아니다.

## 테스트 대응

| 계약 | 사례·독립 기대 결과 |
|---|---|
| 고정 진리표 | 3개 체인 노드의 요청/지원 6비트, 64개 조합. 각각의 bool 논리식·원인 ID/종류·고정 경로와 비교. 전체 30개 기능 조합을 무작정 열거하지 않음 |
| 실제 추가 의존 | Resource Off·AutomaticProduction/OfflineProduction On·LocalSave Off에서 하위 On과 자원/저장 원인 두 경로 유지 |
| 복원/자체 Off | 부모 Off→On에 하위 On 복원·하위 자체 Off 유지. 구현이 없으면 부모 On 복원 후에도 미구현 원인 유지. 이전 결과/입력 불변 |
| 모든 원인/경로 | 자체 Off+미구현+조상 원인의 동시 표시. 다이아몬드의 같은 원인은 한 번, 두 경로는 모두 유지. On 중간 노드를 Off로 표시하지 않음 |
| 실제 미구현 | 현재 제품 빈 지원 목록에서 모든 요청 On을 보존하고 정상 평가/실제 사용 불가·정확한 미구현 경로. 조건 기반 미구현은 소비 기능만 차단하고 독립 Resource는 유지 |
| 순서/출처/불변 | 입력 역순·Turkish 문화권에서도 대상/원인/경로 순서 동일, Default/Explicit 구분, 원본/결과 컬렉션 변경 격리 |
| 실제 평가 예산 | 체인 65개 비용 47905+노드 66→63 비용 2080+독립 15개=구조 50000. 모든 노드 Off/미구현 두 종류면 실제 100000 수용. 독립 한 개 추가하면 실제 100002로 전체 실패. 구조 예산 통과가 실제 예산 통과를 대체하지 않음 |
| 입력 오류 | null 구성/그래프/Scope·잘못된 번호/게임/schema·그래프 revision/노드 집합 불일치·null/다른 ID의 선택·모순/중복/미등록 지원 등은 후보 null과 코드/필드/revision |
| 평가 문맥 | 빈 그래프·int.MaxValue 평가 번호의 값 표현과 입력 stamp/Scope 보존. 번호 발급/다음 증가·낡은 결과 실행 거부는 Step 6 |

기대값은 논리식·고정 ID/경로·독립 경로 길이 합으로 작성하며 SUT 재호출로 기대값을 만들지 않는다. 모든 실제 지원 대역은 테스트 문맥에만 두고 제품 지원 목록에 등록하지 않는다.

# 영향 범위

FeatureAvailability 구현과 Contracts/Core·EditMode/비 Scene metadata, System/Memory/계획/로드맵/Tasks 상태와 이번 증거. 기존 코드·그래프/구성/정책 JSON·검증 스크립트·과거 결과·사용자 파일은 보존했다. Scene·ProjectSettings·패키지는 조사/수정하지 않았다.

# 검증 내용

프로젝트 루트에서 실행한다. 첫 명령은 이전 소스 지문과 제한된 테스트 소스 개수 집계이며 실제 C#/NUnit 실행이 아니다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_06_Step04Audit.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase02/20261127_06_Step04StaticValidation.json
git diff --check
```

통합 11종으로 문서/설계·기존 정책·실제 그래프/CLI fixture·참조/격리·실제 C# 구문/타입을 검사한다. C# 분석은 설치된 Unity 6000.3.5f2의 참조 메타데이터로 수행하며 컴파일러·DLL 생성·Unity·Test Runner·빌드를 실행하지 않는다. 실제 상태 코드의 동작 실행 증거는 Step 9 NUnit에서 확인한다.

# 검증 결과

- [지문/사례 집계](20261127_06_Step04Audit.json): 이전 소스 38개 보존, C# 총 44개/asmdef 7개, 새 96개·현재 전체 640개 예정 NUnit. 실제 발견/실행/통과/실패/건너뜀은 미확인이다.
- 첫 C# 정적 구문/타입 분석은 오류/경고 0이었다. 최종 통합 결과는 [정적 결과 JSON](20261127_06_Step04StaticValidation.json)에 기록했다.
- 기존 Renderer2D GUID 6건은 별도 추적한다. 제품 지원은 계속 명시적 빈 목록이며 판정기 파일이 생겼다는 이유로 FeatureConfiguration/Resource/Conditions를 구현 지원으로 등록하지 않았다.

## 최종 대조

- 통합 11종: KnownFindingsOnly·종료 코드 1, 신규 발견 0·기존 GUID 발견 6. 전체 무오류 통과로 표시하지 않는다.
- C# 44개/asmdef 7개 정적 구문·타입 분석 오류/경고 0. 기존 그래프 CLI fixture 26/26·기존 도구 fixture 40/40 성공이며 제품 NUnit 실행 수에 더하지 않는다.
- 기존 38개 소스 SHA256 일치·제품 지원 출처/그래프/정책 보존, 신규 C# 6개와 비 Scene meta 확인. 문서/설계·참조/Editor/테스트 격리·기존 정책 검사에 신규 오류 없음.
- Task 필수 13개 섹션·현재 Step 1~4 완료/Step 5~10 대기·공백/링크를 대조했다. 마지막 결과 기록 후 문서/규칙/설계 검사를 다시 확인한다.
- 새 테스트는 14개 일반 Test+18개 TestCase+64개 고정 TestCaseSource=96개 예정, 이전 544개와 합쳐 640개 예정이다. 실제 발견/실행/통과/실패/건너뜀은 미확인이다.
- 실제 순수 판정 동작의 C#/NUnit 실행은 Step 9 사용자 증거로 확인한다. 정적 분석/호스트 도구의 성공을 실제 게임·실행 허용·UI·NUnit 성공으로 확대하지 않는다.

# 후속 작업

다음은 Step 5 기능 전체와 개별 콘텐츠 항목의 차단 분리이다. 기능 결과를 항목 소유/추가 요구와 결합하고 독립 항목/상위 메뉴가 잘못 차단되지 않도록 한다. 조건 미달·재화 부족·구매 한도·아이템 소비/효과 실행은 제공 가능성 판정과 구분한다. 항목 경로 출력은 기능 평가의 토큰 사용량을 포함한 공유 한계를 적용한다.

Step 6은 검증 후보/적용/실행 허용·revision 발급/낡은 결과 거부·라이브 적용 거부·데이터 보존을 연결한다. Step 7 제작자 UI, Step 8 통합/결함 대응, Step 9 사용자 컴파일/NUnit/화면 확인은 대기이다.

이번 Step의 수동 작업은 없다. 지금 테스트 실행을 요청하지 않는다. 실제 Unity 컴파일·전체 EditMode·필요한 화면 확인은 Step 9에서 당시 코드 기준 예상 개수와 절차로 안내한다. 빌드·Scene 작업도 이번에는 필요하지 않다. 코드/정적 준비 완료와 실제 실행 성공을 구분한다.

# 관련 문서

- [실행 계획](20261127_02_Roadmap01Phase02Plan.md)
- [FeatureAvailability](../../../../02_Systems/FeatureAvailability.md)
- [FeatureConfiguration](../../../../03_Features/FeatureConfiguration.md)
- [GameConfiguration](../../../../02_Systems/GameConfiguration.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [System Task 템플릿](../../../../99_Templates/SYSTEM_TASK_TEMPLATE.md)

# 관련 작업 기록

- [Step 2 값 계약](20261127_04_Step02FeatureContracts.md)
- [Step 3 그래프](20261127_05_Step03DependencyGraph.md)

# 작성 완료 기준

전체 기능 상태·모든 원인/경로·요청값/입력 보존·독립 기대값·예산·정적 증거·미실행과 후속 책임을 구분해 Step 4 구현 완료 기준에 대응했다. 전체 Phase 2/사용자 실행을 완료 처리하지 않는다.
