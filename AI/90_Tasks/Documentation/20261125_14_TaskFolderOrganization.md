# 작업 정보

## 작업명

Tasks 하위 폴더 정리

## 작업 일자

20261125

## 작업 담당자

Codex

# 작업 목적

작업 문서가 늘어날 때 실행 계획과 완료 기록을 찾아볼 수 있도록 하위 폴더로 분류한다.

# 작업 대상

Tasks 문서 13개, Tasks 안내, 이동 문서를 참조하는 링크와 Task 템플릿의 저장 경로.

# 작업 전 상태

Tasks 루트에 완료 기록 12개와 실행 계획 1개가 함께 있었다.

# 조사 내용

Tasks 안내와 일반 작업 템플릿, 기존 파일 목록과 문서 간 상대 링크를 확인했다. 기존 파일명은 날짜와 당일 번호를 사용한다.

# 작업 내용

- 완료 기록 12개를 `Records/2026/11/`로 이동했다.
- Phase 1 실행 계획을 `Plans/Roadmap01/Phase01/`로 이동했다.
- 이동 문서 내부와 외부 문서의 상대 링크를 새 위치로 수정했다.
- Tasks 안내에 폴더 생성·계획 보존·전체 폴더에 걸친 당일 번호 관리 기준을 추가했다.
- Templates 안내와 Task 템플릿 4개의 완료 기록 저장 경로를 갱신했다.

# 영향 범위

Tasks 문서 위치와 안내, Roadmap 01의 계획 링크, Templates의 저장 위치 안내.

# 검증 내용

로컬 Markdown 링크, Tasks 루트 파일 수, 기록·계획 문서 수, 파일명 날짜와 기록 폴더의 일치, 날짜별 번호 중복, 이동 후 이전 경로 잔존 여부와 공백 오류를 정적으로 검사한다.

# 검증 결과

AI 문서와 루트 README의 상대 링크 283개 검사, Tasks 루트 README만 유지, 완료 기록 13개·실행 계획 1개 확인, 날짜별 폴더 일치·작업 번호 중복·이전 저장 경로 잔존 검사를 통과했다. `git diff --check`도 통과했다. 문서 정리 작업으로 게임 코드 변경과 Unity Unit Test 실행은 없다.

# 후속 작업

새 Task 문서는 Tasks 안내의 하위 폴더 기준에 따라 저장한다. Phase 1 실행 계획은 Step 1부터 대기 상태를 유지한다.

# 관련 문서

- [Tasks 안내](../README.md)
- [Phase 1 실행 계획](../DevelopmentPlanning/Roadmap01/Phase01/20261125_13_Roadmap01Phase01Plan.md)
- [일반 작업 기록 템플릿](../../99_Templates/GENERAL_TASK_TEMPLATE.md)

# 관련 작업 기록

- [로드맵 작성](../DevelopmentPlanning/Roadmaps/20261125_11_ImplementationRoadmaps.md)
