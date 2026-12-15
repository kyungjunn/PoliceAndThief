# 5분 자동 경기 재현

2026-12-14 · 최초 기준 커밋 `9481e9f` · 카페 1차 변경 전후 공용 · Unity 6000.3.10f1 macOS · Python 3

이 폴더는 테스트 전용이다. 원본을 열어 둔 채로 실행할 수 있도록 별도 임시 프로젝트에서만 동작시킨다. 프로젝트 루트에서 아래 명령을 실행한다. 임시 폴더에는 실제 게임에 포함시키지 않을 테스트용 입력 코드, 경로 데이터, 개발 빌드가 생긴다. 각 방은 같은 기기의 호스트 한 개와 클라이언트 세 개로 구성된다.

```bash
set -e
src="$PWD/docs/qa/Classic300/replay"
testdir=$(mktemp -d /private/tmp/TTBalance.XXXXXX)
cp -cR Assets Packages ProjectSettings "$testdir/"
cd "$testdir"
cp "$src/BalanceBot.cs" Assets/
if grep -q 'ProtocolVersion = 23;' Assets/Scripts/Networking/SessionConnector.cs; then
    cp "$src/../../ParkPhase2/ParkChecks.cs" "$src/../../NorthPhase3/NorthChecks.cs" Assets/
fi
cp "$src/BalanceBuild.cs" "$src/Probe.cs" Assets/Editor/
cp "$src/rooms.sh" "$src/report.py" .
unity=/Applications/Unity/Hub/Editor/6000.3.10f1/Unity.app/Contents/MacOS/Unity
"$unity" -batchmode -quit -projectPath "$PWD" -executeMethod BalanceBuild.Survey -logFile "$PWD/survey.log"
"$unity" -batchmode -quit -projectPath "$PWD" -executeMethod BalanceBuild.Build -logFile "$PWD/build.log"
# 변경 전 후보지 측정은 18 버전에서만 실행한다.
if grep -q 'ProtocolVersion = 18;' Assets/Scripts/Networking/SessionConnector.cs; then
    "$unity" -batchmode -quit -projectPath "$PWD" -executeMethod Probe.Run -logFile "$PWD/clearance.log"
    grep '^PROBE' clearance.log
fi
bash rooms.sh league 19340 2 0 1 4 5
bash rooms.sh spread 19360 1 10 11 12 13
python3 report.py
echo "$PWD/results"
```

- `Survey`는 씬의 충돌체를 추출하고 문짝을 제외한 길 찾기 데이터를 별도로 만든다. 플레이어는 그 데이터를 월드 밖으로 옮겨 사용한다. 실제 문, 감옥, 서버 석방 경로에는 영향을 주지 않는다. `Probe.Run`은 씬 저장 없이 후보지의 발판 여유와 보행 거리를 측정한다.
- 네 방씩 동시에 실행한다. 첫 묶음은 방마다 두 경기, 두 번째 묶음은 방마다 한 경기다. 방 번호와 참가자 ID는 별개다. 첫 경찰 배정은 게임의 무작위 규칙을 사용해 실행 때마다 달라질 수 있다. 같은 조건을 다시 실행해도 결과는 달라진다.
- 최초 측정에서는 A·B 테스트 후 C 분기를 추가해 C용 앱을 별도로 빌드했다. 이 폴더에는 세 조건을 한 빌드에서 재현할 수 있도록 마지막 코드를 보관한다. 서비스 빌드에는 넣지 않는다.
- 결과는 호스트 기준이며 `report.py`는 참여자별 승패·체포·구출 합계와 표본에서 집계한 체포·구출 수를 대조한다. 12경기, 피어 48행인지 확인한다. 중단된 방은 결과에서 빠질 수 있으므로 각 폴더의 로그와 TIMEOUT 여부도 확인한다.


## 19 버전의 호송 전용 검사

