# 작업 정보

이 문서는 Phase2의 누적 완료·인계 기록이다. 개별 작업의 반복 로그는 로컬 보관으로 옮겼으며, 공개 근거는 Evidence.json에 요약한다. 새 작업마다 별도 기록 파일을 만들지 않는다.

- 일자: 2026-12-05
- 대상: Step18-2·부모Step18·Roadmap02 Phase2 최종 완료/Phase3 인계
- 상태: **Phase2 완료. 다음은Phase3 실행 계획 작성.** Roadmap02 전체·Android/기기 검증은 미완료다.

# 작업 목적

18-1의 네 조건 충족 판정을 최종 완료 상태에 연결하고, 실제 제품을 다음Phase에서 재현·검증하는 데 필요한 기준과 남은 책임을 인계한다.

# 작업 대상

현재 초기화/연결 명세·자산/정의/revision·기준 시나리오와 기존 발견/실행 제한을 정리한다. 부모 완료와 오래된 진행 문서를 갱신하며 Phase3 실행 계획 전체 작성·구현/빌드를 앞당기지 않는다.

# 작업 전 상태

Step1~17/T1~T4와18-1을 완료했다.18-1은 네 조건/12개 항목·검사22종·실험8개와Step17 실제2117개 성공을 대조하여18-2 진입 가능, 필수누락/미해결수용규칙모순0으로 판정했다. 현재Scene의내용/메타데이터는 AI가 확인하지 않았다.

# 조사 내용

현재 소스/도구·원본JSON과 확장14285개 입력이18-1 근거와 일치한다. 제품은game-0003/구성revision1/정책47/지원2다. Warm/Cool은themeSchema2/revision4,11역할·5entry이며success-effect는700ms/최대4/anchor-local이다. 현재지문과값은 [인계 스냅샷](Evidence.json)에 기록했다.

사용자 최종 전체2117개 성공은 실제 보고이며 정적예정2117개·이전2067개·중간집중실행을 합산하지 않는다. 프로젝트기록의Editor는6000.3.5f2이나 사용자실행버전/Android환경은 미보고이므로 동일하다고 추정하지 않는다.

# 작업 내용

## 1. Phase2 완료 판정

| 완료 조건 | 최종 판정·근거 |
|---|---|
|탭→자원→구매→생산|충족.18-1 C1a~d와 실제정상Play/가격변경·현재전체회귀|
|부족구매·정보UI 오처리 없음|충족.18-1 C2a~c, 실제입력/스크롤/재연결과 정확부족/가격/진행 결함검출|
|기능On/Off의 실제 제어|충족.18-1 C3a~c, 실제탭/구매Off·생산Off의구매의존성차단과 보유생산Off 테스트|
|T1~T4 구현/Editor 근거|충족.18-1 C4a~b와Step13~15/17, 실제자원·교체/수명·작성GUI/단건실행/장식실패 원자성|

세부 항목과 제한은 [최종 판정표](Evidence.json)를 그대로 따른다. 완료는Phase2에 한정한다. Android 기본플레이와표시/터치 일치라는Phase3의 두 완료 조건은 아직 미검증이다.

## 2. 실제 초기화와 연결 기준

아래는 코드/자산에서 확인한 연결 **명세**다. 현재Scene에 이렇게 들어있음을 AI가 조사했다는 뜻이 아니다. 기존 연결은 사용자Step15-7과17의 정상보고를 재사용하며 지금 다시 배치할 필요가 없다. Phase3에서다른Scene을사용할때만 사용자가 명세를 적용한다.

| 위치/필드 | 기준 |
|---|---|
|PrototypeGameBootstrap / Identifier Profile|Assets/MorakMorak/Policies/IdentifierProfile.json|
|Feature Graph|Assets/MorakMorak/Configuration/FeatureDependencies.json|
|Game Registry|Assets/MorakMorak/Policies/ProductGameRegistry.json|
|Configuration / Policy|Assets/MorakMorak/Configuration/PrototypeGame.json / Assets/MorakMorak/Policies/PrototypePolicy.json|
|Bootstrap / Host|기존 SessionLifecycleHost 연결. Scene 오브젝트 이름은 특정하지 않음|
|PlayerGameplayHost / Bootstrap·Document|위Bootstrap과기존UIDocument 연결|
|UIDocument / Source Asset|Assets/MorakMorak/UI/PlayerGameplay.uxml. PlayerGameplay.uss와기존화면용Panel Settings 사용|
|Host / 사용할테마|Off·Warm·Cool. Authoring/Selections의off/warm/cool.json을사용하는기존드롭다운. 제거된제품기본값/게임설정선택을다시도입하지않음|
|테마 정의/typed catalog|Art/ThemeMediaV2의theme-0001/0002.json과warm/cool-catalog-v2.asset 각2개. v1카탈로그배열은0, 기존v1원본은삭제하지않음|
|장식·효과/오디오·Shader/Camera|기존사전배치UI2/Object2/효과8/Panel투영0과AudioSource/Shader2개. 구체값은 아래연결명세 참조|

