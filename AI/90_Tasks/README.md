# Task Documents

## 현재 작업

Roadmap01/02는 완료했다. Roadmap03 Phase1 실행 계획을 작성했으며 실제 18개 실행 단위는 모두 대기다. 다음은 **Step1**이다. 정책 결정/검증 코드·테스트/실제 저장·오프라인 구현은 아직 수행하지 않았다.

| 단계 | 계획·현재 기록 |
|---|---|
|Roadmap01 Phase1|[계획](DevelopmentPlanning/Roadmap01/Phase01/20261125_13_Roadmap01Phase01Plan.md)|
|Roadmap01 Phase2|[계획](DevelopmentPlanning/Roadmap01/Phase02/20261127_02_Roadmap01Phase02Plan.md)|
|Roadmap01 Phase3|[완료](DevelopmentPlanning/Roadmap01/Phase03/20261130_06_Phase03Completion.md)|
|Roadmap02 Phase1|[완료](DevelopmentPlanning/Roadmap02/Phase01/20261130_19_Phase01Completion.md)|
|Roadmap02 Phase2|[계획](DevelopmentPlanning/Roadmap02/Phase02/20261130_20_Roadmap02Phase02Plan.md) · [완료·인계](DevelopmentPlanning/Roadmap02/Phase02/Completion.md) · [연결 참조](DevelopmentPlanning/Roadmap02/Phase02/PresentationSetup.md) · [필수 근거](DevelopmentPlanning/Roadmap02/Phase02/Evidence.json)|
|Roadmap02 Phase3|[완료·인계](DevelopmentPlanning/Roadmap02/Phase03/Completion.md) · [실행 계획](DevelopmentPlanning/Roadmap02/Phase03/20261205_07_Roadmap02Phase03Plan.md) · [진행/검증 요약](DevelopmentPlanning/Roadmap02/Phase03/Evidence.json)|
|Roadmap03 Phase1|[실행 계획](DevelopmentPlanning/Roadmap03/Phase01/20261209_01_Roadmap03Phase01Plan.md) · 계획 작성 완료/실제 Step 대기|

## 기록·보관 원칙

- 실행 단위마다 새Task/감사스크립트/JSON보고서를 만들지 않는다. 기존 Phase 계획의 상태와해당단계 결과를 갱신한다.
- Git에는 **계획, Phase 완료·인계, 필요한 연결 참조, Phase당 Evidence.json 하나**를 기본으로 남긴다. 독립적인 큰 설계/문제에만 추가 문서를 만든다.
- 표준검사 원문·소스복사/전체파일지문·중간실패/입력덤프는 **.local/validation/** 에 기록하고 버전관리하지 않는다. 필요한 결론·실행수·기대실패/복원·제약·출처만 Evidence.json에 누적한다.
- 완료된 Phase의 세부 기록은 **.local/task-history/** 에 로컬 보관한다. public clone에서필요한결정·원본/버전·재현조건은위공개요약에남기며로컬보관파일을필수입력으로삼지않는다.
- 현재 staged에 있던 새 세부 기록은삭제하지않고위로이동했다. 과거HEAD에이미추적된다른로드맵역사는이번정리에서제거하지않는다.
- Unit Test/정적검사 코드는 재사용 가능한 Tools/Validation 또는 제품Tests에 유지한다. 일회성검사출력은그코드와구분한다.

## 저장 위치와 파일명

작업 의도에 따라 DevelopmentPlanning 등 기존 범주 아래에 둔다. 독립 계획/설계가 필요하면 YYYYMMDD_<당일번호>_주제.md를 사용하고 같은날 전체범주에서 번호를 중복하지 않는다. 일반작업/버그/기능/시스템 기록은 AI/99_Templates의 해당 구조를 따른다.

Phase 누적기록은 안정된 이름 Completion.md, PresentationSetup.md, Evidence.json을 사용할 수 있다. 단순 상태 변경에는 새 날짜 파일을 만들지 않는다. 같은정보를Memory/Tasks목록/단계별파일에 반복 복제하지 않는다.

## 확인 범위

실행하지않은테스트·빌드·기기결과를통과로기록하지않는다. 정적예정수와사용자실행수/발견·실패·건너뜀을구분한다. Scene/메타/빌드Scene목록·Unity/빌드/Test Runner 작업은 사용자 경계를 따른다. 기준이바뀌면필요한지문을다시확인하며과거의거대한덤프를영구증명으로삼지않는다.