경기용 코드와 집계기는 각 빌드에서 골목과 테라스 차단봉 좌표를 읽는다. 기존 경기의 좌표는 변경 전 씬에서만 재현한다. 19 버전의 별도 호송 검사는 위 명령에서 처음 빌드하기 전에 아래 두 파일을 임시 프로젝트로 추가 복사한다.

```bash
cp "$src/../../CafePhase1/EscortTrials.cs" "$src/../../CafePhase1/ReplayEast.cs" Assets/
```

빌드 후 아래 명령으로 각각 새 방에서 실행한다. 호스트 로그에서 TRIAL과 REPLAY를 확인한다. 두 모드의 초기 위치 지정 및 호송 상태 설정은 동선 검사 전용이다. 자동 경기 승패 집계 폴더에는 넣지 않는다.

```bash
bash rooms.sh escort 19500 1 20
bash rooms.sh stuck 19600 1 21
grep '^TRIAL' escort/20-h.csv
grep '^REPLAY' stuck/21-h.csv
```

## 20 버전의 공원·상점 검사

A·B는 카페의 기존 두 창과 두 차단봉을 계속 목표로 사용한다. C는 기존 북쪽 분산 출발이다. 집계기는 상점 동창과 양쪽 주차장도 따로 인식한다. 22번 검사를 실행하려면 위 절차에서 빌드 전에 아래 파일을 임시 프로젝트로 복사한다.

```bash
cp "$src/../../ParkPhase2/ParkChecks.cs" Assets/
```

빌드 후 아래 순서로 실행한다. 검사 22번은 각 위치에서 이동 입력을 주기 전에 서버가 참가자를 배치한다. 30~33번은 실제 경기에서 도둑의 초반 목적지를 새 통로로 지정한다. 양쪽 모두 A·B·C 결과에서 제외한다.

```bash
bash rooms.sh passes 19790 1 22
grep '^CHECK' passes/22-h.csv
bash rooms.sh park 19830 1 30 31 32 33
python3 report.py park
```

20 버전 최초 측정에서 B4의 종료 기록이 누락됐다. 이 경우에만 새 방에서 `bash rooms.sh retry 19800 1 7`로 B4를 다시 실행한 뒤 `python3 report.py`로 집계한다. 유효한 B4가 두 번 들어가거나 참가 결과가 하나라도 빠지면 집계를 통과하지 못한다.

## 21 버전 동쪽 주차장

버전 21에서 기본 명령으로 기존 전략 12경기를 재현할 수 있다. 아래 명령으로 동쪽 주차장 출발 조건 16경기를 별도 집계한다. 처음 실행할 때 사용하지 않은 폴더 이름과 포트가 필요하다.

```bash
bash rooms.sh tuning 20300 4 40 41 42 43
python3 report.py tuning
```

각 방은 같은 출발 경로에서 네 번 재경기한다. 게임의 경찰 순환 규칙을 유지한다. 40번 방부터 순서대로 화단 사이, 차단물, 택시 오른쪽, 차단물을 선택한다. 41번과 43번은 상점과 공원 담당 도둑의 이동 방향 및 경찰의 순찰 순서가 다르다. 플레이어는 준비 시간에 출발 지점으로 걸어가며 위치를 강제로 설정하지 않는다.

- 별도 검사에서는 테스트용 입력 코드가 준비 단계에서만 네 참가자에게 같은 설정을 적용한다. L은 기존 능력치, S는 경찰 속도만 변경, C는 재사용 시간만 변경, T는 두 값 모두 변경한 조건이다. 각 방의 첫 조건을 하나씩 뒤로 돌려 모든 조건을 1~4회차에 한 번씩 배정한다. 일반 경기 A·B·C에서는 설정을 덮어쓰지 않는다.
- `rules.csv`는 준비 시점의 실제 설정이다. `attempts.csv`는 호스트에서 체포 가능 시각이 갱신된 순간과 누적 체포 수를 기록한다. 재사용 시간이 바뀌는 경우에만 시도를 세고 관측된 연속 시도의 간격을 검사한다. 같은 경기의 참가자 네 명이 같은 설정과 결과를 기록해야 한다.
- `python3 report.py`의 C는 기존 북쪽 분산 출발이다. `python3 report.py tuning`의 C는 체포 재사용 시간만 변경한 경우다. 두 결과는 각각 `results`, `tuning-results`로 구분한다.