세부경로·직계부모·역할/콘텐츠키·anchor공간·초기비활성·Camera설정은 [15-6 연결명세](PresentationSetup.md)와 [15-7 적용방법](PresentationSetup.md)을 따른다. 필요할때사용자가Scene에서수행한다. 원본Prefab을고쳐배치를맞추거나runtime에UI트리/오브젝트/particle을추가하는방식을도입하지않는다. Generated/Presentation의이전내보내기패키지와현재제품typed공급을혼동하지않는다.

초기화경로는Bootstrap.Start → InitializeNewGame → PrototypeProductController → PrototypeProductComposition.Prepare → 정의/정책로드·제품지원2 → GameSession 생성/최초Observe → SessionLifecycleHost.Attach다. PlayerGameplayHost는UIDocument의기존트리를바인딩하고LateUpdate로표현세대/프레임을관리한다. 명령은동일GameSession으로들어가성공후에만상태·기록·시간root를게시한다. 표현은구매판정/게임상태를독립적으로수정하지않는다.

게임구성/정책은저장후새Play에서읽는다. Feature Settings의Apply는창내검토용이다. 같은로더가이전정의를보유한재읽기와새Play의첫초기화를구분한다. 새Play에추가contentRevision증가는필수가아니며변경정의를같은로더에서재읽으면revision호환규칙이적용된다. Retry Player Presentation은게임진행/밸런스를바꾸지않는표현재준비이며구성재시작수단이아니다.

## 3. 원본·revision·지원 경계

| 대상 | 인계값 |
|---|---|
|gameId / definitionSchema / contentRevision|game-0003 / 1 / 1|
|policySchema / policyRevision|1 / 47. GUI시험가격11은원본10으로정확복원됨|
|graphSchema / graphRevision / registryRevision|1 / 1 / 1|
|제품supportRevision|2. feature-0001/0005/0006/0007/0008의실제workspace/query/tap/tick/purchase 연결|
|resource-0001|초기0, 탭1. 내부값은정확수치이며표시반올림/축약으로구매를허용하지않음|
|automation-0001|초기가격10, 증가비6/5, 주기1초, 단위생산1, 초기보유0|
|automation-0002|초기가격100, 증가비6/5, 주기2초, 단위생산10, 초기보유0|
|automation-0003|초기가격1000, 증가비6/5, 주기5초, 단위생산100, 초기보유0|
|테마|theme-0001 Warm/theme-0002 Cool, schema2/revision4,11역할·5entry, 유한700ms/최대4/anchor-local 효과|
|입력|PointerUp, NoRepeat, FirstUntilAllReleased. 영역이탈/레이아웃변경취소. 임계값/비율은Snapshot의정책을사용|

구매수별독립주기를다시만들지않는다. 종류첫구매가통합주기를시작하고추가구매는기존진행에합류한다. 실패한입장명령도sequence를소비하며새명령에새번호가필요하다. 같은번호재사용으로재시도/이중지급을만들지않는다. 수치·자리수·작업예산실패는후보전체를폐기하고미검증root를게시하지않는다.

현재지원등록을늘리는것은문자열추가만의작업이아니다. 실제서비스/세션/실행과테스트가필요하다. 저장·오프라인·강화·업적등의완료를이번지원값에서추론하지않는다.

## 4. Phase3가 재사용할 기준 시나리오

아래고정값은수학/세션단위의독립기준이다. 실기기에서손으로누르는시간을고정시계와같다고가정하지않고실제경과/생산을분리해대조한다. 이미성공한NUnit전체를현재단계에서반복하라는요청이아니다.

| 기준 | 기대값·기존증거 |
|---|---|
|기본흐름|초기0에서10탭→10, 자동화1 첫구매→보유1/잔액0, 유효생산1초→1획득. 실제기기검증은구매이후유효경과를별도측정|
|반복가격|자동화1의첫4개가격10,12,72/5,432/25. 현재구매index를사용|
|통합주기|진행2/5에서추가구매하면남은3/5경계에보유2로생산2·진행0. 구매시초기화/즉시생산없음|
|정확부족|가격72/5에서잔액14399/1000은거절,72/5는성공. 표시문자열과실제허용을분리|
|입력/정보영역|상하단·구매·스크롤/드래그를중앙탭으로오처리하지않음. 첫포인터잠금·캡처해제·영역이탈·초점/레이아웃취소 후새입력1회|
|중단/복귀|유효실행시간만생산,중단벽시각을자동보상하지않음. OfflineProductionDisabled 경계유지. 프로세스종료후저장복구는별도후속기능|
|표현/Off/재연결|Warm/Cool 실제이미지/오디오/UI·Object/효과가선택에맞고Off에서도게임동작. 재연결/명시retry는세대갱신·늦은지급/중복효과없음|
|성장/누적일치|정확가격/생산/보유·원인/기록값을쿼리와UI에대조. 기기소수표시만으로누적오차를추정하지않고원시정확값/유효시간을함께기록|

