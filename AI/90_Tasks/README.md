# Task Documents

## 현재 작업

Roadmap01~03과 Roadmap04 Phase 1을 완료했다. 다음 작업은 Roadmap04 Phase 2의 강화와 구매 한도 구현이다. [Phase 1 완료와 인계](DevelopmentPlanning/20261228_02_Roadmap04Phase01Plan.md#step-11-완료-판정과-구현-인계) · [Roadmap04](../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_04.md)

| 단계 | 계획·현재 기록 |
|---|---|
|Roadmap01 Phase1|[계획](DevelopmentPlanning/Roadmap01/Phase01/20261125_13_Roadmap01Phase01Plan.md)|
|Roadmap01 Phase2|[계획](DevelopmentPlanning/Roadmap01/Phase02/20261127_02_Roadmap01Phase02Plan.md)|
|Roadmap01 Phase3|[완료](DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md)|
|Roadmap02 Phase1|[완료](DevelopmentPlanning/Roadmap02/Phase01/20261130_19_Phase01Completion.md)|
|Roadmap02 Phase2|[계획](DevelopmentPlanning/Roadmap02/Phase02/20261130_20_Roadmap02Phase02Plan.md) · [완료·인계](DevelopmentPlanning/Roadmap02/Phase02/Completion.md) · [연결 참조](DevelopmentPlanning/Roadmap02/Phase02/PresentationSetup.md) · [필수 근거](DevelopmentPlanning/Roadmap02/Phase02/Evidence.json)|
|Roadmap02 Phase3|[완료·인계](DevelopmentPlanning/Roadmap02/Phase03/Completion.md) · [실행 계획](DevelopmentPlanning/Roadmap02/Phase03/20261205_07_Roadmap02Phase03Plan.md) · [진행/검증 요약](DevelopmentPlanning/Roadmap02/Phase03/Evidence.json)|
|Roadmap03 Phase1|[실행 계획](DevelopmentPlanning/Roadmap03/Phase01/20261209_01_Roadmap03Phase01Plan.md) · 완료 (2026-12-13) · [완료와 인계](DevelopmentPlanning/Roadmap03/Phase01/Completion.md) · [누적 근거](DevelopmentPlanning/Roadmap03/Phase01/Evidence.json)|
|Roadmap03 Phase2|[실행 계획](DevelopmentPlanning/Roadmap03/Phase02/20261213_01_Roadmap03Phase02Plan.md) · 완료 (2026-12-20) · [완료와 인계](DevelopmentPlanning/Roadmap03/Phase02/Completion.md)|
|Roadmap03 Phase3|[실행 계획](DevelopmentPlanning/Roadmap03/Phase03/20261220_01_Roadmap03Phase03Plan.md) · 완료 (2026-12-28) · [완료와 인계](DevelopmentPlanning/Roadmap03/Phase03/Completion.md) · [누적 근거](DevelopmentPlanning/Roadmap03/Phase03/Evidence.json)|
|Roadmap04 Phase1|완료 · [강화와 구매 정책 실행 계획](DevelopmentPlanning/20261228_02_Roadmap04Phase01Plan.md) · [완료와 구현 인계](DevelopmentPlanning/20261228_02_Roadmap04Phase01Plan.md#step-11-완료-판정과-구현-인계)|
|Roadmap04 Phase2|대기 · [강화와 구매 한도 구현 실행 계획](DevelopmentPlanning/20261229_01_Roadmap04Phase02Plan.md)|
|Roadmap09|Roadmap08 완료 후 착수 · [로드맵](../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_09.md) · [Step별 실행 계획](DevelopmentPlanning/20261228_01_Roadmap09RecoveryPlan.md)|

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