## 22 버전 경찰 스태미나

위 기본 절차에서 개발 빌드 전에 아래 검사 파일도 임시 프로젝트에 복사한다.

```bash
cp "$src/../../PoliceStamina/StaminaTrial.cs" Assets/
```

기본 12경기와 별도로 주차장 출발 4경기와 소진·회복 전용 검사를 실행한다. 50~53번은 기존 40~43번과 같은 초반 이동 목표를 사용한다. 네 방 모두 게임에 저장한 능력치로 실행하며 버전 21의 T1~T4와 비교한다.

```bash
bash rooms.sh east 21100 1 50 51 52 53
python3 report.py east
bash rooms.sh probe 20800 1 23
bash rooms.sh remote 20850 1 23
bash rooms.sh owner 20900 1 23
cp "$src/../../PoliceStamina/probe.py" .
python3 probe.py probe remote owner
```

23번 전용 검사에서만 시작할 때 경찰 한 명을 서쪽 끝 직선 구간에 배치한다. 첫 경찰은 게임에서 임의로 배정하므로 폴더 이름과 경찰의 호스트 여부는 무관하다. 게임 설정을 변경하지 않고 키 입력에 해당하는 이동 요청을 보낸다. 이 방 세 개는 승패 집계에 포함하지 않는다. `energy.csv`는 호스트가 약 0.2초 간격으로 기록한 본경기 경찰의 잔량, 지면 이동 상태와 호송 여부다.

## 23 버전 북쪽 주택·정비소

기본 절차는 버전 23에서 창 통과 검사에 쓰는 두 파일도 임시 프로젝트로 복사한다. 기본 12경기와 다음 세 묶음을 같은 빌드로 실행한다. 장시간 실행할 때 Mac이 잠자기에 들어가지 않도록 한다.

```bash
bash rooms.sh east 22300 1 50 51 52 53
python3 report.py east
bash rooms.sh north 22400 1 60 61 62 63
python3 report.py north
bash rooms.sh checks 22500 1 24
python3 "$src/../../NorthPhase3/collect.py"
```

- 50~53번은 버전 22의 주차장 출발 조건이다. 60~63번은 도둑 둘에게 각각 주택과 정비소 서창을 첫 목표로 지정한다. 나머지 한 명은 상점으로 간다. 15초가 지나거나 목표를 마치면 일반 행동을 따른다. N1은 두 곳 모두 퇴장, N2는 주택 진입, N3은 정비소 진입, N4는 두 곳 모두 진입이다. 위치 기록의 창 열림 값에 주택 8, 정비소 16을 추가했다.
- 24번은 통과와 점유 검사 전용이다. 매 조건의 시작 위치와 점유자를 서버가 배치한다. 검사 결과는 `checks/passes.csv`와 `checks/occupancy.csv`에서 확인한다. 승패 집계에서 제외한다.
- `results`, `east-results`, `north-results`는 각각 기본 경기, 주차장, 북쪽 결과다. [보관된 기록](../../NorthPhase3/README.md)은 프로젝트 루트에서 `python3 docs/qa/NorthPhase3/compare.py`로 재검사할 수 있다.

주택 북문 앞 호송을 추가 확인하려면 같은 임시 프로젝트에서 아래 순서로 실행한다. 방 11의 분산 출발 두 판을 추가로 진행한다. 기존 C2와 결과를 합치지 않는다.

```bash
bash rooms.sh c2repeat 23700 2 11
python3 "$src/../../NorthPhase3/escort.py"
```
