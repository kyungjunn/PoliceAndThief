# ThiefTag

경찰 1명과 도둑 3명이 참여하는 Unity 멀티플레이 추격 게임입니다.

## 실행

Unity 6000.3.10f1에서 프로젝트를 엽니다. 새로 복제했다면 MINIMO Starter Pack을 원본 GUID를 유지해 `Assets/Minimo`에 임포트하세요. 클래식 맵에서 사용하는 ZENRIN 도시·차량 모델과 텍스처는 [MIT 라이선스](docs/ZENRIN-LICENSE.txt)와 함께 저장소에 포함됩니다.

`Assets/Scenes/Bootstrap.unity`에서 시작합니다. 한 명이 방을 만들고 나머지 세 명은 호스트 IPv4 주소로 참가합니다. 같은 컴퓨터에서는 `127.0.0.1`을 사용합니다. 에디터 4인 실행 시 Play Mode 시나리오에서 **Classic 4 Editor Players**를 선택합니다.

## 화면과 카메라

`Bootstrap`은 네트워크 세션과 입력 이벤트를 유지합니다. 실제 시작 화면은 `Intro`이며, 에디터에서 이 씬을 직접 열어도 플레이할 수 있습니다. 방에 접속하면 `TeamLobby`가 열립니다. 방장이 경기를 시작하면 서버가 `InGame`을 Additive로 로드하고, 참가자 전원이 로드를 마치면 선택된 `MapData.sceneName`의 맵을 추가로 로드합니다. 네 피어가 맵 로드를 마친 뒤 준비 시간이 시작됩니다.

`InGame`은 경기 중 활성 씬이며 `MainCanvas`와 `Chase Camera`를 소유합니다. `Classic_Blockout`은 지형·구조물, 문·은신처, 경찰서·구출 장치, 스폰·석방 마커와 맵 설정을 소유합니다. 로비에서도 필요한 NGO 세션과 `RoundController`는 `Bootstrap`에 유지됩니다. 재경기 시 서버가 맵과 인게임 씬을 차례로 언로드합니다. 학교 등 같은 규칙의 맵을 추가하려면 맵 씬에 `ClassicArena`의 필수 경찰서·스폰·구출 참조를 설정하고 Build Settings 및 `RoundConfig.maps`에 새 `MapData`를 등록하세요.

`Assets/Prefabs/UI/Canvases`의 `IntroCanvas`, `TeamLobbyCanvas`, `MainCanvas`를 Prefab Mode에서 열어 각 화면의 배치를 편집할 수 있습니다. 세 캔버스 모두 Screen Space – Overlay와 1920×1080 기준 해상도를 사용합니다. 인트로와 로비의 카메라는 고정되어 있고 경기의 독립된 `Chase Camera`가 로컬 플레이어를 따라갑니다.

## 프리팹

- `UI/Canvases`에는 화면별 캔버스, `UI/Controls`에는 버튼과 주소 입력칸, `UI/Panels`에는 배경과 슬롯 등 공통 UI를 둡니다.
- `Players`에는 `BasePlayer`와 경찰·도둑 Variant를 둡니다.
- `Gameplay`에는 구출 장치와 감옥 창살, `Environment`에는 도로 표시와 공원 소품을 둡니다.

## 클래식 도시 V3

[맵 배치와 건물 평면도, 4인 실행 검증](docs/ClassicCityV3.md)에서 구역별 동선과 성능 측정을 확인할 수 있습니다. 동쪽 주차장과 경찰 능력치를 조정한 빌드의 네트워크 호환 버전은 21입니다. 같은 버전으로 접속하세요.

[카페 1차 개선과 4인 재검증](docs/qa/CafePhase1/README.md)에서 동문 호송길과 새 차단봉 위치를 확인할 수 있습니다.

준비 10초 후 **5분** 동안 추격합니다. 경찰이 도둑을 모두 수감하면 일찍 끝납니다. [카페 동선과 배치도](docs/ClassicCafeTraversal.md)에서 지름길 위치를 확인할 수 있습니다.

- **E**로 카페 동·서쪽과 상점 동쪽의 청록색 창을 열고 닫습니다. 열린 창을 향해 이동하면서 **Space**로 넘습니다. 다른 사람이 통과하는 동안에는 닫을 수 없습니다.
- 경찰과 도둑 모두 **이동 + Space**로 중앙 공원의 화단 두 곳과 경찰서 바깥 차단물 두 곳을 넘을 수 있습니다. 청록색 위쪽 화살표를 향해 뛰세요.
- 도둑은 지상에서 **Q**로 3m를 슬라이딩합니다. 재사용 시간은 12초입니다. 카페 골목·테라스와 경찰서 양쪽 주차장의 노란 화살표 아래를 통과할 수 있습니다.

