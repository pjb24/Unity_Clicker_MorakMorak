# 시스템 개요

## 시스템명

SaveData

## 목적

세션 값 스냅샷을 저장 표현으로 변환하고 읽은 데이터를 복원 후보로 전달한다. 설계 정의이며 아직 제품 코드로 구현하지 않았다.

# 시스템 책임

- 저장 식별 정보·스키마 메타데이터·스냅샷의 변환 경계를 제공한다.
- 숫자 한 개의 정규형·문자열 저장·왕복 계약은 [수치 정책](../00_Project/NUMERIC_POLICY.md)을 적용하며 잔액과 미지급 값을 모두 보존한다.
- 시간 메타데이터·미처리 원장·영수증은 [시간 정책](../00_Project/TIME_POLICY.md)의 일관된 관측 기준과 함께 변환한다. 복원 중 이전 프로세스 단조 Counter를 새 시간 원천으로 사용하지 않는다.
- 읽기 결과의 데이터 없음·성공·손상·호환 실패·저장 실패를 구분한다.
- 물리 저장은 플랫폼 포트에 맡기고 복원 후보를 호출자에 반환한다.

# 시작 조건

GameSession이 LocalSave 사용 가능 상태에서 읽기·쓰기 요청을 전달할 때.

# 종료 조건

저장 결과 또는 복원 후보/실패를 반환했을 때.

# 관리 대상

저장 DTO·직렬화 결과·호환 진단. 라이브 게임 상태와 실제 파일 경로를 직접 소유하지 않는다.

# 입력

GameSession의 일관된 값 스냅샷·게임별 저장 식별 정보, IStoragePort의 읽기/쓰기 결과.

# 출력

GameSession에 저장 내구성 결과·복원 후보·메타데이터·오류. PlatformServices에 물리 저장 요청.

# 시스템 경계

변환·저장 포트 경계이다. 게임 상태의 유효성·복원 적용은 GameSession과 Core가 담당한다. 저장 차단만으로 세션 내 인벤토리나 다른 독립 기능을 차단하지 않는다.

# 관련 System

- [GameSession](GameSession.md)
- [PlatformServices](PlatformServices.md)
- [GameState](GameState.md)
- [ProgressRecords](ProgressRecords.md)

# 제약 사항

Infrastructure 구현은 Contracts만 참조하며 Core 구현·Presentation·Scene을 참조하지 않는다. 게임/슬롯 소유 키·최소 봉투·버전 판정·이전 계획은 [식별자 정책](../00_Project/IDENTIFIER_POLICY.md)을 따른다. 실제 payload 포맷·주기·손상 복구·원자 쓰기·마이그레이션은 Roadmap 03에서 구현한다. 저장 실패를 자동 데이터 삭제로 바꾸지 않는다.

# 문서 작성 원칙

이 문서는 책임·경계·값 계약만 관리한다. 기능 동작은 관련 Feature 문서, 조합·상태 소유권·예정 어셈블리는 [Architecture](../00_Project/ARCHITECTURE.md)를 따른다. 작업 결과와 검증 증거는 Task에서 관리한다.

