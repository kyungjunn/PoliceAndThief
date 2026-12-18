# ThiefTag

**4~8명이 함께하는 3D 멀티플레이 추격 게임**입니다. 경찰은 도둑을 체포해 감옥까지 호송하고, 도둑은 도시의 지름길과 은신처를 활용해 추격을 피하며 수감된 동료를 구출합니다.

| 8인 방 세팅 | 경기 화면 · 경찰 1명과 도둑 7명 |
|---|---|
| ![대도시와 경찰 3명을 선택한 방 세팅](docs/qa/ClassicRooms/screens/panel-1280x720-8.png) | ![도둑 7명의 상태를 보여 주는 경기 화면](docs/qa/ClassicRooms/screens/hud-1920x1080-8.png) |

## 실행과 접속

1. Unity **6000.3.10f1**에서 프로젝트를 엽니다. 처음 복제했다면 아래 [외부 에셋](#외부-에셋)을 준비하세요.
2. [Bootstrap](Assets/Scenes/Bootstrap.unity) 씬에서 플레이하고 한 명이 방을 만듭니다. 나머지 참가자는 호스트의 IPv4 주소를 입력합니다. 같은 컴퓨터에서는 `127.0.0.1`을 사용합니다.
3. 방장이 **방 세팅**에서 맵과 경찰 수를 정합니다. 방장을 포함해 4명 이상 입장하고 방장 외 참가자가 모두 준비하면 방장이 경기를 시작할 수 있습니다.

참가자 전원이 같은 빌드를 사용하세요. 네트워크 호환 버전은 **28**이며 경기 도중에는 입장할 수 없습니다. 에디터에서 4인으로 실행하려면 Play Mode 시나리오에서 **Classic 4 Editor Players**를 선택합니다.

## 클래식 방 세팅

**소도시**와 **대도시** 모두 아래 11가지 팀 구성을 지원합니다. 일반 빌드는 두 맵 중 랜덤으로, 에디터와 개발 빌드는 대도시로 기본 설정됩니다.

| 참가자 | 선택 가능한 경찰 수 | 경찰 대 도둑 |
|---|---|---|
| 4명 | 1명 | 1:3 |
| 5명 | 1~2명 | 1:4, 2:3 |
| 6명 | 1~2명 | 1:5, 2:4 |
| 7명 | 1~3명 | 1:6, 2:5, 3:4 |
| 8명 | 1~3명 | 1:7, 2:6, 3:5 |

- 팀 로비는 [4명까지 한 줄](docs/qa/ClassicRooms/screens/lobby-1280x720-4.png)이고 [5명부터 아래에 네 칸](docs/qa/ClassicRooms/screens/lobby-1920x1080-5.png)이 추가됩니다. 인원이 4명으로 줄면 한 줄로 돌아갑니다.
- 맵이나 경찰 수를 변경해 적용하면 준비가 해제됩니다. 취소하거나 같은 설정을 다시 적용하면 준비 상태가 유지됩니다. 퇴장으로 경찰 수가 상한을 넘으면 서버가 자동으로 조정합니다.
- 방장은 경찰 수를 정하고 서버가 역할을 배정합니다. 경찰을 맡은 횟수가 적은 참가자를 우선하며, 동률이면 직전 경기에서 경찰을 맡지 않은 참가자를 우선합니다.

## 경기 규칙과 조작

준비 **10초** 후 최대 **5분** 동안 추격합니다. 모든 도둑이 수감되거나 이탈하면 경찰이 승리합니다. 시간이 끝날 때 수감되지 않은 도둑이 한 명이라도 남아 있으면 도둑이 승리합니다. 호송 중인 도둑도 여기에 포함됩니다. 마지막 경찰이 이탈하면 경기는 무효가 됩니다.

| 역할 | 입력 | 동작 |
|---|---|---|
| 공통 | WASD · Shift · Ctrl | 이동 · 스태미나를 쓰는 질주 · 무음 걷기 |
| 공통 | E · 이동 + Space | 문과 창문 조작 · 열린 창문이나 표시된 장애물 넘기 |
| 경찰 | 좌클릭 · E | 전방의 도둑 체포 · 감옥 앞 노란 원에서 한 명씩 수감 |
| 도둑 | Q · T | 지상에서 3m 슬라이딩(재사용 12초) · 옷장이나 책상에 숨기 및 나오기 |
| 도둑 | E 길게 · G | 외곽 장치 해킹 또는 동료 구출 · 수감 중 구조 요청 |

### 체포와 호송

체포를 시도한 경찰은 성공 여부와 관계없이 **경찰 1명일 때 4초, 2명일 때 6초, 3명일 때 8초**를 기다려야 다시 시도할 수 있습니다. 대기시간은 경찰마다 따로 적용하며 경기 중 이탈이 있어도 시작 시 정한 경찰 수를 기준으로 합니다.

여러 경찰이 같은 순간에 한 도둑을 노리면 가까운 경찰이 우선합니다. 각 경찰은 여러 도둑을 호송할 수 있으며, 호송 인원에 따른 감속과 집단 탈출 판정은 경찰별로 처리합니다. 경찰이 이탈하면 해당 경찰이 호송하던 도둑만 풀려납니다.

### 협동 구출

외곽 장치에서 E를 길게 눌러 셔터를 엽니다. 완전히 열린 뒤 경찰서 측면 조작점에서 E를 길게 눌러 개방 시간이 끝나기 전에 가장 오래 수감된 동료 한 명을 구출하세요. 두 단계를 서로 다른 도둑이 맡아도 됩니다.

| 경기 시작 시 경찰 수 | 외곽 해킹 | 셔터 개방 시간 | 직접 구출 | 다음 구출까지 대기 |
|---:|---:|---:|---:|---:|
| 1명 | 3.5초 | 18초 | 3초 | 4초 |
| 2명 | 1.8초 | 30초 | 1.2초 | 1.5초 |
| 3명 | 1초 | 35초 | 0.8초 | 1.2초 |

경기 중 경찰이 나가도 해당 경기의 구출 시간은 유지됩니다. 두 측면 조작점은 대기시간을 공유합니다. 석방 직후 3초간 이동 속도가 15% 증가하며 즉시 다시 체포될 수 있습니다.

### 은신과 교란

옷장 앞에서 E로 문을 열고 T로 숨은 뒤 E로 닫습니다. 경찰은 옷장을 열어 도둑이 보이면 체포할 수 있습니다. 소도시 서쪽 상점에서는 도둑이 E로 사이렌을 작동해 추적을 교란하고 경찰이 E로 끌 수 있습니다.

## 씬과 네트워크 구조

Unity Netcode for GameObjects **2.13.3**과 Unity Transport를 사용합니다. 호스트가 이동·체포·수감·구출과 승패를 판정합니다. 방장 권한을 위임해도 네트워크 호스트는 유지됩니다.

- `Bootstrap`은 네트워크 세션과 `RoundController`를 유지합니다. `Intro`에서 방을 만들거나 참가하면 `TeamLobby`가 열립니다.
- 서버는 경기 시작 명단을 확정하고 `InGame`과 선택한 맵을 차례로 추가 로드합니다. 각 씬의 로드 완료 명단을 시작 명단과 대조합니다. 로딩이나 준비 중 이탈하면 로비로 돌아갑니다.
- `InGame`은 경기 화면과 추적 카메라를 관리합니다. [소도시](Assets/Scenes/Classic_Blockout.unity)와 [대도시](Assets/Scenes/ExpandedCity_Test.unity) 씬에는 지형, 상호작용 장치, 경찰서, 스폰 및 석방 지점이 있습니다.
- 경기 종료 화면에서 팀과 개인의 체포·수감·구출 기록을 확인할 수 있습니다. 재경기 시 서버가 맵과 경기 씬을 차례로 내리고 로비에서 새 명단을 받습니다.

<details>
<summary>프리팹과 맵 편집</summary>

- [화면별 캔버스](Assets/Prefabs/UI/Canvases)의 IntroCanvas, TeamLobbyCanvas, MainCanvas는 1920×1080 기준 Screen Space Overlay를 사용합니다. 공통 버튼과 슬롯은 UI/Controls와 UI/Panels에서 편집합니다.
- [플레이어 프리팹](Assets/Prefabs/Players)은 BasePlayer와 경찰·도둑 Variant로 구성됩니다. [클래식 설정](Assets/Data/Classic.asset)에서 기본 수치와 지원 맵을 관리합니다.
- 새 맵은 ClassicArena에 스폰·경찰서·구출 참조를 연결하고 Build Settings와 RoundConfig.maps에 등록합니다. [경찰서](Assets/Prefabs/Gameplay/PoliceStation.prefab)를 옮기면 해당 인스턴스의 위치 마커를 연결하세요.
- 충돌 구조를 바꾼 뒤에는 **Tools → ThiefTag → Bake classic release routes**로 석방 경로를 갱신하고 **Check classic map scale**로 주요 지점 사이의 보행 거리를 확인합니다.

</details>

## 외부 에셋

원본 GUID를 유지해 MINIMO Starter Pack은 `Assets/Minimo`, 카페 가구는 `Assets/LowPolyInteriorsFree`에 임포트하세요. 도시 환경에는 Elementary Dungeon Pack Lite, Mini World Studio City Starter Pack, Rozity Urban Props Pack을 사용합니다. ZENRIN 도시·차량 모델과 텍스처는 [MIT 라이선스](docs/ZENRIN-LICENSE.txt)와 함께 저장소에 포함됩니다.

## 검증 기록

macOS에서 참가자별로 Unity 프로세스를 실행해 **두 맵의 22개 팀 조합**을 검증했습니다. 참가자 기록 **142건**에서 같은 경기의 맵·역할·승패·팀 통계가 모두 일치했습니다. 조합 검사는 위치와 입력을 제어한 기능 테스트입니다. 실제 이동 봇을 사용한 대도시 5인 경기와 경찰 역할 순환 결과는 별도로 기록했습니다.

- [4~8인 검증 결과·예외 처리·실행 화면·재현 방법](docs/qa/ClassicRooms/README.md)
- [대도시 전용 이동 봇 66경기 · 정원과 경찰 수별 승률 및 구출률](docs/qa/ClassicBalance/expanded/README.md)
- [경찰 1·2·3명 체포 대기시간 4·6·8초 적용 전후 · 44경기씩 비교](docs/qa/ClassicBalance/arrest/README.md)
- [경찰 인원별 구출 시간 조정 전후 · 44경기씩 비교](docs/qa/ClassicBalance/rescue/README.md)
- [조정 전 이동 봇 44경기 · 팀 구성별 승률, 경기 시간, 구출률과 북문 호송 지연](docs/qa/ClassicBalance/README.md)
- [대도시 초기 배치](docs/ExpandedCity.md) · [시야와 구출 동선 조정 후 재경기](docs/qa/ExpandedMatches/retune/README.md)
- [소도시 평면도](docs/ClassicCityV3.md) · [실내와 은신](docs/ClassicCityInteriorAndHiding.md) · [카페 지름길](docs/ClassicCafeTraversal.md) · [협동 구출](docs/ClassicJailV2.md)
- [카페](docs/qa/CafePhase1/README.md) · [공원](docs/qa/ParkPhase2/README.md) · [동쪽 주차장](docs/qa/EastParking/README.md) · [북쪽 창문](docs/qa/NorthPhase3/README.md) · [경찰 스태미나](docs/qa/PoliceStamina/README.md)
- [초기 게임 기획서](docs/GameDesign.md)
