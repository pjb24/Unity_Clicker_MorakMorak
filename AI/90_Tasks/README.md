# Task Documents

## 현재 작업

Roadmap01/02는 완료했다. Roadmap03 Phase1은 2026-12-10 상위 Step1(1-1~1-4)의 조사·검증 재사용/영향 파일 종합을 완료했다. 60개 실행 단위 중 60개 완료·0개 대기이며 **상위 Step1~12와 Phase1을 완료**했다. 상위 Step7의 저장·오프라인 정책 검사와 통합 검증을 완료했다. 상위 Step8의 등록·정적 집계·격리 검증 및 통합 회귀를 완료했다. Step9-1~9-3의 저장 프로필 reader와 개별·내부 검증을 완료했다. Step9-4~9-5의 오프라인 프로필 reader, EditMode suite 등록, 내부 제약 검증을 완료했다. Step9-6의 정책 및 기능 그래프 교차 검증을 완료했다. Step9-7의 통합 정적 검증과 인계를 마쳐 상위 Step9를 완료했다. Step10-1의 정적 근거 대조를 완료했다. Step10-2에서 사용자 Unity 컴파일 성공과 EditMode 2,490건 성공 보고를 확보했다. Step10-3에서 정적 기준선과 사용자 보고를 대조해 상위 Step10을 완료했다. Step11-1의 확정 정책과 프로필 대조를 완료했다. Step11-2의 코드 경계와 검증 근거 대조를 완료했다. Step11-3의 후속 구현·실증 인계를 정리해 상위 Step11을 완료했다. Step12에서 Phase1 완료 근거를 기록하고 Phase2에 인계했다. Phase2 [실행 계획](DevelopmentPlanning/Roadmap03/Phase02/20261213_01_Roadmap03Phase02Plan.md) 작성이 완료됐으며 구현은 대기 중이다. Step6은 6-1~6-7로 세분화했고 6-1~6-7과 상위 Step6을 완료했다. Step3은3-1~3-6으로 나눴으며 모두 완료했다. Step4는4-1~4-6으로 세분화했다. Step4-1 초기 명시 On 사용자 선택·대상/실가용성·차단/보존 설계 완료,4-2 과거 구간 출처·판정 설계 완료, 4-3 초기 1배와 적용 위치 설계 완료, 4-4 초기 24시간 상한 설계 완료, 4-5 공유 주기·정확 나머지·분할 설계 완료, 4-6 기간제 효과·만료 및 상위 Step4 종합 설계 완료다. Step5는 5-1~5-6으로 세분화했고 5-1~5-6의 UTC·수명 전이, 영속 정산 확정·보상 노출 및 복구 설계를 완료했다. 현재 제품의 Offline/LocalSave 미지원과 누락 기본 Off는 유지한다. Step2 전체(2-1~2-6)의 소유/출처·상태/공유 주기/누적 사실·시간/관측/수명 논리 필드 및 전체 캡처/복원 후보 검증·호환/명시 이전·확장/실패 보존 설계를 완료했으며 첫 저장 정책 suite를 등록했으며 후속 검증과 실제 기능 구현은 대기다.

| 단계 | 계획·현재 기록 |
|---|---|
|Roadmap01 Phase1|[계획](DevelopmentPlanning/Roadmap01/Phase01/20261125_13_Roadmap01Phase01Plan.md)|
|Roadmap01 Phase2|[계획](DevelopmentPlanning/Roadmap01/Phase02/20261127_02_Roadmap01Phase02Plan.md)|
|Roadmap01 Phase3|[완료](DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md)|
|Roadmap02 Phase1|[완료](DevelopmentPlanning/Roadmap02/Phase01/20261130_19_Phase01Completion.md)|
|Roadmap02 Phase2|[계획](DevelopmentPlanning/Roadmap02/Phase02/20261130_20_Roadmap02Phase02Plan.md) · [완료·인계](DevelopmentPlanning/Roadmap02/Phase02/Completion.md) · [연결 참조](DevelopmentPlanning/Roadmap02/Phase02/PresentationSetup.md) · [필수 근거](DevelopmentPlanning/Roadmap02/Phase02/Evidence.json)|
|Roadmap02 Phase3|[완료·인계](DevelopmentPlanning/Roadmap02/Phase03/Completion.md) · [실행 계획](DevelopmentPlanning/Roadmap02/Phase03/20261205_07_Roadmap02Phase03Plan.md) · [진행/검증 요약](DevelopmentPlanning/Roadmap02/Phase03/Evidence.json)|
|Roadmap03 Phase1|[실행 계획](DevelopmentPlanning/Roadmap03/Phase01/20261209_01_Roadmap03Phase01Plan.md) · 완료 (2026-12-13) · [완료와 인계](DevelopmentPlanning/Roadmap03/Phase01/Completion.md) · [누적 근거](DevelopmentPlanning/Roadmap03/Phase01/Evidence.json)|
|Roadmap03 Phase2|[실행 계획](DevelopmentPlanning/Roadmap03/Phase02/20261213_01_Roadmap03Phase02Plan.md) · 계획 작성 완료 · 구현 대기|

## 기록·보관 원칙

- 실행 단위마다 새Task/감사스크립트/JSON보고서를 만들지 않는다. 기존 Phase 계획의 상태와해당단계 결과를 갱신한다.
- Git에는 **계획, Phase 완료·인계, 필요한 연결 참조, Phase당 Evidence.json 하나**를 기본으로 남긴다. 독립적인 큰 설계/문제에만 추가 문서를 만든다.
- 검증 결론·실행 수·기대 실패와 복구 결과·제약·출처는 Evidence.json에 누적한다. 재생성 가능한 검사 출력·사본·덤프는 작업 중 임시로 사용할 수 있다.
- 완료 판정과 후속 작업에 필요한 결정·입력 버전·재현 조건은 Git에서 찾을 수 있는 계획·완료 문서·Evidence.json에 남긴다.
- Unit Test/정적검사 코드는 재사용 가능한 Tools/Validation 또는 제품Tests에 유지한다. 일회성검사출력은그코드와구분한다.

## 저장 위치와 파일명

작업 의도에 따라 DevelopmentPlanning 등 기존 범주 아래에 둔다. 독립 계획/설계가 필요하면 YYYYMMDD_<당일번호>_주제.md를 사용하고 같은날 전체범주에서 번호를 중복하지 않는다. 일반작업/버그/기능/시스템 기록은 AI/99_Templates의 해당 구조를 따른다.

Phase 누적기록은 안정된 이름 Completion.md, PresentationSetup.md, Evidence.json을 사용할 수 있다. 단순 상태 변경에는 새 날짜 파일을 만들지 않는다. 같은정보를Memory/Tasks목록/단계별파일에 반복 복제하지 않는다.

## 확인 범위

실행하지않은테스트·빌드·기기결과를통과로기록하지않는다. 정적예정수와사용자실행수/발견·실패·건너뜀을구분한다. Scene/메타/빌드Scene목록·Unity/빌드/Test Runner 작업은 사용자 경계를 따른다. 기준이바뀌면필요한지문을다시확인하며과거의거대한덤프를영구증명으로삼지않는다.
