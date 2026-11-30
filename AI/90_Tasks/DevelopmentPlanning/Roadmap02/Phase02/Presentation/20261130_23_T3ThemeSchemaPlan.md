# 작업 정보

- 작업명: Roadmap 02 Phase 2 T3 확장 schema/역할·타입 설계 및 구현 계획
- 작업 일자: 20261130
- 작업 담당자: Codex 계약/구현/테스트·정적 검사, 사용자 필요한 제작자 GUI/실제 타입 연결 결과
- 유형/상태: 별도 실행 Task 계획 작성 완료. 설계 T3-D1~D3/주 Step 12, 구현 T3-I1~I3/주 Step 13 모두 대기.

# 작업 목적

v1 원형을 보존하면서 새 장식 UI/Object·효과·구매 표현을 명시적인 v2 계약으로 확장하고 T4가 임의 필드/타입/수명을 추가하지 않게 한다.

# 작업 대상

Theme/카탈로그/manifest 버전·parser/validator·제작자 문서/저장/공급·역할/타입/효과 예산 및 자원 포트. 역할/교체 단위 원본은 GamePresentation이다.

# 작업 전 상태

현재 reader는 v1이며 v2 지원이 없다. T1/T2와 공통 수명/실데이터 경계를 먼저 준비한다. 단순 reader 허용만으로 전체 확장 완료하지 않는다.

# 조사 내용

[GamePresentation](../../../../../02_Systems/GamePresentation.md)은 tap-surface/automation-row의 ui-template(VisualTreeAsset/StyleSheet), scene-decoration의 object-prefab, tap-success-effect/purchase-success-effect의 effect-prefab 및 선택 purchase-icon/purchase-sound를 예정 역할로 정의했다. 이것은 현재 v1 지원이나 임의 스크립트 실행 권한이 아니다.

# 작업 내용

| 세부 작업 | 실제 산출물 | 상태 |
|---|---|---|
| T3-D1 | v2 필드/필수·선택/역할·타입/참조/호환 계약 | 대기 |
| T3-D2 | 컴포넌트/주입 포트 허용 목록·효과 입출력/유한 수명/동시 개수·문서/노드/자원 예산 | 대기 |
| T3-D3 | 버전별 정상/오류/미래 버전·원형 저장/명시 내보내기 fixture와 진단 기대값 | 대기 |
| T3-I1 | 버전별 reader/validator·카탈로그/manifest·자원 포트 구현 | 대기 |
| T3-I2 | 제작자 UI/검증/저장/재열기·명시 v2 작성/내보내기·공급 구현 | 대기 |
| T3-I3 | v1 회귀/v2 오류·호환/수명 NUnit·host 도구·사용자 GUI 근거 | 대기 |

설계: 타입/키/소유 테마·의존·선언 누락 오류와 미선언 장식의 공통 최소 표현을 구분한다. 허용된 표현 컴포넌트/주입 포트만 사용하며 독자 명령/Scene 검색/게임 타이머·추가 구매 콜백을 막는 구조/검사 범위를 명시한다. 새 카탈로그/manifest 영향 버전과 한계 수치를 확정한 후 구현한다. 엄격 검사를 보안 샌드박스라고 주장하지 않는다.

구현: v1 읽기/그대로 v1 저장·v2 명시 작성/내보내기·미지원/미래 버전 원본/Current 보존을 구현한다. v2 읽기 성공만을 위해 v1 parser를 느슨하게 만들거나 기존 테마를 무음 승격하지 않는다. T4의 교체 후보/소유 포트와 타입 공급을 함께 연결한다.

# 영향 범위

실행 시 GamePresentation/역할/schema 정의·Contracts/Core/Infrastructure/Presentation/Editor·manifest/카탈로그와 검증 도구/Tests를 갱신한다. 설계/fixture와 구현/실행 성공의 범위를 분리한다. 현재 제품 파일은 변경하지 않는다.

# 검증 내용

정적/host: 버전별 필드/키/참조·역할/타입·선언 누락/중복·컴포넌트 허용/의존·한계 직전/일치/초과·JSON/Unicode/깊이/노드·호환/원본 보존·검사 오류/종료 코드 fixture를 검증한다. 실제 UnityEngine 타입 metadata와 UI template 참조는 비 Scene 범위에서 AI가 대조한다.

NUnit: v1 기존 회귀·v1 원형 roundtrip·v2 정상/필수·미지원 미래 버전/혼합 불일치·잘못된 역할/종류/타입/lease·선언 누락/예산·명시 내보내기/취소·편집/저장 경합·실패 Current/파일 보존을 검증한다. 기대값은 설계 fixture에서 가져온다. 실제 Unity 제작자 편집/저장/재열기는 사용자 결과를 받는다.

# 검증 결과

현재 계획 작성만 완료했다. Step 12 설계 완료는 v2 구현 완료가 아니며, Step 13 코드/테스트·도구·제작자 GUI 근거까지 있어야 T3 전체를 완료한다.

# 후속 작업

T3 타입/reader/공급 준비 후 T4 교체/효과 구현. 현재 Scene/빌드·사용자 실행은 필요 없다.

# 관련 문서

- [주 실행 계획](../20261130_20_Roadmap02Phase02Plan.md) · [T4](20261130_24_T4PresentationReplacementPlan.md)
- [GamePresentation](../../../../../02_Systems/GamePresentation.md) · [GameConfiguration](../../../../../02_Systems/GameConfiguration.md) · [검증 규칙](../../../../../01_Rules/VERIFICATION_RULE.md)

# 관련 작업 기록

- [Phase 1 표현 확장 결정](../../Phase01/20261130_14_Step05InputPresentation.md) · [최종 인수인계](../../Phase01/20261130_19_Phase01Completion.md)

# 작성 완료 기준

설계 선행·타입/버전/상한·v1 보존/명시 내보내기·구현/테스트와 T4 의존을 구분하고 모든 실행 작업을 대기로 유지한다.
