# 작업 정보

- 작업명: Staged 파일 유지 및 Roadmap 02 감사 바이트 보존
- 작업 일자: 20261130
- 작업 담당자: Codex
- 상태: 속성/안내·staging 정리 및 읽기 전용 체크아웃 변환 검증

# 문제 현상

검토 시 staged 87개는 필요한 소스/정책/테스트/Unity meta·검증 도구·정의/Task/실행 근거였으며 제외할 캐시/빌드/임시 산출물은 없었다. 그러나 core.autocrlf=true의 Git 체크아웃 변환 결과에서 감사 JSON 3개·사용자 보고·정의 문서의 바이트가 현재 원본과 달라졌다. SHA256을 연결한 완료/계획 감사가 새 체크아웃에서 실패할 수 있었다.

# 재현 조건

기존 `.gitattributes`에는 Roadmap 02 Task와 인수인계 정의 문서의 줄바꿈 보존 규칙이 없었다. 현재 원본과 `git cat-file --filters :<path>`의 출력 바이트를 비교하면 차이가 발생했다. 실제 checkout/reset이나 Scene/Unity 실행은 하지 않았다.

# 원인 조사

Step 18→19→Phase 2 계획 감사는 이전 JSON/사용자 원문/정의 문서의 SHA256을 검사한다. 원본은 LF·CRLF·혼합 줄바꿈과 일부 스크립트 BOM을 포함한다. 특히 GameConfiguration.md는 혼합 줄바꿈이므로 일괄 LF 고정으로 원래 지문을 보존할 수 없다. 모든 정의 9개의 현재 지문은 기록된 값과 일치했다.

# 원인

Git의 텍스트 정규화/체크아웃 줄바꿈 변환과 원본 바이트를 대상으로 한 감사 계약의 차이이다. 필요 파일 여부나 게임 코드 오류는 아니다. 일부 과거 감사 스크립트는 당시 후속 Step 대기 상태를 요구하므로 현재 CI로 일괄 실행할 수도 없다.

# 수정 내용

- 기존 staged 파일은 전부 유지한다. 원본 데이터/과거 감사/실행 보고를 다시 생성하거나 삭제하지 않는다.
- Roadmap 02의 md/json/txt/ps1은 `-text`로 원본 바이트/BOM/혼합 줄바꿈을 보존한다.
- GameConfiguration.md는 `-text`, 나머지 인수인계 정의 8개는 실제 원본과 같은 LF/CRLF를 파일별로 고정한다.
- 기존 입력 지문에 포함된 Numeric/Time/Identifier·PresentationDemo fixture도 원본과 같은 줄바꿈을 명시한다. fixture 내용은 바꾸지 않는다.
- 원본 보존 경로는 CR-at-EOL을 허용하되 실제 후행 공백/빈 줄·탭 앞 공백 검사는 유지한다. 속성 변경 뒤 Git index는 명시적 재정규화로 갱신한다.
- 현재 진입점 Invoke-Validation과 날짜별 이력용 Audit 스크립트의 용도를 검증 도구 안내에서 구분한다.
- 변경 전 staged 목록을 기준으로 필요한 원본만 다시 stage하고 새 정리 기록/감사도 함께 stage한다. 커밋은 하지 않는다.

# 영향 범위

`.gitattributes`, Tools/Validation/README.md·Tasks 안내, 본 기록/감사 ps1/json과 Git index이다. 기존 C#/정책/정의 문서·과거 감사/보고의 작업 파일 바이트는 변경하지 않는다. 줄바꿈 규칙을 반영한 index blob의 변경은 의도한 보존 작업이다. Phase 2 구현은 대기 상태를 유지한다.

# 검증 내용

[감사 스크립트](20261130_25_StagedCleanupAudit.ps1)로 Phase 1/2 계획의 기존 지문·감사 연결·staged 원본 목록 보존과, core.autocrlf=true/false/input에서 Git 필터 출력 바이트를 확인한다. 임시 소스 checkout/삭제 없이 메모리에서 SHA256을 계산한다. Scene 경로는 대상에 포함하지 않는다. 문서 정적 검사 3종·staged diff 공백 검사와 최종 unstaged 없음도 확인한다.

# 검증 결과

실제 결과/검증 수/허용한 안내 변경은 [감사 JSON](20261130_25_StagedCleanupAudit.json)에 기록한다. Git 속성 변경에 대한 검사이며 새로운 Unity 컴파일/Test Runner/빌드 성공으로 확대하지 않는다. 기존 1,198개 성공과 GUID 6건은 원래 범위를 유지한다.

# 후속 작업

추가 수동 작업 없음. 사용자가 staged 결과를 검토해 커밋할 수 있다. 다음 개발 작업은 기존 Phase 2 계획 Step 1이며 과거 Step 감사 일괄 재실행은 요청하지 않는다.

# 관련 문서

- [검증 도구 안내](../../../../Tools/Validation/README.md)
- [Git 속성](../../../../.gitattributes)
- [AI 작업 원칙](../../../01_Rules/AI_RULE.md) · [검증 규칙](../../../01_Rules/VERIFICATION_RULE.md)

# 관련 작업 기록

- [Phase 1 인수인계](../../DevelopmentPlanning/Roadmap02/Phase01/20261130_19_Phase01Completion.md)
- [Phase 2 실행 계획](../../DevelopmentPlanning/Roadmap02/Phase02/20261130_20_Roadmap02Phase02Plan.md)

# 작성 완료 기준

필요 파일/이력을 보존하고 감사 지문과 체크아웃 바이트를 대조했다. 실제 작업/CI와 이력용 감사의 범위, staging과 커밋의 차이를 구분한다.
