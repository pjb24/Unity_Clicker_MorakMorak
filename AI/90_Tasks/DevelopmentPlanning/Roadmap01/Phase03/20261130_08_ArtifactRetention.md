# 작업 정보

## 작업명

Roadmap 01 · Phase 3 상세 검증 출력·이전 생성 패키지 형상관리 정리

## 작업 일자

20261130

## 작업 담당자

Codex — 요약/지문 보존·참조 정리·로컬 보관·정적 검증과 staged 제외 반영.

## 상태

정리 완료. 상세 정적 결과 9개는 요약본으로 대체하고, 선택되지 않은 이전 패키지는 형상관리/현재 Assets에서 제외한다. 로컬 원본은 `.utmp/Phase03ArtifactRetention-20261130/`에 보관한다. 이는 새 Unity/Unit Test 실행이나 과거 실행 증거의 변경이 아니다.

# 작업 목적

환경별 진단/임시 경로·중복 목록이 많은 검증 출력과 사용하지 않는 생성 사본을 커밋에서 제외하면서, 완료 판정의 근거와 현재 실행 공급을 유지한다.

# 작업 대상

Phase03의 `*StaticValidation.json` 9개, 이전 `package-5ca7844e2bc1e51d/`와 대응 `.meta` 10개, 참조하는 Task/감사 스크립트와 `.gitignore`.

# 작업 전 상태

상세 정적 결과 9개(4,961,640 bytes)가 staged에 있었고 여러 Task와 감사 스크립트에서 읽었다. 이전 패키지도 staged에 있었으나 `current-package.txt`는 `package-32870c59d9cb1eab`를 선택한다. 단순 제외 시 문서 링크/감사 스크립트가 깨지므로 참조를 먼저 정리해야 했다.

# 조사 내용

실제 공급/테스트는 현재 포인터의 패키지를 사용한다. 보관 패키지는 존재할 때 추가 검사되지만 존재 자체가 실행 요건은 아니다. 과거 Audit/Evidence JSON은 경로·SHA256이 서로 연결된 시점별 증거이므로 원문을 수정하지 않고 별도 보존 매핑으로 해석한다.

# 작업 내용

| 항목 | 처리 |
|---|---|
| 상세 정적 출력 9개 | `*StaticValidationSummary.json`으로 대체. 총괄/검사별 종료 코드·Errors/Warnings·주요 scalar 집계와 생략한 컬렉션 수, 원본 경로/크기/SHA256 보존 |
| 상세 출력의 실시간 참조 | Markdown과 감사 `.ps1`은 요약본으로 연결. 전체 출력이 아니며 시점별 요약임을 명시 |
| 과거 Audit/Evidence JSON 17개 | 원문/지문 보존. 내부의 이전 경로·해시는 당시 출처이며 [보존 매핑](20261130_08_ArtifactRetention.json)으로 요약본/보관 위치를 찾음 |
| 이전 생성 패키지/메타데이터 | 현재 Assets 밖의 무시되는 로컬 보관소로 이동. payload/metadata별 원본 지문을 매핑에 보존 |
| 현재 패키지·포인터·작성 원본 | 유지. 활성 manifest/payload와 제품 소스/검증 도구 지문 보존 |
| `.gitignore`·staging | 상세 출력과 해당 이전 패키지에만 제외 규칙 추가. 기존 staged 후보를 제외하고 요약본/참조 정리를 반영 |

## 향후 결과 보관

상세 결과는 `.utmp` 등 무시되는 위치에 생성하고 커밋에는 요약/필수 사용자 증거와 재현 가능한 검사 도구를 유지한다. 예:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Invoke-Validation.ps1 -OutputPath .utmp/current-static-validation.json
```

이는 현재 시점의 재검사이다. 과거 Step의 상세 출력 바이트/SHA256을 재생성한다는 뜻이 아니며 요약본의 과거 성공 값을 새 실행 결과로 복사하지 않는다. 집계·검사 결과가 실패하면 기존 문제/신규 문제를 구분하고 종료 코드 1을 유지한다.

로컬 보관소는 버전 관리 대상이 아니다. 새 checkout에는 요약과 원본 지문만 있으며 과거 상세 진단 전체나 이전 패키지의 복원을 보장하지 않는다. 요약은 원본 내용 전체의 대체 증명이 아니며 원본이 로컬에 있을 때 [정리 감사](20261130_08_ArtifactRetentionAudit.ps1)가 추가 대조한다.

# 영향 범위

제품 C#·테스트·asmdef·정책/작성 원본·현재 생성 패키지·사용자 보고 원문은 변경하지 않는다. Scene 내용/메타데이터·빌드 목록은 조사하거나 편집하지 않는다. 과거 감사 스크립트는 해당 Step 시점의 기준용이며 현재 전체 실행을 대신하지 않는다.

# 검증 내용

[정리 감사 스크립트](20261130_08_ArtifactRetentionAudit.ps1)는 요약/원본 지문과 집계의 일치, 과거 JSON 17개·제품 소스/도구/입력의 보존, 현재 package/manifest/payload·이전 파일 부재를 검사한다. StaticProject/RuleDocuments/Architecture·PresentationPackage 및 ProjectBaseline으로 링크/참조·메타데이터·현재 공급과 기존 GUID 발견 상태를 확인한다. 결과 파일은 [정리 감사 JSON](20261130_08_ArtifactRetentionAudit.json)에 남긴다.

# 검증 결과

상세 출력 약 4.96 MB를 약 198 KB의 요약 9개로 줄였다. 현재 공급·지문/사용자 실행 증거의 의미를 유지한다. 정확한 정적 판정/종료 코드와 단계별 오류는 정리 감사 JSON을 따른다. 기존 GUID 6건은 열린 문제로 유지하며 무오류 통과로 바꾸지 않는다. Unity/빌드/Test Runner/Scene·제품 mutation은 실행하지 않았다.

# 후속 작업

추가 수동 작업 없음. 커밋에는 요약/보존 매핑·참조 수정과 현재 패키지를 포함한다. 실제 검증을 다시 실행할 때 상세 출력은 무시 경로에 두고 필요한 요약을 별도로 갱신한다.

# 관련 문서

- [Phase 3 최종 대조](20261130_06_Phase03Completion.md)
- [검증 도구](../../../../../Tools/Validation/README.md)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)

# 관련 작업 기록

- [Step 9 사용자 증거](20261130_04_Step09Evidence.json)
- [보존 매핑](20261130_08_ArtifactRetention.json)

# 작성 완료 기준

제외한 파일의 활성 참조가 요약/현재 공급으로 연결되고, 과거 지문과 사용자 증거가 보존되어 있으며 정적 검사에 새 오류가 없어야 한다. 형상관리 제외와 실제 실행 검증을 구분한다.

Git checkout의 자동 줄바꿈 변환과 SHA256 보존은 [후속 바이트 보존 정리](20261130_09_BytePreservation.md)의 staged 재현 검증을 따른다.
