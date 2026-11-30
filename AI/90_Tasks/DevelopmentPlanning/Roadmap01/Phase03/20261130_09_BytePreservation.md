# 작업 정보

## 작업명

Roadmap 01 · Phase 3 staged 파일의 checkout 줄바꿈·SHA256 보존 정리

## 작업 일자

20261130

## 작업 담당자

Codex — Git 속성·index 정리, staged checkout 재현과 정적 검증. Unity/빌드/Test Runner/Scene 작업은 수행하지 않는다.

## 상태

수정/검증 완료. `core.autocrlf=true/false` 두 staged checkout에서 원본 지문·현재 패키지와 정적 검사 4종씩 모두 통과했다. [감사 JSON](20261130_09_BytePreservationAudit.json)에 기록한다. 작업 폴더 검사와 실제 index에서 꺼낸 파일의 검사를 구분한다.

# 작업 목적

커밋/checkout 과정에서 줄바꿈만 달라져 현재 표현 패키지와 과거 감사 지문이 무효화되는 문제를 해결한다.

# 작업 대상

프로젝트 루트 `.gitattributes`, 바이트 지문에 참여하는 파일의 Git index 표현, staged checkout 검증 스크립트/결과와 관련 Task 참조.

# 작업 전 상태

`core.autocrlf=true`·별도 속성 없음 상태에서 staged 파일을 새 디렉터리로 꺼내면 `configurations/game-0001.json`이 240 bytes(LF)에서 251 bytes(CRLF)로 바뀌었다. JSON 의미는 같지만 manifest의 payload SHA256과 달라 `PresentationPayloadHashMismatch`가 발생했다. 과거 감사 JSON 4개와 소스/도구/입력 기준 지문도 일부 불일치했다. 앞선 정리는 작업 폴더의 원문만 검증하여 이 차이를 놓쳤다.

# 조사 내용

- 패키지 공급과 검증기는 실제 파일 바이트의 SHA256을 검사한다. 의미가 같은 JSON이나 같은 코드라도 줄바꿈이 다르면 다른 지문이다.
- 과거 감사/보고에는 LF와 CRLF 파일의 원래 지문이 섞여 있다. 원문·과거 지문을 보존하려면 소스/도구/입력에는 원래 LF/CRLF를 checkout 속성으로 고정하고, 과거 증거는 자동 변환을 끄고 원래 바이트를 반영해야 한다.
- `-text`는 Git의 줄바꿈 변환을 비활성화하는 속성이다. 텍스트 diff와 JSON/코드의 의미를 바꾸는 설정이 아니다.

# 작업 내용

1. C#/asmdef·검증 도구/정책·작성/생성 JSON에는 `text eol=lf`와 기존 CRLF 파일별 예외를 명시한다. 새 파일의 기본은 LF이다. Phase 3의 증거 JSON/사용자 보고 TXT와 줄바꿈 없는 포인터는 `-text`로 원래 바이트를 보존한다. fixture·다른 Task/Scene 파일은 일괄 변환하지 않는다.
2. Scene/Scene 메타데이터와 빌드 Scene 목록은 속성·index 정리 대상에서 제외한다. 일반 `.meta`나 관계없는 텍스트도 일괄 정규화하지 않는다.
3. 대상 파일만 index에 다시 반영한다. 기존 소스는 Git의 텍스트 저장 방식을 유지하고 checkout 줄바꿈만 고정하므로 줄바꿈만 바뀐 대규모 코드 diff를 만들지 않는다. 과거 증거는 원래 작업 바이트를 index에 반영한다. 제품 로직은 수정하지 않는다.
4. staged 파일을 `core.autocrlf=true`와 `false` 두 조건으로 각각 새 `.utmp` 디렉터리에 꺼낸다. 선택적 파일 목록을 사용하고 Scene 관련 파일은 읽거나 생성하지 않는다.
5. 각 checkout에서 요약 9개·과거 JSON 17개·소스/도구/입력과 사용자 원문 지문, 현재 manifest/payload를 검사하고 문서/구조/실제 공급 정적 검사를 수행한다. 원본 비교와 속성 판정만으로 checkout 성공을 추정하지 않는다.

# 영향 범위

바이트 보존 속성과 index, 이 정리의 감사/설명 문서만 변경한다. 작업 폴더의 제품 코드/정책/현재 패키지/과거 증거 원문과 지문은 보존한다. 상세 출력 9개와 이전 패키지의 제외 규칙도 유지한다.

# 검증 내용

[감사 스크립트](20261130_09_BytePreservationAudit.ps1)는 실제 index를 두 설정으로 꺼내 검증한다. checkout마다 요약/역사 기록·136개 소스·도구/입력·사용자 보고의 원래 SHA256과 현재 패키지를 대조한다. StaticProject/RuleDocuments/Architecture/PresentationPackage는 복사본에서 실행한다. package cache가 없는 복사본의 ProjectBaseline을 실행해 환경 차이를 신규 발견으로 혼동하지 않는다. 기존 GUID 6건은 이번 줄바꿈 수정과 별도인 미해석 참조 기록이다.

# 검증 결과

두 설정 모두 요약 9개·과거 JSON 17개·소스 136개·도구 25개·입력 10개·사용자 원문 6개·현재 payload 10개의 지문 불일치가 0이다. 정적 검사 4종씩 총 8회 통과, 제외 대상 19개는 index에 없다. 정확한 설정별 결과·오류는 감사 JSON을 따른다. AI는 Unity/빌드/컴파일러/Test Runner/Scene을 실행하거나 변경하지 않았다. 새 게임 Unit Test나 사용자 재실행은 요구하지 않는다.

# 후속 작업

향후 해시 계약 파일은 원래 줄바꿈도 바이트 계약의 일부로 관리한다. 의도적으로 줄바꿈을 변경한다면 공급 manifest/버전·감사 근거를 해당 변경으로 갱신해야 한다. 이번 작업은 기존 증거를 재작성하지 않고 Git 자동 변환만 막는다.

# 관련 문서

- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [표현 공급](20261129_06_Step03PresentationSupply.md)
- [형상관리 제외 정리](20261130_08_ArtifactRetention.md)

# 관련 작업 기록

- [원본/요약 보존 매핑](20261130_08_ArtifactRetention.json)
- [Phase 3 최종 대조](20261130_06_Phase03Completion.md)

# 작성 완료 기준

두 staged checkout 조건에서 바이트 지문·현재 공급과 문서 검사가 성공하고 제외 대상이 index에 없으며, 과거 증거와 제품 의미를 보존해야 한다.
