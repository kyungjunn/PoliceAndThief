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

## 클래식 도시 공원

`Classic_Blockout`은 남쪽 경찰서와 도시 공원으로 구성됩니다. 서쪽 산책길과 동쪽 카페 골목의 장치는 북쪽 순환로로 연결됩니다. 맵을 다른 체크아웃에서 열 때는 Elementary Dungeon Pack Lite, Mini World Studio City Starter Pack, Rozity Urban Props Pack의 원본 GUID를 유지해 임포트하세요.

[PoliceStation.prefab](Assets/Prefabs/Gameplay/PoliceStation.prefab)에는 이중문, 수감 원, 좌우 구출 위치와 석방 위치가 들어 있습니다. 새 맵에서 경찰서를 회전하거나 옮길 때는 프리팹 루트를 배치하고 해당 인스턴스의 위치 마커를 `ClassicArena`에 연결하세요. 자유 도둑이 외곽 장치에서 E를 3초 유지하면 검은 셔터가 열립니다. 완전히 열린 뒤 25초 안에 경찰서 측면 조작점에서 E를 2.5초 유지하면 가장 오래 수감된 동료 한 명이 석방됩니다. 두 단계를 서로 다른 도둑이 맡을 수 있습니다.

수감자는 유치장 안에서 WASD로 이동하고 G로 자유 상태 동료에게 구조 요청을 보낼 수 있습니다. 석방된 도둑은 3초간 이동속도가 15% 증가하며 즉시 재체포될 수 있습니다.

[V2.0 구현 순서와 검증 기록](docs/ClassicJailV2.md)에서 서버 판정과 4인 시나리오 결과를 확인할 수 있습니다. 맵 충돌 구조를 수정한 뒤에는 **Tools → ThiefTag → Bake classic release routes**로 석방 경로 데이터를 갱신하세요. **Tools → ThiefTag → Check classic map scale**에서 수감 원과 각 장치 사이, 좌우 구출 지점 사이의 보행거리를 확인할 수 있습니다.

동쪽 카페의 남쪽 정문과 동쪽 후문은 경찰·도둑 모두 E로 조작합니다. 도둑은 작업실 책상에서 E로 숨고 같은 키로 나옵니다. 홀의 옷장에서는 E로 문을 열고, 열린 문 앞에서 E로 숨습니다. 옷장 안에서 문이 열려 있으면 E로 닫고, 닫혀 있으면 E로 나옵니다. 경찰은 E로 옷장을 열고 닫을 수 있고, 시야에 들어온 도둑은 기존 좌클릭으로 체포합니다. 호송 중에도 건물 출입문을 사용할 수 있습니다.

카페 가구는 `Assets/LowPolyInteriorsFree`에 원본 GUID를 유지해 임포트하세요. 프로젝트 소유 프리팹과 원본 의존성, 검사 항목은 [카페 구현 및 검증 기록](docs/ClassicCityInteriorAndHiding.md#실제-구현-기록)에 정리했습니다.

[게임 기획서](docs/GameDesign.md)
