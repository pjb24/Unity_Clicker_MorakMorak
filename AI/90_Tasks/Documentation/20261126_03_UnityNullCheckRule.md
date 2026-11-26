# 작업 정보

## 작업명

Unity null 검사와 null 조건부 접근 금지 규칙 반영

## 작업 일자

20261126

## 작업 담당자

Codex

# 작업 목적

사용자 지시에 따라 `?.`로 null 확인을 축약하지 않으며 Unity 객체의 오버로드된 null 판정을 사용하도록 규칙을 명시한다.

# 작업 대상

CODING_STYLE.md와 IMPLEMENTATION_RULE.md.

# 작업 전 상태

Unity 객체와 일반 C# 객체의 null 판정을 구분한다는 기준만 있었으며 `?.` 금지가 명시되지 않았다.

# 조사 내용

두 규칙 문서를 확인했다. Assets의 C# 파일에서 수정할 기존 `?.` 사용은 발견되지 않았다.

# 작업 내용

Coding Style에 `?.`를 통한 null 확인 축약 금지와 UnityEngine.Object 파생 타입의 명시적인 `== null`·`!= null` 검사를 추가했다. Unity 객체의 유효성 검사를 일반 참조 비교로 우회하지 않도록 했고 Implementation Rule에서 해당 기준을 연결했다.

# 영향 범위

Rules의 코드 작성·구현 원칙과 이번 Task 기록. 제품 코드·Scene은 변경하지 않았다.

# 검증 내용

문서 정적 검사기로 필수 섹션·상대 링크·공백을 검사하고 규칙 간 일관성을 검토한다.

# 검증 결과

실제 규칙·Project Memory 8종의 필수 섹션 85개·상대 링크 55개 검사와 이번 Task 링크 검사를 통과했다. 규칙 변경의 공백 검사도 통과했다. Unity 빌드·Test Runner는 실행하지 않았다.

# 후속 작업

향후 코드 작성·검토에서 해당 규칙을 적용한다.

# 관련 문서

- [Coding Style](../../01_Rules/CODING_STYLE.md)
- [Implementation Rule](../../01_Rules/IMPLEMENTATION_RULE.md)

# 관련 작업 기록

- [작업 규칙 확정](../DevelopmentPlanning/Roadmap01/Phase01/20261126_02_Step02ProjectRules.md)
