# Classic City V3 사용 모델

Unity 6000.3.10f1에서 AssetDatabase로 읽은 원본 목록을 씬 및 진입 건물 프리팹의 GUID와 대조했다. 크기는 원본 프리팹의 Renderer 월드 경계 합집합이며 단위는 m다. Collider는 하위 컴포넌트를 포함한 원본 개수다. 배치 시 크기와 충돌체가 달라지는 사례는 [설계 기록](../ClassicCityV3.md)에 정리했다.

| 원본 | X, Y, Z | Collider | 원본 재질 | GUID |
|---|---|---:|---|---|
| SM_LPI_Open_DoorLeaf_01 | 0.94, 2.05, 0.17 | 1 | M_LPI_Main | `bf66dc95b8a3e44789ff5ea3ee746beb` |
| SM_LPI_Seat_Chair_01 | 0.45, 0.92, 0.53 | 1 | M_LPI_Main | `608afaaf63b884e7c8fbb84301601c8d` |
| SM_LPI_Seat_Sofa_01 | 2.00, 0.83, 0.90 | 1 | M_LPI_Main | `3392b6a2b4103473b88b24101998300d` |
| SM_LPI_Seat_Sofa_02 | 2.20, 0.83, 0.92 | 1 | M_LPI_Main | `9e3fcd0a087034bd1beeb6c9a9dc8875` |
| SM_LPI_Table_Coffee_01 | 1.10, 0.42, 0.60 | 1 | M_LPI_Main | `ff20e8b48968e443192892cb1a7fb4c0` |
| SM_LPI_Table_Dining_01 | 1.60, 0.75, 0.90 | 1 | M_LPI_Main | `e5a0371093e0b47f995c0a03c5d32341` |
| SM_LPI_Storage_Bookcase_02 | 0.95, 2.08, 0.35 | 1 | M_LPI_Main | `7a4c7a50368cf455984c9ca903732738` |
| SM_LPI_Storage_Bookcase_04 | 0.92, 1.10, 0.32 | 1 | M_LPI_Main | `085575d59ec5b44fca946c107cee3572` |
| SM_LPI_Storage_Bookcase_05 | 1.10, 1.14, 0.34 | 1 | M_LPI_Main | `2e140b704af804712901568ed53d4845` |
| SM_LPI_Bed_Double_01 | 1.50, 1.02, 2.11 | 1 | M_LPI_Main | `4c3c48b4afe174bd9bc06c01fb995521` |
| SM_LPI_Bed_Nightstand_01 | 0.49, 0.56, 0.49 | 1 | M_LPI_Main | `114276df7835f4121a4e4a50a0e01517` |
| SM_LPI_Kitchen_Island_01 | 1.84, 0.90, 0.96 | 1 | M_LPI_Main | `fd347bb23900e4797bc858650686cda4` |
| SM_LPI_Kitchen_SinkBase_01 | 0.82, 1.23, 0.64 | 1 | M_LPI_Main | `01e12d1e3be414a11b4187ed8d5fbdd3` |
| SM_LPI_Kitchen_Tall_01 | 0.60, 2.05, 0.64 | 1 | M_LPI_Main | `8ef5a7b53d5894071b49240959d60b54` |
| SM_LPI_Appl_Fridge_01 | 0.60, 1.78, 0.71 | 1 | M_LPI_Main | `6ee29b67df2a1492c9a34eccde68c710` |
| SM_LPI_Ware_Kettle_01 | 0.20, 0.24, 0.28 | 1 | M_LPI_Main | `fee98976482f0449fa8397dd011958ad` |
| SM_LPI_Ware_Mug_01 | 0.14, 0.11, 0.08 | 1 | M_LPI_Main | `3cf1b37f0b6224b50b43725609720fad` |
| SM_LPI_Food_CerealBox_01 | 0.16, 0.25, 0.06 | 1 | M_LPI_Main | `1d5120125068a4899bbe038d92213daf` |
| SM_LPI_Food_PastaPacket_01 | 0.10, 0.21, 0.04 | 1 | M_LPI_Main | `ad14b016c838e4fb8ba56299ba1554c2` |
| SM_LPI_Light_Pendant_01 | 0.38, 0.80, 0.38 | 1 | M_LPI_Main,M_LPI_Emissive | `7eb455cdd8f9a4e3085ef44bab42d58c` |
| SM_LPI_Decor_Basket_01 | 0.33, 0.24, 0.33 | 1 | M_LPI_Main | `e45cda0f2cd0049ab93b20626ad6f32f` |
| SM_LPI_Decor_BookRow_02 | 0.22, 0.24, 0.21 | 1 | M_LPI_Main | `12b4cac2994c5495b8050a1c12299a29` |
| SM_LPI_Decor_BookStack_01 | 0.23, 0.13, 0.27 | 1 | M_LPI_Main | `0fe14a16614ea48bd908720ef1ad4770` |
| SM_LPI_Decor_Picture_04 | 0.56, 0.86, 0.05 | 1 | M_LPI_Main | `28dc2a6c1e8e54e4e85ff2f08ca94c87` |
| SM_LPI_Decor_PictureSet_01 | 1.16, 0.50, 0.04 | 1 | M_LPI_Main | `cf2e54c9af2ab421e92fea0c0cbc48bb` |
| SM_LPI_Decor_WallClock_01 | 0.32, 0.31, 0.05 | 1 | M_LPI_Main | `ba0e9ee4a04e24e4ca76b4af63fc08a5` |
| SM_LPI_Plant_FiddleLeaf_01 | 0.59, 1.48, 0.59 | 1 | M_LPI_Main | `137d41846681d40e2a0f8d8ef78dcd57` |
| SM_LPI_Plant_Monstera_01 | 0.99, 0.79, 0.93 | 1 | M_LPI_Main | `58772c65d08e64ad39fe07ae86c5018c` |
| SM_LPI_Plant_Succulent_01 | 0.18, 0.16, 0.18 | 1 | M_LPI_Main | `3d34a994d14e1497bb5fa1e1bae1aedf` |
| SM_LPI_Tech_MonitorWide_01 | 0.86, 0.61, 0.20 | 1 | M_LPI_Main,M_LPI_Emissive | `598422424ce564c96a1972ee9c886781` |
| SM_LPI_Office_Desk_01 | 1.40, 0.75, 0.70 | 1 | M_LPI_Main | `267bc948953dc4fb5a31fa4879e493e0` |
| SM_LPI_Util_ShelfRack_01 | 0.90, 1.81, 0.40 | 1 | M_LPI_Main | `d35529cf941674258a729db35dc9fdd6` |
| SM_Barrier_01 | 1.13, 0.65, 0.65 | 1 | M_Barrier_01 | `d9090b942f74c384f92a6f6a1da65c98` |
| SM_Park_Bench_01 | 1.91, 1.15, 0.81 | 1 | M_Park_Bench_01 | `041832d8bf9188842a129f958565eb20` |
| SM_StreetLight_Modern_01 | 1.25, 3.60, 0.59 | 1 | M_StreetLight_Modern_02,M_StreetLight_Modern_Glass_02 1 | `0ad63c4275340074b8c67687efc61c0e` |
| SM_TrashCan_01 | 0.62, 0.73, 0.60 | 1 | M_TrashCan_01 | `9b0a0f5a10e3c1d4b833dfc73f1820a9` |
| Big tree 1 lite | 12.85, 20.61, 9.67 | 0 | CitySimple_Color | `179ccf3490ed5bd4ab43bbc525b9c8a7` |
| Building01 | 10.00, 22.27, 10.00 | 0 | CitySimple_Color | `773e5490b0b0d414983215b8273c6fa6` |
| Building02 | 10.00, 22.27, 10.00 | 0 | CitySimple_Color | `6f841f10040f6fb40a72618b3086c3da` |
| Building03 | 10.00, 22.27, 10.00 | 0 | CitySimple_Color | `573eb13209beed446bb3e083db905c5c` |
| PQ_Remake_AKIHABARA | 71.53, 12.43, 89.63 | 0 | 005339_08932_25_14_TransP_unitedmat_2 외 616개 (일부 외관만 사용) | `c925872ce3bfa384589bf34b953d5a65` |
| Car_TAXI_01 | 0.21, 0.20, 0.54 | 0 | mat_Taxi_01 | `9966bef51f8cb6d4493dcebd711faeab` |
| CafeDoor | 1.92, 2.54, 0.22 | 5 | M_LPI_Main,Shutter | `b03102cab1a0741ed81c70530060bedf` |
| HideSpot_Desk | 2.31, 1.13, 1.30 | 5 | M_LPI_Main | `ab085b44feb4041739b4fe0789060250` |
| HideSpot_Wardrobe | 1.86, 2.34, 1.40 | 7 | Shutter,Buildings,Trim,Concrete | `f30124ac97ab1428d9b4fc300147dba9` |
