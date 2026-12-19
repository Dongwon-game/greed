# GREED 검증 결과 보관과 복원

2026-12-19부터 격리 검증이 성공하면 `tools/complete-greed-check.ps1`이 적용된다. Windows 예약 작업은 없다. 별도 설치가 필요 없다.

- `check-engine-loop.ps1`은 엔진 검사 종류별로, `check-player-persistence.ps1`은 저장 검사용으로, `check-prototype-startup.ps1`은 압축 해제한 후보용으로, `Experiments/Rotation/Build-Lab.ps1`은 실험 빌드용으로 분리한다.
- 같은 출력 위치와 종류에서 새로 등록한 최근 성공 두 회를 보관한다. 그보다 오래된 성공본 중 전용 표식과 검증 증거가 일치하는 항목만 살핀다. 저장된 파일 목록·크기·수정 시각이 바뀐 폴더, 링크, 복구 폴더는 해당 정리에서 제외한다. Unity 또는 시험 프로그램 실행 중에는 삭제를 미룬다.
- 정리 대상은 추출한 소스 사본, Unity 임시 캐시, 저장 검사용 플레이어, 시작 검사 압축 해제본, 실험용 Windows 복사본 등이다. 엔진 후보 폴더는 보관 ZIP의 SHA-256이 맞을 때만 포함한다. 소스 ZIP은 등록 시점과 정리 시점 모두 origin 추적 브랜치에서 해당 커밋을 찾을 수 있어야 한다. 추적 브랜치는 로컬 정보다. 장기 보관하려는 커밋은 원격 태그와 독립 복원으로 따로 검증한다.
- 보고서, 로그, 화면 자료, 후보 및 실험 배포 ZIP, 실험 소스는 보관한다. 실패한 검사, 등록 전 자료, 프로젝트 본체, 개인 저장, 수동으로 만든 플레이 폴더는 자동 삭제하지 않는다. 이 때문에 사용량이 완전히 고정되지는 않는다.
- 검사에 지정한 출력 위치를 개인 작업용으로 쓰지 않는다. 정리 도구는 검사 성공 직후 실행된다. 임의의 과거 작업을 수동 등록하지 않는다. 이미 등록한 신규 검사 결과에 `-Preview`를 사용하면 이전 정리 후보를 읽기만 한다.

## 과거 소스 5개 복원

GitHub의 보관 태그는 아래와 같다. 원격에서 독립 저장소로 받은 커밋과 트리, 원본 검증용 ZIP에 대한 SHA-256 일치를 모두 확인했다.

| 태그 | 소스 ZIP SHA-256 |
| --- | --- |
| archive/greed-check-66ff5c6 | 3CD7A0633551FCABBACAD677751259085AA50B4781C61C1310B0CFBADFC5E29A |
| archive/greed-check-da6f56a | 4F609B3355342C470CD63ED9F83C96D1D08DEE1E61033369273E13A458E72BDF |
| archive/greed-check-0115fc3 | 9970B37B63E3B76F79434816E6C96C43B58670A2B7F21F5E386EA7F16DA35B8A |
| archive/greed-check-c029344 | EDCECDD78BEADDB4EBC5826F19D904F331E76BD09C49A7DD228495CE10871550 |
| archive/greed-check-d30b8e0 | F9422889C397BA77A43CC787DFCF8E1FFCA64D365E370F822B7F6585B592FAA8 |

C 드라이브에서 새 폴더로 아래 예시처럼 가져온다. 마지막 7자만 원하는 태그로 바꾼다. 기존 플레이 폴더를 덮어쓰지 않는다.

```powershell
$short = '66ff5c6'
$tag = "archive/greed-check-$short"
git clone --depth 1 --single-branch --branch $tag https://github.com/Dongwon-game/greed.git "Greed-restore-$short"
git -C "Greed-restore-$short" rev-parse HEAD
```

태그에는 해당 시점의 추적 소스가 들어 있다. 필요하면 프로젝트가 기록한 Unity 버전으로 다시 빌드한다. 당시 개인 저장 또는 빌드 바이너리 자체의 복원은 이 검사의 범위 밖이다.
