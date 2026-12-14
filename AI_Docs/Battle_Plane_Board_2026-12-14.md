# 배틀 Plane 보드 전환 설계 및 구현 계획 (2026-12-14)

## 승인 범위
논리/표시 그리드 분리, Plane 바닥, 정규 칸, 스폰/이동/미리보기 좌표 통일, 기울어진 카메라 및 기존 무빙 전환. 기존 기능과 설정을 삭제하지 않고 비활성 경로로 보존한다.

## 설계
- GridManager의 기존 셀 배열과 GridQuadWarpController의 네 꼭짓점은 그대로 보관한다. 새 BattleBoardPresentation이 별도의 씬 배치 셀 배열과 보드 Transform을 제공한다.
- usePlaneBoard를 시작 전 설정하는 단일 복구 스위치로 사용한다. 실행 중 전투 상태/애니메이션을 변환하는 핫스왑은 제공하지 않는다. false로 설정 후 재실행하면 기존 바닥, 그리드, 스폰 오프셋, 카메라 경로를 사용한다.
- 보드 좌표는 column-major GridIndex를 유지하고 XZ 평면의 동일 크기 칸 중심으로 변환한다. 행 0은 뒤쪽(+Z), 마지막 행은 앞쪽(-Z)이다.
- 캐릭터/몬스터의 스폰과 이동은 동일한 GetWorldPositionByIndex를 사용한다. SpriteRoot는 세워 두고 접지점과 그림의 위치 보정을 분리한다.
- 카메라는 기존 연출 파라미터를 보존하고 기본 경사 프레임 안에서 위치/회전을 계산한다. 입력 월드 위치는 프레임 좌표로, 최종 카메라 자세는 월드 좌표로 변환한다. 배틀룸 밖에서는 기존 카메라 프레임을 사용한다.
- 배경 프리팹에는 Plane과 명시적인 기존 바닥 참조를 추가한다. 기존 레이어 배경은 경사 프레임에 맞춰 배치하고 전투 외 방에서는 원래 배치를 복원한다.
- 기존 유저 변경(폰트 및 Art Test Scene)은 수정하지 않는다.

## 구현 순서
1. 보드 좌표/모드 컴포넌트와 씬의 신규 표시 셀 구성.
2. GridManager 및 스폰/미리보기/장판/정렬 연결.
3. 배경 프리팹에 Plane 추가 및 기존 이미지 비활성 전환.
4. 카메라 좌표 프레임, 이동 추적/포커스/피격/복귀 연결.
5. 정적 씬 참조/프리팹/컴파일 검증, 좌표 변환 및 복구 테스트.

## 검증 및 제한
테스트는 Assets/Tests/EditMode~/에만 작성한다. Unity 직접 제어와 batchmode를 사용하지 않는다. 코드/씬 YAML/컴파일을 검증하고 구도, 스프라이트 접지/가림, VFX 시각 품질은 에디터 화면 미검증으로 보고한다.

## 멀티플레이
Command -> State Change -> Result/Event, GridIndex 및 점유 상태는 유지한다. 표시 좌표와 카메라만 변경하며 네트워크 의존성/전투 랜덤은 추가하지 않는다.

## 실제 적용 및 복구