[2차 동선과 4인 경기 결과](docs/qa/ParkPhase2/README.md)에서 새 통로의 위치와 양방향 통과 검사를 확인할 수 있습니다.

[동쪽 주차장과 경찰 밸런스 테스트](docs/qa/EastParking/README.md)에서 경로별 결과를 비교할 수 있습니다. 동쪽 주차장 출구에서는 서쪽 차단물을 넘거나, 화단 사이로 꺾거나, 택시 오른쪽을 따라 카페로 달릴 수 있습니다.

경찰의 걷기 속도는 5.8m/s, 달리기 속도는 6.6m/s입니다. 체포를 시도하면 성공 여부와 관계없이 4초 뒤에 다시 시도할 수 있습니다. 도둑은 5.5m/s로 걷고 체력이 있을 때 7.5m/s로 달립니다.

청록색 문턱의 주택·상점·카페·정비소를 통과할 수 있습니다. 도둑은 서쪽 상점 안의 SIREN 앞에서 E로 3초 동안 소음을 내고, 경찰은 작동 중 E로 끌 수 있습니다. 재사용 간격은 25초입니다. Ctrl 무음 이동과 기존 구출 조작은 유지됩니다.

`Classic_Blockout`은 남쪽 경찰서와 도시 공원으로 구성됩니다. 서쪽 산책길과 동쪽 카페 골목의 장치는 북쪽 순환로로 연결됩니다. 맵을 다른 체크아웃에서 열 때는 Elementary Dungeon Pack Lite, Mini World Studio City Starter Pack, Rozity Urban Props Pack의 원본 GUID를 유지해 임포트하세요.

[PoliceStation.prefab](Assets/Prefabs/Gameplay/PoliceStation.prefab)에는 이중문, 수감 원, 좌우 구출 위치와 석방 위치가 들어 있습니다. 새 맵에서 경찰서를 회전하거나 옮길 때는 프리팹 루트를 배치하고 해당 인스턴스의 위치 마커를 `ClassicArena`에 연결하세요. 자유 도둑이 외곽 장치에서 E를 3초 유지하면 검은 셔터가 열립니다. 완전히 열린 뒤 25초 안에 경찰서 측면 조작점에서 E를 2.5초 유지하면 가장 오래 수감된 동료 한 명이 석방됩니다. 두 단계를 서로 다른 도둑이 맡을 수 있습니다.

수감자는 유치장 안에서 WASD로 이동하고 G로 자유 상태 동료에게 구조 요청을 보낼 수 있습니다. 석방된 도둑은 3초간 이동속도가 15% 증가하며 즉시 재체포될 수 있습니다.

[V2.0 구현 순서와 검증 기록](docs/ClassicJailV2.md)에서 서버 판정과 4인 시나리오 결과를 확인할 수 있습니다. 맵 충돌 구조를 수정한 뒤에는 **Tools → ThiefTag → Bake classic release routes**로 석방 경로 데이터를 갱신하세요. **Tools → ThiefTag → Check classic map scale**에서 수감 원과 각 장치 사이, 좌우 구출 지점 사이의 보행거리를 확인할 수 있습니다.

모든 건물의 출입문은 경찰과 도둑 모두 E로 조작합니다. 문을 바라보면 손잡이를 따로 조준할 필요 없이 반대편으로 열립니다. 문이 막혔다는 안내가 뜨면 문짝이 회전할 공간을 비워 주세요. 호송 중에도 건물 출입문을 사용할 수 있습니다.

- **E**로 옷장의 양쪽 문을 함께 열고 닫습니다. 도둑은 옷장 안에서도 문만 조작할 수 있습니다. 경찰은 옷장을 열어 도둑이 보이면 좌클릭으로 체포합니다.
- 도둑은 열린 옷장이나 책상 앞에서 **T**로 숨고, 다시 **T**로 나옵니다. 옷장에 들어가도 문은 열려 있으므로 숨은 뒤 **E**로 닫으세요. 닫힌 옷장에서 **T**를 누르면 문과 출구가 안전할 때 문을 열고 나옵니다.

카페 가구는 `Assets/LowPolyInteriorsFree`에 원본 GUID를 유지해 임포트하세요. 프로젝트 소유 프리팹과 원본 의존성, 검사 항목은 [카페 구현 및 검증 기록](docs/ClassicCityInteriorAndHiding.md#실제-구현-기록)에 정리했습니다.

[게임 기획서](docs/GameDesign.md)
