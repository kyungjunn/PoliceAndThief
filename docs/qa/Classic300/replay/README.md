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