- Battle 및 DebugBattle의 `BattleRoom/View/Grid`에 `BattleBoardPresentation`을 연결했다.
- 복구: Play를 종료한 뒤 해당 컴포넌트의 **Use Plane Board**를 끄고 다시 실행한다. 기존 GridManager 셀 배열, GridQuadWarpController 네 꼭짓점, 원래 바닥 SpriteRenderer, 기존 스폰 오프셋 및 카메라 값이 사용된다.
- 실행 중 스위치 변경은 현재 전투에 적용하지 않는다. 세션 시작 시 모드를 고정해 이동 중인 유닛과 점유 상태의 좌표 전환을 피한다.
- 새 표시 칸은 `View/PlaneBoard_VisualGrid`에 씬 오브젝트로 배치했다. 편집 시 기존 상태를 보존하도록 비활성으로 저장하고, 새 모드 초기화 시에만 활성화한다. 기존 35칸은 새 모드에서 비활성화한다.
- 새 모드 필수 셀 참조가 누락되면 오류를 남기고 기존 모드로 복귀한다.
- 기본 보드 칸 크기: 1.8 × 0.9, 7열 × 5행, 카메라 경사: 45도. Board Root의 위치/회전/스케일, Cell Size, Grid Surface Offset, Camera Pitch는 인스펙터에서 조정한다.
- 새 바닥은 St1_00 / St1_01 / St1_02 / St1_boss / St1_boss_2 프리팹의 `Plane_*` 및 `BattlePlaneBackground.Floors`에서 크기·위치·머티리얼을 조정한다. 원래 바닥 텍스처와 색을 재사용했다. 바닥 이미지의 원근감이 그림 자체에 들어 있다면 아트 보정이 추가로 필요할 수 있다.
- 배경의 비바닥 레이어는 유지하고 기울어진 카메라 프레임에 맞춰 배치한다. 전투 외 방에서는 원래 배경 배치와 바닥 표시를 복원한다.
- 새 보드 위치 조회는 스폰, 이동, 넉백/끌기, 장판, 유령 및 이동 경로에서 공유한다. 투사체가 기존 Z값을 강제로 유지하던 부분도 새 모드에서는 대상 칸의 깊이를 사용한다.
- 정렬은 바닥의 앞뒤 위치를 기준으로 하며, 도약 높이가 행 정렬을 바꾸지 않도록 한다. 바닥형 거미줄/잔류물/포탈에는 명시적인 Surface 설정과 기존 2D Collider를 대신할 비활성 3D Collider를 추가했다. 원래 Collider는 새 모드에서만 비활성화한다.
- 기본 카메라·피격·이동 추적·선택·줌·패럴랙스와 보스 소개/배경 시퀀스/패널 이동을 같은 카메라 프레임에 연결했다. 보스 소개의 기존 좌표값은 새 모드에서 카메라 프레임의 X/Y/Z 값으로 해석한다.
- 여러 대상의 공격 구도는 실제 카메라 투영으로 확인하고 필요한 경우 거리를 늘려 화면 여백 안에 포함한다.

## 검증 결과

- Unity 6000.0.68f1에 포함된 Roslyn 및 현재 프로젝트 응답 파일을 사용한 독립 런타임 C# 컴파일: 성공. 출력은 Temp/PlaneBoardValidation에 격리했으며 Unity 에디터를 조작하지 않았다.
- EditMode 회귀 테스트 6개 작성 및 독립 컴파일: 성공. 칸 번호/간격, 보드 Transform, 경사 카메라 이동/복귀, 행 정렬, 구 모드, 참조 누락 복구를 포함한다.
- `node Assets/Tests/EditMode~/BattlePlaneBoardSceneAudit.cjs`: 성공. Battle/DebugBattle 각각 35개 새 칸, 기존 셀/왜곡 설정 보존, 스폰/카메라/배경 명시 참조, 중복 ID 및 신규 로컬 참조, 배경 5종의 원본 SpriteRenderer 보존/Plane 연결을 확인했다.
- `git diff --check`: 성공.

## 미검증 항목

- Unity EditMode 테스트 실제 실행, PlayMode 전투 시나리오 및 셰이더의 실제 렌더링은 수행하지 않았다.
- 에디터 화면에서의 바닥 텍스처 범위, 발 접지감, 스프라이트/그림자/VFX 겹침, 카메라 구도와 UI 가림, 일반/보스/이벤트/휴식 방 전환 체감은 미검증이다.
- 기본 카메라 경사와 Plane 크기는 코드/씬 데이터 기준 초기값이며 최종 아트 구도 확정값이 아니다.

## 변경 파일 범위

