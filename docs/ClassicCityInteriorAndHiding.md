# ThiefTag — 클래식 도시 맵 실내 진입 및 은신 시스템

> 현재 조작과 판정은 [옷장 수동 개폐 개정](#옷장-수동-개폐-개정)을 따른다. 아래 초기 기획과 180초 시험은 당시 수색 규칙의 기록이다.
- 문서 상태: 기획 원안 및 동쪽 카페 구현 기록 (2026-12-11)
- 이미지: `docs/images/`의 PNG 7개를 함께 유지. 아래 평면도·구조도는 실제 씬 캡처가 아닌 구현용 개념도이며 실제 좌표와 규격은 로컬 씬에서 검증한다.
- 대상: PoliceAndThief / `Classic_Blockout`
- 기준: Unity 6000.3.10f1, NGO 2.13.3, URP 17.3.0, namespace CatchMe
- 목표: 기존 4인 추격·호송·이중 보안 감옥·구출·재경기 구조를 유지하면서 실내 추격, 시야 차단, 은신 및 수색 추가.
- 참조: [README](https://github.com/kyungjunn/PoliceAndThief/blob/main/README.md), [RoundController](https://github.com/kyungjunn/PoliceAndThief/blob/main/Assets/Scripts/Gameplay/RoundController.cs), [ChasePlayer](https://github.com/kyungjunn/PoliceAndThief/blob/main/Assets/Scripts/Player/ChasePlayer.cs), [ThirdPersonControls](https://github.com/kyungjunn/PoliceAndThief/blob/main/Assets/Scripts/Player/ThirdPersonControls.cs), [Notion portfolio](https://app.notion.com/p/432261fc4ea681fbb6c8cf4d7dd7c562). 로컬 최신 브랜치 및 실제 씬/에셋은 Codex가 먼저 확인할 것. 신규 클래스명/수치는 제안이며 기존 관례 우선.

## 1. 기획 목표

- 도둑: 건물 진입 → 시야 끊기 → 도주/은신 선택 → 경찰 이탈 후 탈출·구출 복귀.
- 경찰: 출입구 확인 → 실내 추적 → 옷장 수색 및 책상 확인 → 기존 체포·호송.
- 숨기 자체에 무적 시간, 시간 추가, 자동 승리 효과 없음. 숨어 있는 도둑도 자유 상태로 승패 판단.
- 기존 준비 10초, 경기 180초, 경찰 1명/도둑 3명, Q 대시, Ctrl 무음 이동, 감옥 해킹 E 3초/구출 E 2.5초 유지.

## 2. 맵 설계

기존 남쪽 경찰서, 서쪽 산책길 장치, 동쪽 카페 골목 장치, 북쪽 순환로 유지. 최초 1개 건물(동쪽 카페/사무실 후보)에 구현하고 검증 후 북쪽 소형 주택과 서쪽 상점 등으로 확장. 실제 건물 위치는 씬에서 조사해 결정. 감옥과 구출 동선을 침범하지 말 것.

| 구분 | 초안 |
|---|---|
| 1차 | 1층 실내 1개, 출입구 2개, 옷장 1개, 책상 1개 |
| 확장 | 건물 총 3개, 건물별 출입구 2개, 은신처 2개 정도 |
| 초기 크기 | 약 8×10 m, 통로 1.8~2.2 m, 출입문 유효 폭 1.3~1.5 m 이상; 캡슐/호송 실제 폭 기준 조정 |
| 외관 | 기존 도시 외관과 동일한 색감/스케일, 진입 가능 문에 일관된 표식 |
| 구성 | 벽/바닥/천장/문틀/문짝/가구/입구·출구/카메라 제한/은신 마커 |

기존 도시 건물이 통짜 메시일 경우 문을 겉에 붙이는 것만으로는 진입 불가. 메시와 Collider 양쪽에 실제 개구부를 만들거나 기존 건물 한 동만 모듈형 벽체로 교체. 내부 면이 보이는 벽과 천장 사용. 2층, 창문 넘기, 별도 실내 씬, 파괴/잠금은 MVP 제외. 기존 Additive 맵 씬 안에서 직접 보행 진입.



![그림 1. 기존 도시 맵과 실내 확장 위치 개념도](images/CityMapLayout.png)



![그림 2. 건물 내부 평면도 및 출입구·은신처 위치](images/BuildingInterior.png)

## 3. 에셋

아래 후보는 이전 기획서 기준이다. 실제 스토어 표시 가격·호환 버전·구성 및 라이선스는 임포트 전에 다시 확인한다.

- 1순위 [IGS Free](https://assetstore.unity.com/packages/3d/props/furniture/low-poly-furniture-pack-free-by-igs-389770): 35개, 문/문틀/옷장 2종/컴퓨터 책상. 애니메이션 없음. 옷장 내부 및 문짝 분리 여부 직접 검증.
- [House Interior Free](https://assetstore.unity.com/packages/3d/props/interior/house-interior-free-258782), [Office Pack Free](https://assetstore.unity.com/packages/3d/props/interior/office-pack-free-258600): 같은 제작자, 주택/사무실 보충.
- [Home Interior Props Low Poly](https://assetstore.unity.com/packages/3d/props/interior/home-interior-props-low-poly-435044): 167개, URP, Unity 6000.0.32 기반.
- [DOLLHOUSE Free](https://assetstore.unity.com/packages/3d/props/interior/dollhouse-free-modular-low-poly-interiors-furniture-room-kit-411314): 300개 및 16개 데모 씬, Unity 6000.4.2 기반이므로 별도 테스트 없이는 사용 보류. 엔진 업그레이드 금지.
- [Kenney Furniture Kit](https://kenney.nl/assets/furniture-kit): 140개 CC0 모델, 공개 저장소 활용에 유리.

원본 에셋 수정 금지, 프로젝트 소유 wrapper prefab 사용. Asset Store 에셋 원본은 공개 GitHub에 재배포하지 말고 라이선스와 GUID/임포트 경로를 README에 기록. Codex가 에셋을 사용할 수 없으면 기본 Primitive로 기능 우선 검증하고 실제 에셋 경로를 요청사항으로 남길 것. 이미 임포트된 에셋 우선. 상용 무료 에셋이라도 라이선스 조건 확인.

## 4. 상호작용 규칙

| 대상 | 도둑 E | 경찰 E | 동작 |
|---|---|---|---|
| 건물 문 | 열기/닫기 | 열기/닫기 | 양쪽 사용, 잠금 없음 |
| 옷장 | 숨기 / 숨은 상태에서 나오기 | 수색 | 1인 점유, 닫힌 문으로 시야 차단 |
| 책상 | 숨기 / 나오기 | 일반 시야 확인 및 수색(동일 E 검사 가능) | 1인 점유, 몸 웅크림, 물리적 가림만 |
| 기존 감옥/장치 | 기존 홀드 유지 | 기존 수감 E | 우선 처리, 회귀 금지 |

- E 누름 에지에서 대상 하나 확정. 홀드 해킹·구출과 새 상호작용 중복 방지. 숨은 상태에서 E는 본인 은신처 탈출만. 수감/호송 대상은 새 상호작용 금지. 경찰 호송 중에는 건물 문만 허용(수감 E 우선), 수색은 불가.
- 신규 입력은 Playing + 서버 마감 전만 허용. 준비 중에도 도둑의 기존 이동은 유지하되 은신/수색/문 토글은 비활성. 문 기본 닫힘, 준비 중 진입 필요하면 시작 위치 배치로 해결.
- 거리 1.6m, 전방 반각 60도, 지면 접촉, 이동 가능한 상태, 벽/문 너머 상호작용 불가. 후보 UI는 로컬 힌트만, 서버는 요청된 target 및 거리/각도/LOS 재검증. 숨은 플레이어가 본인 은신처에서 탈출할 때만 일반 전방 검사 예외.
- HUD: `E 문 열기`, `E 숨기`, `E 나오기`, `E 수색`, `사용 중`, `출구가 막혔습니다`. 경찰에게 점유 여부를 미리 알려주지 말 것. 옷장이 차 있는지 여부는 수색 결과로만 체감.

## 5. 문

- 서버 상태 Closed → Opening → Open → Closing → Closed. 기본 전환 0.35초, 개방각 90도 또는 실제 모델 기준. 전환 중 입력 무시, 재토글 간격 0.5초. 자동 닫힘 없음.
- 고정된 hinge pivot, 문짝과 충돌체가 실제 회전. 서버가 문 진행률에 따라 Collider 갱신; 클라이언트는 서버 시각/상태로 표현. 닫기 전과 이동 중 회전 영역 점유 확인, 겹치면 닫기 거절 또는 안전하게 재개방. 호송 슬롯/캡슐도 검사. 통과/시야/카메라 레이어는 기존 쿼리 마스크를 조사해 동일한 차폐 규칙 사용. 서버 틱 Physics.SyncTransforms 적용.
- 공간 음향: 문 열기/닫기 효과음은 상태 전이당 한 번, 기본 감지거리 8m(튜닝값). 신규 접속/라운드 초기화 때 소리 중복 재생 금지. 모든 문은 동일하게 열리고 경찰을 가두는 잠금 기능 없음.



![그림 3. 문 개폐 상태와 경찰 수색 분기](images/InteractionFlow.png)

## 6. 은신 및 수색

- 상태 Normal → Hidden → Normal. 은신 시 서버에서 빈 점유권을 먼저 예약하고 입구/HideAnchor/ExitAnchor의 안전성을 검사, 실제 캐릭터를 앵커에 이동. 점유권과 플레이어 상태는 같은 서버 틱에 변경, 실패 시 예약 롤백. 입장/탈출 표현은 0.25초 내외로 처리하되 판정은 서버 확정 시점 기준. 전환 중 중복 입력 금지.
- 옷장: 실제 내부 빈 공간과 문짝이 있는 모델. 입장 후 문 닫기. 도둑의 모델을 공간 내부에 배치하고 정상적인 LOS로 가림. 경찰 E 수색 시 0.6초 고정 서버 시간 후 문이 열리고 도둑이 유효 출구로 강제 이동. 빈 옷장도 동일한 동작/소리/시간. 수색자는 거리·시야 유지, 이동/점프/체포/포커스 상실 등 기존 입력 방식과 연동해 취소 가능하게 구성(취소 시 재시작). 숨은 도둑은 자발적 이탈 가능, 수색 종료 시 이미 비었으면 빈 결과.
- 책상: 책상 밑 실제 공간 사용. 캐릭터 몸/캡슐을 웅크림에 맞게 축소하고 복구. 책상 밑이 열려 있어 보일 경우 일반 체포 가능. 책상 밑 은신이라는 이유로 체포 목록에서 일괄 제외 금지. 기존 서 있는 눈높이 기반 LOS를 은신 자세의 검사점으로 보완. 수색 시 책상 아래 실제 시야 확보 및 거리 조건 충족 후 강제 이탈. 빈 책상과 동일 UI/시간.
- 경찰 수색 성공 = 도둑 노출, 자동 수감/체포 아님. 기존 체포 버튼/쿨타임/거리/각도/시야 검증 후 호송. 닫힌 옷장은 LOS로 체포 차단, 문 열린 뒤에는 기존 판정 사용. 체포 시 반드시 은신 상태와 점유 해제 후 AttachPrisoner 호출. 면역 없음.
- 은신 중 이동/점프/질주/대시/해킹/구출 금지, 발소리 Gait.Idle, E 탈출과 제한된 카메라 회전 허용. 이동 입력/대시 잔여/홀드 입력 정리. 스태미나 회복은 기존 정책을 유지하도록 명시적으로 처리. 퇴장 후 은신 재진입 쿨타임 1.5초(초기값).
- 시간제한은 초기에는 없음. 고정 위치 수색과 제한된 은신처로 대응. 180초 경기의 과도한 캠핑이 확인되면 20~30초 이후 간헐적 소음 등 추가 옵션을 별도 검토(이번 구현 제외).
- 출구가 막힌 자발 탈출은 거절. 강제 노출/체포는 대체 출구 검사, 막힌 경우 억지 텔레포트 금지: 옷장 문을 열고 실제 앵커 위치에서 체포 가능한 노출 상태로 두거나 안전 후보 확보 후 퇴장. 상태 정리/캐릭터 충돌 복구를 일관되게 처리.



![그림 4. 은신·호송·수감 상태 전이](images/PlayerStateMachine.png)

## 7. 구조 설계

![그림 5. 서버 권한 환경 상호작용 아키텍처](images/SystemArchitecture.png)

신규 이름은 제안. 기존 코드 분리 패턴 우선. `RoundController`는 이미 partial 클래스이므로 `RoundInteraction.cs` 후보. 새 매니저를 통해 RoundController를 우회하지 말 것.

| 컴포넌트 | 책임 |
|---|---|
| InteractionResolver | E 후보 및 서버 검증, 기존 수감/구출 우선순위, 라운드별 요청 큐, 중복 방지 |
| NetworkDoor : NetworkBehaviour | 문 상태/전이 시작 서버시각, 회전/충돌체 및 표현 |
| HideSpot : NetworkBehaviour | 유형·마커·1인 점유, 수색 진행, 점유 획득/해제 |
| ChasePlayer 확장 | 서버 은신 상태 및 참조, Step 차단, Relocate/체포/수감 연동, Gait·자세·캡슐 복구 |
| ThirdPersonControls 확장 | E press routing, HUD 후보, 숨은 상태 카메라, 기존 RescueHoldInput 유지 |
| RoundConfig 또는 별도 SO | 거리, 각도, 문 전환, 수색, 재진입 쿨타임 |
| ClassicArena 확장 | 현 Additive 씬의 상호작용 객체 등록/검증, 필요 시 경로 재베이크 |

### RPC 및 복제

- Player owner RPC `RequestInteractRpc(roundId, sequence, NetworkObjectReference target, ...)` 제안. sender/owner, roundId, sequence, target spawned, scene, phase, deadline, 역할/상태, 거리/시야/방향을 서버에서 검증. 대상 선택용 추가 데이터는 서버가 신뢰하지 않음. 직접 RPC에서 즉시 텔레포트하지 않고 틱에서 확정. 스팸 제한. 한 E edge당 하나의 동작.
- `NetworkDoor`와 `HideSpot`는 서버 소유 in-scene NetworkObject. 부모 인테리어는 정적 GameObject. 중첩 NetworkObject 프리팹 제약을 확인하고 씬 배치/네트워크 등록 검증.
- DoorState 및 transition server time을 지속 복제. 숨은 플레이어의 자세/위치(기존 NetworkTransform) 및 필요한 상태 복제. 경찰용 HUD에 occupant ID, occupied flag, 숨은 위치 힌트를 직접 제공하지 않음. NGO owner-read의 owner는 해당 NetworkObject 소유자(서버 소유 HideSpot의 owner는 도둑 아님)임에 유의. 점유 ID는 서버 필드, 개인 HUD는 플레이어 owner-read 상태 또는 owner-targeted RPC. 상태는 기존 클라이언트가 정상 표현할 최소한으로 복제. Host/치트 클라이언트의 메모리 열람 방지는 이 범위에서 보장 불가.
- 수색/문 전환은 서버시간에 의해 완결. 애니메이터나 클라이언트 콜라이더 이벤트로 판정하지 않음. 모든 변경은 서버 write, Late join/재스폰/초기 state 적용 처리.

### 기존 실제 코드 통합

- `ThirdPersonControls.Update()`의 현재 E는 경찰 Deposit, 도둑 해킹/구출은 `SendInput()` 및 `WantsRescue()`에서 처리. 새 E edge 라우팅을 추가하고 구출 hold를 기존 `RescueHoldInput`과 동일한 sequence/releaseSequence 체계로 유지. 한 번 누른 E가 도중에 다른 대상으로 재사용되지 않도록 release까지 대상 고정. 기존 입력 포커스 복구 유지.
- `RoundController.Simulate()`는 현재 각 `ChasePlayer.Step()` → `Physics.SyncTransforms()` → Deposit/Arrest → UpdateEscort → UpdateRescue → 승패. 신규 요청 큐 처리 시 문/은신 입출력의 우선순위를 명시. 권장: 진행 중 문/수색 업데이트 → 이동 → SyncTransforms → 기존 체포/수감 → 호송 → 기존 구출 → 신규 E 요청 → SyncTransforms → 승패. 이미 그 틱에 기존 체포된 도둑의 은신 요청 거부. 기존 체포/구출 우선순위 및 마감 처리 보존. 수색 완료로 인한 노출은 이동 전 처리, 같은 틱의 일반 체포 판정 가능. 신규 동작은 기존 단계 전후 관계를 테스트로 고정.
- `ChasePlayer.Step()`의 Dragged/Captured 분기 전에 은신 정합성을 정리하고 정상 은신인 경우 이동 대신 Gait.Idle/은신 자세/회복만 처리. `Relocate()`는 입력·속도·Gait·Pose를 초기화하고 NetworkTransform.Teleport를 사용하므로 은신 진입/이탈 시 motor.enabled, capsule 높이, 자세를 일관되게 관리. 기존 PoseHashes 배열 enum 확장 시 인덱스 안전. 웅크림 애니메이션 부재 시 임시 자세/간단 애니메이션을 분리.
- `TryArrest()`는 기존 거리/전방각/`ClassicArena.Visible` 검사 유지하되 은신 자세의 유효 검사점 반영. `AttachPrisoner` 이전 점유 및 상태 해제. 호송 경로가 문 통과 가능하도록 기존 보정 및 폭 검증. `WantsRescue` 및 server `CanRequestRescue`도 은신 시 거절.
- `Prepare`, `Finish`, `Disconnected`, `ReturnToLobby`, scene unload 및 player despawn에서 점유/수색/문 예약/요청 큐/카메라 복구. 새 라운드마다 reset, 이전 roundId 요청 무시.

## 8. 프리팹 제안

```
Building_Interior (static)
  Exterior / InteriorWalls / Floor / Ceiling
  Door_Front (scene NetworkObject)
    Frame / Hinge / LeafMesh / LeafCollider / InteractPoint
  Door_Back (scene NetworkObject)
  HideSpot_Wardrobe (scene NetworkObject)
    Body / Hinge / LeafMesh / Colliders
    InteractPoint / HideAnchor / ExitAnchor / AlternateExit / CameraAnchor
  HideSpot_Desk (scene NetworkObject)
    Top / Legs / Colliders
    InteractPoint / HideAnchor / ExitAnchor / AlternateExit / CameraAnchor
  Props_Static
```

- 책상: 상판과 다리 분리 BoxCollider, 아래가 빈 공간. 전체 Bounds BoxCollider 금지.
- 옷장: 좌/우/뒤 벽과 문짝 Collider 분리, 내부 공간 유지, 입장/이탈 경로 및 충분한 높이 검사.
- 씬 네트워크 객체만 상태 복제, 정적 벽/소품마다 NetworkObject 추가 금지. 고정 가구 Rigidbody 불필요.
- 기존 `ThirdPersonControls.LateUpdate`의 SphereCast 마스크(현재 1)와 체포 LOS 마스크 확인. 실내 카메라 거리 2~2.5m 후보, 벽 뒤를 보지 않도록 거리 압축. 옷장 내부 시야는 틈이 실제 있는 경우에만 보이거나 제한 시점/어두운 내부로 표현; 외부 벽을 숨기지 말 것. 책상은 낮은 카메라 피벗. 탈출/강제 노출/라운드 종료 후 기존 4.5m 카메라 복원.
- 기존 씬 조명/URP 머티리얼 확인; 실내 그림자/라이트는 필요 최소한. 가구 장식은 static batching/공유 재질 활용. 동적 문/은신체는 정적 배치 제외.



![그림 6. 정적 건물 및 네트워크 프리팹 계층](images/PrefabHierarchy.png)



![그림 7. 책상·옷장 Collider 구성 비교](images/ColliderStructure.png)

## 9. 구현 순서 / 완료 기준

1. 로컬 코드·씬·레이어·현재 프리팹·임포트 상태·git diff 조사. 사용자 작업 보존. 프로젝트 버전/패키지 변경 금지.
2. 새 기능 없는 1개 실내 blockout 제작: 실제 개구부/2개 통로/천장/카메라/호송 통과. 기존 도시를 무단 전면 교체하지 말 것.
3. E 상호작용 분기와 서버 권한 문 개폐 구현. Host + 원격 클라이언트 검증.
4. 옷장 점유/은신/자발 탈출/경찰 수색/체포·호송 연동 구현. 이후 책상 자세/충돌/LOS 추가.
5. 실제 가구 모델로 치환 및 UI/음향/카메라 보완. 에셋 미존재 시 placeholder 유지 및 정확한 안내.
6. 기존 release routes bake 및 Check classic map scale 수행. EditMode/PlayMode/4인 테스트와 README·설계 문서 갱신.
7. 합격 후 건물 2개 추가는 별도 단계. 수치 플레이테스트 전 무조건 확대 금지.

| 테스트 | 기대 결과 |
|---|---|
| Host/Client 문 열기·닫기 | 모든 피어 문 상태/충돌/소리 일치, 막힌 문 안전 처리 |
| 도둑 2명이 같은 은신처에 동시 E | 단 한 명 점유, 중복 예약 없음 |
| 닫힌 옷장 벽 너머 체포/수색 | 거절 |
| 옷장 수색, 빈/찬 경우 | 동일 전반 동작, 찬 경우만 노출; 기존 체포 입력 필요 |
| 책상 아래 시야 노출 | 정상 거리/각도/LOS 충족 시 기존 체포 |
| 탈출 출구 점유, 수색 중 탈출 | 관통/텔레포트 겹침 없음, 점유 누수 없음 |
| 은신 중 입력, 발소리, 카메라 | 이동/점프/대시/구출 차단, 무음, 벽 너머 시야 없음 |
| 호송 중 문 통과 | 끼임, 벽 관통, 수감 E 오작동 없음 |
| 기존 감옥 E 홀드 및 연속 입력 | 신규 문/은신과 경합 없음; 기존 입력 순서 역전 방어 유지 |
| 마감 직전/라운드 종료/이탈/재경기 | 마감 후 요청 거부, 상태·점유·카메라 정리 |
| 4인 지연/손실 모사 (기존 35~55ms, 2%) | 상태/승패 일치, 중복 요청/이전 라운드 RPC 안전 |
| 빌드 및 플레이테스트 | 컴파일 에러/새 네트워크 경고 없음, 스폰/석방 경로 유지 |

## 10. Codex 실행 지시

이 문서와 `docs/images/` 폴더를 함께 프로젝트에 복사하고, 그림 1~7을 참고하여 기존 프로젝트를 먼저 분석한 뒤 1~6단계까지만 구현하라. 실제 클래스/경로/씬 이름을 확인하여 기존 패턴에 맞게 적용하라. 특히 현재 ThirdPersonControls의 E 입력이 해킹/구출 hold와 경찰 Deposit에 이미 사용되고 있으므로 분기 및 sequence를 유지하고 신규 E 요청이 한 번만 발생하도록 처리하라. 서버 권한으로 문, 은신, 수색을 구현하며 기존 호송/감옥/재경기 로직을 보존하라. Unity MCP가 연결되어 있다면 실제 씬 및 프리팹 구성과 Inspector 참조를 검증하라. 에셋이 없으면 기본 메시로 테스트 가능하게 만들고 필요한 임포트 목록을 알려라. Unity/NGO 버전 변경, 외부 유료 에셋 구매, 원본 에셋 공개 커밋, 기존 도시 전면 교체 금지. 실제 테스트와 실패를 구분해 기록하고 변경 파일 목록, 남은 작업, 테스트 로그, 기존 기능 회귀 결과를 보고하라. 테스트하지 못한 항목은 검증 완료로 기재하지 말라. 구현 및 테스트를 하지 않은 상태에서 포트폴리오 개발 완료 항목으로 변경하지 말라.

## 실제 구현 기록

### 설계 이미지와 씬 적용

| 설계 이미지 | 적용한 구조 |
|---|---|
| CityMapLayout | 동쪽 `City Park`의 기존 카페 위치 (17, 0, 11)를 사용했다. 기존 통짜 외관과 footprint 인스턴스를 비활성화하고 차양과 외부 서비스 벽을 보존했다. |
| BuildingInterior | 10×8m 홀과 작업실을 나눴다. 남쪽 정문과 동쪽 후문의 개구부는 각각 1.8m다. 옷장을 북서쪽, 책상을 북동쪽에 배치했다. |
| ColliderStructure | 옷장은 좌우·뒤·상판과 경첩 문판을 분리했다. 책상은 상판, 두 측면 다리, 뒤 가림판을 분리했다. Imported prefab의 전체 충돌체는 인스턴스에서 비활성화했다. |
| InteractionFlow | 출입문이 0.35초 동안 회전하며 서버가 회전 궤적의 플레이어를 검사한다. 경찰 수색은 0.6초 뒤 노출을 시도한다. 체포에는 별도 입력이 필요하다. |
| PlayerStateMachine | 소유자의 은신처 참조와 공개 웅크림 자세를 분리했다. 책상 아래에서는 낮은 검사점으로 체포 LOS를 확인한다. 점유 해제 후 기존 호송·수감 흐름을 사용한다. |
| PrefabHierarchy | `Building_Interior` 아래 정적 `Cafe_Shell`, 같은 문 프리팹의 인스턴스 2개, 옷장·책상 프리팹 각 1개가 있다. 은신처마다 상호작용·은신·카메라·기본/대체 출구 마커를 연결했다. |
| SystemArchitecture | 로컬 E 입력이 후보 하나를 선택하고 플레이어 소유자 RPC로 요청한다. 서버 라운드 틱에서 진행 중 수색·문, 이동, 기존 수감/체포·호송·구출, 신규 E 순으로 판정한다. |

### 씬과 에셋

- `Assets/Scenes/InGame.unity`의 `InGame` 루트가 카메라와 HUD를 소유한다. 서버의 NGO 씬 완료 통지 후 `MapData`가 지정한 맵을 로드한다. `Classic_Blockout`의 유일한 루트는 `Classic Arena`다. 런타임 씬 사이에 Inspector 참조를 걸지 않는다.
- `Assets/Prefabs/Environment/Interior/`의 네 프로젝트 프리팹에 원본 모델 인스턴스, 충돌체, 경첩과 마커를 구성했다. 문은 서버 시간과 상태로 각 피어에서 회전하며 기존 `LockPins.wav`를 8m 공간 음향으로 사용한다.
- 원본 임포트 경로는 `Assets/LowPolyInteriorsFree/Prefabs/`다. 모델 원본은 로컬에서 관리한다. BrokenVector의 Locker/Cabinet도 조사했다. Locker의 폭은 약 0.44m이며 전용 셰이더를 사용한다. 카페에는 URP/Lit을 쓰는 LowPolyInteriorsFree를 채택했다.
- 옷장 원본은 일체형 메시다. 원본 외관을 경첩 문판 두께에 맞추고 프로젝트 소유의 빈 몸체를 조립했다. 정문·후문은 문틀 일체형 DoorSet과 별도로 제공되는 DoorLeaf를 사용한다.

| 주요 원본 프리팹 | GUID |
|---|---|
| 02_Openings/SM_LPI_Open_DoorLeaf_01 | `bf66dc95b8a3e44789ff5ea3ee746beb` |
| 06_Storage/SM_LPI_Storage_Wardrobe_01 | `79c6d7774b559408591dab74590b1c67` |
| 19_Office/SM_LPI_Office_Desk_01 | `267bc948953dc4fb5a31fa4879e493e0` |
| 04_Seating/SM_LPI_Seat_Sofa_01 | `3392b6a2b4103473b88b24101998300d` |
| 05_Tables/SM_LPI_Table_Coffee_01 | `ff20e8b48968e443192892cb1a7fb4c0` |

### 실행 검증 · 2026-12-11

| 환경 | 실행한 검사와 결과 |
|---|---|
| Unity MCP · Edit Mode | 카메라·HUD의 씬 소속, 문짝과 경첩, 은신·카메라·기본/대체 출구 마커, 각 은신처의 캡슐 공간과 체포 시야선을 확인했다. 반복 검사는 **Tools → ThiefTag → Check classic interior**에서 실행할 수 있다. |
| 기존 경로 및 입력 | 석방 경로를 재베이크했다. 서쪽 장치까지 43.01m(7.82초), 동쪽 장치까지 53.95m(9.81초), 좌우 직접 구출 지점 간 25.28m로 기존 기준을 통과했다. 기존 구출 입력 순서 검사도 통과했다. |
| 독립 macOS 플레이어 4개 | 호스트 1명, 클라이언트 3명이 같은 테스트 빌드로 참가했다. 원격 UDP에 편도 35~55ms 지연과 2% 손실을 설정했다. 실행 중 6,157개 중 136개를 드롭했다. |
| 신규 기능 | 양쪽 출입문 상태 복제, 회전 영역 점유 시 닫기 거절, 두 도둑의 옷장 경합과 단일 점유, 닫힌 옷장 너머 체포 거절, 수색에 의한 노출, 책상 자발 탈출·재진입·수색, 책상 아래 직접 체포가 통과했다. |
| 기존 경기 | 경찰과 호송 대상이 열린 정문을 걸어서 통과했다. 수감 → 외곽 해킹 → 직접 구출이 성공했다. 마감을 앞당겨 시간 만료 승패를 네 피어에서 확인한 뒤 로비 복귀 및 2라운드를 시작했다. 문·체포·구출 카운터 초기화를 확인했다. |
| 에디터 호스트 + 독립 클라이언트 3개 | 활성 씬이 InGame인 상태에서 Unity Input System에 E 키의 누름·해제 이벤트를 넣었다. 도둑 HUD의 문 열기 → 실제 개방, 숨기 → 옷장 점유·Idle, 나오기 → 탈출을 확인했다. 다른 두 도둑이 양쪽 출구를 점유했을 때 탈출이 거절되고 ‘출구가 막혔습니다’가 표시됐다. 출구를 비운 뒤 다시 누른 E로 (13.22, 0.07, 12.54)에 나왔다. |

독립 플레이어 테스트는 준비 위치를 서버에서 지정하고 각 소유자의 입력 RPC를 통해 동작을 발생시켰다. 모든 참가자가 실제 키보드로 180초 동안 대전하는 밸런스 테스트와 공간 음향의 청취 평가는 별도 항목이다. 4인 테스트에서 나온 서버 판정과 피어별 확인 메시지는 [실행 로그 발췌](qa/ClassicInteriorFourPeers.txt)에 있다. 첫 검사에서 소파와 테이블이 옷장 앞 수색 위치와 기본 출구에 겹쳐 홀 가구를 1.36m 옮긴 후 다시 검사했다.

에디터 콘솔에는 MINIMO의 Character-01 및 Character 프리팹 임포트 결과 불일치 경고가 기록됐다. 독립 4인 플레이어 실행 로그에서 NGO 경고나 예외는 발견되지 않았다.

별도 후속 검사에서 180초 보행·은신·구출 시나리오와 정문·후문 실내외의 오디오 출력을 측정했다. 조건과 비교 결과는 [동쪽 카페 180초 플레이테스트](qa/ClassicCafePlaytest.md)에 정리했다.

## 옷장 수동 개폐 개정 · 호환 버전 17

| 대상과 역할 | 조작 |
|---|---|
| 책상 · 도둑 | T 숨기, T 나오기 |
| 책상 · 경찰 | 시야에 들어온 도둑을 기존 좌클릭으로 체포 |
| 닫힌 옷장 · 도둑 | E 옷장 열기 |
| 열린 옷장 밖 · 도둑 | E 옷장 닫기, T 숨기 |
| 옷장에 숨은 도둑 · 문 열림 | E 옷장 닫기, T 나오기 |
| 옷장에 숨은 도둑 · 문 닫힘 | E 옷장 열기, T 나오기. 출구와 문이 안전하면 닫힌 문을 열고 나온다. |
| 옷장 · 경찰 | E 옷장 열기 또는 닫기. 시야에 들어온 도둑은 별도 좌클릭으로 체포한다. |

문을 열거나 닫아도 옷장 점유자는 기존 위치에 머문다. 경찰 수색, 수색 타이머, 강제 노출 이동은 제거했다. 실제 옷장 문판이 체포 시야를 가리고, 열린 상태에서는 기존 거리·각도·시야 검사를 통과해야 체포된다. 옷장 문판이 움직일 공간을 서버에서 확인하며, 도둑이 직접 나갈 때는 바깥 충돌과 출구 점유도 확인한다.

### 이전 버전 검증 기록

수동 개폐 도입 후 독립 Unity 플레이어 4개를 편도 35~55ms 지연과 2% 손실 환경에서 실행했다. 회전 범위 점유 시 개폐 거절, 옷장 진입과 내부 닫기·자발 탈출, 경찰 개폐 시 점유 유지, 열린 옷장의 별도 체포, 책상에서 경찰 E 무효와 직접 체포를 확인했다. 기존 건물 문·호송·수감·해킹·구출·재경기 검사도 통과했다. [4인 회귀 로그](qa/ClassicWardrobeManualFourPeers.txt)

이전 입력 검증은 당시 닫기에 F를 사용하던 빌드의 기록이다.

E 단일 입력 개정에서는 에디터 호스트와 클라이언트 3개로 E 열기 → E 숨기 → E 닫기 → 키를 뗀 뒤 E 나가기를 확인했다. 닫을 때 E를 계속 누르고 있어도 자동으로 나가지 않는다. 별도 4인 빌드 테스트에서도 이전 문 상태에서 보낸 조작이 지연 도착했을 때 다른 행동으로 실행되지 않았으며, 구출과 재경기가 통과했다.

옷장 몸체와 같은 `Shutter` 재질의 바닥판과 충돌체를 추가했다. 이번 버전의 직접 체포·구출 비교와 은신 카메라 재현 수치는 [동쪽 카페 180초 플레이테스트](qa/ClassicCafePlaytest.md)에 기록했다.
