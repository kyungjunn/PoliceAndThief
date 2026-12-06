# ThiefTag

경찰 1명과 도둑 3명이 참여하는 Unity 멀티플레이 추격 게임입니다.

## 실행

Unity 6000.3.10f1에서 프로젝트를 엽니다. 새로 복제했다면 MINIMO Starter Pack을 원본 GUID를 유지해 `Assets/Minimo`에 임포트하세요. 클래식 맵에서 사용하는 ZENRIN 도시·차량 모델과 텍스처는 [MIT 라이선스](docs/ZENRIN-LICENSE.txt)와 함께 저장소에 포함됩니다.

`Assets/Scenes/Bootstrap.unity`에서 시작합니다. 한 명이 방을 만들고 나머지 세 명은 호스트 IPv4 주소로 참가합니다. 같은 컴퓨터에서는 `127.0.0.1`을 사용합니다. 에디터 4인 실행 시 Play Mode 시나리오에서 **Classic 4 Editor Players**를 선택합니다.

## 화면과 카메라

`Bootstrap`은 네트워크 세션과 입력 이벤트를 유지합니다. 실제 시작 화면은 `Intro`이며, 에디터에서 이 씬을 직접 열어도 플레이할 수 있습니다. 방에 접속하면 `TeamLobby`, 경기가 시작되면 `Classic_Blockout`으로 이동합니다.

`Assets/Prefabs/UI/Canvases`의 `IntroCanvas`, `TeamLobbyCanvas`, `MainCanvas`를 Prefab Mode에서 열어 각 화면의 배치를 편집할 수 있습니다. 세 캔버스 모두 Screen Space – Overlay와 1920×1080 기준 해상도를 사용합니다. 인트로와 로비의 카메라는 고정되어 있고 경기의 독립된 `Chase Camera`가 로컬 플레이어를 따라갑니다.

## 프리팹

- `UI/Canvases`에는 화면별 캔버스, `UI/Controls`에는 버튼과 주소 입력칸, `UI/Panels`에는 배경과 슬롯 등 공통 UI를 둡니다.
- `Players`에는 `BasePlayer`와 경찰·도둑 Variant를 둡니다.
- `Gameplay`에는 구출 장치와 감옥 창살, `Environment`에는 도로 표시와 공원 소품을 둡니다.

[게임 기획서](docs/GameDesign.md)