- 씬: Assets/Project/Scenes/YDM/Battle.unity, DebugBattle.unity.
- 배경: Assets/Project/PrefabsR/Battle/BackGround/St1_*.prefab 및 신규 *_Plane_*.mat/.meta.
- 바닥형 효과: Assets/Project/Art/VFX/Grid_object/GR_spider_web.prefab, GR_Residue.prefab, Vfx_Gr_Mon_E_01_move.prefab, Vfx_Gr_Mon_B_01_move.prefab.
- 신규 코드: BattleBoardPresentation, BattleBoardSurface, BattleCameraFrame, BattlePlaneBackground, BattlePlaneFloor.shader 및 meta.
- 좌표/표시 연결: GridManager, GridCell, GridWarpController, BattleUnitSpawner, BattleMonsterSpawner, YSortSprite, BattleCharacter, BattleUnitAnimator, MoveGhostPreview, MovePathPreview, MovePathTileView, BattleGridEffectController, GridEffectWorldVfxPresenter, PlayerSkillReservationController, BattleWorldVfxHandle.
- 카메라/배경 연결: BattleCameraController, StageBackgroundController, BossSpawnPresentation, SpriteTransformSequence, PanelCameraMover.
- 테스트: Assets/Tests/EditMode~/BattlePlaneBoardTests.cs, BattlePlaneBoardSceneAudit.cjs.

커밋/Push/PR 및 브랜치/worktree 작업은 수행하지 않았다. 전투 상태/Command/점유/랜덤에는 변경을 추가하지 않았으며 멀티플레이 동기화 경계를 유지했다.

## 2026-12-14 이벤트방 누락 및 저장 상태 보정
조사 결과 바닥/카메라 활성 조건이 전투 그리드의 활성 상태에만 의존하여 이벤트방에서는 기존 이미지 바닥으로 복귀했다. 기존 승인 범위의 표시 기능 누락을 보정한다.

- IsBattleActive와 IsPresentationActive를 분리한다. 씬에서 EventRoom 참조를 연결하여 이벤트방에서도 경사 카메라와 Plane 바닥을 사용한다. 전투 그리드는 전투방 아래에 유지한다.
- 이벤트 파티 스폰 앵커와 MapVisual 오브젝트는 공통 EventGroundPoint 변환으로 XZ 바닥에 배치한다. 기존 화면 가로/세로 간격을 보존하며 캐릭터 정렬에도 보드 기준을 연결한다.
- 지도/휴식 진입은 기존 좌표 및 카메라를 복원한다. 앵커 원래 위치는 보존한다. UI Canvas와 전투 상태 계산은 변경하지 않는다.
- 프리팹 자체에 실제 XZ Plane을 활성 상태로 저장하고 원래 바닥 SpriteRenderer는 비활성으로 보존한다. 원래 배경 루트 자세와 렌더러 활성값을 직렬화하여 기존 모드 복구를 지원한다.
- 씬의 새 그리드는 활성값으로 저장하되 기존 BattleRoom 부모의 진입/퇴장 활성 흐름을 따른다. 기존 35개 셀과 왜곡 컴포넌트는 비활성화하고 원래 셀 활성값/왜곡 설정을 보존한다.
- 카메라를 45도 자세로 저장하고 초기 프레임을 명시하여 이중 회전을 방지한다. Unity 기본 Plane은 이미 XZ 면이므로 추가 90도 회전하지 않는다. 배경 부모의 45도 회전을 역회전으로 상쇄하여 바닥 월드 자세는 수평을 유지한다.
- 앞서 검토한 별도 Authored 씬 루트/초기 배경 재사용 구조는 도입하지 않는다. 배경 생성은 기존 StageBackgroundController 경로를 유지한다.

검증: 씬/프리팹 정적 검사, 런타임/테스트 독립 C# 컴파일을 수행한다. Unity 테스트 실행, 이벤트 상호작용/입퇴장 애니메이션과 화면 접지감은 에디터 직접 제어 금지에 따라 미검증이다.

보정 검증 결과: Battle/DebugBattle 씬 및 배경 5종 YAML 검사 통과. Unity 제공 Roslyn을 사용한 런타임 코드와 EditMode 테스트 코드 독립 컴파일 통과. 이벤트 진입/퇴장 프레임, 바닥 좌표, 저장된 카메라 초기 프레임 테스트 3개를 추가했다. Unity에서 테스트를 실행한 결과는 아니다. git diff --check 통과.
