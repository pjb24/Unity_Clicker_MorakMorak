# 작업 정보

이 기록과 검증 JSON은 프로필 2의 3자리 계약에 대한 과거 증거이다. 현재 유효한 규칙은 [4자리 0001~9999 변경 기록](20261126_11_FourDigitIdentifierPolicy.md)을 따른다. 아래의 형식·사례·결과는 수행 당시 이력으로 보존한다.

## 작업명

식별자를 카테고리 prefix와 001~999 고정 3자리 번호로 변경

## 작업 일자

20261126

## 작업 담당자

Codex

## 상태

완료 — 정책·프로필·호스트 참조 모델·관련 문서 수정 및 검증 완료.

# 작업 목적

사용자 요청에 따라 비슷한 개체를 같은 카테고리 prefix로 묶고 뒤에 고정 3자리 번호를 부여한다. 개체마다 의미 이름을 다르게 붙이던 최초 Step 6 초안을 대체한다.

# 작업 대상

[식별자 정책](../../../../00_Project/IDENTIFIER_POLICY.md)·프로필·호스트 검증기와 fixture, Project Memory·실행 계획·로드맵·과거 Task의 최신 문서 안내.

# 작업 전 상태

최초 Step 6은 `resource.main-currency`·`automation.primary-producer` 등 개체별 의미 이름을 채택했다. 사용자는 비슷한 부류끼리 같은 prefix를 사용하고 숫자는 001~999의 3자리 고정으로 지정했다. 실제 제품 정의·저장 데이터 구현은 아직 없어 제품 저장을 이전할 대상은 없었다.

# 조사 내용

AI 진입점·작업 규칙·코드 네이밍·식별자 정책·기능 레지스트리·호스트 검증기와 기존 fixture를 확인했다. 기존 Feature 30개와 PascalCase 문서의 대응은 유지하고 데이터 ID만 명시적인 번호로 교체한다. 이전 검증 JSON은 과거 증거로 보존한다.

# 작업 내용

- 형식은 `<category-prefix>-<001~999>`이다. 자원은 `resource-001`/`resource-002`, 자동화는 `automation-001`/`automation-002`처럼 같은 prefix를 공유한다.
- 탭 강화는 `upgrade-tap-001`, 생산 강화는 `upgrade-production-001`처럼 하위 카테고리를 등록할 수 있다. 각각 번호를 독립적으로 발급하고 참조 검사는 공통 contentKind인 upgrade로 판정한다.
- game·feature·theme·slot도 `game-001`·`feature-001`·`theme-001`·`slot-001` 형식을 사용한다. 기존 Feature와의 대응표를 저장하며 배열 순서로 실행 중 ID를 재계산하지 않는다.
- `000`·`1000`·다른 자릿수·대문자·미등록 prefix·경로 문자는 거부한다. 숫자 자동 패딩·번호 순환·삭제 번호 재사용·정렬에 따른 재부여를 금지한다.
- 번호 발급 범위와 999 도달 시 추가 발급 실패 계약을 정의했다. 실제 발급 원장·동시성·삭제 이력 검사 도구는 후속 구현이며 호스트 모델이 이를 구현했다고 보고하지 않는다.
- 상대 저장 키는 `saves/game-001/slot-001/progress.json` 형식이다. 이미 prefix를 포함한 ID에 prefix를 중복해서 붙이지 않는다. 게임/슬롯 분리·표현 독립성·호환 실패 보존 원칙은 유지한다.
- 프로필 개정은 identifierPolicySchema 2이다. 제품 구현 전 초안 수정이므로 초기 definitionSchema/saveSchema 1은 유지하며 실제 배포 데이터의 무음 변환 근거로 사용하지 않는다.

# 영향 범위

Project·실행 계획·로드맵·Tasks·식별자 호스트 검증 도구. 클래스·변수·System·Feature 문서명을 숫자 이름으로 바꾸지 않았다. Assets·ProjectSettings·Packages·Scene은 수정하지 않았다.

# 검증 내용

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-IdentifierPolicy.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-RuleDocuments.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File Tools/Validation/Test-Architecture.ps1
```

호스트 fixture에 모든 카테고리의 001/999 경계, 000/1000/패딩 오류·분류 종류 오류·같은 번호의 다른 카테고리·하위 종류 참조·명시적 rename·정렬 후 번호 유지 사례를 포함했다. 기존 정의 필드/타입·중복·소유·버전·입력 보존 검증도 새 ID로 갱신했다. 실제 저장 파일은 사용하지 않았다.

임시 스크립트 사본에서 000 허용·4자리 허용·저장 키의 gameId 누락·없는 참조 검사 생략 결함을 넣어 실패 검출을 확인하고 사본을 삭제했다. 실제 검증기는 변형하지 않았다. 문서 상대 링크·Task 섹션·JSON·PowerShell 구문·공백도 정적으로 검사했다.

# 검증 결과

- 프로필 2의 184/184 사례 통과, 예상 오류 128개, 입력 보존 184개, Feature 레지스트리 대응 30개.
- 임시 결함은 000 허용 5개·4자리 허용 10개·게임 ID 누락 5개·참조 검사 생략 2개 사례에서 실패했다. 모두 종료 코드 1로 검출했다.
- Rules·Architecture와 문서 정적 검사는 [검증 증거](20261126_10_CategorizedIdentifierValidation.json)를 따른다. 제품 콘텐츠·발급 원장·Unity 제품 Unit Test·실제 저장/이전 검증과 구분한다.

현재 요청의 정책 변경을 완료했다. 수동 작업은 없다. Unity Editor·빌드·Test Runner·Scene 작업은 수행하지 않았다. 기존 레거시 GUID 6건은 이번 범위 밖이며 해결로 표시하지 않는다.

# 후속 작업

Step 7 정적 검사 통합, Step 8 순수 제품 정책과 NUnit 작성·사용자 실행은 기존 계획을 따른다. 제작 도구의 번호 발급·삭제 이력·동시성 검증과 제품 콘텐츠 등록은 후속 구현에서 수행한다. Phase 1 전체는 Step 7~9 완료 전까지 진행 중이다.

# 관련 문서

- [식별자 정책](../../../../00_Project/IDENTIFIER_POLICY.md)
- [정책 프로필](../../../../00_Project/IDENTIFIER_POLICY.json)
- [호스트 검증기](../../../../../Tools/Validation/Test-IdentifierPolicy.ps1)
- [검증 규칙](../../../../01_Rules/VERIFICATION_RULE.md)
- [일반 작업 템플릿](../../../../99_Templates/GENERAL_TASK_TEMPLATE.md)

# 관련 작업 기록

- [최초 Step 6](20261126_09_Step06IdentifierPolicy.md)
- [Phase 1 계획](20261125_13_Roadmap01Phase01Plan.md)

# 작성 완료 기준

최신 형식·범위·기존 초안과의 관계·수행한 검증과 구현되지 않은 발급 책임을 구분하여 기록했다.
