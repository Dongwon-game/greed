# Greed

기획서를 읽는 사람이 **Windows PC에서 조작 감각과 대표 한 판을 체험하는 Unity 리듬 탈출 프로토타입**이다. Unity 프로젝트 표시명은 `greed last`다. 2026-11-02 사용자 결정으로 모바일 빌드·실기기 검증은 현재 목표에서 제외했다.

처음 보는 사람은 [PC 체험 안내](Docs/GreedLast_Prototype_PCReview.md)를 먼저 따른다. Unity 설치 없이 기존 Windows 체험 실행본으로 확인한다.

[처음부터 확인하기](Docs/GreedLast_Prototype_QuickCheck.md) · [기획과 구현 범위](Docs/GreedLast_Prototype_PlanCoverage.md) · [검증 이력](Docs/GreedLast_Prototype_CheckHistory.md)

기존 진행도를 건드리지 않고 처음부터 직접 볼 때는 [새 시작용 체험 실행본](Docs/GreedLast_Prototype_Demo.md)을 연다. 게임 코드는 기존 검증본과 같고 저장 공간만 분리한 로컬 Windows 제품이다.

[12월 3일 PC 확인 기록](Docs/GreedLast_Prototype_CheckHistory.md#2026-12-03-pc-탈출-결과)에 새 입구에서 일반 런을 시작해 탈출 결과, 조합 저장, 무한 런으로 이어지는 확인 결과를 정리했다. [움직임 미리보기](Docs/GreedLast_Prototype_MotionPreview.md)에는 앞선 출발·정지·재개 자료를 보존한다.

Windows 주행 화면의 **이집트풍 3D 인간 주자**는 피라미드 통로 안에서 함정과 함께 렌더링된다. 달리기 중 발을 딛는 위치와 점프·숙이기·비틀기는 달리는 거리와 기존 판정에 맞춰 움직인다. [3D 주자와 자산 출처](Docs/ArtDrafts/PyramidRunner-3D.md)

Windows의 주행 음악은 하프·갈대 피리·가죽북을 합성한 120 BPM 원곡이다. 위험이 보일 때 방향별 예고음이 울리고, 함정의 입력 중심에는 정박·클러치·엇박별 악기 소리가 난다. 일시정지 메뉴의 **음악** 버튼은 반주 크기를 65% → 35% → 0% → 100% 순서로 바꾼다. **소리** 버튼은 함정·판정 효과음 크기를 조절한다. 원곡과 악기 클립은 `node tools/bake-greed-run-audio.mjs`로 재생성할 수 있다.

<img src="Assets/Resources/GreedLast/PrototypeEgyptianRunner.png" alt="이집트풍 인간 주자의 기본 달리기 자원" width="220">

위 이미지는 초기 2D 캐릭터 자원이다. 아래는 11월 8일 움직임 시계 수정 후보의 내부 카메라 한 프레임이다. 누적 시간 뒤 주행 고정과 속도 전환 역행의 수정·검증 범위, 로컬 체험 후보는 [움직임 기록](Docs/Motion-Clock-20261108.md)을 따른다. [10월 30일 미리보기](Docs/ArtDrafts/EgyptianRunnerPreview-20261030.md)와 [10월 21일 연습 화면](Docs/Images/GreedLast-Prototype-20261021.png)은 과거 기록으로 보존한다.

![움직임 시계 수정 후보의 왼쪽 비틀기 함정 — 내부 카메라 한 프레임](Docs/Images/GreedLast-Run-20261108.png)

## 시작

1. Unity Hub에서 이 저장소 폴더를 Unity 6.4 `6000.4.3f1`로 연다.
2. `Assets/Scenes/GreedLast_Boot.unity`를 연다.
3. Game 뷰를 가로 화면으로 두고 Play한다. 3D 입구 화면에서 로딩이 끝나면 일반 런과 기초 연습을 고를 수 있다.
4. 입구에서 **일반 런**을 선택한다. 세 대응을 먼저 익히려면 **기초 연습**을 따로 선택한다.

가운데 바닥과 천장 함정은 모두 `↓`나 화면 가운데로 대응한다. 바닥은 점프하고 천장은 숙인다. 벽 함정은 반대쪽, 코너는 돌아가는 쪽을 누른다. 자세한 조작은 [빠른 확인](Docs/GreedLast_Prototype_QuickCheck.md)을 따른다.

무한모드 결과에서 **같은 조합 재도전**은 방금 쓴 슬롯과 시작 기프트·유물을 그대로 사용해 새 판을 열고 한 번을 차감한다. 다른 슬롯에 사용권이 남으면 **저장 조합 변경**을, 가능한 슬롯이 모두 비면 **보충 안내**를 선택한다.

Android 설치·APK·휴대폰 센서/지연/FPS 확인은 현재 완료 조건이 아니다. [이전 모바일 준비 기록](Docs/GreedLast_Prototype_MobileSetup.md)은 과거 작업 근거로만 보존하며 자동 재개하지 않는다.

## 대표 흐름

직선 주행 → 함정 회피와 정확 타이밍 보상 → 루트·기프트·유물 선택 → 공명핵 회수 → 탈출 → 원하는 한 칸에 한 번 저장 → 무한 정비 → 실제 두 번째 시작에 슬롯 자동 비움 → 시작한 런 유지/기록으로 이어진다.

일반 런은 4장 24개 함정과 탈출 3개 함정으로 구성되며, 메뉴·선택·카운트를 뺀 주행은 약 1분을 목표로 한다. 탈출 결과의 **저장 슬롯 선택**에서 첫 조합을 저장하면 무한 런이 열린다. 무한모드의 체험 기준은 주행 2분이며 체력이 남으면 계속 달릴 수 있다. PC 키보드/마우스에서 위험·박자·보상이 읽히고 한 판을 자연스럽게 마치는지가 최종 확인 기준이다.

## 검증과 Windows 빌드

- Play를 중지한 뒤 `Greed Last > Run Prototype Smoke Check`로 편집기 통합 검사를 실행한다.
- `Greed Last > Build Verified Windows Prototype`은 스모크 후 비개발 Windows 실행본과 식별 자료를 만든다. Windows Build Support가 필요하다.
- 빌드 메뉴의 기본 출력은 `Builds/GreedLastPrototype/GreedLastPrototype.exe`다. 복원 후 개인 저장과 분리한 PC 체험본은 `Builds/PCReview-current.json`에 실제 생성한 실행 파일·ZIP·소스 식별을 기록한다. 이 파일이 없으면 새 배포 완료로 보지 않는다. 검증 범위는 [확인 이력](Docs/GreedLast_Prototype_CheckHistory.md)을 따른다.
- 무적·바로가기·위협 조절은 에디터/개발 빌드 전용이다. 확인용으로 개인 진행도나 보관할 조합을 초기화·소모하지 않는다.
- 실제 종료/새 프로세스의 저장 검사는 [실행 파일 검증](Docs/GreedLast_Prototype_PlayerChecks.md)을 따른다. 시험 전용 복사본/제품을 쓰며 정식 실행본에 시험 코드를 넣지 않는다.
- 11월5일 작업 후보의 [직접 Windows 검증](Docs/Native-Review-20261105.md)은 기존 배포와 구분한다. 정지/설정 재실행과 실제 저장·정비 취소·두 번 사용은 확인했으며, 자동 입력이 실제 드래그를 전달하지 못한 메뉴 검사는 미완료다.
- 후속 소스의 PC 조작 안내와 입력 변경을 확인할 때는 [11월 6일 검증 대기 목록](Docs/PC-Guidance-20261106.md)을 사용한다.
- 새 사본의 전체 엔진 검사는 `tools/check-engine-loop.ps1`, 짧은 함정 예고/재개 검사는 `-CueOnly`다. 개인 저장소와 분리해 두 재로딩 방식을 확인하며, 준비 조건/범위는 같은 [검증 절차](Docs/GreedLast_Prototype_PlayerChecks.md#새-사본의-엔진-검사-도구)를 따른다.
- `check-engine-loop.ps1 -SmokeOnly`는 격리 사본에서 그래픽/창 없이 편집기 스모크만 실행한다. 전체 Play-mode 사이클과 실제 PC 입력/손맛 확인은 별개다. 저장 검사에서 기본 실행본 폴더가 없으면 `check-player-persistence.ps1 -VerifiedReleasePath '<검증 실행본 폴더>'`를 사용한다.

## 저장소 구성

- `Assets`, `Packages`, `ProjectSettings`: Unity 프로젝트 소스·자원·설정.
- `Docs`: 기획 범위, 구현 기준, 직접 확인 순서와 검증 이력.
- `tools`: 로컬 배포 파일/초기 구동 확인 도구.
- `Library`, `Builds`, `Logs`, `UserSettings`와 개인 저장값은 GitHub에 포함하지 않는다. 저장소에서 실행 파일이나 검사 원시 자료를 내려받는 형태는 아니다.

포함 글꼴의 고지는 [Noto Sans KR](Assets/ThirdParty/NotoSansKR/NOTICE.txt), [KR OFL](Assets/ThirdParty/NotoSansKR/OFL.txt), [Symbols 2 OFL](Assets/ThirdParty/NotoSansSymbols2/OFL.txt)을 참고한다.