근거테스트/사례/단언은 [18-1 판정표](Evidence.json)의12개항목과실험8개를참조한다. 실제실험원문은 [Step17 보고](Evidence.json)에있다. 과거2067개와집중성공을더해새실행수를만들지않는다.

## 5. Phase3 후속 검증과 담당

| 대상 | Phase3 책임·인계 제한 |
|---|---|
|실행계획|다음요청에서Phase3 Task계획을작성. 기기/API·ABI·해상도/세로방향·측정방법·완료근거를확정. 이번문서는그전체계획/구현이아님|
|Android빌드/배포|사용자가Editor에서수행. 설치모듈/SDK·NDK/JDK/빌드설정의정적가능범위는AI가확인하되빌드Scene목록/실제빌드·기기는사용자. 지금실행요구없음|
|화면/안전영역|사용자가세로화면·노치/시스템영역·비율변경·Camera/anchor표현을기기에서확인. UXML/USS/정책최솟값과기존슬롯으로대응하며runtime요소생성으로보충하지않음|
|터치|실기기탭/홀드/드래그/구매·멀티터치·초점/크기변경. 단위테스트/마우스Editor성공을기기성공으로확대하지않음|
|수명|실기기pause/resume/focus·중단시간제외와세대/입력취소. 저장없는프로세스재시작/복원을동일계약으로오인하지않음|
|성장/표현|고정시계계약과관측시간을분리해자원/가격/보유/생산/원인기록/UI를대조. 실제URP/Shader/투명particle/음성호환 확인|
|원본/봉인|원본/descriptor가바뀌면최소영향정적검사와필요한Editor import·검증/봉인을사용자에게안내. 현재불변자산을무조건재봉인하지않음. proof가무효일때제거/우회하지않음|
|기존GUID6개|owner=Project asset reference review. KnownFindings의각followup과strict exit1을인계. 현재해결/Android무영향으로판정하지않으며기기/원본참조 검토에서영향을확인|

[KnownFindings](../../../../../Tools/Validation/KnownFindings.json)의열린6개는신규실패와구분한다. owner/followup은Snapshot에도보존했다. 네이티브타입/fileID·import·렌더성공은정적hash만으로증명되지않는다. 미보고된사용자Editor버전·독립발견/건너뜀·XML·각중간복원직후성공도임의로채우지않는다. 마지막전체정상결과를복원후지정테스트성공근거로사용한범위를유지한다.

## 6. 완료와 다음 작업

18-1의모든필수조건이충족되고이번인계와진행문서정합성정리가끝났으므로 **18-2·Step18·Roadmap02 Phase2를완료**한다. 다음은 **Roadmap02 Phase3 실행계획작성**이다. 별도Phase3계획파일이나새기능/Scene/기기검증을이번에생성/실행하지않았다.

# 영향 범위

완료/인계문서·현재지문스냅샷과Plan·Roadmap02·로드맵진입점·Tasks·Memory의현재진행상태만수정했다. 제품코드/테스트/도구/정책/원본자산/Scene은변경하지않았다. 역사Task의당시완료수와결과는덮어쓰지않았다.

# 검증 내용

18-1의판정/입력/보고서해시,제품C#/asmdef329개·원본JSON·도구와확장14285개입력을재확인했다. 주요경로/revision/지원/가격/주기/테마값을현재비Scene파일에서확인했다. UI/Scene 연결은 명세·사용자 결과를 참조했으며 새로 조사하지 않았다. 이번문서·체크박스·진행상태는정적문서검사로확인한다.

# 검증 결과

[완료 검증](Evidence.json)과 [18-1의최종근거](Evidence.json)를따른다. Phase2 필수누락/미해결수용규칙모순0,신규발견0이며기존GUID6개/strict exit1은유지한다. 전체정적오류0·Roadmap02전체완료·Android성공을선언하지않는다. 사용자최신전체2117개성공은실제보고로유지하고이번에재실행하지않았다.

# 후속 작업

현재추가수동작업은없다. 다음요청은**Phase3 실행계획작성**이다. 기기/해상도/Android환경등의미정사항과Scene/빌드/기기담당은그계획에서구체화한다. 저장/오프라인/강화등은후속로드맵으로유지한다. AI는Unity/빌드/Test Runner/Scene작업을수행하지않았다.

# 관련 문서

- [Roadmap02](../../../../04_Implementation_Roadmap/IMPLEMENTATION_ROADMAP_02.md)
- [Phase2 실행계획](20261130_20_Roadmap02Phase02Plan.md)
- [최종수용판정](Completion.md)

# 관련 작업 기록

- [Step17 완료](Completion.md)
- [실제공급/T4완료](Completion.md)
- [원본/버전 스냅샷](Evidence.json)

# 작성 완료 기준

원본/초기화/연결/버전·시나리오와남은책임을확정하고네조건을최종대조해Phase2만완료한다. Phase3계획/Android/전체로드맵완료를앞당기지않는다.
