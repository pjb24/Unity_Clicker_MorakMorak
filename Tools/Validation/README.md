# 정적 검증 도구

이 폴더의 도구는 Windows PowerShell 5.1과 내장 .NET으로 실행한다. Unity Editor·컴파일러·빌드·Test Runner를 실행하지 않는다. Scene 내용·Scene 메타데이터·Scene 템플릿·빌드 Scene 목록은 읽거나 수정하지 않는다.

## 통합 실행

프로젝트 루트에서 실행한다. Bypass는 자식 PowerShell 프로세스에만 적용하며 시스템 실행 정책을 변경하지 않는다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1
```

결과를 파일로 남기려면 워크스페이스 안의 출력 경로를 지정한다. 기본 실행은 결과 JSON만 표준 출력으로 보낸다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath .utmp/validation-result.json
```

종료 코드 0은 실행한 검사 범위의 성공, 1은 발견 사항 또는 도구 실패이다. `KnownFindingsOnly`도 종료 코드 1이며 전체 통과가 아니다. 알려진 문제를 이유로 검사를 생략하지 않는다. 기존 결과와 현재 발견을 구분하고, 등록된 발견이 사라지면 검토 후 등록을 갱신한다.

## 검사 구성

| 검사 | 범위 |
|---|---|
| Test-StaticProject.ps1 | 필수 문서·Feature 필수 섹션·전체 inline 상대 링크·필수 JSON·실제 제품 asmdef/asmref·C# 소스 규칙 |
| Test-ProjectBaseline.ps1 | manifest/lock·비 Scene meta/GUID·직렬화 에셋 참조·입력 액션 |
| Test-RuleDocuments.ps1 | 실제 Rules·Memory의 필수 섹션·링크·미완성 안내문 |
| Test-Architecture.ps1 | 설계 System/어셈블리 그래프·순환·참조 방향·Feature 소유 |
| Test-NumericPolicy.ps1 | 정확 수치·저장 숫자·표시의 고정 입력 호스트 참조 모델 |
| Test-TimePolicy.ps1 | 시간 경계·수명·원장 보존의 고정 입력 호스트 참조 모델 |
| Test-IdentifierPolicy.ps1 | 4자리 ID·분류·참조·게임별 저장 키·호환 계획의 호스트 참조 모델 |
| Test-CSharpAnalysis.ps1 | 설치된 분석 라이브러리와 참조 DLL 메타데이터로 실제 C# 구문·타입/참조 진단; DLL 생성·컴파일러 실행·NUnit 실행 없음 |
| Test-ValidationTools.ps1 | 임시 정상/오류 프로젝트 fixture를 이용한 검사기 자체 테스트 |

개별 실행은 위 파일을 `-File Tools/Validation/<파일명>`으로 지정한다. 자체 테스트만 실행할 수 있다.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-ValidationTools.ps1
```

## 판정과 범위

[검사 정책](ValidationPolicy.json)은 검사할 파일·필수 섹션·소스 규칙을 관리한다. Feature 템플릿의 마지막 작성 안내 섹션은 제품 동작 섹션이 아니므로 제외한다. 실제 Rules·System 섹션 검사는 기존 전용 도구가 수행한다. [기존 발견 목록](KnownFindings.json)은 정확한 상대 경로·GUID·후속 책임을 기록하며 오류를 무시하는 허용 목록이 아니다.

제품 C#·실제 asmdef·콘텐츠 정의가 아직 없으면 미존재/미구현을 명시한다. 설계 그래프와 정책 fixture 통과를 제품 구현·콘텐츠 검증 완료로 확대하지 않는다. 외부/패키지 소스는 변경하거나 정적 소스 규칙을 강제하지 않는다. 제품 소스 범위는 `Assets/MorakMorak`이며 실제 asmdef는 설계 참조와 일치해야 한다. 새 패키지 어셈블리 참조는 설계 결정을 먼저 갱신한다.

소스 검사는 주석/문자열을 가리는 제한된 어휘 검사이다. `?.`, 직접 시각 접근, 순수 영역의 플랫폼 참조·근사 수치 변환·테마 문자열을 검출한다. 타입 추론·별칭·문자열 보간의 실행 식·모든 손실 변환을 증명하지 않으므로 코드 리뷰와 사용자 컴파일 결과가 필요하다. 허용 예외는 정책의 sourceExceptions에 정확한 파일·규칙·줄·토큰·사유를 등록한다. 일치하지 않는 예외는 실패하며 현재 예외는 없다.

GUID 해석은 해당 식별자의 존재만 확인한다. fileID·타입·렌더링 호환·실제 실행 성공을 뜻하지 않는다. 상대 링크는 inline 목적지만 검사하며 앵커·reference-style 링크·외부 URL은 해석하지 않는다. JSON 검사는 구문과 대상별 제한된 구조 검사이며 정책별 계약은 각 전용 검사 결과를 함께 확인한다.

## 사용자 확인 경계

Step 8의 사용자 기본 컴파일·389개 성공에 이어 20261127 결함 3종의 올바른 실패·상태 None·복원 후 389개 성공을 확인하여 Phase 1을 완료했다. [최종 증거](../../AI/90_Tasks/DevelopmentPlanning/Roadmap01/Phase01/20261127_01_Phase01Completion.md)를 따른다. 실제 NUnit 결과는 사용자 보고이며 AI의 정적 검사 결과와 구분한다. 이후 변경의 빌드·Test Runner 실행도 사용자가 수행한다.

C# 분석은 설치된 Unity 6000.3.5f2의 Mono Roslyn·.NET 4.8 참조와 NUnit 메타데이터를 사용한다. Windows PowerShell에서 분석 라이브러리를 구동하기 위해 설치된 Visual Studio의 System.Numerics.Vectors DLL도 읽으며 설치 경로가 다르면 `-UnityEditorPath`·`-VectorsAssemblyPath`로 지정한다. 의존성이 없으면 실패를 보고하며 통과로 숨기지 않는다. DLL 출력·컴파일러 프로세스·Unity·테스트 코드를 실행하지 않는 정적 타입 분석이다. 실제 Unity 컴파일·IL2CPP 검증을 뜻하지 않는다.

Scene 확인이 필요한 후속 작업에서는 사용자가 해당 Scene을 열고 Missing Script/참조 누락, 카메라·표현 연결, Build Profiles의 Scene 목록을 직접 확인한다. 대상 Scene·확인 항목·Console 오류·결과를 해당 작업 Task에 기록한다. 이 절차 안내는 Scene 검증 완료 증거가 아니다.
