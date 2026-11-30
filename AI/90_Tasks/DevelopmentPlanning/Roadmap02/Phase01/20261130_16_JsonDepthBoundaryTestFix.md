# JSON 깊이 경계 EditMode 테스트 수정

# 작업 정보

- 작업명: Roadmap 02 Phase 1 JSON 깊이 경계 테스트 수정
- 작업 일자: 20261130
- 작업 담당자: Codex
- 상태: 테스트 코드 수정·정적 검증 및 사용자 컴파일/전체 EditMode 재실행 확인 완료

# 문제 현상

사용자가 EditMode 테스트 1개 실패를 보고했다. `JsonCharacterAndDepthBounds_RejectBeforeSemanticValidation`에서 `System.NullReferenceException`이 발생했고 보고 위치는 `PrototypePolicyCodecTests.cs:47`이다. 전체 발견·실행·성공·건너뜀 수와 XML은 제공되지 않았다.

# 재현 조건

기존 테스트가 빈 객체를 `MaximumDepth`(8)회 감싼 JSON을 파싱한 뒤 실패를 예상하여 `Error.Code`를 읽는다. AI는 Unity Test Runner를 실행하지 않았으며 재현 근거는 사용자 보고와 해당 코드의 정적 대조이다.

# 원인 조사

[StrictJson](../../../../../Assets/MorakMorak/Runtime/Infrastructure/StrictJson.cs)은 `Value(0)`으로 시작하고 자식에서 깊이를 1 증가시키며, 기본 모드는 `depth > maximumDepth`일 때 거부한다. [정책 코덱](../../../../../Assets/MorakMorak/Runtime/Infrastructure/PrototypePolicyJsonCodec.cs)은 이 기본 모드를 사용한다. 기존 입력의 가장 깊은 값은 깊이 8이므로 허용된다.

# 원인

테스트가 허용 경계 입력을 초과 입력으로 잘못 취급했다. 정상 파싱 결과의 `Error`는 null이므로 `Error.Code` 접근에서 예외가 발생한다.

# 수정 내용

[테스트](../../../../../Assets/MorakMorak/Tests/EditMode/PrototypePolicyCodecTests.cs)의 동일한 테스트 메서드를 수정했다.

- 최대 문자 수와 정확히 같은 정상 JSON은 허용하고 한 문자 초과는 거부하는지 확인한다.
- 빈 객체·빈 배열·숫자 말단 각각 깊이 8에서 파싱 성공, 한 번 더 감싼 깊이 9에서 예산 오류를 확인한다.
- 오류 코드를 읽기 전에 실패 여부를 단언하고 실패 결과에 값이 없는지도 확인한다.

# 영향 범위

테스트 한 메서드와 작업 기록/현재 상태 링크만 변경했다. 공용 파서·런타임 정책·가격 데이터는 변경하지 않았다. 기존 Step 6 감사 자료는 과거 증거로 보존한다. 새 테스트 속성을 추가하지 않아 예정 사례 수는 유지된다.

# 검증 내용

- `powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-CSharpAnalysis.ps1`: Roslyn 구문·타입 바인딩만 수행, Emit·컴파일러 실행 없음.
- `powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-Phase02Contracts.ps1`: 정적 테스트 목록 대조.
- 문서 정적 검사와 `git diff --check`.

# 검증 결과

C# 정적 분석 종료 0, 오류 0·경고 0. 테스트 목록 대조 종료 0, Roadmap 02 신규 예정 109개·전체 예정 1,198개 유지. 이는 NUnit 실행 결과가 아니다. 문서 검사 결과와 변경 파일 지문은 [정적 검증 요약](20261130_16_JsonDepthBoundaryStaticValidation.json)에 기록한다.

# 후속 작업

수정 후 [사용자 실행 보고](20261130_16_UserExecutionReport.txt)로 Unity Script Compilation 성공과 EditMode 1,198개 시도/성공, 양쪽 예상 밖 Error/Warning 없음을 확인했다. 정적 예정 1,198개와 일치하므로 본 버그 수정 검증은 완료한다. 별도 발견/건너뜀 수·XML·실행 Unity 버전은 미제공이며 프로젝트 선언 버전 6000.3.5f2와 구분한다.

같은 소스의 컴파일/전체 EditMode를 다시 요청하지 않는다. AI는 Unity 실행·빌드·Test Runner·Scene 작업을 하지 않았다. Step 7 통합 대조에서 필수 결함 실험 여부를 정해야 하므로 Step 8 전체와 Phase 1은 아직 완료하지 않는다.

# 관련 문서

- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [Phase 1 실행 계획](20261130_07_Roadmap02Phase01Plan.md)

# 관련 작업 기록

- [Step 6 정책/검증 코드 준비](20261130_15_Step06PolicyValidation.md)

# 작성 완료 기준

보고된 예외와 입력 경계의 관계, 수정 범위, 정적 검증과 사용자 실제 실행 증거를 구분했다. 사용자 실행 성공의 범위를 컴파일/전체 EditMode로 한정한다.
