# 작업 정보

- 작업명: Roadmap 02 Phase 2 T3 확장 schema/역할·타입 설계 및 구현 계획
- 작업 일자: 20261130
- 작업 담당자: Codex 계약/구현/테스트·정적 검사, 사용자 필요한 제작자 GUI/실제 타입 연결 결과
- 유형/상태: **T3 완료.** 설계 T3-D1~D3/주 Step12 및 구현 T3-I1~I3/주 Step13을 완료했다. [확정 계약/fixture·검증](../Completion.md)과 [구현/사용자 완료 근거](../Completion.md)를 따른다. 실제 장식/효과 어댑터는 후속 T4 범위다.

# 작업 목적

v1 원형을 보존하면서 새 장식 UI/Object·효과·구매 표현을 명시적인 v2 계약으로 확장하고 T4가 임의 필드/타입/수명을 추가하지 않게 한다.

# 작업 대상

Theme/카탈로그/manifest 버전·parser/validator·제작자 문서/저장/공급·역할/타입/효과 예산 및 자원 포트. 역할/교체 단위 원본은 GamePresentation이다.

# 작업 전 상태

계획 작성 당시 reader는 v1이며 v2 지원이 없었다. T1/T2와 공통 수명/실데이터 경계를 먼저 준비하고, 단순 reader 허용만으로 전체 확장을 완료하지 않도록 계획했다. 현재 결과는 아래 검증 결과를 따른다.

# 조사 내용

[GamePresentation](../../../../../02_Systems/GamePresentation.md)은 tap-surface/automation-row의 ui-template(VisualTreeAsset/StyleSheet), scene-decoration의 object-prefab, tap-success-effect/purchase-success-effect의 effect-prefab 및 선택 purchase-icon/purchase-sound를 예정 역할로 정의했다. 이것은 현재 v1 지원이나 임의 스크립트 실행 권한이 아니다.

# 작업 내용

| 세부 작업 | 실제 산출물 | 상태 |
|---|---|---|
| T3-D1 | v2 필드/필수·선택/역할·타입/참조/호환 계약 | 설계 완료 |
| T3-D2 | 컴포넌트/주입 포트 허용 목록·효과 입출력/유한 수명/동시 개수·문서/노드/자원 예산 | 설계 완료 |
| T3-D3 | 버전별 정상/오류/미래 버전·원형 저장/명시 내보내기 fixture와 진단 기대값 | 완료 — 설계/host 대조 및 Step13 실제 회귀 성공 |
| T3-I1 | 버전별 reader/validator·카탈로그/manifest·자원 포트 구현 | 완료 |
| T3-I2 | 제작자 UI/검증/저장/재열기·명시 v2 작성/내보내기·공급 구현 | 완료 — 사용자 정상 확인 |
| T3-I3 | v1 회귀/v2 오류·호환/수명 NUnit·host 도구·사용자 GUI 근거 | 완료 — 사용자 컴파일/1650개 성공 및 GUI/공급 정상 확인 |

설계: 타입/키/소유 테마·의존·선언 누락 오류와 미선언 장식의 공통 최소 표현을 구분한다. 허용된 표현 컴포넌트/주입 포트만 사용하며 독자 명령/Scene 검색/게임 타이머·추가 구매 콜백을 막는 구조/검사 범위를 명시한다. 새 카탈로그/manifest 영향 버전과 한계 수치를 확정한 후 구현한다. 엄격 검사를 보안 샌드박스라고 주장하지 않는다.

구현: v1 읽기/그대로 v1 저장·v2 명시 작성/내보내기·미지원/미래 버전 원본/Current 보존을 구현한다. v2 읽기 성공만을 위해 v1 parser를 느슨하게 만들거나 기존 테마를 무음 승격하지 않는다. T4의 교체 후보/소유 포트와 타입 공급을 함께 연결한다.

# 영향 범위

Step12에서는 설계/fixture를 확정했고 Step13에서 GamePresentation/역할/schema·Contracts/Core/Application/Infrastructure/Presentation/Bootstrap/Editor·manifest/카탈로그·Tests를 확장했다. 구체적인 변경/보존 범위는 Step13 수행 기록을 따른다. 이번 사용자 완료 대조는 문서/검증 상태만 갱신하며 제품 코드/에셋/Scene은 변경하지 않는다.

# 검증 내용

정적/host: 버전별 필드/키/참조·역할/타입·선언 누락/중복·컴포넌트 허용/의존·한계 직전/일치/초과·JSON/Unicode/깊이/노드·호환/원본 보존·검사 오류/종료 코드 fixture를 검증한다. 실제 UnityEngine 타입 metadata와 UI template 참조는 비 Scene 범위에서 AI가 대조한다.

NUnit: v1 기존 회귀·v1 원형 roundtrip·v2 정상/필수·미지원 미래 버전/혼합 불일치·잘못된 역할/종류/타입/lease·선언 누락/예산·명시 내보내기/취소·편집/저장 경합·실패 Current/파일 보존을 검증한다. 기대값은 설계 fixture에서 가져온다. 실제 Unity 제작자 편집/저장/재열기는 사용자 결과를 받는다.

# 검증 결과

Step12 설계/fixture와86건 host 대조·타입 metadata17개·검사기 정상/결함4건을 완료했다. 이후 Step13에서 실제 reader/validator·원형 저장/명시 내보내기·typed 공급을 구현하고 정적으로 검증했다. 20261203 사용자 컴파일 성공·EditMode1650개 시도/성공·예상 밖 Error/Warning 없음과 제작자 GUI/카탈로그/package2/실제 Warm·Cool·Off 정상 확인으로 T3 완료 조건을 충족했다. [사용자 검증 기록](../Evidence.json)을 따른다.

# 후속 작업

다음 작업은 T4 교체 호스트/효과 구현이며 아직 착수하지 않았다. 이번 완료 처리의 추가 필수 수동 작업은 없다.

# 관련 문서

- [주 실행 계획](../20261130_20_Roadmap02Phase02Plan.md) · [T4](20261130_24_T4PresentationReplacementPlan.md)
- [GamePresentation](../../../../../02_Systems/GamePresentation.md) · [GameConfiguration](../../../../../02_Systems/GameConfiguration.md) · [검증 규칙](../../../../../01_Rules/VERIFICATION_RULE.md)

# 관련 작업 기록

- [Phase 1 표현 확장 결정](../../Phase01/20261130_14_Step05InputPresentation.md) · [최종 인수인계](../../Phase01/20261130_19_Phase01Completion.md)

# 작성 완료 기준

설계 선행·타입/버전/상한·v1 보존/명시 내보내기·구현/테스트·사용자 실행 근거를 대조하여 T3를 완료했다. T4와 Phase2 전체 완료는 구분한다.
