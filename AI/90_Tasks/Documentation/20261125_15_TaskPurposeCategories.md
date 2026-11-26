# 작업 정보

## 작업명

Task 문서를 작업 의도와 범주로 재분류

## 작업 일자

20261125

## 작업 담당자

Codex

# 작업 목적

사용자 요청에 따라 날짜 중심 분류를 작업의 의도와 범주 중심 분류로 변경한다.

# 작업 대상

Tasks 문서 14개, Tasks 안내, 이동 문서의 참조 링크와 Task 템플릿 저장 기준.

# 작업 전 상태

완료 기록은 Records의 연도·월 폴더에, 실행 계획은 Plans의 로드맵·Phase 폴더에 저장되어 있었다.

# 조사 내용

각 기록의 작업 목적과 현재 실행 계획을 확인하여 프로젝트 정의, 기능 정의, 아키텍처, 개발 계획, 문서 관리의 다섯 범주로 분류했다.

# 작업 내용

- 프로젝트 정의 5개를 `ProjectDefinition`, 기능 정의 4개를 `FeatureDefinition`, 구조 정리 1개를 `Architecture`로 이동했다.
- 로드맵 작성 기록과 Phase 1 실행 계획을 `DevelopmentPlanning`의 해당 주제로 이동했다.
- README 작성·폴더 정리 기록을 `Documentation`으로 이동했다. 이번 재분류 기록도 같은 범주에 저장했다.
- 빈 Records·Plans 폴더를 제거하고 날짜는 기존 파일명에 유지했다.
- 문서 내부·외부 상대 링크, Tasks 범주 안내와 템플릿 저장 기준을 수정했다.
- 여러 범주에 걸친 문서는 주된 목적에 따라 한 곳에 저장하고 계획과 결과 기록은 같은 주제로 묶도록 했다.

# 영향 범위

Tasks 구조와 안내, Roadmap 01의 계획 참조, Templates 저장 경로 안내.

# 검증 내용

상대 Markdown 링크, 범주별 문서 배치, Tasks 루트 파일, 이전 폴더 제거, 날짜별 번호 중복, 활성 안내의 이전 경로 잔존과 공백 오류를 정적으로 검사한다. 이전 기록에 적힌 과거 구조는 작업 이력으로 유지한다.

# 검증 결과

상대 링크 291개, 다섯 범주 내 Task 15개 배치, Tasks 루트 README만 유지, 이전 폴더 제거, 당일 번호 중복 없음과 활성 저장 안내 갱신 검사를 통과했다. `git diff --check`도 통과했다. 게임 코드 변경은 없으며 Unity Unit Test는 실행하지 않았다.

# 후속 작업

새 Task는 주요 목적에 해당하는 범주에 저장한다. Phase 1 실행 계획의 작업 상태는 대기를 유지한다.

# 관련 문서

- [Tasks 안내](../README.md)
- [Phase 1 실행 계획](../DevelopmentPlanning/Roadmap01/Phase01/20261125_13_Roadmap01Phase01Plan.md)
- [일반 작업 기록 템플릿](../../99_Templates/GENERAL_TASK_TEMPLATE.md)

# 관련 작업 기록

- [이전 폴더 정리](20261125_14_TaskFolderOrganization.md)
