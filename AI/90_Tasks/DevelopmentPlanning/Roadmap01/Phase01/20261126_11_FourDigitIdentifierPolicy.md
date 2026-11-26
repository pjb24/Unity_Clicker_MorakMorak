# 작업 정보

## 작업명

카테고리 식별자 번호를 0001~9999 고정 4자리로 확장

## 작업 일자

20261126

## 작업 담당자

Codex

## 상태

완료 — 정책·레지스트리·호스트 모델·검증 사례·진행 문서 갱신 완료.

# 작업 목적

사용자가 채택한 4자리 권장안을 적용하여 카테고리당 9,999개의 영구 번호를 사용할 수 있게 한다.

# 작업 대상

[식별자 정책](../../../../00_Project/IDENTIFIER_POLICY.md)과 프로필, Feature/테마 레지스트리, 호스트 검증기·fixture, Project Memory·실행 계획·로드맵 및 과거 Task의 최신 문서 안내.

# 작업 전 상태

프로필 2는 카테고리 prefix + 001~999의 3자리 번호였다. 사용자가 향후 누적 콘텐츠와 번호 재사용 금지를 고려한 4자리 0001~9999 권장안의 적용을 요청했다. 제품 정의·저장 구현은 아직 없어 실제 진행 데이터 이전 대상은 없었다.

# 조사 내용

AI 진입점·AI 작업 규칙·현재 식별자 정책·프로필·호스트 모델·현재 실행 계획과 Task 번호를 확인했다. Feature 문서 대응 30개와 기존 카테고리 구분은 유지한다. 수치 정책의 정밀도·표시 자릿수와 시간 원장 sequence는 데이터 ID 자릿수와 별개이므로 변경하지 않는다.

# 작업 내용

- 모든 작성 데이터 ID의 숫자를 4자리 고정 0001~9999로 변경했다. 예: `resource-0001`, `resource-0002`, `automation-0001`, `upgrade-tap-0001`.
- 0000·3자리 이하·5자리 이상·전각 숫자는 거부하고 0999·1000·9999는 허용한다. 자동 패딩·삭제 번호 재사용·번호 순환·정렬에 따른 재부여 금지는 유지한다.
- 저장 키 예시는 `saves/game-0001/slot-0001/progress.json`이다. Feature 30개와 테마 예시의 번호만 같은 값을 4자리로 표기하도록 갱신했으며 기존 문서 대응과 카테고리는 유지했다.
- 프로필은 identifierPolicySchema 3으로 개정했다. 제품 구현 전 초안 수정이므로 definitionSchema/saveSchema 초기 값 1은 유지한다. 배포 후 실제 ID 변경 시에는 별도 버전·이전 검증이 필요하다.
- 이전 132개/184개 결과와 프로필은 각 과거 Task의 증거로 보존하고 최신 계약·진행 문서에서 이번 기록을 참조한다.

# 영향 범위

Project·로드맵·실행 계획·Tasks와 식별자 호스트 검증 도구. Assets·ProjectSettings·Packages·Scene과 제품 C# 코드는 변경하지 않았다.

# 검증 내용

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-IdentifierPolicy.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-RuleDocuments.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-Architecture.ps1
```

기존 정의·참조·중복·저장 소유·버전·rename 검증 사례를 새 ID로 갱신하고 0001/0999/1000/9999 경계, 0000/001/999/00001/10000 거부 사례를 추가했다. 각 사례의 입력 보존도 확인했다.

임시 스크립트 사본에 0000 허용·3자리 허용·5자리 허용·저장 키의 gameId 누락 결함을 넣어 실패 검출과 종료 코드 1을 확인한 뒤 사본을 삭제했다. 실제 검증기는 변형하지 않았다. 문서 상대 링크·Task 템플릿·JSON·PowerShell 구문·공백과 현재 규칙의 이전 자릿수 잔존도 정적으로 확인했다.

# 검증 결과

- 식별자 프로필 3: 204/204 사례 통과, 예상 오류 138개, 입력 보존 204개, Feature 대응 30개.
- 임시 결함 검출: 0000 허용 5개·3자리 허용 10개·5자리 허용 10개·게임 ID 누락 5개 사례 실패, 모두 종료 코드 1.
- Rules 8문서/85섹션/63링크와 Architecture 10 System/8 예정 어셈블리/30 Feature/130섹션 검사 통과.
- 상세 정적 결과와 실행 범위는 [검증 증거](20261126_11_FourDigitIdentifierValidation.json)를 따른다. 기존 미해석 레거시 GUID 6건은 이번 범위 밖이며 해결로 표시하지 않는다.

필수 수동 작업은 없다. Unity Editor·빌드·Test Runner·Scene 작업은 수행하지 않았다. 호스트 결과는 제품 NUnit·실제 저장/이전·번호 발급 도구의 검증 완료를 의미하지 않는다.

# 후속 작업

기존 Step 7 정적 검증 통합·Step 8 제품 순수 정책/NUnit 작성 및 사용자 실행·Step 9 최종 대조를 따른다. 번호 발급 원장·삭제 이력·동시성 처리는 후속 제작 도구 책임이다. Phase 1 전체는 진행 중이다.

# 관련 문서

- [식별자 정책](../../../../00_Project/IDENTIFIER_POLICY.md)
- [정책 프로필](../../../../00_Project/IDENTIFIER_POLICY.json)
- [호스트 검증기](../../../../../Tools/Validation/Test-IdentifierPolicy.ps1)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [일반 Task 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md)

# 관련 작업 기록

- [최초 Step 6](20261126_09_Step06IdentifierPolicy.md)
- [이전 3자리 정책](20261126_10_CategorizedIdentifierPolicy.md)
- [Phase 1 실행 계획](20261125_13_Roadmap01Phase01Plan.md)

# 작성 완료 기준

요청한 4자리 적용 범위·유효/무효 경계·관련 레지스트리·검증 결과와 후속 구현 책임을 구분하여 기록했다.
