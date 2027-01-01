using Relic.Gameplay.Monster;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static class BattleCameraPositionPolicy
{
    public static float ResolveMeleeRowZoomOffset(int gridIndex, int rows, float topRowOffset, float rowStep)
    {
        if (gridIndex < 0 || rows <= 0)
            return Mathf.Max(0f, topRowOffset);

        int row = gridIndex % rows;
        return Mathf.Max(0f, topRowOffset - row * Mathf.Max(0f, rowStep));
    }

    public static Vector3 ResolveSceneStartBattlePosition(
        Vector3 mapPosition,
        float panelDownPositionY)
    {
        mapPosition.y = panelDownPositionY;
        return mapPosition;
    }
}

public class BattleCameraController : MonoBehaviour
{
    public static BattleCameraController Instance { get; private set; }

    // ===== 기본 · 기준 위치 =====
    [Header("기본 · 기준 위치")]
    [Tooltip("제어할 카메라입니다. 비워두면 Main Camera를 사용합니다.")]
    [SerializeField] private Camera targetCamera;
    [Tooltip("전투 보드(Grid)입니다. 연결되어 있으면 씬에 설정한 카메라 회전을 기준 회전으로 사용해 모든 카메라 움직임을 계산합니다.")]
    [SerializeField] private BattleBoardPresentation boardPresentation;
    [Tooltip("켜면 씬에 저장된 카메라 위치·회전을 이미 기준 회전이 적용된 상태로 보고 그대로 시작합니다. 끄면 시작 시 카메라를 기준 회전만큼 다시 돌립니다. 보통 켜 둡니다.")]
    [SerializeField] private bool scenePoseUsesBoardFrame;
    [Tooltip("캐릭터를 선택해 BattleHUDCanvas(캐릭터 패널)가 올라와 있는 동안(예약 행동 입력 중)의 카메라 기본 위치(월드 좌표)입니다. 회전은 씬에 둔 Main Camera 회전을 사용합니다. 캐릭터 선택 포커스는 이 위치를 기준으로 계산합니다.")]
    [SerializeField] private Vector3 mapPosition = new Vector3(0f, 0f, -20f);
    [Tooltip("평소(캐릭터 패널이 내려가 있을 때, End 이후 행동 실행 중, 방 이동, 전투 종료 후 등) 카메라 기본 위치(월드 좌표)입니다. 행동 줌·피격·복귀 등 실행 중 움직임의 기준이 됩니다.")]
    [SerializeField] private Vector3 battlePosition = new Vector3(0f, 6f, -10f);
    [Tooltip("평소 카메라 기본 회전(월드 오일러 각)입니다. 캐릭터 패널이 올라와 있는 동안(예약 행동 입력 중)에는 씬에 둔 Main Camera 회전을 사용합니다.")]
    [SerializeField] private Vector3 battleRotation = new Vector3(35f, 0f, 0f);
    [Tooltip("End 버튼을 눌렀을 때 평소 자세(Battle Position/Rotation)로 이동하는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float battlePositionMoveDuration = 0.3f;
    [Tooltip("위치 제한을 켠 이동(캐릭터 선택 포커스 등)에서 카메라가 갈 수 있는 최소 X/Y 값(카메라 기준 좌표)입니다.")]
    [SerializeField] private Vector2 minCameraPosition = new Vector2(-0.5f, -1f);
    [Tooltip("위치 제한을 켠 이동(캐릭터 선택 포커스 등)에서 카메라가 갈 수 있는 최대 X/Y 값(카메라 기준 좌표)입니다.")]
    [SerializeField] private Vector2 maxCameraPosition = new Vector2(0.5f, 1f);
    [Tooltip("켜면 특정 위치로 줌할 때(ZoomToPosition) 카메라 위치를 Min/Max Camera Position 범위 안으로 제한합니다.")]
    [SerializeField] private bool clampZoomPosition = false;

    // ===== 줌 공통 =====
    [Header("줌 공통")]
    [Tooltip("직교 카메라 크기로 줌할 때 사용할 Orthographic Size입니다. Use Orthographic Size Zoom이 켜져 있을 때만 사용합니다.")]
    [SerializeField] private float zoomSize = 3.7f;
    [Tooltip("근거리 행동·대상으로 줌인하는 데 걸리는 시간(초)입니다.")]
    [SerializeField] private float zoomDuration = 0.3f;
    [Tooltip("줌을 마치고 기본 위치로 돌아오는 시간(초)입니다. BattleEffect 판 복귀 시간에도 함께 쓰입니다.")]
    [SerializeField] private float returnDuration = 0.3f;
    [Tooltip("줌인·복귀 등 카메라 이동의 속도 곡선입니다. 비어 있으면 부드러운 기본 곡선을 사용합니다.")]
    [SerializeField] private AnimationCurve zoomCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
    [Tooltip("대상에게 줌할 때 목표 위치에 더하는 X/Y 오프셋입니다.")]
    [SerializeField] private Vector2 zoomOffset = new Vector2(0f, 0.35f);
    [Tooltip("켜면 카메라를 앞뒤(Z)로 움직여 줌합니다. 끄면 Z 위치는 그대로 둡니다. 원근 카메라는 켜 두세요.")]
    [SerializeField] private bool usePositionZZoom = true;
    [Tooltip("0번 행의 근거리 공격 줌 Z 오프셋입니다.")]
    [SerializeField] private float zoomZOffset = 3.5f;
    [Tooltip("공격자가 한 행 아래에 있을 때마다 근거리 줌 Z 오프셋에서 뺄 값입니다.")]
    [SerializeField, Min(0f)] private float meleeZoomRowStep = 0.5f;
    [Tooltip("켜면 Orthographic Size를 Zoom Size로 바꿔 줌합니다. 직교 카메라용 옵션입니다.")]
    [SerializeField] private bool useOrthographicSizeZoom = false;
    [Tooltip("공격 연출 종료 시 BattleEffect 회전이 카메라 줌아웃보다 먼저 복귀하기 시작하는 시간(초)입니다. 0이면 동시 시작합니다.")]
    [SerializeField, Min(0f)] private float battleEffectReturnLeadTime = 0.05f;

    // ===== 행동 구도 =====
    [Header("행동 구도")]
    [Tooltip("전투 행동 중 시전자와 대상 방향에 따라 Y축 카메라 회전을 적용합니다.")]
    [SerializeField] private bool enableActionDirectionYaw = true;
    [Tooltip("오른쪽 공격은 음수, 왼쪽 공격은 양수로 적용되는 회전 크기입니다.")]
    [SerializeField, Range(0f, 15f)] private float actionDirectionYaw = 5f;
    [Tooltip("대상과 시전자의 X 거리 차이가 이 값 미만이면 카메라를 정면으로 유지합니다.")]
    [SerializeField, Min(0f)] private float actionYawDeadZone = 0.15f;
    [Tooltip("회전 중 주변 배경이 지나치게 잘리지 않도록 원근 카메라의 거리를 보정합니다.")]
    [SerializeField] private bool compensateActionYawFrame = true;
    [Tooltip("시전자와 모든 대상이 화면 가장자리에 닿지 않도록 확보하는 여백 비율입니다.")]
    [SerializeField, Range(0f, 0.5f)] private float actionFramePadding = 0.20f;
    [Tooltip("단일 대상일 때도 지나치게 확대되지 않도록 보장하는 반쪽 화면 높이(월드 단위)입니다.")]
    [SerializeField, Min(0.1f)] private float actionFrameMinHalfHeight = 1.1f;
    [Tooltip("전투 그리드의 좌우 끝 두 열에 포커스할 때 화면 바깥 배경 노출을 줄입니다.")]
    [SerializeField] private bool useCombatEdgeFraming = true;
    [Tooltip("왼쪽 0~9번 그리드에 포커스할 때 카메라를 오른쪽으로 이동할 거리입니다.")]
    [SerializeField, Min(0f)] private float leftEdgeCameraInset = 3.0f;
    [Tooltip("오른쪽 25~34번 그리드에 포커스할 때 카메라를 왼쪽으로 이동할 거리입니다.")]
    [SerializeField, Min(0f)] private float rightEdgeCameraInset = 3.0f;
    [Tooltip("좌우 끝 두 열의 아래쪽 3~4행에 포커스할 때 카메라를 맵 위쪽으로 이동할 거리입니다.")]
    [SerializeField, Min(0f)] private float bottomEdgeCameraInset = 1.4f;
    [Tooltip("원거리 공격 시 카메라 Z = Map Position Z + 이 값입니다. 대상이 잘리면 더 뒤로 이동합니다.")]
    [SerializeField] private float rangedExecutionZoomZOffset = 1f;
    [Tooltip("버프·디버프 연출의 배틀 기본 Z 기준 오프셋입니다.")]
    [SerializeField] private float statusExecutionZoomZOffset = -4f;
    [Tooltip("원거리 스킬 실행 시작 시 Z 줌에 걸리는 시간입니다.")]
    [SerializeField] private float rangedExecutionZoomDuration = 0.25f;
    [Tooltip("시전자에서 피격 대상으로 이동할 때의 부드러운 전환 시간입니다.")]
    [SerializeField, Min(0.05f)] private float combatTargetFocusDuration = 0.38f;
    [Tooltip("한 번의 대상 포커스 이동에서 허용할 최대 XY 거리입니다. 0이면 제한하지 않습니다.")]
    [SerializeField, Min(0f)] private float combatTargetFocusMaxDistance = 0f;
    [Tooltip("버프/디버프 시전자 포커스 이동에 걸리는 시간입니다. 줌 거리에는 상태 효과의 Z 오프셋을 사용합니다.")]
    [SerializeField, Min(0.05f)] private float statusCasterFocusDuration = 0.30f;
    [Tooltip("연속 행동이 실행되는 동안 기본 위치 복귀를 보류하고 다음 행동 구도로 바로 이동합니다.")]
    [SerializeField] private bool preserveCameraBetweenActions = true;
    [Tooltip("이동 직후 구도 유지 판정 시 화면 가장자리의 여유 비율입니다. 0.08은 상하좌우 8% 여유를 의미합니다.")]
    [SerializeField, Range(0f, 0.3f)] private float movementToActionViewportPadding = 0.08f;

    // ===== 이동 카메라 =====
    [Header("이동 카메라")]
    [Tooltip("그리드 이동 전용 카메라 Z = Map Position Z + 이 값입니다. 공격 및 피격 줌 설정에는 영향을 주지 않습니다.")]
    [SerializeField] private float movementZoomZOffset = -7f;
    [Tooltip("전투 행동이 명시적으로 요청한 이동 유닛 중심으로 카메라 줌을 적용합니다.")]
    [SerializeField] private bool enableGridMovementImpactZoom = true;
    [Tooltip("그리드 이동 중 이동하는 유닛을 따라갈 때의 부드러움(SmoothDamp 시간, 초)입니다. 클수록 느리게 따라갑니다.")]
    [SerializeField, Min(0.01f)] private float movementFollowSmoothTime = 0.12f;

    // ===== 피격 연출 =====
    [Header("피격 연출")]
    [Tooltip("피격 시 카메라 연출(줌, 흔들림, 히트스톱, 반동)을 사용합니다.")]
    [SerializeField] private bool enableDamageImpact = true;
    [Tooltip("피격 시 카메라를 Z축으로 살짝 기울이는 연출을 사용합니다.")]
    [SerializeField] private bool enableDamageImpactRotation = true;
    [Tooltip("피격할 때마다 순서대로 적용할 카메라 Z 회전 각도(도) 목록입니다. 목록 끝에 도달하면 마지막 두 값을 번갈아 사용합니다.")]
    [SerializeField] private float[] damageImpactRotationZPattern = { 0f, -1f, 1f };
    [Tooltip("피격 시 Orthographic Size를 줄이는 양(직교 카메라 줌)입니다. 0이면 사용하지 않습니다.")]
    [SerializeField] private float impactZoomAmount = 0f;
    [Tooltip("피격 시 카메라가 앞으로(Z) 다가가는 거리입니다. Use Position Z Zoom이 켜져 있을 때 사용합니다.")]
    [SerializeField] private float impactZoomZOffset = 1.5f;
    [Tooltip("피격 줌인에 걸리는 시간(초)입니다.")]
    [SerializeField] private float impactZoomInDuration = 0.08f;
    [Tooltip("피격 줌인 후 원래 위치로 돌아오는 시간(초)입니다.")]
    [SerializeField] private float impactZoomOutDuration = 0.12f;
    [Tooltip("피격 시 화면 흔들림이 지속되는 시간(초)입니다.")]
    [SerializeField] private float impactShakeDuration = 0.08f;
    [Tooltip("피격 시 화면 흔들림의 세기(월드 거리)입니다.")]
    [SerializeField] private float impactShakeStrength = 0.1f;
    [Tooltip("피격 시 화면 흔들림의 빈도(초당 흔들림 횟수)입니다.")]
    [SerializeField] private float impactShakeFrequency = 20f;
    [Tooltip("약한 피해일 때의 히트스톱 시간(초)입니다. 0이면 사용하지 않습니다.")]
    [SerializeField, Min(0f)] private float lightHitStopDuration = 0.03f;
    [Tooltip("보통 피해일 때의 히트스톱 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float mediumHitStopDuration = 0.06f;
    [Tooltip("큰 피해일 때의 히트스톱 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float heavyHitStopDuration = 0.09f;
    [Tooltip("이 피해량부터 보통 피해로 봅니다.")]
    [SerializeField, Min(1)] private int mediumHitDamage = 7;
    [Tooltip("이 피해량부터 큰 피해로 봅니다.")]
    [SerializeField, Min(1)] private int heavyHitDamage = 13;
    [Tooltip("마지막 적이나 보스가 아닌 일반 처치의 히트스톱 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float normalKillHitStopDuration = 0.15f;
    [Tooltip("히트스톱 동안의 게임 속도(Time.timeScale, 0~1)입니다. 작을수록 더 멈춘 것처럼 보입니다.")]
    [SerializeField, Range(0f, 1f)] private float impactHitStopTimeScale = 0.05f;
    [Tooltip("히트스톱이 끝난 직후 잠깐 게임 속도를 빠르게 하는 배율입니다. 1이면 사용하지 않습니다.")]
    [SerializeField, Min(1f)] private float impactRecoverySpeedMultiplier = 1.5f;
    [Tooltip("히트스톱 후 빠른 속도를 유지하는 시간(초)입니다. 0이면 사용하지 않습니다.")]
    [SerializeField, Min(0f)] private float impactRecoverySpeedDuration = 0.18f;
    [Tooltip("켜면 피격 연출 시간을 게임 속도(히트스톱)와 무관한 실제 시간으로 계산합니다.")]
    [SerializeField] private bool useUnscaledTimeForImpact = true;
    [Tooltip("피격 직전 카메라가 공격 방향으로 살짝 당겨지는 거리입니다.")]
    [SerializeField, Min(0f)] private float impactCompressionDistance = 0.08f;
    [Tooltip("피격 순간 카메라가 반대 방향으로 튕겨 나가는 반동 거리입니다.")]
    [SerializeField, Min(0f)] private float impactRecoilDistance = 0.16f;
    [Tooltip("반동 후 제자리로 돌아오며 살짝 지나치는 거리입니다.")]
    [SerializeField, Min(0f)] private float impactOvershootDistance = 0.035f;
    [Tooltip("피격 직전 당겨지는 동작의 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float impactCompressionDuration = 0.035f;
    [Tooltip("피격 반동 동작의 시간(초)입니다. 원거리 피격 반동에도 사용합니다.")]
    [SerializeField, Min(0f)] private float impactRecoilDuration = 0.045f;
    [Tooltip("반동 후 제자리로 돌아와 안정되는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float impactSettleDuration = 0.09f;
    [Tooltip("원거리 공격 명중 시 적용할 약한 Z 줌 거리입니다. 근거리 impactZoomZOffset과 별도로 사용합니다.")]
    [SerializeField] private float rangedImpactZoomZOffset = 0.5f;
    [Tooltip("원거리 공격 명중 시 약한 줌이 들어가는 시간입니다.")]
    [SerializeField] private float rangedImpactZoomInDuration = 0.06f;
    [Tooltip("원거리 공격 명중 후 원래 카메라 Z 위치로 돌아오는 시간입니다.")]
    [SerializeField] private float rangedImpactZoomOutDuration = 0.12f;
    [Tooltip("버프/디버프 적용 순간 화면을 살짝 확대했다가 복귀하는 연출을 사용합니다. 화면 흔들림과 히트스톱은 사용하지 않습니다.")]
    [SerializeField] private bool enableStatusEffectZoomPulse = true;
    [Tooltip("상태 효과 적용 시 카메라가 추가로 가까워지는 Z 거리입니다. 원근 카메라에서 사용합니다.")]
    [SerializeField, Min(0f)] private float statusEffectPulseZOffset = 0.45f;
    [Tooltip("직교 카메라에서 상태 효과 적용 시 줄어드는 Orthographic Size입니다.")]
    [SerializeField, Min(0f)] private float statusEffectPulseSizeOffset = 0.20f;
    [Tooltip("버프·디버프 적용 시 펄스 줌인에 걸리는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float statusEffectPulseZoomInDuration = 0.10f;
    [Tooltip("버프·디버프 펄스 줌을 유지하는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float statusEffectPulseHoldDuration = 0.09f;
    [Tooltip("버프·디버프 펄스 줌에서 돌아오는 시간(초)입니다.")]
    [SerializeField, Min(0f)] private float statusEffectPulseZoomOutDuration = 0.17f;
    [Tooltip("실제 버프/디버프 대상이 있을 때 공격 적중 연출에 가까운 템포를 유지하는 최소 줌 펄스 시간(초)입니다. 부족한 시간은 확대 유지 구간에 추가됩니다.")]
    [SerializeField, Min(0f)] private float statusEffectPulseMinimumDuration = 0.60f;
    [Tooltip("중요한 처치(마지막 적, 보스, 아군이 쓰러짐)일 때 줌을 더 하고 히트스톱을 더 길고 느리게 하는 연출을 사용합니다.")]
    [SerializeField] private bool enableLethalImpact = true;
    [Tooltip("사망 타격일 때 평소 피격 줌 거리에 추가로 더 다가가는 거리입니다. Use Position Z Zoom이 켜져 있을 때 사용합니다.")]
    [SerializeField, Min(0f)] private float lethalImpactExtraZoomZ = 1.5f;
    [Tooltip("사망 타격일 때의 히트스톱 시간(초)입니다. 평소 히트스톱 대신 사용합니다.")]
    [SerializeField, Min(0f)] private float lethalHitStopDuration = 0.5f;
    [Tooltip("사망 타격일 때 히트스톱 동안의 게임 속도(0~1)입니다. 작을수록 더 느려집니다.")]
    [SerializeField, Range(0f, 1f)] private float lethalHitStopTimeScale = 0.03f;
    [Tooltip("사망 타격 후 원래 속도로 돌아오는 곡선입니다. 가로축은 경과 비율(0~1), 세로축은 회복 정도(0=느린 속도, 1=원래 속도)입니다. Lethal Hit Stop Duration 동안 이 곡선을 따라 회복합니다.")]
    [SerializeField] private AnimationCurve lethalSlowMotionRecoveryCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    // ===== 선택 · 정보 포커스 =====
    [Header("선택 · 정보 포커스")]
    [Tooltip("캐릭터를 선택하면 카메라가 그 캐릭터 쪽으로 이동하는 기능을 사용합니다.")]
    [SerializeField] private bool enableCharacterSelectionFocus = true;
    [Tooltip("캐릭터 선택 포커스로 이동하는 시간(초)입니다. Minimum 값보다 짧으면 Minimum 값을 사용합니다.")]
    [SerializeField] private float characterSelectionFocusDuration = 0.55f;
    [Tooltip("캐릭터 선택 포커스 이동 시간의 최소값(초)입니다.")]
    [SerializeField] private float minimumCharacterSelectionFocusDuration = 0.55f;
    [Tooltip("그리드 기반 오프셋을 끈 경우, 선택 포커스 위치에 더하는 고정 X/Y 오프셋입니다.")]
    [SerializeField] private Vector2 characterSelectionFocusOffset = new Vector2(0f, 0.25f);
    [Tooltip("켜면 선택한 캐릭터가 서 있는 그리드 칸 위치에 따라 포커스 오프셋을 계산합니다(아래 네 모서리 값을 보간).")]
    [SerializeField] private bool useGridBasedCharacterSelectionFocusOffset = true;
    [Tooltip("그리드 기반 오프셋 계산에 사용하는 그리드 가로 칸 수입니다.")]
    [SerializeField] private int characterSelectionFocusGridColumnCount = 7;
    [Tooltip("그리드 기반 오프셋 계산에 사용하는 그리드 세로 칸 수입니다.")]
    [SerializeField] private int characterSelectionFocusGridRowCount = 5;
    [Tooltip("그리드 왼쪽 위 칸을 선택했을 때의 포커스 X/Y 오프셋입니다.")]
    [SerializeField] private Vector2 characterSelectionFocusLeftTopOffset = new Vector2(-1f, 0.5f);
    [Tooltip("그리드 왼쪽 아래 칸을 선택했을 때의 포커스 X/Y 오프셋입니다.")]
    [SerializeField] private Vector2 characterSelectionFocusLeftBottomOffset = new Vector2(-1f, -1f);
    [Tooltip("그리드 오른쪽 위 칸을 선택했을 때의 포커스 X/Y 오프셋입니다.")]
    [SerializeField] private Vector2 characterSelectionFocusRightTopOffset = new Vector2(1f, 0.5f);
    [Tooltip("그리드 오른쪽 아래 칸을 선택했을 때의 포커스 X/Y 오프셋입니다.")]
    [SerializeField] private Vector2 characterSelectionFocusRightBottomOffset = new Vector2(1f, -1f);
    [Tooltip("켜면 캐릭터 선택 포커스 때 카메라 Z를 Character Selection Focus Z Offset 위치로 옮깁니다. 끄면 현재 Z를 유지합니다.")]
    [SerializeField] private bool useCharacterSelectionFocusZ = true;
    [Tooltip("캐릭터 선택 포커스 Z = Map Position Z + 이 값입니다. 음수면 뒤로 물러나고(축소), 양수면 앞으로 다가갑니다(확대).")]
    [SerializeField] private float characterSelectionFocusZOffset = -9f;
    [Tooltip("켜면 캐릭터 선택 포커스 때 Orthographic Size를 바꿉니다. 직교 카메라용 옵션입니다.")]
    [SerializeField] private bool useCharacterSelectionFocusOrthographicSize = false;
    [Tooltip("캐릭터 선택 포커스 때 사용할 Orthographic Size입니다.")]
    [SerializeField] private float characterSelectionFocusOrthographicSize = 4.4f;
    [Tooltip("켜면 캐릭터 선택·몬스터 정보 포커스 위치를 Min/Max Camera Position 범위 안으로 제한합니다.")]
    [SerializeField] private bool clampCharacterSelectionFocusPosition = false;
    [Tooltip("몬스터 정보를 열 때 카메라가 그 몬스터 쪽으로 이동하는 기능을 사용합니다.")]
    [SerializeField] private bool enableMonsterInfoFocus = true;
    [Tooltip("몬스터 정보 포커스 위치에 더하는 고정 X/Y 오프셋입니다.")]
    [SerializeField] private Vector2 monsterInfoFocusOffset = Vector2.zero;
    [Tooltip("몬스터 정보 포커스 때 그리드 위치에 따른 X 오프셋에 곱하는 배율입니다.")]
    [SerializeField, Min(0f)] private float monsterInfoFocusXMultiplier = 1.75f;
    [Tooltip("몬스터 정보 포커스 때 카메라 Z = 기준 위치 Z + 이 값입니다. 양수면 앞으로 다가갑니다.")]
    [SerializeField] private float monsterInfoFocusZOffset = 2f;
    [Tooltip("몬스터 정보 포커스로 이동하는 시간(초)입니다. 0.55 또는 0.2로 두면 0.3초를 사용합니다.")]
    [SerializeField, Min(0f)] private float monsterInfoFocusDuration = 0.3f;

    // ===== 마우스 패럴랙스 =====
    [Header("마우스 패럴랙스")]
    [Tooltip("마우스 위치에 따라 카메라가 살짝 움직이는 패럴랙스 효과를 사용합니다.")]
    [SerializeField] private bool enableMouseParallax = true;
    [Tooltip("마우스가 화면 끝에 있을 때 카메라가 움직이는 최대 X/Y 거리입니다.")]
    [SerializeField] private Vector2 mouseParallaxPositionAmount = new Vector2(0.08f, 0.05f);
    [Tooltip("마우스 상하 이동에 따른 카메라 X 회전, 좌우 이동에 따른 Y 회전의 기본 각도입니다.")]
    [SerializeField] private Vector2 mouseParallaxRotationAmount = new Vector2(1f, 1f);
    [Tooltip("Mouse Parallax Y 회전 추가 배율입니다. 0이면 Y 회전 없음, 1이면 기존 설정 유지입니다.")]
    [SerializeField, Min(0f)] private float mouseParallaxYRotationMultiplier = 1f;
    [Tooltip("캐릭터/몬스터 그리드 선택 포커스 중에도 줌 상태의 Parallax 강도를 사용합니다.")]
    [SerializeField] private bool treatGridSelectionAsZoomForParallax = true;
    [Tooltip("패럴랙스가 마우스를 따라가는 속도입니다. 클수록 빠르게 반응하고, 0이면 즉시 따라갑니다.")]
    [SerializeField, Min(0f)] private float mouseParallaxSmoothSpeed = 8f;
    [Tooltip("카메라 줌·포커스·피격 연출 중에 패럴랙스 세기에 곱하는 배율(0~1)입니다. 0이면 연출 중에는 패럴랙스를 끕니다.")]
    [SerializeField, Range(0f, 1f)] private float mouseParallaxCameraMotionMultiplier = 0.35f;

    // ===== 몬스터 페이즈 조명 =====
    [Header("몬스터 페이즈 조명")]
    [Tooltip("몬스터 페이즈 카메라 연출에서 밝기를 조절할 씬의 Global Light 2D입니다. BattleCameraController에 한 번만 연결하면 됩니다.")]
    [SerializeField] private Light2D monsterPhaseGlobalLight2D;

    private BattleCameraFrame cameraFrame;
    private Camera frameCamera;
    private Quaternion baseCameraRotation = Quaternion.identity;
    private BattleCameraFrame CameraTransform
    {
        get
        {
            if (cameraFrame == null || frameCamera != targetCamera)
            {
                frameCamera = targetCamera;
                cameraFrame = new BattleCameraFrame(targetCamera.transform, boardPresentation,
                    scenePoseUsesBoardFrame && boardPresentation != null ? baseCameraRotation : Quaternion.identity,
                    baseCameraRotation);
                scenePoseUsesBoardFrame = false;
            }
            return cameraFrame;
        }
    }
    public Vector3 WorldToCameraFrame(Vector3 world) => targetCamera != null ? CameraTransform.ToFramePoint(world) : world;
    public Vector3 CameraFrameToWorld(Vector3 point) => targetCamera != null ? CameraTransform.ToWorldPoint(point) : point;
    public Quaternion CameraFrameRotationToWorld(Quaternion rotation) =>
        boardPresentation != null && targetCamera != null ? CameraTransform.ActiveRotation * rotation : rotation;
    private Vector3 FramePoint(Vector3 world) => CameraTransform.ToFramePoint(world);
    private Vector3 FocusPosition(Transform target) => FramePoint(target.position);

    private float activeBattleEffectReturnLeadProgress;
    public Light2D MonsterPhaseGlobalLight2D => monsterPhaseGlobalLight2D;
    private Coroutine monsterPhaseLightingRoutine;
    private bool monsterPhaseLightingSaved;
    private float monsterPhaseOriginalLightIntensity;

    private void StartMonsterPhaseStepLighting(MonsterPhaseCameraSequence.CameraStep step)
    {
        if (monsterPhaseGlobalLight2D == null || step == null || !step.overrideLightIntensity)
            return;
        if (!monsterPhaseLightingSaved)
        {
            monsterPhaseOriginalLightIntensity = monsterPhaseGlobalLight2D.intensity;
            monsterPhaseLightingSaved = true;
        }
        StartMonsterPhaseLightTransition(Mathf.Max(0f, step.lightIntensity), step.duration, step.curve);
    }

    private void StartMonsterPhaseReturnLighting(MonsterPhaseCameraSequence sequence)
    {
        if (!monsterPhaseLightingSaved || monsterPhaseGlobalLight2D == null || sequence == null)
            return;
        StartMonsterPhaseLightTransition(monsterPhaseOriginalLightIntensity,
            sequence.ReturnDuration, sequence.ReturnCurve);
    }

    private void StartMonsterPhaseLightTransition(float intensity, float duration, AnimationCurve curve)
    {
        if (monsterPhaseLightingRoutine != null)
        {
            StopCoroutine(monsterPhaseLightingRoutine);
            monsterPhaseLightingRoutine = null;
        }
        if (monsterPhaseGlobalLight2D == null)
            return;
        if (duration <= 0f || !isActiveAndEnabled)
        {
            monsterPhaseGlobalLight2D.intensity = intensity;
            return;
        }
        monsterPhaseLightingRoutine = StartCoroutine(AnimateMonsterPhaseLight(intensity, duration, curve));
    }

    private IEnumerator AnimateMonsterPhaseLight(float intensity, float duration, AnimationCurve curve)
    {
        if (monsterPhaseGlobalLight2D == null)
            yield break;
        float startingIntensity = monsterPhaseGlobalLight2D.intensity;
        float elapsed = 0f;
        while (elapsed < duration && monsterPhaseGlobalLight2D != null)
        {
            elapsed += GetCameraDeltaTime();
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = curve != null ? curve.Evaluate(t) : t * t * (3f - 2f * t);
            monsterPhaseGlobalLight2D.intensity = Mathf.Lerp(startingIntensity, intensity, eased);
            yield return null;
        }
        if (monsterPhaseGlobalLight2D != null)
            monsterPhaseGlobalLight2D.intensity = intensity;
        monsterPhaseLightingRoutine = null;
    }

    private void RestoreMonsterPhaseLightingImmediate()
    {
        if (monsterPhaseLightingRoutine != null)
        {
            StopCoroutine(monsterPhaseLightingRoutine);
            monsterPhaseLightingRoutine = null;
        }
        if (monsterPhaseLightingSaved && monsterPhaseGlobalLight2D != null)
            monsterPhaseGlobalLight2D.intensity = monsterPhaseOriginalLightIntensity;
        monsterPhaseLightingSaved = false;
    }

    private MonsterPhaseCameraSequence activeMonsterPhaseCamera;
    private Coroutine monsterPhaseStepsRoutine;
    private Coroutine monsterPhaseReturnRoutine;
    private bool monsterPhaseStepsRunning;
    private bool monsterPhaseReturnRequested;
    private bool monsterPhaseReturning;

    private void ClearMonsterPhaseCameraState()
    {
        RestoreMonsterPhaseLightingImmediate();
        if (monsterPhaseStepsRoutine != null)
            StopCoroutine(monsterPhaseStepsRoutine);
        if (monsterPhaseReturnRoutine != null)
            StopCoroutine(monsterPhaseReturnRoutine);
        monsterPhaseStepsRoutine = null;
        monsterPhaseReturnRoutine = null;
        monsterPhaseStepsRunning = false;
        monsterPhaseReturnRequested = false;
        monsterPhaseReturning = false;
        activeMonsterPhaseCamera = null;
    }

    private GridManager combatEdgeGridManager;

    private bool turnExecutionEventActive;
    private bool pendingTurnCameraReturn;
    private BattleTurnExecutor cachedTurnExecutor;
    private Coroutine deferredReturnRoutine;

    private void OnEnable()
    {
        BattleTurnExecutor.BattleExecutionStarted -= HandleTurnExecutionStarted;
        BattleTurnExecutor.BattleExecutionStarted += HandleTurnExecutionStarted;
        BattleTurnExecutor.PlayerTurnReturned -= HandlePlayerTurnReturned;
        BattleTurnExecutor.PlayerTurnReturned += HandlePlayerTurnReturned;
        BattleDamageTextPopupUI.DamageFeedbackRequested -= RecordImpactDamage;
        BattleDamageTextPopupUI.DamageFeedbackRequested += RecordImpactDamage;
    }

    // ===== 타격 세기 판별 =====
    private int recordedImpactDamage;
    private int recordedImpactFrame = -10;

    /// <summary>방금 들어간 타격의 세기입니다. 0=약함, 1=보통, 2=큼. 범위 공격은 가장 큰 피해를 기준으로 합니다.</summary>
    public int CurrentImpactTier
    {
        get
        {
            // 중독 같은 이전 피해가 다음 타격 세기에 섞이지 않게 방금 들어온 피해만 씁니다.
            if (Time.frameCount - recordedImpactFrame > 1)
                return 0;
            if (recordedImpactDamage >= heavyHitDamage)
                return 2;
            return recordedImpactDamage >= mediumHitDamage ? 1 : 0;
        }
    }

    private void RecordImpactDamage(Transform target, int damage)
    {
        recordedImpactDamage = Time.frameCount == recordedImpactFrame
            ? Mathf.Max(recordedImpactDamage, damage)
            : damage;
        recordedImpactFrame = Time.frameCount;
    }

    private float GetHitStopDuration(int impactTier)
    {
        if (impactTier >= 2)
            return heavyHitStopDuration;
        return impactTier == 1 ? mediumHitStopDuration : lightHitStopDuration;
    }

    // ===== 사망 타격 판별 =====
    private readonly List<BattleCharacter> lethalWatchCharacters = new();
    private readonly List<MonsterUnit> lethalWatchMonsters = new();

    // 지금 살아 있는 유닛을 기록합니다. 이후 피격 연출 때 이 중 사망한 유닛이 있으면 사망 타격으로 봅니다.
    private void CaptureLethalImpactWatch()
    {
        lethalWatchCharacters.Clear();
        lethalWatchMonsters.Clear();

        foreach (BattleCharacter character in FindObjectsByType<BattleCharacter>(FindObjectsSortMode.None))
        {
            if (character != null && character.RuntimeData != null && !character.RuntimeData.IsDead)
                lethalWatchCharacters.Add(character);
        }

        foreach (MonsterUnit monster in FindObjectsByType<MonsterUnit>(FindObjectsSortMode.None))
        {
            if (monster != null && monster.RuntimeData != null && !monster.RuntimeData.IsDead)
                lethalWatchMonsters.Add(monster);
        }
    }

    // 기록한 유닛 중 사망한 유닛을 목록에서 빼고 killed로 알립니다. (한 번만 사망 연출)
    // 마지막 적, 보스, 아군이 쓰러진 중요한 처치일 때만 true를 돌려줍니다.
    private bool ConsumeLethalImpact(out bool killed)
    {
        bool major = false;
        bool monsterKilled = false;

        for (int i = lethalWatchCharacters.Count - 1; i >= 0; i--)
        {
            BattleCharacter character = lethalWatchCharacters[i];
            if (character == null || character.RuntimeData == null || character.RuntimeData.IsDead)
            {
                lethalWatchCharacters.RemoveAt(i);
                major = true;
            }
        }

        for (int i = lethalWatchMonsters.Count - 1; i >= 0; i--)
        {
            MonsterUnit monster = lethalWatchMonsters[i];
            if (monster == null || monster.RuntimeData == null || monster.RuntimeData.IsDead)
            {
                lethalWatchMonsters.RemoveAt(i);
                monsterKilled = true;
                major |= monster != null && monster.RuntimeData != null &&
                    string.Equals(monster.RuntimeData.Grade, "Boss", System.StringComparison.OrdinalIgnoreCase);
            }
        }

        killed = major || monsterKilled;
        if (monsterKilled && !major)
            major = !HasLivingMonster();

        return major && enableLethalImpact;
    }

    // 전투 중 소환되거나 분열한 적도 포함해 살아 있는 적이 남았는지 확인합니다.
    private static bool HasLivingMonster()
    {
        foreach (MonsterUnit monster in FindObjectsByType<MonsterUnit>(FindObjectsSortMode.None))
        {
            if (monster != null && monster.RuntimeData != null && !monster.RuntimeData.IsDead)
                return true;
        }

        return false;
    }

    private void HandleTurnExecutionStarted()
    {
        turnExecutionEventActive = true;
        gridMovementFocusedUnit = null;
        pendingTurnCameraReturn = false;
        if (deferredReturnRoutine != null)
        {
            StopCoroutine(deferredReturnRoutine);
            deferredReturnRoutine = null;
        }

        // End 버튼으로 행동이 실행되면 평소 자세(Battle Position/Rotation)로 전환하고 이동합니다.
        SetReservationCameraPoseActive(false);
        CaptureLethalImpactWatch();
        MoveToCurrentCameraPose();
    }

    private void HandlePlayerTurnReturned()
    {
        turnExecutionEventActive = false;
        BattleActorOcclusionFader.End();

        if (!pendingTurnCameraReturn || !isActiveAndEnabled)
            return;

        pendingTurnCameraReturn = false;
        if (deferredReturnRoutine != null)
            StopCoroutine(deferredReturnRoutine);
        deferredReturnRoutine = StartCoroutine(FinishDeferredTurnCameraReturn());
    }

    // 예약 자세(캐릭터 패널이 올라와 있는 동안: Map Position·씬 회전) ↔ 평소 자세(Battle Position/Rotation)를 바꿉니다.
    // 카메라의 월드 위치·회전은 유지한 채 기준만 바꾸며, 진행 중이던 이동은 이전 기준의 좌표라 중단합니다.
    // stopActiveRoutines가 false면 호출한 코루틴이 직접 이동을 관리합니다. (패널 다운 복귀 중 호출용)
    private void SetReservationCameraPoseActive(bool active, bool stopActiveRoutines = true)
    {
        if (useReservationCameraPose == active)
            return;

        useReservationCameraPose = active;
        if (targetCamera == null)
            return;

        RemoveMouseParallax();
        RemoveExternalShakeOffset();
        EndZoomFollowTarget();
        if (stopActiveRoutines && routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
        if (stopActiveRoutines && panelDownReturnRoutine != null)
        {
            StopCoroutine(panelDownReturnRoutine);
            panelDownReturnRoutine = null;
        }

        if (boardPresentation != null)
        {
            CameraTransform.SetActiveRotationKeepingWorldPose(
                active ? baseCameraRotation : Quaternion.Euler(battleRotation));
        }
    }

    // 현재 자세의 기본 위치·회전으로 이동합니다.
    private void MoveToCurrentCameraPose()
    {
        if (targetCamera == null || !isActiveAndEnabled || activeMonsterPhaseCamera != null)
            return;

        ClearImpactOffset();
        hasActiveGridSelectionFocus = false;
        hasActiveMonsterInfoFocus = false;
        routine = StartCoroutine(MoveCamera(
            defaultPosition, defaultSize, battlePositionMoveDuration, false, true, false, 0f));
    }

    private IEnumerator FinishDeferredTurnCameraReturn()
    {
        // 이전 행동/타격 효과가 종료되는 프레임에서 카메라가 튀지 않도록 다음 프레임에 복귀합니다.
        yield return null;
        // PlayerTurnReturned can be emitted before IsExecuting is cleared.
        // Wait for that flag to settle rather than abandoning the zoom-out.
        while (!turnExecutionEventActive && IsTurnCameraExecutionActive())
            yield return null;
        deferredReturnRoutine = null;
        if (turnExecutionEventActive)
            yield break;

        // 턴 종료는 전투 종료가 아닙니다. 예약 입력으로 돌아갈 때는
        // 기본 카메라(Y=1)를 경유하지 않고 현재 선택 캐릭터 구도로 복귀합니다.
        if (TryRestoreSelectedCharacterFocusAfterTurn())
            yield break;

        // 선택된 캐릭터가 없거나 전투가 끝난 경우에만 기본 구도로 돌아갑니다.
        yield return ReturnDefault();
    }

    private bool TryRestoreSelectedCharacterFocusAfterTurn()
    {
        if (BattleResultChecker.Instance != null && BattleResultChecker.Instance.BattleEnded)
            return false;

        BattleTimelineController timeline =
            FindFirstObjectByType<BattleTimelineController>(FindObjectsInactive.Include);
        if (!enableCharacterSelectionFocus || timeline == null || timeline.SelectedCharacter == null)
            return false;

        if (targetCamera == null)
            targetCamera = Camera.main;
        if (targetCamera == null)
            return false;

        // 마지막 전투 행동의 카메라 소유권만 해제합니다.
        // ReturnDefault()로 중간에 기본 위치까지 줌아웃하지 않습니다.
        RemoveMouseParallax();
        EndZoomFollowTarget();
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
        if (panelDownReturnRoutine != null)
        {
            StopCoroutine(panelDownReturnRoutine);
            panelDownReturnRoutine = null;
        }
        ClearImpactOffset();
        BattleEffectPlaneRotation.BeginCameraReturnFeedback(returnDuration, zoomCurve);
        ApplyCameraRotationZ(0f);
        ResetDamageImpactRotationSequence();
        hasActiveCombatZoom = false;
        ResetCombatFocusTracking();
        hasActiveMonsterInfoFocus = false;
        hasActiveGridSelectionFocus = false;

        timeline.RefocusCurrentSelectedCharacterWhenInputReady();
        return true;
    }

    private bool ShouldPreserveTurnSelectionFocus()
    {
        if (BattleResultChecker.Instance != null && BattleResultChecker.Instance.BattleEnded)
            return false;
        if (!turnExecutionEventActive && !pendingTurnCameraReturn && deferredReturnRoutine == null)
            return false;

        BattleTimelineController timeline =
            FindFirstObjectByType<BattleTimelineController>(FindObjectsInactive.Include);
        return timeline != null && timeline.SelectedCharacter != null;
    }

    private bool IsTurnCameraExecutionActive()
    {
        if (!preserveCameraBetweenActions)
            return false;

        if (cachedTurnExecutor == null)
            cachedTurnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Exclude);

        return turnExecutionEventActive ||
               (cachedTurnExecutor != null && cachedTurnExecutor.IsExecuting);
    }

    private Transform gridMovementFocusedUnit;

    private bool useReservationCameraPose;

    private float defaultSize;
    // 현재 기준 위치(평소: Battle Position, 캐릭터 패널이 올라와 있는 예약 행동 입력 중: Map Position)를 카메라 프레임 좌표로 변환한 값입니다.
    // 기본 위치와 모든 오프셋의 기준입니다.
    private Vector3 CurrentBasePosition => useReservationCameraPose ? mapPosition : battlePosition;
    private Vector3 defaultPosition => targetCamera != null ? CameraTransform.ToFramePoint(CurrentBasePosition) : CurrentBasePosition;
    private Coroutine routine;
    private Coroutine panelDownReturnRoutine;
    private bool holdDefaultReturn;
    private bool hasActiveCombatZoom;
    private bool hasActiveMonsterInfoFocus;
    private bool hasActiveGridSelectionFocus;

    private enum CombatCameraFocusMode
    {
        None,
        Melee,
        Ranged
    }

    private Transform activeCombatFocusOwner;
    private CombatCameraFocusMode activeCombatFocusMode = CombatCameraFocusMode.None;

    private Transform zoomFollowTarget;
    private Transform dashAttackFollowTarget;
    private Vector3 zoomFollowVelocity;
    private Vector3 movementFocusVelocity;
    private float ZoomFollowSmoothTime => Mathf.Max(0.01f, movementFollowSmoothTime);

    private Vector3 activeImpactOffset;
    private Vector3 lastImpactAppliedPosition;
    private bool isImpactHitStopActive;
    private float previousTimeScale = 1f;
    private bool impactHitStopPausedVfx;
    private bool skipImpactRecoveryBoost;
    private Coroutine impactRecoverySpeedRoutine;
    private bool isImpactRecoverySpeedActive;
    private float impactRecoveryBaseTimeScale = 1f;
    private int damageImpactRotationIndex;
    private int nextImpactHorizontalDirection = 1;
    private bool hasPreparedDamageImpact;
    private bool hasPreparedRangedImpact;
    private float preparedImpactBaseX;
    private float preparedImpactBaseZ;

    private Vector2 currentMouseParallax;
    private Vector3 lastMouseParallaxPositionOffset;
    private Quaternion lastMouseParallaxRotationOffset = Quaternion.identity;
    private bool hasAppliedMouseParallax;
    private Coroutine externalShakeRoutine;
    private Vector3 externalShakeOffset;
    private Vector3 appliedExternalShakeOffset;
    private bool hasAppliedExternalShake;
    private bool hasCinematicCameraState;
    private Vector3 cinematicRestorePosition;
    private Quaternion cinematicRestoreRotation;
    private float cinematicRestoreSize;

    public bool IsCombatZoomActive => hasActiveCombatZoom;
    public bool IsMonsterInfoFocusActive => hasActiveMonsterInfoFocus;

    public IEnumerator WaitForCurrentMotionComplete()
    {
        Coroutine currentMotion = routine;
        if (currentMotion != null)
            yield return currentMotion;
    }

    private void Awake()
    {
        Instance = this;

        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera != null)
        {
            // 씬에 설정한 Main Camera 회전을 전투 카메라의 기준 회전으로 사용합니다. (보드 Camera Pitch는 사용하지 않음)
            baseCameraRotation = targetCamera.transform.rotation;
            Vector3 initialFramePosition = CameraTransform.position;
            defaultSize = targetCamera.orthographicSize;
            hasSceneCameraRotation = true;

            // 평소 카메라는 Battle Position/Rotation을 사용합니다.
            // 씬에 둔 카메라 자세(Map Position·회전)는 캐릭터 패널이 올라와 있는 예약 행동 입력 중의 기준입니다.
            if (boardPresentation != null)
            {
                CameraTransform.SetActiveRotationKeepingWorldPose(Quaternion.Euler(battleRotation));
                targetCamera.transform.SetPositionAndRotation(battlePosition, Quaternion.Euler(battleRotation));
            }
            // 씬 복원 시 임시 지도/연출 카메라 위치를 전투 포커스 기준으로 저장하지 않습니다.
        }
    }

    private bool hasSceneCameraRotation;

    /// <summary>씬에 설정한 Main Camera 회전의 X값(보드 Camera Pitch 기준)입니다. Awake 이후에만 true를 돌려줍니다.</summary>
    public bool TryGetSceneCameraPitch(out float pitch)
    {
        pitch = 0f;
        if (!hasSceneCameraRotation)
            return false;

        float x = baseCameraRotation.eulerAngles.x;
        pitch = x > 180f ? x - 360f : x;
        return true;
    }

    private void OnDisable()
    {
        BattleTurnExecutor.BattleExecutionStarted -= HandleTurnExecutionStarted;
        BattleTurnExecutor.PlayerTurnReturned -= HandlePlayerTurnReturned;
        BattleDamageTextPopupUI.DamageFeedbackRequested -= RecordImpactDamage;
        turnExecutionEventActive = false;
        pendingTurnCameraReturn = false;
        if (deferredReturnRoutine != null)
        {
            StopCoroutine(deferredReturnRoutine);
            deferredReturnRoutine = null;
        }
        gridMovementFocusedUnit = null;
        RestoreCinematicCameraImmediate();
        ClearMonsterPhaseCameraState();
        StopExternalShake();
        RemoveMouseParallax();
        RestoreTimeScaleIfNeeded();
        CancelImpactRecoverySpeedBoost();
        ClearImpactOffset();
        ForceReturnDefaultImmediate();
    }

    private void Update()
    {
        if (targetCamera != null) { Vector3 currentFramePosition = CameraTransform.position; }
        RemoveExternalShakeOffset();
        RemoveMouseParallax();
        HandleZoomFollowTarget();
    }

    private void LateUpdate()
    {
        HandleDashAttackFollow();
        ApplyMouseParallax();
        ApplyExternalShakeOffset();
    }

    public bool UsesCameraTransform(Transform candidate)
    {
        if (targetCamera == null)
            targetCamera = GetComponent<Camera>();
        if (targetCamera == null)
            targetCamera = Camera.main;

        return targetCamera != null && candidate == targetCamera.transform;
    }

    // The monster information panel uses the panel-down camera height as its origin,
    // then offsets the focus toward the monster's grid cell.
    public void FocusMonsterInfoForGridIndex(Transform target, int gridIndex)
    {
        if (!enableMonsterInfoFocus || target == null || hasActiveCombatZoom)
            return;

        if (targetCamera == null)
            targetCamera = Camera.main;
        if (targetCamera == null)
            return;

        if (panelDownReturnRoutine != null)
        {
            StopCoroutine(panelDownReturnRoutine);
            panelDownReturnRoutine = null;
        }

        RemoveMouseParallax();
        EndZoomFollowTarget();
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
        ClearImpactOffset();
        ApplyCameraRotationZ(0f);

        Vector2 gridOffset = GetCharacterSelectionGridFocusOffset(gridIndex);
        Vector3 destination = GetNeutralBattlePosition();
        destination.x += gridOffset.x * monsterInfoFocusXMultiplier + monsterInfoFocusOffset.x;
        destination.y += gridOffset.y + monsterInfoFocusOffset.y;
        destination.z = defaultPosition.z + monsterInfoFocusZOffset;

        hasActiveMonsterInfoFocus = true;
        hasActiveGridSelectionFocus = false;
        MoveCameraWithOptionalImmediate(
            destination,
            defaultSize,
            Mathf.Approximately(monsterInfoFocusDuration, 0.55f) || Mathf.Approximately(monsterInfoFocusDuration, 0.2f)
                ? 0.3f : monsterInfoFocusDuration,
            clampCharacterSelectionFocusPosition,
            true);
    }

    public bool TryBeginCinematicCamera()
    {
        if (hasCinematicCameraState)
            return false;

        return BeginCinematicCamera();
    }

    public bool BeginCinematicCamera()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;
        if (targetCamera == null)
            return false;

        RemoveExternalShakeOffset();
        RemoveMouseParallax();
        EndZoomFollowTarget();
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
        ClearImpactOffset();

        if (!hasCinematicCameraState)
        {
            cinematicRestorePosition = CameraTransform.position;
            cinematicRestoreRotation = CameraTransform.rotation;
            cinematicRestoreSize = targetCamera.orthographicSize;
            hasCinematicCameraState = true;
        }

        return true;
    }

    public void ApplyCinematicCameraPose(
        Vector3 position,
        Quaternion rotation,
        float orthographicSize,
        bool applyPosition,
        bool applyRotation,
        bool applyOrthographicSize)
    {
        if (targetCamera == null || !hasCinematicCameraState)
            return;

        RemoveExternalShakeOffset();
        RemoveMouseParallax();

        BattleCameraFrame cameraTransform = CameraTransform;
        if (applyPosition)
            cameraTransform.position = FramePoint(position);
        if (applyRotation)
            cameraTransform.rotation = CameraTransform.ToFrameRotation(rotation);
        if (applyOrthographicSize && targetCamera.orthographic)
            targetCamera.orthographicSize = Mathf.Max(0.01f, orthographicSize);
    }

    public void RestoreCinematicCameraImmediate()
    {
        if (!hasCinematicCameraState)
            return;

        if (targetCamera != null)
        {
            RemoveExternalShakeOffset();
            RemoveMouseParallax();
            CameraTransform.SetPositionAndRotation(
                cinematicRestorePosition,
                cinematicRestoreRotation);
            if (targetCamera.orthographic)
                targetCamera.orthographicSize = cinematicRestoreSize;
        }

        hasCinematicCameraState = false;
    }

    public void EndCinematicCameraKeepingCurrentPose()
    {
        StopExternalShake();
        ClearMouseParallaxImmediate();
        EndZoomFollowTarget();
        movementFocusVelocity = Vector3.zero;
        hasCinematicCameraState = false;
    }

    public void PlayExternalShake(float duration, float strength, float frequency, bool useUnscaledTime)
    {
        StopExternalShake();

        if (!isActiveAndEnabled || targetCamera == null || duration <= 0f || strength <= 0f)
            return;

        externalShakeRoutine = StartCoroutine(
            ExternalShakeRoutine(duration, strength, frequency, useUnscaledTime));
    }

    public void StopExternalShake()
    {
        if (externalShakeRoutine != null)
        {
            StopCoroutine(externalShakeRoutine);
            externalShakeRoutine = null;
        }

        RemoveExternalShakeOffset();
        externalShakeOffset = Vector3.zero;
    }

    private IEnumerator ExternalShakeRoutine(
        float duration,
        float strength,
        float frequency,
        bool useUnscaledTime)
    {
        float safeDuration = Mathf.Max(0f, duration);
        float safeStrength = Mathf.Max(0f, strength);
        float safeFrequency = Mathf.Max(0f, frequency);
        float seedX = Random.Range(0f, 1000f);
        float seedY = Random.Range(0f, 1000f);
        float elapsed = 0f;

        while (elapsed < safeDuration)
        {
            elapsed += useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            float progress = safeDuration > 0f ? Mathf.Clamp01(elapsed / safeDuration) : 1f;
            float amount = safeStrength * (1f - progress);
            float sample = elapsed * safeFrequency;
            externalShakeOffset = new Vector3(
                (Mathf.PerlinNoise(seedX, sample) * 2f - 1f) * amount,
                (Mathf.PerlinNoise(seedY, sample) * 2f - 1f) * amount,
                0f);
            yield return null;
        }

        externalShakeOffset = Vector3.zero;
        externalShakeRoutine = null;
    }

    private void ApplyExternalShakeOffset()
    {
        if (targetCamera == null || externalShakeOffset == Vector3.zero)
            return;

        appliedExternalShakeOffset = externalShakeOffset;
        CameraTransform.localPosition += appliedExternalShakeOffset;
        hasAppliedExternalShake = true;
    }

    private void RemoveExternalShakeOffset()
    {
        if (targetCamera == null || !hasAppliedExternalShake)
            return;

        CameraTransform.localPosition -= appliedExternalShakeOffset;
        appliedExternalShakeOffset = Vector3.zero;
        hasAppliedExternalShake = false;
    }

    // Ultimate intro uses the movement focus distance, not the attack zoom.
    // The action camera can then take over when the skill actually executes.
    public IEnumerator FocusForUltimateIntroduction(Transform caster)
    {
        if (targetCamera == null || caster == null)
            yield break;

        hasActiveGridSelectionFocus = false;
        hasActiveCombatZoom = true;
        activeCombatFocusOwner = caster;
        activeCombatFocusMode = CombatCameraFocusMode.None;
        RemoveMouseParallax();
        hasActiveMonsterInfoFocus = false;
        EndZoomFollowTarget();
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
        ClearImpactOffset();

        Vector3 destination = FocusPosition(caster);
        destination.y += zoomOffset.y;
        destination.z = usePositionZZoom
            ? GetMovementZoomZPosition()
            : CameraTransform.position.z;
        float targetSize = useOrthographicSizeZoom
            ? zoomSize : targetCamera.orthographicSize;
        destination.x = CalculateCameraXForScreenAnchor(
            FocusPosition(caster), destination.z, CameraTransform.rotation,
            0.5f, targetSize) + zoomOffset.x;
        // Apply the same inward framing as direct movement before the cutscene starts.
        destination += GetCombatEdgeCameraOffset(FocusPosition(caster));

        // Combat focus is intentionally not clamped to the grid camera bounds.
        routine = StartCoroutine(MoveCamera(
            destination, targetSize, zoomDuration, false, useOrthographicSizeZoom));
        yield return routine;
    }

    public IEnumerator ZoomTo(Transform target)
    {
        if (targetCamera == null || target == null)
            yield break;

        yield return ZoomToPosition(target.position);
    }

    // Legacy entry points retained for existing boss phase call sites.
    // All camera settings live exclusively on the monster's own component.
    // No component means no phase-camera animation (and no global fallback).
    public IEnumerator PlayArabellaPhaseTransitionCamera(Transform target)
    {
        MonsterPhaseCameraSequence sequence = target != null
            ? target.GetComponentInParent<MonsterPhaseCameraSequence>() : null;
        if (sequence == null || !sequence.isActiveAndEnabled || !sequence.EnablePhaseCamera)
            yield break;

        // Start the camera sequence independently. The phase caller may yield this
        // legacy IEnumerator before playing its 2Phase clip; waiting here would
        // incorrectly postpone the animation until all camera steps had finished.
        // The camera remains owned by the monster and is returned by the existing
        // return call (or the component's Auto Return After Steps setting).
        StartCoroutine(PlayMonsterPhaseCamera(sequence.FocusTarget, sequence));
        yield break;
    }

    public IEnumerator ReturnFromArabellaPhaseTransitionCamera()
    {
        MonsterPhaseCameraSequence sequence = activeMonsterPhaseCamera;
        if (sequence != null)
            yield return ReturnFromMonsterPhaseCamera(sequence);
    }

    /// <summary>
    /// Play only the sequence configured on this particular monster prefab.
    /// This is not a global camera preset; callers explicitly select a monster.
    /// </summary>
    public IEnumerator PlayMonsterPhaseCamera(Transform target, MonsterPhaseCameraSequence sequence)
    {
        if (targetCamera == null)
            targetCamera = Camera.main;
        if (targetCamera == null || target == null || sequence == null || !sequence.EnablePhaseCamera)
            yield break;

        // Repeated calls from the same monster must not restart its unfinished steps.
        if (activeMonsterPhaseCamera == sequence && (monsterPhaseStepsRunning || monsterPhaseReturning))
            yield break;

        // Another monster explicitly taking ownership may cancel the previous sequence.
        if (activeMonsterPhaseCamera != null)
            ClearMonsterPhaseCameraState();
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
        StopExternalShake();
        RemoveMouseParallax();
        EndZoomFollowTarget();
        ClearImpactOffset();
        hasActiveMonsterInfoFocus = false;
        hasActiveGridSelectionFocus = false;
        activeMonsterPhaseCamera = sequence;
        sequence.NotifyPhaseCameraStarted();
        monsterPhaseStepsRunning = true;
        monsterPhaseReturnRequested = false;
        monsterPhaseReturning = false;

        // This coroutine owns the phase steps independently of the general combat camera.
        monsterPhaseStepsRoutine = StartCoroutine(RunMonsterPhaseCameraSteps(target, sequence));
        yield return monsterPhaseStepsRoutine;
    }

    private IEnumerator RunMonsterPhaseCameraSteps(Transform target, MonsterPhaseCameraSequence sequence)
    {
        MonsterPhaseCameraSequence.CameraStep[] steps = sequence.Steps;
        if (steps != null)
        {
            foreach (MonsterPhaseCameraSequence.CameraStep step in steps)
            {
                if (target == null || sequence == null || activeMonsterPhaseCamera != sequence)
                    yield break;
                if (step == null || !step.enabled)
                    continue;

                Vector3 destination = FocusPosition(target) + new Vector3(step.offset.x, step.offset.y, 0f);
                destination.z = step.zPosition;
                StartMonsterPhaseStepLighting(step);
                yield return MoveCameraUsingCurve(destination, step.orthographicSize,
                    step.duration, step.curve, targetCamera.orthographic);

                if (step.shake && step.shakeDuration > 0f && step.shakeStrength > 0f)
                    PlayExternalShake(step.shakeDuration, step.shakeStrength,
                        step.shakeFrequency, true);

                float elapsed = 0f;
                while (elapsed < step.holdDuration)
                {
                    elapsed += GetCameraDeltaTime();
                    yield return null;
                }
            }
        }

        monsterPhaseStepsRunning = false;
        monsterPhaseStepsRoutine = null;
        hasActiveCombatZoom = true;

        // The animation may request return before the last step completes.
        // In that case, defer return until this point instead of aborting the steps.
        if (activeMonsterPhaseCamera == sequence &&
            (monsterPhaseReturnRequested || sequence.AutoReturnAfterSteps))
        {
            if (!monsterPhaseReturning)
            {
                monsterPhaseReturning = true;
                monsterPhaseReturnRoutine = StartCoroutine(ReturnFromMonsterPhaseCameraAfterAnimation(sequence));
            }
        }
    }

    public IEnumerator ReturnFromMonsterPhaseCamera(MonsterPhaseCameraSequence sequence)
    {
        if (targetCamera == null)
            targetCamera = Camera.main;
        if (targetCamera == null || sequence == null || activeMonsterPhaseCamera != sequence)
            yield break;

        // Do not interrupt the camera steps, even if the phase clip ends first.
        monsterPhaseReturnRequested = true;
        while (activeMonsterPhaseCamera == sequence && monsterPhaseStepsRunning)
            yield return null;

        if (activeMonsterPhaseCamera != sequence)
            yield break;

        // Camera steps and the configured phase Animator must BOTH finish before return.
        yield return sequence.WaitForPhaseAnimationCompletion();
        if (activeMonsterPhaseCamera != sequence)
            yield break;

        if (!monsterPhaseReturning)
        {
            monsterPhaseReturning = true;
            monsterPhaseReturnRoutine = StartCoroutine(ReturnFromMonsterPhaseCameraSteps(sequence));
        }
        while (activeMonsterPhaseCamera == sequence && monsterPhaseReturning)
            yield return null;
    }

    private IEnumerator ReturnFromMonsterPhaseCameraAfterAnimation(MonsterPhaseCameraSequence sequence)
    {
        yield return sequence.WaitForPhaseAnimationCompletion();
        if (activeMonsterPhaseCamera != sequence)
            yield break;
        yield return ReturnFromMonsterPhaseCameraSteps(sequence);
    }

    private IEnumerator ReturnFromMonsterPhaseCameraSteps(MonsterPhaseCameraSequence sequence)
    {
        if (targetCamera == null || activeMonsterPhaseCamera != sequence)
            yield break;
        StopExternalShake();
        RemoveMouseParallax();
        EndZoomFollowTarget();
        ClearImpactOffset();
        ApplyCameraRotationZ(0f);
        ResetDamageImpactRotationSequence();
        StartMonsterPhaseReturnLighting(sequence);

        yield return MoveCameraUsingCurve(GetNeutralBattlePosition(), defaultSize,
            sequence.ReturnDuration, sequence.ReturnCurve, true, true);
        RestoreMonsterPhaseLightingImmediate();

        hasActiveCombatZoom = false;
        ResetCombatFocusTracking();
        hasActiveMonsterInfoFocus = false;
        hasActiveGridSelectionFocus = false;
        monsterPhaseReturnRoutine = null;
        monsterPhaseReturning = false;
        monsterPhaseReturnRequested = false;
        activeMonsterPhaseCamera = null;
    }

    private IEnumerator MoveCameraUsingCurve(
        Vector3 targetPosition,
        float targetSize,
        float duration,
        AnimationCurve curve,
        bool applyOrthographicSize,
        bool resetRotation = false)
    {
        Vector3 startPosition = CameraTransform.position;
        float startSize = targetCamera.orthographicSize;
        Quaternion startRotation = CameraTransform.rotation;

        if (duration <= 0f)
        {
            CameraTransform.position = targetPosition;
            if (applyOrthographicSize)
                targetCamera.orthographicSize = targetSize;
            if (resetRotation)
                CameraTransform.rotation = Quaternion.identity;
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += GetCameraDeltaTime();
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = curve != null ? curve.Evaluate(t) : t * t * (3f - 2f * t);
            CameraTransform.position = Vector3.Lerp(startPosition, targetPosition, eased);
            if (applyOrthographicSize)
                targetCamera.orthographicSize = Mathf.Lerp(startSize, targetSize, eased);
            if (resetRotation)
                CameraTransform.rotation = Quaternion.Slerp(startRotation, Quaternion.identity, eased);
            yield return null;
        }

        CameraTransform.position = targetPosition;
        if (applyOrthographicSize)
            targetCamera.orthographicSize = targetSize;
        if (resetRotation)
            CameraTransform.rotation = Quaternion.identity;
    }

    public IEnumerator ZoomToBetween(Transform first, Transform second)
    {
        if (targetCamera == null || first == null || second == null)
            yield break;

        Vector3 focusPosition = (first.position + second.position) * 0.5f;
        yield return ZoomToPosition(focusPosition);
    }

    public IEnumerator ZoomToAttacker(Transform attacker)
    {
        if (targetCamera == null || attacker == null)
            yield break;

        // 같은 공격자가 같은 근거리 연출을 연속으로 사용할 때만 현재 줌을 유지합니다.
        // 공격자가 바뀌거나 원거리 -> 근거리처럼 연출 타입이 바뀌면 새 기준으로 다시 포커스합니다.
        if (hasActiveCombatZoom &&
            activeCombatFocusOwner == attacker &&
            activeCombatFocusMode == CombatCameraFocusMode.Melee)
        {
            yield break;
        }

        yield return ZoomForActionTargets(attacker, null, false, false);
    }

    public IEnumerator ZoomToHitTarget(Transform hitTarget)
    {
        // 기존 호출부 호환용이다. 실제 기준은 피격자가 아니라 최초 타격자다.
        yield return ZoomToAttacker(hitTarget);
    }

    /// <summary>
    /// 원거리 공격의 시전자 중심 포커스입니다. 시전자가 없으면 현재 위치에서 Z만 적용합니다.
    /// </summary>
    public IEnumerator ZoomForRangedSkill(Transform attacker = null)
    {
        if (targetCamera == null)
            yield break;

        // 같은 공격자가 같은 원거리 연출을 연속으로 사용할 때만 현재 줌을 유지합니다.
        // 공격자가 바뀌거나 근거리 -> 원거리처럼 연출 타입이 바뀌면 Z 줌을 다시 갱신합니다.
        if (hasActiveCombatZoom &&
            activeCombatFocusOwner == attacker &&
            activeCombatFocusMode == CombatCameraFocusMode.Ranged)
        {
            yield break;
        }

        if (attacker != null)
        {
            yield return ZoomForActionTargets(attacker, null, false, true);
            yield break;
        }

        hasActiveGridSelectionFocus = false;
        hasActiveCombatZoom = true;
        activeCombatFocusOwner = attacker;
        activeCombatFocusMode = CombatCameraFocusMode.Ranged;
        ResetDamageImpactRotationSequence();
        RemoveMouseParallax();
        hasActiveMonsterInfoFocus = false;
        EndZoomFollowTarget();

        if (routine != null)
            StopCoroutine(routine);

        ClearImpactOffset();

        Vector3 targetPos = CameraTransform.position;
        targetPos.z = GetRangedExecutionZoomZPosition();

        routine = StartCoroutine(MoveCamera(
            targetPos,
            targetCamera.orthographicSize,
            rangedExecutionZoomDuration,
            false,
            false));
        yield return routine;
    }

    /// <summary>
    /// 버프/디버프는 상태 효과의 줌 거리에서 시전자를 향해 부드럽게 이동합니다.
    /// </summary>
    public IEnumerator ZoomForStatusSkill(Transform caster)
    {
        if (targetCamera == null || caster == null)
            yield break;

        hasActiveGridSelectionFocus = false;
        hasActiveCombatZoom = true;
        activeCombatFocusOwner = caster;
        activeCombatFocusMode = CombatCameraFocusMode.Ranged;
        ResetDamageImpactRotationSequence();
        RemoveMouseParallax();
        hasActiveMonsterInfoFocus = false;
        EndZoomFollowTarget();

        if (routine != null)
            StopCoroutine(routine);

        ClearImpactOffset();
        Vector3 destination = FocusPosition(caster);
        destination.x += zoomOffset.x;
        destination.y += zoomOffset.y;
        destination.z = defaultPosition.z + statusExecutionZoomZOffset;

        routine = StartCoroutine(MoveCamera(
            destination,
            targetCamera.orthographicSize,
            Mathf.Max(0.05f, statusCasterFocusDuration),
            false,
            false));
        yield return routine;
    }

    /// <summary>
    /// 대상들의 중심으로 전투 카메라를 천천히 이동합니다. 현재 줌 깊이는 유지합니다.
    /// 시전자 포커스와의 급격한 XY 전환을 방지합니다.
    /// </summary>
    public IEnumerator FocusCombatTargets(System.Collections.Generic.IReadOnlyList<Transform> targets)
    {
        if (targetCamera == null || targets == null || targets.Count == 0)
            yield break;

        Vector3 center = Vector3.zero;
        int validCount = 0;
        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] == null)
                continue;
            center += FocusPosition(targets[i]);
            validCount++;
        }

        if (validCount == 0)
            yield break;

        center /= validCount;
        Vector3 start = CameraTransform.position;
        Vector2 destinationXY = new Vector2(center.x + zoomOffset.x, center.y + zoomOffset.y);
        Vector2 offset = destinationXY - new Vector2(start.x, start.y);
        if (combatTargetFocusMaxDistance > 0f)
            offset = Vector2.ClampMagnitude(offset, combatTargetFocusMaxDistance);

        if (offset.sqrMagnitude < 0.0001f)
            yield break;

        RemoveMouseParallax();
        EndZoomFollowTarget();
        if (routine != null)
            StopCoroutine(routine);
        ClearImpactOffset();

        Vector3 destination = new Vector3(start.x + offset.x, start.y + offset.y, start.z);
        routine = StartCoroutine(MoveCamera(
            destination,
            targetCamera.orthographicSize,
            Mathf.Max(0.05f, combatTargetFocusDuration),
            false,
            false));
        yield return routine;
    }

    /// <summary>
    /// 시전자와 실제 효과 대상 전체를 한 구도로 잡습니다.
    /// 시전자 -> 피격자 이동 단계를 없애고, 시작 위치에서 최종 구도로 한 번만 이동합니다.
    /// 버프/디버프는 상태 효과 전용 줌 거리를 사용합니다.
    /// </summary>
    public IEnumerator ZoomForActionTargets(
        Transform caster, System.Collections.Generic.IReadOnlyList<Transform> targets,
        bool isStatusSkill, bool isRangedSkill, Vector3? fixedWorldTarget = null)
    {
        if (targetCamera == null || caster == null)
            yield break;
        // 행동 중인 유닛보다 앞에 그려지는 유닛을 반투명하게 합니다. (행동 대상은 제외)
        BattleActorOcclusionFader.Begin(caster, targets);
        CaptureLethalImpactWatch();

        bool useRangedFrame = isStatusSkill || isRangedSkill;
        hasActiveGridSelectionFocus = false;
        hasActiveCombatZoom = true;
        activeCombatFocusOwner = caster;
        activeCombatFocusMode = useRangedFrame
            ? CombatCameraFocusMode.Ranged : CombatCameraFocusMode.Melee;
        ResetDamageImpactRotationSequence();
        RemoveMouseParallax();
        hasActiveMonsterInfoFocus = false;
        EndZoomFollowTarget();
        if (routine != null)
            StopCoroutine(routine);
        ClearImpactOffset();

        // 시전자를 항상 포함하므로 자기 자신 버프, 대상이 없는 공격도 같은 흐름입니다.
        float minX = FocusPosition(caster).x;
        float maxX = minX;
        float minY = FocusPosition(caster).y;
        float maxY = minY;
        if (targets != null)
        {
            for (int i = 0; i < targets.Count; i++)
            {
                Transform target = targets[i];
                if (target == null)
                    continue;
                Vector3 p = FocusPosition(target);
                minX = Mathf.Min(minX, p.x);
                maxX = Mathf.Max(maxX, p.x);
                minY = Mathf.Min(minY, p.y);
                maxY = Mathf.Max(maxY, p.y);
            }
        }

        // Ground-targeted projectiles have a fixed impact cell, not a moving
        // Transform. Include that cell in the framing bounds.
        if (fixedWorldTarget.HasValue)
        {
            Vector3 point = FramePoint(fixedWorldTarget.Value);
            minX = Mathf.Min(minX, point.x);
            maxX = Mathf.Max(maxX, point.x);
            minY = Mathf.Min(minY, point.y);
            maxY = Mathf.Max(maxY, point.y);
        }

        // 근거리 공격은 시전자와 실제 피격 대상(들)을 포함한 구도의 중심을 사용합니다.
        // 직접 그리드 이동은 별도의 FocusMovingGridUnit에서 이동 유닛을 중심으로 유지합니다.
        // 상태 효과는 기존처럼 시전자와 효과 대상 전체의 중앙 구도를 유지합니다.
        Vector3 destination = CameraTransform.position;
        destination.x = (minX + maxX) * 0.5f + zoomOffset.x;
        destination.y = (minY + maxY) * 0.5f + zoomOffset.y;

        float desiredZ = isStatusSkill ? defaultPosition.z + statusExecutionZoomZOffset
            : isRangedSkill ? GetRangedExecutionZoomZPosition()
            : usePositionZZoom ? GetMeleeZoomZPosition(caster) : destination.z;
        float desiredSize = !useRangedFrame && useOrthographicSizeZoom
            ? zoomSize : targetCamera.orthographicSize;

        float aspect = Mathf.Max(0.1f, targetCamera.aspect);
        float paddingFactor = 1f + Mathf.Max(0f, actionFramePadding);
        float halfWidth = Mathf.Max(0f, (maxX - minX) * 0.5f) * paddingFactor;
        float halfHeight = Mathf.Max(actionFrameMinHalfHeight,
            Mathf.Max(0f, (maxY - minY) * 0.5f) * paddingFactor);
        float requiredHalfHeight = Mathf.Max(halfHeight, halfWidth / aspect);

        if (targetCamera.orthographic)
        {
            desiredSize = Mathf.Max(desiredSize, requiredHalfHeight);
        }
        else if (usePositionZZoom)
        {
            float verticalHalfFov = targetCamera.fieldOfView * Mathf.Deg2Rad * 0.5f;
            float tanHalfFov = Mathf.Max(0.01f, Mathf.Tan(verticalHalfFov));
            float requiredDistance = requiredHalfHeight / tanHalfFov;
            destination.z = Mathf.Min(desiredZ, FocusPosition(caster).z - requiredDistance);
        }
        if (targetCamera.orthographic || !usePositionZZoom)
            destination.z = usePositionZZoom ? desiredZ : CameraTransform.position.z;

        float actionYaw = 0f;
        if (enableActionDirectionYaw && !isStatusSkill && fixedWorldTarget.HasValue)
        {
            float differenceX = FramePoint(fixedWorldTarget.Value).x - FocusPosition(caster).x;
            if (Mathf.Abs(differenceX) >= actionYawDeadZone)
                actionYaw = differenceX < 0f ? actionDirectionYaw : -actionDirectionYaw;
        }
        else if (enableActionDirectionYaw && !isStatusSkill && targets != null)
        {
            float targetXSum = 0f;
            int targetCount = 0;
            for (int i = 0; i < targets.Count; i++)
            {
                if (targets[i] == null || targets[i] == caster)
                    continue;
                targetXSum += FocusPosition(targets[i]).x;
                targetCount++;
            }
            if (targetCount > 0)
            {
                float differenceX = targetXSum / targetCount - FocusPosition(caster).x;
                if (Mathf.Abs(differenceX) >= actionYawDeadZone)
                    actionYaw = differenceX < 0f ? actionDirectionYaw : -actionDirectionYaw;
            }
        }

        // 카메라 회전으로 화면 가장자리가 잘리는 것을 줄이기 위해 원근 거리만 보수적으로 보정합니다.
        if (compensateActionYawFrame && !targetCamera.orthographic && usePositionZZoom && Mathf.Abs(actionYaw) > 0.001f)
        {
            float yawRadians = Mathf.Abs(actionYaw) * Mathf.Deg2Rad;
            float extraDistance = requiredHalfHeight * Mathf.Tan(yawRadians);
            destination.z = Mathf.Min(destination.z, FocusPosition(caster).z - requiredHalfHeight /
                Mathf.Max(0.01f, Mathf.Tan(targetCamera.fieldOfView * Mathf.Deg2Rad * 0.5f)) - extraDistance);
        }

        Vector3 screenAnchor = new Vector3(
            (minX + maxX) * 0.5f,
            (minY + maxY) * 0.5f,
            FocusPosition(caster).z);
        Quaternion framingRotation = Quaternion.Euler(0f, actionYaw, 0f);
        destination.x = CalculateCameraXForScreenAnchor(
            screenAnchor, destination.z, framingRotation, 0.5f, desiredSize) + zoomOffset.x;
        if (isStatusSkill)
            destination += GetCombatEdgeCameraOffset(screenAnchor);

        FitPlaneActionFrame(ref destination, ref desiredSize, framingRotation, caster, targets,
            fixedWorldTarget, isStatusSkill ? null : screenAnchor);
        float duration = useRangedFrame ? rangedExecutionZoomDuration : zoomDuration;
        routine = StartCoroutine(MoveCamera(
            destination, desiredSize, duration, false,
            targetCamera.orthographic || (!useRangedFrame && useOrthographicSizeZoom),
            false, actionYaw));
        yield return routine;
    }

    // Check actual projection after pitch/yaw and edge offsets. Preserve the legacy framing path.
    private void FitPlaneActionFrame(ref Vector3 destination, ref float size, Quaternion rotation,
        Transform caster, IReadOnlyList<Transform> targets, Vector3? fixedWorldTarget, Vector3? attackAnchor)
    {
        if (boardPresentation == null || !boardPresentation.IsBattleActive) return;
        List<Vector3> points = new();
        AddUnitFramePoints(points, caster);
        if (targets != null)
            foreach (Transform target in targets)
                if (target != null && target != caster) AddUnitFramePoints(points, target);
        if (fixedWorldTarget.HasValue) points.Add(FramePoint(fixedWorldTarget.Value));
        Vector3 savedPosition = CameraTransform.position;
        Quaternion savedRotation = CameraTransform.rotation;
        float savedSize = targetCamera.orthographicSize;
        try
        {
            CameraTransform.rotation = rotation;
            for (int attempt = 0; attempt < 80; attempt++)
            {
                // Recenter at the final depth when widening a tilted attack shot.
                if (attackAnchor.HasValue)
                    destination.x = CalculateCameraXForScreenAnchor(
                        attackAnchor.Value, destination.z, rotation, 0.5f, size) + zoomOffset.x;

                CameraTransform.position = destination;
                targetCamera.orthographicSize = size;
                bool visible = true;
                foreach (Vector3 point in points)
                    if (!IsWithinActionViewport(point, movementToActionViewportPadding))
                    { visible = false; break; }
                if (visible) break;
                if (targetCamera.orthographic) size += 0.25f;
                else destination.z -= 0.5f;
            }

            if (attackAnchor.HasValue)
                destination.x = CalculateCameraXForScreenAnchor(
                    attackAnchor.Value, destination.z, rotation, 0.5f, size) + zoomOffset.x;
        }
        finally
        {
            CameraTransform.SetPositionAndRotation(savedPosition, savedRotation);
            targetCamera.orthographicSize = savedSize;
        }
    }

    private void AddUnitFramePoints(List<Vector3> points, Transform unit)
    {
        if (unit == null) return;
        points.Add(FramePoint(unit.position));
        bool found = false;
        foreach (SpriteRenderer sprite in unit.GetComponentsInChildren<SpriteRenderer>())
        {
            if (!sprite.enabled || sprite.name != "SpriteRoot") continue;
            found = true;
            Bounds bounds = sprite.bounds;
            for (int x = 0; x < 2; x++)
                for (int y = 0; y < 2; y++)
                    for (int z = 0; z < 2; z++)
                        points.Add(FramePoint(new Vector3(x == 0 ? bounds.min.x : bounds.max.x,
                            y == 0 ? bounds.min.y : bounds.max.y, z == 0 ? bounds.min.z : bounds.max.z)));
        }
        if (!found) points.Add(FramePoint(unit.position + Vector3.up * 2f));
    }

    // Preview the new action's zoom/yaw while retaining the current movement X/Y.
    // When every participant fits inside this view, no recentering is necessary.
    private bool AreActionTargetsVisibleAtCameraPosition(
        Vector3 currentPosition, float actionZ, float actionYaw, float actionSize,
        Transform caster, System.Collections.Generic.IReadOnlyList<Transform> targets)
    {
        if (targetCamera == null || caster == null)
            return false;

        BattleCameraFrame cameraTransform = CameraTransform;
        Vector3 originalPosition = cameraTransform.position;
        Quaternion originalRotation = cameraTransform.rotation;
        float originalSize = targetCamera.orthographicSize;
        float pad = Mathf.Clamp(movementToActionViewportPadding, 0f, 0.3f);
        try
        {
            cameraTransform.position = new Vector3(currentPosition.x, currentPosition.y, actionZ);
            cameraTransform.rotation = Quaternion.Euler(0f, actionYaw, 0f);
            if (targetCamera.orthographic)
                targetCamera.orthographicSize = actionSize;

            if (!IsWithinActionViewport(FocusPosition(caster), pad))
                return false;
            if (targets != null)
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    Transform target = targets[i];
                    if (target != null && !IsWithinActionViewport(FocusPosition(target), pad))
                        return false;
                }
            }
            return true;
        }
        finally
        {
            cameraTransform.position = originalPosition;
            cameraTransform.rotation = originalRotation;
            if (targetCamera.orthographic)
                targetCamera.orthographicSize = originalSize;
        }
    }

    private bool IsWithinActionViewport(Vector3 worldPosition, float padding)
    {
        Vector3 viewport = targetCamera.WorldToViewportPoint(CameraTransform.ToWorldPoint(worldPosition));
        return viewport.z > 0f &&
               viewport.x >= padding && viewport.x <= 1f - padding &&
               viewport.y >= padding && viewport.y <= 1f - padding;
    }

    // Place a world-space anchor at a specific horizontal screen fraction,
    // while preserving the requested camera Z and yaw.  The perspective case
    // also accounts for the change in camera-relative depth caused by yaw.
    // The grid is indexed by column (five rows per column). The camera is
    // nudged inward near columns 0-1 and 5-6, without enabling world clamps.
    // Movement, status and introduction framing use this world-space offset.
    // The bottom correction applies only at the two outer columns.
    private Vector3 GetCombatEdgeCameraOffset(Vector3 focusWorldPosition)
    {
        if (!useCombatEdgeFraming)
            return Vector3.zero;

        if (combatEdgeGridManager == null)
            combatEdgeGridManager = FindFirstObjectByType<GridManager>();
        GridManager grid = combatEdgeGridManager;
        if (grid == null || grid.Width < 5 || grid.Height < 5)
            return Vector3.zero;

        int height = grid.Height;
        float leftStartX = FramePoint(grid.GetWorldPositionByIndex(0)).x;
        float leftEndX = FramePoint(grid.GetWorldPositionByIndex(height)).x;
        float rightStartX = FramePoint(grid.GetWorldPositionByIndex((grid.Width - 2) * height)).x;
        float rightEndX = FramePoint(grid.GetWorldPositionByIndex((grid.Width - 1) * height)).x;
        bool increasingX = rightEndX > leftStartX;
        float directionalX = increasingX ? focusWorldPosition.x : -focusWorldPosition.x;
        float leftBoundary = increasingX ? leftEndX : -leftEndX;
        float rightBoundary = increasingX ? rightStartX : -rightStartX;

        float leftFadeEnd = leftBoundary + Mathf.Abs(leftEndX - leftStartX);
        float rightFadeStart = rightBoundary - Mathf.Abs(rightEndX - rightStartX);
        float leftWeight = 0f;
        float rightWeight = 0f;
        if (directionalX <= leftFadeEnd)
        {
            float t = Mathf.InverseLerp(leftBoundary, leftFadeEnd, directionalX);
            leftWeight = 1f - Mathf.SmoothStep(0f, 1f, t);
        }
        else if (directionalX >= rightFadeStart)
        {
            float t = Mathf.InverseLerp(rightFadeStart, rightBoundary, directionalX);
            rightWeight = Mathf.SmoothStep(0f, 1f, t);
        }

        float xInset = leftEdgeCameraInset * leftWeight - rightEdgeCameraInset * rightWeight;
        if (!increasingX)
            xInset = -xInset;

        // With column-major indexing, rows 3 and 4 are the bottom two cells.
        // Start blending at row 2 and reach full correction at row 3.
        // Derive the positive/upward direction from actual grid world positions.
        float row2Y = FramePoint(grid.GetWorldPositionByIndex(2)).y;
        float row3Y = FramePoint(grid.GetWorldPositionByIndex(3)).y;
        float topY = FramePoint(grid.GetWorldPositionByIndex(0)).y;
        float bottomY = FramePoint(grid.GetWorldPositionByIndex(height - 1)).y;
        float bottomWeight = Mathf.SmoothStep(0f, 1f,
            Mathf.InverseLerp(row2Y, row3Y, focusWorldPosition.y));
        float towardTop = topY >= bottomY ? 1f : -1f;
        float yInset = towardTop * bottomEdgeCameraInset *
            Mathf.Max(leftWeight, rightWeight) * bottomWeight;
        return new Vector3(xInset, yInset, 0f);
    }

    private float CalculateCameraXForScreenAnchor(
        Vector3 anchor, float cameraZ, Quaternion cameraRotation,
        float viewportX, float orthographicSize)
    {
        if (targetCamera == null)
            return anchor.x;

        Vector3 right = cameraRotation * Vector3.right;
        Vector3 forward = cameraRotation * Vector3.forward;
        float depthDelta = anchor.z - cameraZ;
        float centeredX = Mathf.Clamp01(viewportX) * 2f - 1f;
        float localX;
        float localZ;

        if (targetCamera.orthographic)
        {
            localX = centeredX * Mathf.Max(0.01f, orthographicSize) * targetCamera.aspect;
            if (Mathf.Abs(forward.z) < 0.0001f)
                return anchor.x;
            localZ = (depthDelta - right.z * localX) / forward.z;
        }
        else
        {
            float tangent = Mathf.Tan(targetCamera.fieldOfView * Mathf.Deg2Rad * 0.5f);
            float screenSlope = centeredX * tangent * targetCamera.aspect;
            float denominator = forward.z + right.z * screenSlope;
            if (Mathf.Abs(denominator) < 0.0001f)
                return anchor.x;
            localZ = depthDelta / denominator;
            localX = screenSlope * localZ;
        }

        return anchor.x - (right.x * localX + forward.x * localZ);
    }

    public void SetHoldDefaultReturn(bool hold)
    {
        holdDefaultReturn = hold;
    }

    public void BeginZoomFollowTarget(Transform target)
    {
        zoomFollowTarget = target;
        zoomFollowVelocity = Vector3.zero;
    }

    public void EndZoomFollowTarget()
    {
        gridMovementFocusedUnit = null;
        dashAttackFollowTarget = null;
        zoomFollowTarget = null;
        zoomFollowVelocity = Vector3.zero;
    }

    public void BeginDashAttackFollow(Transform attacker)
    {
        if (targetCamera == null || attacker == null || hasCinematicCameraState)
            return;

        EndZoomFollowTarget();
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }

        RemoveMouseParallax();
        dashAttackFollowTarget = attacker;
        hasActiveCombatZoom = true;
        activeCombatFocusOwner = attacker;
        activeCombatFocusMode = CombatCameraFocusMode.Melee;
    }

    public void EndDashAttackFollow(Transform attacker)
    {
        if (attacker == null || dashAttackFollowTarget != attacker)
            return;

        // The last movement step can finish before LateUpdate.
        HandleDashAttackFollow();
        dashAttackFollowTarget = null;
    }

    private void HandleDashAttackFollow()
    {
        if (targetCamera == null || dashAttackFollowTarget == null || routine != null)
            return;

        Vector3 anchor = FocusPosition(dashAttackFollowTarget);
        Vector3 destination = CameraTransform.position;
        destination.x = CalculateCameraXForScreenAnchor(
            anchor, destination.z, CameraTransform.rotation, 0.5f, targetCamera.orthographicSize) + zoomOffset.x;
        destination.y = anchor.y + zoomOffset.y;
        // Use the unit's current frame position without movement smoothing or map-edge insets.
        CameraTransform.position = destination;
    }

    public IEnumerator ReturnDefaultIfNotHeld()
    {
        if (holdDefaultReturn)
            yield break;

        yield return ReturnDefault();
    }

    public IEnumerator ZoomToPosition(Vector3 worldPosition)
    {
        if (targetCamera == null)
            yield break;

        RemoveMouseParallax();
        hasActiveMonsterInfoFocus = false;
        EndZoomFollowTarget();

        if (routine != null)
            StopCoroutine(routine);

        ClearImpactOffset();

        Vector3 targetPos = FramePoint(worldPosition);
        targetPos.x += zoomOffset.x;
        targetPos.y += zoomOffset.y;
        targetPos.z = usePositionZZoom
            ? GetZoomZPosition()
            : CameraTransform.position.z;

        float targetSize = useOrthographicSizeZoom ? zoomSize : targetCamera.orthographicSize;
        routine = StartCoroutine(MoveCamera(
            targetPos,
            targetSize,
            zoomDuration,
            clampZoomPosition,
            useOrthographicSizeZoom));
        yield return routine;
    }

    public void FocusOnCharacterSelection(Transform target)
    {
        FocusOnCharacterSelection(target, -1);
    }

    public void FocusOnCharacterSelection(Transform target, int gridIndex)
    {
        if (!enableCharacterSelectionFocus)
            return;

        if (targetCamera == null || target == null)
            return;

        if (hasActiveCombatZoom)
            return;

        RemoveMouseParallax();
        hasActiveMonsterInfoFocus = false;
        hasActiveGridSelectionFocus = true;
        EndZoomFollowTarget();

        if (routine != null)
            StopCoroutine(routine);

        ClearImpactOffset();

        // 캐릭터를 선택해 패널이 올라오면 예약 자세(Map Position·씬 회전)로 전환합니다.
        SetReservationCameraPoseActive(true);

        Vector2 gridFocusOffset = GetCharacterSelectionGridFocusOffset(gridIndex);

        // 선택 캐릭터 포커스는 캐릭터의 월드 좌표를 기준으로 잡지 않는다.
        // 기본 카메라 위치를 기준으로 그리드 번호에 따른 고정 포커스 좌표만 적용한다.
        // 기본 카메라가 (0, 0, -20)이라면 선택 포커스 좌표는 아래 범위 안에서 움직인다.
        // X: -1 ~ 1, Y: -1 ~ 0.5, Z: -17.5
        Vector3 targetPos = defaultPosition;

        if (useGridBasedCharacterSelectionFocusOffset && gridIndex >= 0)
        {
            targetPos.x = defaultPosition.x + gridFocusOffset.x;
            targetPos.y = defaultPosition.y + gridFocusOffset.y;
        }
        else
        {
            targetPos.x += characterSelectionFocusOffset.x;
            targetPos.y += characterSelectionFocusOffset.y;
        }

        targetPos.z = useCharacterSelectionFocusZ
            ? GetCharacterSelectionFocusZPosition()
            : CameraTransform.position.z;

        float targetSize = useCharacterSelectionFocusOrthographicSize
            ? characterSelectionFocusOrthographicSize
            : targetCamera.orthographicSize;

        float focusDuration = Mathf.Max(characterSelectionFocusDuration, minimumCharacterSelectionFocusDuration);

        routine = StartCoroutine(MoveCamera(
            targetPos,
            targetSize,
            focusDuration,
            clampCharacterSelectionFocusPosition,
            useCharacterSelectionFocusOrthographicSize,
            false,
            0f));
    }

    // Compatibility with other monster selection callers; the shared focus settings apply.
    public void FocusMonsterInfo(Transform target)
    {
        FocusMonsterInfoForGridIndex(target, -1);
    }

    public void FocusMonsterInfoWithPanelSide(Transform target, bool panelOnLeft)
    {
        FocusMonsterInfoForGridIndex(target, -1);
    }

    public void ReturnDefaultFromMonsterInfoFocus()
    {
        if (activeMonsterPhaseCamera != null)
            return;
        if (!hasActiveMonsterInfoFocus)
            return;

        // BattleCharacterPanel에 캐릭터 또는 몬스터 선택이 남아 있다면
        // 패널 내부 UI 조작으로 간주하고 선택 포커스를 유지합니다.
        if (HasActiveInfoSelection())
            return;

        if (targetCamera == null)
            return;

        RemoveMouseParallax();
        if (!isActiveAndEnabled)
        {
            ForceReturnDefaultImmediate();
            return;
        }

        EndZoomFollowTarget();

        if (routine != null)
            StopCoroutine(routine);

        ClearImpactOffset();

        hasActiveMonsterInfoFocus = false;
        hasActiveGridSelectionFocus = false;
        MoveCameraWithOptionalImmediate(
            GetNeutralBattlePosition(),
            defaultSize,
            Mathf.Max(characterSelectionFocusDuration, minimumCharacterSelectionFocusDuration),
            false,
            true);
    }

    // Camera-frame neutral battle pose used by ForceReturnSceneStartPositionImmediate.
    // Cinematics blend here first so the final snap does not jump.
    public Vector3 NeutralBattleFramePosition => GetNeutralBattlePosition();

    private Vector3 GetNeutralBattlePosition()
    {
        // 전투 기본 위치 = Map Position(월드 좌표) 그대로입니다.
        return defaultPosition;
    }

    public void ForceReturnMapImmediate()
    {
        ClearMonsterPhaseCameraState();
        pendingTurnCameraReturn = false;
        if (targetCamera == null)
            targetCamera = Camera.main;

        if (targetCamera == null)
            return;
        BattleActorOcclusionFader.EndImmediate();

        if (panelDownReturnRoutine != null)
        {
            StopCoroutine(panelDownReturnRoutine);
            panelDownReturnRoutine = null;
        }

        ClearMouseParallaxImmediate();
        EndZoomFollowTarget();

        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }

        ClearImpactOffset();

        SetReservationCameraPoseActive(false);
        CameraTransform.position = defaultPosition;
        CameraTransform.rotation = Quaternion.identity;
        targetCamera.orthographicSize = defaultSize;
        BattleEffectPlaneRotation.UpdateCameraReturnFeedback(1f);
        hasActiveCombatZoom = false;
        ResetCombatFocusTracking();
        ResetDamageImpactRotationSequence();
        hasActiveMonsterInfoFocus = false;
        hasActiveGridSelectionFocus = false;
    }

    public void StartReturnPanelDown()
    {
        if (panelDownReturnRoutine != null)
            return;

        StartReturnPanelDownInternal(returnDuration);
    }

    public void StartReturnPanelDown(float moveDuration)
    {
        if (panelDownReturnRoutine != null)
        {
            StopCoroutine(panelDownReturnRoutine);
            panelDownReturnRoutine = null;
        }

        StartReturnPanelDownInternal(moveDuration);
    }

    private void StartReturnPanelDownInternal(float moveDuration, bool forceMonsterInfo = false)
    {
        if (activeMonsterPhaseCamera != null)
            return;
        // 실행 중 또는 턴 종료 후 캐릭터 포커스 복귀가 예정되어 있다면
        // 패널 이동 이벤트가 카메라를 Y=1로 덮어쓰지 않게 합니다.
        if (!forceMonsterInfo && (hasActiveMonsterInfoFocus || ShouldPreserveTurnSelectionFocus()))
            return;

        if (targetCamera == null)
            return;

        RemoveMouseParallax();
        if (!isActiveAndEnabled)
        {
            ForceReturnPanelDownImmediate();
            return;
        }

        panelDownReturnRoutine = StartCoroutine(ReturnPanelDownRoutine(moveDuration));
    }

    private IEnumerator ReturnPanelDownRoutine(float moveDuration)
    {
        yield return ReturnPanelDown(moveDuration);
        panelDownReturnRoutine = null;
    }

    public IEnumerator ReturnPanelDown()
    {
        yield return ReturnPanelDown(returnDuration);
    }

    private IEnumerator ReturnPanelDown(float moveDuration)
    {
        if (activeMonsterPhaseCamera != null)
            yield break;
        if (targetCamera == null)
            yield break;

        RemoveMouseParallax();
        EndZoomFollowTarget();

        if (routine != null)
            StopCoroutine(routine);

        ClearImpactOffset();

        // 패널이 내려가면 평소 자세(Battle Position/Rotation)로 돌아갑니다.
        SetReservationCameraPoseActive(false, false);

        ApplyCameraRotationZ(0f);
        ResetDamageImpactRotationSequence();

        routine = StartCoroutine(MoveCamera(GetNeutralBattlePosition(), defaultSize, moveDuration, false, true, false, 0f));
        yield return routine;

        ApplyCameraRotationZ(0f);
        hasActiveCombatZoom = false;
        ResetCombatFocusTracking();
        hasActiveMonsterInfoFocus = false;
        hasActiveGridSelectionFocus = false;
    }

    public void ForceReturnPanelDownImmediate()
    {
        ClearMonsterPhaseCameraState();
        pendingTurnCameraReturn = false;
        if (targetCamera == null)
            return;
        BattleActorOcclusionFader.EndImmediate();

        if (panelDownReturnRoutine != null)
        {
            StopCoroutine(panelDownReturnRoutine);
            panelDownReturnRoutine = null;
        }

        ClearMouseParallaxImmediate();
        EndZoomFollowTarget();

        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }

        ClearImpactOffset();

        SetReservationCameraPoseActive(false);
        CameraTransform.position = GetNeutralBattlePosition();
        CameraTransform.rotation = Quaternion.identity;
        targetCamera.orthographicSize = defaultSize;
        BattleEffectPlaneRotation.UpdateCameraReturnFeedback(1f);
        hasActiveCombatZoom = false;
        ResetCombatFocusTracking();
        ResetDamageImpactRotationSequence();
        hasActiveMonsterInfoFocus = false;
        hasActiveGridSelectionFocus = false;
    }

    public void StartReturnDefault()
    {
        // BattleCharacterPanel이 올라와 있는 동안에는 카메라를 기본 위치로
        // 복귀시키지 않습니다. 실제 선택이 모두 해제되어 패널이 내려갈 때만
        // 기본 위치 복귀를 허용합니다.
        if (HasActiveInfoSelection())
            return;

        // 선택이 해제되어 패널이 내려가면 평소 자세(Battle Position/Rotation)로 돌아갑니다.
        // (우클릭으로 선택을 유지한 채 복귀할 때는 예약 자세를 유지합니다.)
        SetReservationCameraPoseActive(false);
        StartReturnDefaultCore();
    }

    public void StartReturnDefaultKeepingCharacterSelection()
    {
        // 우클릭으로 캐릭터 선택은 유지하면서 카메라만 복귀할 때 사용합니다.
        // 몬스터 정보 포커스가 활성 상태라면 기존 닫기 흐름이 소유권을 유지합니다.
        if (MonsterUnit.CurrentInfoSelectedMonster != null)
            return;

        StartReturnDefaultCore();
    }

    private void StartReturnDefaultCore()
    {
        if (activeMonsterPhaseCamera != null)
            return;

        if (targetCamera == null)
            return;

        RemoveMouseParallax();
        if (!isActiveAndEnabled)
        {
            ForceReturnDefaultImmediate();
            return;
        }

        StartCoroutine(ReturnDefault());
    }

    private bool HasActiveInfoSelection()
    {
        if (MonsterUnit.CurrentInfoSelectedMonster != null)
            return true;

        BattleTimelineController timelineController =
            FindFirstObjectByType<BattleTimelineController>(FindObjectsInactive.Include);

        return timelineController != null &&
               timelineController.SelectedCharacter != null;
    }

    // 보스 등장 연출 종료 후 전투 시작 인트로의 카메라 위치(Y=1)로 복귀합니다.
    // 캐릭터 포커스 계산에 사용되는 기본 위치는 지도 기준으로 유지합니다.
    public void ForceReturnSceneStartPositionImmediate()
    {
        ForceReturnPanelDownImmediate();
    }

    public void ForceReturnDefaultImmediate()
    {
        ClearMonsterPhaseCameraState();
        pendingTurnCameraReturn = false;
        if (targetCamera == null)
            return;
        BattleActorOcclusionFader.EndImmediate();

        if (panelDownReturnRoutine != null)
        {
            StopCoroutine(panelDownReturnRoutine);
            panelDownReturnRoutine = null;
        }

        ClearMouseParallaxImmediate();
        EndZoomFollowTarget();

        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }

        ClearImpactOffset();

        SetReservationCameraPoseActive(false);
        CameraTransform.position = GetNeutralBattlePosition();
        CameraTransform.rotation = Quaternion.identity;
        targetCamera.orthographicSize = defaultSize;
        hasActiveCombatZoom = false;
        ResetCombatFocusTracking();
        ResetDamageImpactRotationSequence();
        hasActiveMonsterInfoFocus = false;
        hasActiveGridSelectionFocus = false;
    }

    /// <summary>
    /// 전투 종료 시 씬 기본 카메라 위치로 부드럽게 돌아갑니다.
    /// 인트로 텍스트와 결과 패널은 이 코루틴 종료 후 표시합니다.
    /// </summary>
    private IEnumerator BeginBattleEffectReturnWithLead(float cameraDuration)
    {
        activeBattleEffectReturnLeadProgress = 0f;
        bool hasEffect = BattleEffectPlaneRotation.HasActiveAttackRotationFeedback();
        BattleEffectPlaneRotation.BeginCameraReturnFeedback(cameraDuration, zoomCurve);
        if (!hasEffect || cameraDuration <= 0f || battleEffectReturnLeadTime <= 0f)
            yield break;

        float lead = Mathf.Min(battleEffectReturnLeadTime, cameraDuration * 0.5f);
        float elapsed = 0f;
        while (elapsed < lead)
        {
            elapsed += GetCameraDeltaTime();
            float t = Mathf.Clamp01(elapsed / lead);
            float leadFraction = lead / (cameraDuration + lead);
            activeBattleEffectReturnLeadProgress = leadFraction;
            BattleEffectPlaneRotation.UpdateCameraReturnFeedback(EvaluateZoomCurve(t * leadFraction));
            yield return null;
        }
    }

    private void UpdateBattleEffectReturnAlongCamera(float cameraProgress)
    {
        float t = Mathf.Lerp(activeBattleEffectReturnLeadProgress, 1f, Mathf.Clamp01(cameraProgress));
        BattleEffectPlaneRotation.UpdateCameraReturnFeedback(EvaluateZoomCurve(t));
    }

    public IEnumerator ReturnSceneStartSmooth()
    {
        if (targetCamera == null)
            targetCamera = Camera.main;
        if (targetCamera == null)
            yield break;
        BattleActorOcclusionFader.End();

        if (panelDownReturnRoutine != null)
        {
            StopCoroutine(panelDownReturnRoutine);
            panelDownReturnRoutine = null;
        }

        RemoveMouseParallax();
        EndZoomFollowTarget();
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }

        ClearImpactOffset();
        ResetDamageImpactRotationSequence();

        // 전투 종료 시에는 평소 기준(Battle Position/Rotation)으로 돌아갑니다.
        SetReservationCameraPoseActive(false);

        // 전투 종료 처리는 카메라의 일반 이동 코루틴(routine)에 종속시키지 않습니다.
        // 다른 포커스 동작이 해당 코루틴을 중단해도 보상 흐름은 계속되어야 합니다.
        Vector3 startPosition = CameraTransform.position;
        float startSize = targetCamera.orthographicSize;
        Quaternion startRotation = CameraTransform.rotation;
        Vector3 destination = GetNeutralBattlePosition();
        if (!usePositionZZoom)
            destination.z = startPosition.z;

        float duration = Mathf.Max(0f, returnDuration);
        yield return BeginBattleEffectReturnWithLead(duration);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = EvaluateZoomCurve(t);
            CameraTransform.position = Vector3.Lerp(startPosition, destination, eased);
            CameraTransform.rotation = Quaternion.Slerp(startRotation, Quaternion.identity, eased);
            targetCamera.orthographicSize = Mathf.Lerp(startSize, defaultSize, eased);
            UpdateBattleEffectReturnAlongCamera(t);
            yield return null;
        }

        CameraTransform.position = destination;
        CameraTransform.rotation = Quaternion.identity;
        targetCamera.orthographicSize = defaultSize;
        hasActiveCombatZoom = false;
        ResetCombatFocusTracking();
        hasActiveMonsterInfoFocus = false;
        hasActiveGridSelectionFocus = false;
    }

    public IEnumerator ReturnDefault()
    {
        return ReturnDefaultInternal(false);
    }

    // 5번 슬롯까지 모두 완료된 후에는 실행 플래그가 남아 있어도
    // 턴 종료 회복 및 패시브 효과에 앞서 카메라를 복귀시킵니다.
    public IEnumerator ReturnDefaultAfterTimelineActions()
    {
        return ReturnDefaultInternal(true);
    }

    private IEnumerator ReturnDefaultInternal(bool timelineActionsCompleted)
    {
        // Phase camera owns its framing until all steps and its own return finish.
        if (activeMonsterPhaseCamera != null)
            yield break;
        if (targetCamera == null)
            yield break;

        // 턴 중간에는 복귀하지 않고, 모든 예약 행동 완료 후에만 예외를 허용합니다.
        if (!timelineActionsCompleted && IsTurnCameraExecutionActive())
        {
            pendingTurnCameraReturn = true;
            yield break;
        }
        pendingTurnCameraReturn = false;
        // 행동 중 앞쪽 유닛 반투명을 서서히 되돌립니다.
        BattleActorOcclusionFader.End();

        // 카메라/Plane의 기존 복귀 속도를 유지하고 마지막 행동 유닛의 Idle 전환만 맞춥니다.
        if (hasActiveCombatZoom)
            BattleUnitAnimator.SyncLastActionIdleWithCameraReturn(returnDuration);

        RemoveMouseParallax();
        EndZoomFollowTarget();

        if (routine != null)
            StopCoroutine(routine);

        ClearImpactOffset();

        ResetDamageImpactRotationSequence();

        // BattleEffect의 복귀 시작과 줌아웃의 길이/곡선을 일치시킵니다.
        yield return BeginBattleEffectReturnWithLead(returnDuration);
        routine = StartCoroutine(MoveCamera(GetNeutralBattlePosition(), defaultSize, returnDuration, false, true, true, 0f));
        yield return routine;

        ApplyCameraRotationZ(0f);
        hasActiveCombatZoom = false;
        ResetCombatFocusTracking();
        hasActiveMonsterInfoFocus = false;
        hasActiveGridSelectionFocus = false;
    }

    private void ResetCombatFocusTracking()
    {
        gridMovementFocusedUnit = null;
        activeCombatFocusOwner = null;
        activeCombatFocusMode = CombatCameraFocusMode.None;
    }

    /// <summary>
    /// 버프/디버프가 실제로 적용된 직후 현재 구도에서 짧게 확대했다가 복귀합니다.
    /// 시전자/대상 간 재이동, 화면 흔들림, 히트스톱 없이 X/Y 및 회전을 유지합니다.
    /// </summary>
    public IEnumerator PlayStatusEffectZoomPulse()
    {
        if (!enableStatusEffectZoomPulse || targetCamera == null)
            yield break;

        // 다른 카메라 이동과 중첩하지 않도록 현재 구도 진입이 끝날 때까지 기다립니다.
        if (routine != null)
            yield return routine;

        float baseSize = targetCamera.orthographicSize;
        float baseZ = CameraTransform.position.z;
        bool orthographic = targetCamera.orthographic;
        float targetSize = orthographic
            ? Mathf.Max(0.1f, baseSize - statusEffectPulseSizeOffset)
            : baseSize;
        float targetZ = orthographic
            ? baseZ : baseZ + statusEffectPulseZOffset;

        // 버프/디버프는 공격처럼 피해 히트스톱/충격 연출이 없기 때문에
        // 기존 짧은 줌 펄스(기본 0.36초)만 재생하면 대상이 있어도 지나치게 빨리 끝납니다.
        // 전체 구도를 유지한 채 확대 유지 시간을 보충하여 공격 적중과 유사한 템포로 맞춥니다.
        // 이 메서드는 유효 대상이 있을 때만 호출되므로 빈 범위의 30% 빠른 종료는 유지됩니다.
        float zoomInDuration = Mathf.Max(0f, statusEffectPulseZoomInDuration);
        float zoomOutDuration = Mathf.Max(0f, statusEffectPulseZoomOutDuration);
        float holdDuration = Mathf.Max(0f, statusEffectPulseHoldDuration);
        holdDuration += Mathf.Max(0f,
            statusEffectPulseMinimumDuration - (zoomInDuration + holdDuration + zoomOutDuration));
        float[] durations = { zoomInDuration, holdDuration, zoomOutDuration };
        float elapsed = 0f;
        while (elapsed < durations[0])
        {
            elapsed += GetImpactDeltaTime();
            float t = EvaluateZoomCurve(Mathf.Clamp01(elapsed / Mathf.Max(0.0001f, durations[0])));
            ApplyStatusPulseZoom(Mathf.Lerp(baseSize, targetSize, t), Mathf.Lerp(baseZ, targetZ, t), orthographic);
            yield return null;
        }
        ApplyStatusPulseZoom(targetSize, targetZ, orthographic);

        elapsed = 0f;
        while (elapsed < durations[1])
        {
            elapsed += GetImpactDeltaTime();
            yield return null;
        }

        elapsed = 0f;
        while (elapsed < durations[2])
        {
            elapsed += GetImpactDeltaTime();
            float t = EvaluateZoomCurve(Mathf.Clamp01(elapsed / Mathf.Max(0.0001f, durations[2])));
            ApplyStatusPulseZoom(Mathf.Lerp(targetSize, baseSize, t), Mathf.Lerp(targetZ, baseZ, t), orthographic);
            yield return null;
        }
        ApplyStatusPulseZoom(baseSize, baseZ, orthographic);
    }

    private void ApplyStatusPulseZoom(float size, float z, bool orthographic)
    {
        if (targetCamera == null)
            return;

        if (orthographic)
            targetCamera.orthographicSize = size;
        else
        {
            Vector3 position = CameraTransform.position;
            position.z = z;
            CameraTransform.position = position;
        }
    }

    public IEnumerator PlayDamageImpact()
    {
        if (targetCamera == null || !enableDamageImpact)
            yield break;

        int impactTier = CurrentImpactTier;
        RemoveMouseParallax();
        ApplyNextDamageImpactRotation();

        if (routine != null)
            yield return routine;

        ClearImpactOffset();

        float baseSize = targetCamera.orthographicSize;
        float targetSize = Mathf.Max(0.1f, baseSize - Mathf.Max(0f, impactZoomAmount));
        float baseZ = hasPreparedDamageImpact
            ? preparedImpactBaseZ
            : CameraTransform.position.z;
        // 중요한 처치면 더 가까이 다가가고 슬로모션을 재생합니다. 일반 처치는 짧게 멈춥니다.
        bool lethal = ConsumeLethalImpact(out bool killed);
        float targetZ = usePositionZZoom
            ? baseZ + Mathf.Max(0f, impactZoomZOffset) + (lethal ? Mathf.Max(0f, lethalImpactExtraZoomZ) : 0f)
            : baseZ;

        float baseX = hasPreparedDamageImpact
            ? preparedImpactBaseX
            : CameraTransform.position.x;
        int impactDirection = ConsumeNextImpactDirection();
        float compressionX = CalculateImpactBeatOffset(impactDirection, impactCompressionDistance).x;
        float recoilX = CalculateImpactBeatOffset(impactDirection, impactRecoilDistance, true).x;
        float overshootX = CalculateImpactBeatOffset(impactDirection, impactOvershootDistance).x;

        if (!hasPreparedDamageImpact)
            yield return LerpImpactHorizontalPosition(baseX, baseX + compressionX, impactCompressionDuration);

        hasPreparedDamageImpact = false;
        yield return LerpImpactZoom(baseSize, targetSize, baseZ, targetZ, impactZoomInDuration);
        yield return ShakeAndHitStop(impactTier, killed, lethal);
        yield return LerpImpactHorizontalPosition(
            CameraTransform.position.x,
            baseX + recoilX,
            impactRecoilDuration);
        yield return LerpImpactZoom(targetCamera.orthographicSize, baseSize, CameraTransform.position.z, baseZ, impactZoomOutDuration);
        yield return LerpImpactHorizontalPosition(
            CameraTransform.position.x,
            baseX + overshootX,
            impactSettleDuration * 0.45f);
        yield return LerpImpactHorizontalPosition(
            CameraTransform.position.x,
            baseX,
            impactSettleDuration * 0.55f);

        if (useOrthographicSizeZoom)
            targetCamera.orthographicSize = baseSize;

        Vector3 restoredPosition = CameraTransform.position;
        restoredPosition.z = baseZ;
        CameraTransform.position = restoredPosition;
        ClearImpactOffset();
    }

    /// <summary>
    /// 원거리 공격용 피격 카메라 연출입니다.
    /// 공격자 위치로 이동하거나 추적하지 않고, 현재 카메라 위치에서 약한 Z 줌과 흔들림/히트스톱만 재생합니다.
    /// </summary>
    public IEnumerator PlayRangedDamageImpact()
    {
        if (targetCamera == null || !enableDamageImpact)
            yield break;

        int impactTier = CurrentImpactTier;
        RemoveMouseParallax();

        if (routine != null)
            yield return routine;

        ClearImpactOffset();

        float baseSize = targetCamera.orthographicSize;
        float baseZ = hasPreparedRangedImpact
            ? preparedImpactBaseZ
            : CameraTransform.position.z;
        // 중요한 처치면 더 가까이 다가가고 슬로모션을 재생합니다. 일반 처치는 짧게 멈춥니다.
        bool lethal = ConsumeLethalImpact(out bool killed);
        float lethalExtraZ = lethal && usePositionZZoom ? Mathf.Max(0f, lethalImpactExtraZoomZ) : 0f;
        float targetZ = (usePositionZZoom
            ? baseZ + Mathf.Max(0f, rangedImpactZoomZOffset)
            : baseZ) + lethalExtraZ;

        if (!hasPreparedRangedImpact)
        {
            yield return LerpImpactZoom(
                baseSize,
                baseSize,
                baseZ,
                targetZ,
                rangedImpactZoomInDuration);
        }
        else if (lethalExtraZ > 0f)
        {
            // 사망 타격: 미리 줌인한 위치에서 추가로 더 다가갑니다.
            yield return LerpImpactZoom(
                targetCamera.orthographicSize,
                baseSize,
                CameraTransform.position.z,
                targetZ,
                rangedImpactZoomInDuration);
        }

        hasPreparedRangedImpact = false;

        yield return ShakeAndHitStop(impactTier, killed, lethal);

        float recoilZ = CalculateImpactDepthBeat(baseZ, rangedImpactZoomZOffset * 0.35f, true);
        yield return LerpImpactZoom(
            targetCamera.orthographicSize,
            baseSize,
            CameraTransform.position.z,
            recoilZ,
            impactRecoilDuration);

        yield return LerpImpactZoom(
            targetCamera.orthographicSize,
            baseSize,
            CameraTransform.position.z,
            CalculateImpactDepthBeat(baseZ, rangedImpactZoomZOffset * 0.12f, false),
            rangedImpactZoomOutDuration * 0.45f);
        yield return LerpImpactZoom(
            targetCamera.orthographicSize,
            baseSize,
            CameraTransform.position.z,
            baseZ,
            rangedImpactZoomOutDuration * 0.55f);

        Vector3 restoredPosition = CameraTransform.position;
        restoredPosition.z = baseZ;
        CameraTransform.position = restoredPosition;
        ClearImpactOffset();
    }

    private void ApplyNextDamageImpactRotation()
    {
        if (targetCamera == null || !enableDamageImpactRotation)
            return;

        float rotationZ = 0f;

        if (damageImpactRotationZPattern != null && damageImpactRotationZPattern.Length > 0)
        {
            int patternIndex = Mathf.Clamp(damageImpactRotationIndex, 0, damageImpactRotationZPattern.Length - 1);
            rotationZ = damageImpactRotationZPattern[patternIndex];

            // 3회 이상 연속 타격이 이어지면 마지막 두 값(-1, 1)을 번갈아 사용한다.
            if (damageImpactRotationIndex >= damageImpactRotationZPattern.Length && damageImpactRotationZPattern.Length >= 2)
            {
                int alternateIndex = damageImpactRotationZPattern.Length - 2 + ((damageImpactRotationIndex - damageImpactRotationZPattern.Length) % 2);
                rotationZ = damageImpactRotationZPattern[alternateIndex];
            }
        }

        ApplyCameraRotationZ(rotationZ);
        damageImpactRotationIndex++;
    }

    private void ApplyCameraRotationZ(float rotationZ)
    {
        if (targetCamera == null)
            return;

        RemoveMouseParallax();
        Vector3 current = CameraTransform.eulerAngles;
        // X는 유지합니다. (Map/Battle 기준 전환 직후 남은 기울기가 한 번에 튀지 않도록)
        CameraTransform.rotation = Quaternion.Euler(Mathf.DeltaAngle(0f, current.x), Mathf.DeltaAngle(0f, current.y), rotationZ);
    }

    private void ResetDamageImpactRotationSequence()
    {
        damageImpactRotationIndex = 0;
    }

    private IEnumerator MoveCamera(
        Vector3 targetPos,
        float targetSize,
        float duration,
        bool clampPosition = true,
        bool applyOrthographicSize = false,
        bool synchronizePlaneReturn = false,
        float targetYaw = float.NaN)
    {
        bool animateYaw = !float.IsNaN(targetYaw);
        Quaternion startRotation = CameraTransform.rotation;
        Quaternion destinationRotation = animateYaw ? Quaternion.Euler(0f, targetYaw, 0f) : startRotation;
        Vector3 startPos = CameraTransform.position;
        float startSize = targetCamera.orthographicSize;

        if (!usePositionZZoom)
            targetPos.z = startPos.z;

        if (duration <= 0f)
        {
            CameraTransform.position = clampPosition ? ClampCameraPosition(targetPos) : targetPos;

            if (applyOrthographicSize)
                targetCamera.orthographicSize = targetSize;
            if (animateYaw)
                CameraTransform.rotation = destinationRotation;
            if (synchronizePlaneReturn)
                BattleEffectPlaneRotation.UpdateCameraReturnFeedback(1f);
            routine = null;
            yield break;
        }

        float timer = 0f;

        while (timer < duration)
        {
            timer += GetCameraDeltaTime();
            float t = Mathf.Clamp01(timer / duration);
            float curvedT = EvaluateZoomCurve(t);

            Vector3 nextPosition = Vector3.Lerp(startPos, targetPos, curvedT);
            CameraTransform.position = clampPosition ? ClampCameraPosition(nextPosition) : nextPosition;

            if (applyOrthographicSize)
            {
                targetCamera.orthographicSize =
                    Mathf.Lerp(startSize, targetSize, curvedT);
            }

            if (animateYaw)
                CameraTransform.rotation = Quaternion.Slerp(startRotation, destinationRotation, curvedT);
            if (synchronizePlaneReturn)
                UpdateBattleEffectReturnAlongCamera(t);
            yield return null;
        }

        CameraTransform.position = clampPosition ? ClampCameraPosition(targetPos) : targetPos;

        if (applyOrthographicSize)
            targetCamera.orthographicSize = targetSize;
        if (animateYaw)
            CameraTransform.rotation = destinationRotation;
        if (synchronizePlaneReturn)
            BattleEffectPlaneRotation.UpdateCameraReturnFeedback(1f);
        routine = null;
    }

    private void MoveCameraWithOptionalImmediate(
        Vector3 targetPos,
        float targetSize,
        float duration,
        bool clampPosition,
        bool applyOrthographicSize)
    {
        if (targetCamera == null)
            return;

        if (duration <= 0f)
        {
            CameraTransform.position = clampPosition ? ClampCameraPosition(targetPos) : targetPos;

            if (applyOrthographicSize)
                targetCamera.orthographicSize = targetSize;

            routine = null;
            return;
        }

        routine = StartCoroutine(MoveCamera(
            targetPos,
            targetSize,
            duration,
            clampPosition,
            applyOrthographicSize));
    }

    private IEnumerator LerpImpactZoom(float startSize, float targetSize, float startZ, float targetZ, float duration)
    {
        if (targetCamera == null)
            yield break;

        if (duration <= 0f)
        {
            if (useOrthographicSizeZoom)
                targetCamera.orthographicSize = targetSize;

            Vector3 instantPosition = CameraTransform.position;
            instantPosition.z = targetZ;
            CameraTransform.position = instantPosition;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += GetImpactDeltaTime();
            float t = Mathf.Clamp01(elapsed / duration);
            float curvedT = EvaluateZoomCurve(t);

            if (useOrthographicSizeZoom)
                targetCamera.orthographicSize = Mathf.Lerp(startSize, targetSize, curvedT);

            Vector3 position = CameraTransform.position;
            position.z = Mathf.Lerp(startZ, targetZ, curvedT);
            CameraTransform.position = position;

            yield return null;
        }

        if (useOrthographicSizeZoom)
            targetCamera.orthographicSize = targetSize;

        Vector3 finalPosition = CameraTransform.position;
        finalPosition.z = targetZ;
        CameraTransform.position = finalPosition;
    }

    private IEnumerator LerpImpactHorizontalPosition(float startX, float targetX, float duration)
    {
        if (targetCamera == null)
            yield break;

        if (duration <= 0f)
        {
            Vector3 instantPosition = CameraTransform.position;
            instantPosition.x = targetX;
            CameraTransform.position = ClampCombatImpactPosition(instantPosition);
            yield break;
        }

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += GetImpactDeltaTime();
            float t = Mathf.Clamp01(elapsed / duration);
            Vector3 position = CameraTransform.position;
            position.x = Mathf.Lerp(startX, targetX, EvaluateZoomCurve(t));
            CameraTransform.position = ClampCombatImpactPosition(position);
            yield return null;
        }

        Vector3 finalPosition = CameraTransform.position;
        finalPosition.x = targetX;
        CameraTransform.position = ClampCombatImpactPosition(finalPosition);
    }

    public void SetNextImpactDirection(int horizontalDirection)
    {
        nextImpactHorizontalDirection = NormalizeImpactDirection(horizontalDirection);
    }

    public IEnumerator PrepareDamageImpact(int horizontalDirection)
    {
        if (targetCamera == null || !enableDamageImpact)
            yield break;

        SetNextImpactDirection(horizontalDirection);
        preparedImpactBaseX = CameraTransform.position.x;
        preparedImpactBaseZ = CameraTransform.position.z;
        hasPreparedDamageImpact = true;
        float compressionX = CalculateImpactBeatOffset(
            horizontalDirection,
            impactCompressionDistance).x;
        yield return LerpImpactHorizontalPosition(
            preparedImpactBaseX,
            preparedImpactBaseX + compressionX,
            impactCompressionDuration);
    }

    public IEnumerator PrepareRangedDamageImpact()
    {
        if (targetCamera == null || !enableDamageImpact)
            yield break;

        preparedImpactBaseZ = CameraTransform.position.z;
        hasPreparedRangedImpact = true;
        float compressedZ = CalculateImpactDepthBeat(
            preparedImpactBaseZ,
            rangedImpactZoomZOffset,
            false);
        yield return LerpImpactZoom(
            targetCamera.orthographicSize,
            targetCamera.orthographicSize,
            preparedImpactBaseZ,
            compressedZ,
            rangedImpactZoomInDuration);
    }

    public void CancelPreparedDamageImpact()
    {
        if (targetCamera == null)
            return;

        if (hasPreparedDamageImpact)
        {
            Vector3 position = CameraTransform.position;
            position.x = preparedImpactBaseX;
            CameraTransform.position = ClampCombatImpactPosition(position);
        }

        if (hasPreparedRangedImpact)
        {
            Vector3 position = CameraTransform.position;
            position.z = preparedImpactBaseZ;
            CameraTransform.position = position;
        }

        hasPreparedDamageImpact = false;
        hasPreparedRangedImpact = false;
    }

    private int ConsumeNextImpactDirection()
    {
        int direction = nextImpactHorizontalDirection;
        nextImpactHorizontalDirection = 1;
        return direction;
    }

    public static int NormalizeImpactDirection(int horizontalDirection)
    {
        return horizontalDirection < 0 ? -1 : 1;
    }

    public static Vector3 CalculateImpactBeatOffset(
        int horizontalDirection,
        float distance,
        bool invertDirection = false)
    {
        float safeDistance = Mathf.Max(0f, distance);
        int direction = NormalizeImpactDirection(horizontalDirection);
        if (invertDirection)
            direction *= -1;

        return new Vector3(direction * safeDistance, 0f, 0f);
    }

    public static float CalculateImpactDepthBeat(float baseZ, float distance, bool recoil)
    {
        float safeDistance = Mathf.Max(0f, distance);
        return baseZ + (recoil ? -safeDistance : safeDistance);
    }

    private IEnumerator ShakeAndHitStop(int impactTier, bool killed, bool lethal)
    {
        if (targetCamera == null)
            yield break;

        // 타격 순간에만 Noise Flow를 잠깐 가속합니다 (공격 시작이나 줌 유지와 무관).
        BattleEffectPlaneRotation.PlayHitNoiseFlowPulse();

        float shakeDuration = Mathf.Max(0f, impactShakeDuration);
        float shakeStrength = Mathf.Max(0f, impactShakeStrength);
        float shakeFrequency = Mathf.Max(1f, impactShakeFrequency);
        float hitStopDuration = GetHitStopDuration(impactTier);
        if (lethal)
            hitStopDuration = lethalHitStopDuration;
        else if (killed)
            hitStopDuration = Mathf.Max(hitStopDuration, normalKillHitStopDuration);
        hitStopDuration = Mathf.Max(0f, hitStopDuration);

        if (shakeDuration <= 0f && hitStopDuration <= 0f)
            yield break;

        float elapsed = 0f;
        float hitStopElapsed = 0f;
        bool hitStopRunning = hitStopDuration > 0f;
        float seedX = Random.Range(0f, 1000f);
        float seedY = Random.Range(0f, 1000f);

        bool lethalSlowMotion = lethal && hitStopRunning;
        float slowTimeScale = 1f;

        if (hitStopRunning)
        {
            CancelImpactRecoverySpeedBoost();
            previousTimeScale = Time.timeScale;

            // 사망 타격은 이펙트를 멈추지 않고 슬로모션으로 계속 재생합니다.
            impactHitStopPausedVfx = !lethalSlowMotion;
            skipImpactRecoveryBoost = lethalSlowMotion;
            if (impactHitStopPausedVfx)
                BattleVfxPlaybackPauseController.PauseAll();

            slowTimeScale = Mathf.Min(previousTimeScale, Mathf.Clamp01(lethal ? lethalHitStopTimeScale : impactHitStopTimeScale));
            Time.timeScale = slowTimeScale;
            isImpactHitStopActive = true;
        }

        activeImpactOffset = Vector3.zero;
        lastImpactAppliedPosition = CameraTransform.position;

        while (elapsed < shakeDuration || hitStopRunning)
        {
            float deltaTime = GetImpactDeltaTime();

            if (hitStopRunning)
            {
                hitStopElapsed +=
                    BattleConsecutiveActionPresentationContext.ScaleDeltaTime(
                        Time.unscaledDeltaTime);

                if (hitStopElapsed >= hitStopDuration)
                {
                    RestoreTimeScaleIfNeeded();
                    hitStopRunning = false;
                }
                else if (lethalSlowMotion)
                {
                    // 중요한 처치만 곡선을 따라 서서히 돌아갑니다. 평소 타격은 멈춘 뒤 바로 원래 속도로 돌아갑니다.
                    AnimationCurve recoveryCurve = lethalSlowMotionRecoveryCurve;
                    float recoverT = Mathf.Clamp01(hitStopElapsed / hitStopDuration);
                    float recover = recoveryCurve != null && recoveryCurve.length > 0
                        ? Mathf.Clamp01(recoveryCurve.Evaluate(recoverT))
                        : recoverT;
                    Time.timeScale = Mathf.Lerp(slowTimeScale, previousTimeScale, recover);
                }
            }

            if (elapsed < shakeDuration && shakeStrength > 0f)
            {
                elapsed += deltaTime;
                float t = shakeDuration > 0f ? Mathf.Clamp01(elapsed / shakeDuration) : 1f;
                float fade = 1f - t;

                Vector3 currentPosition = CameraTransform.position;
                Vector3 basePosition = currentPosition;

                if ((currentPosition - lastImpactAppliedPosition).sqrMagnitude < 0.0001f)
                    basePosition = currentPosition - activeImpactOffset;

                float noiseTime = elapsed * shakeFrequency;
                float x = (Mathf.PerlinNoise(seedX, noiseTime) - 0.5f) * 2f;
                float y = (Mathf.PerlinNoise(seedY, noiseTime) - 0.5f) * 2f;

                activeImpactOffset = new Vector3(x, y, 0f) * shakeStrength * fade;
                CameraTransform.position = ClampCombatImpactPosition(basePosition + activeImpactOffset);
                lastImpactAppliedPosition = CameraTransform.position;
            }

            yield return null;
        }

        RestoreTimeScaleIfNeeded();
        ClearImpactOffset();
    }

    private void HandleZoomFollowTarget()
    {
        if (targetCamera == null || zoomFollowTarget == null || routine != null)
            return;

        Vector3 targetPosition = FocusPosition(zoomFollowTarget);
        targetPosition.x += zoomOffset.x;
        targetPosition.y += zoomOffset.y;
        targetPosition.z = CameraTransform.position.z;
        targetPosition.x = CalculateCameraXForScreenAnchor(
            FocusPosition(zoomFollowTarget), targetPosition.z, CameraTransform.rotation,
            0.5f, targetCamera.orthographicSize) + zoomOffset.x;
        targetPosition += GetCombatEdgeCameraOffset(FocusPosition(zoomFollowTarget));

        // Keep the moving unit centered, without the normal camera position clamp.
        CameraTransform.position = Vector3.SmoothDamp(
            CameraTransform.position,
            targetPosition,
            ref zoomFollowVelocity,
            ZoomFollowSmoothTime,
            Mathf.Infinity,
            Time.deltaTime);
    }

    // 직접 Move 행동과 명시적으로 연출 소유권을 받은 강제 이동만 이 API를 사용합니다.
    public void BeginDirectGridMovement(Transform movingUnit)
    {
        NotifyGridMovementImpactZoom(movingUnit);
    }

    // 현재 소유자가 예상한 유닛일 때만 다음 유닛으로 원자적으로 포커스를 넘깁니다.
    // 지연된 이전 행동 콜백이 새 카메라 소유권을 빼앗는 것을 방지합니다.
    public bool TransferDirectGridMovementFocus(Transform expectedCurrentUnit, Transform nextUnit)
    {
        if (expectedCurrentUnit == null || nextUnit == null)
            return false;

        bool ownsDirectFocus = gridMovementFocusedUnit == expectedCurrentUnit;
        bool ownsFollowFocus = zoomFollowTarget == expectedCurrentUnit;
        if (!ownsDirectFocus && !ownsFollowFocus)
            return false;

        NotifyGridMovementImpactZoom(nextUnit);
        return gridMovementFocusedUnit == nextUnit;
    }

    // Call after the direct Move action ends. Keep the combat zoom until turn end,
    // but do not follow this unit when other actions later displace it.
    public void EndDirectGridMovement(Transform movingUnit)
    {
        if (movingUnit == null || gridMovementFocusedUnit != movingUnit)
            return;

        gridMovementFocusedUnit = null;
        if (zoomFollowTarget == movingUnit)
        {
            zoomFollowTarget = null;
            zoomFollowVelocity = Vector3.zero;
        }
    }

    // Compatibility for older explicit Move-action callers without a unit.
    // No reliable unit can be inferred from position deltas, so do nothing.
    public void NotifyGridMovementImpactZoom()
    {
    }

    // The moving character/monster, rather than the previous camera position,
    // becomes the framing center. Zoom is held until execution returns to the player.
    public void NotifyGridMovementImpactZoom(Transform movingUnit)
    {
        if (!enableGridMovementImpactZoom || !isActiveAndEnabled || targetCamera == null ||
            hasCinematicCameraState || movingUnit == null || !movingUnit.gameObject.activeInHierarchy)
            return;

        if (cachedTurnExecutor == null)
            cachedTurnExecutor = FindFirstObjectByType<BattleTurnExecutor>(FindObjectsInactive.Exclude);

        bool executing = turnExecutionEventActive ||
                         (cachedTurnExecutor != null && cachedTurnExecutor.IsExecuting);
        if (!executing)
            return;

        // A repeated grid step by the same unit should extend its live camera
        // tracking, not restart the same zoom tween at every cell boundary.
        if (gridMovementFocusedUnit == movingUnit && hasActiveCombatZoom)
            return;

        RemoveMouseParallax();
        EndZoomFollowTarget();
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
        ClearImpactOffset();

        gridMovementFocusedUnit = movingUnit;
        movementFocusVelocity = Vector3.zero;
        hasActiveGridSelectionFocus = false;
        hasActiveMonsterInfoFocus = false;
        hasActiveCombatZoom = true;
        activeCombatFocusOwner = null;
        activeCombatFocusMode = CombatCameraFocusMode.None;
        pendingTurnCameraReturn = true;

        routine = StartCoroutine(FocusMovingGridUnit(movingUnit));
    }

    private IEnumerator FocusMovingGridUnit(Transform unit)
    {
        if (targetCamera == null || unit == null)
        {
            routine = null;
            yield break;
        }

        Vector3 startPosition = CameraTransform.position;
        float startSize = targetCamera.orthographicSize;
        float targetSize = useOrthographicSizeZoom ? zoomSize : startSize;
        float duration = Mathf.Max(0f, zoomDuration);
        float elapsed = 0f;

        // Sample FocusPosition(unit) each frame so the XY focus follows a unit that
        // is travelling between grid cells during the zoom-in itself.
        while (elapsed < duration && unit != null && gridMovementFocusedUnit == unit)
        {
            elapsed += GetCameraDeltaTime();
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = EvaluateZoomCurve(t);
            Vector3 desiredPosition = FocusPosition(unit);
            desiredPosition.x += zoomOffset.x;
            desiredPosition.y += zoomOffset.y;
            desiredPosition.z = usePositionZZoom ? GetMovementZoomZPosition() : startPosition.z;
            desiredPosition.x = CalculateCameraXForScreenAnchor(
                FocusPosition(unit), desiredPosition.z, CameraTransform.rotation,
                0.5f, useOrthographicSizeZoom ? Mathf.Lerp(startSize, targetSize, eased) : startSize)
                + zoomOffset.x;
            desiredPosition += GetCombatEdgeCameraOffset(FocusPosition(unit));
            // Follow the changing target continuously instead of lerping from an
            // obsolete starting point. This avoids cornering jitter on L-shaped paths.
            Vector3 nextXY = Vector3.SmoothDamp(
                CameraTransform.position, desiredPosition,
                ref movementFocusVelocity, ZoomFollowSmoothTime,
                Mathf.Infinity, GetCameraDeltaTime());
            nextXY.z = Mathf.Lerp(startPosition.z, desiredPosition.z, eased);
            CameraTransform.position = nextXY;
            if (useOrthographicSizeZoom)
                targetCamera.orthographicSize = Mathf.Lerp(startSize, targetSize, eased);
            yield return null;
        }

        if (unit != null && gridMovementFocusedUnit == unit)
        {
            Vector3 finalPosition = FocusPosition(unit);
            finalPosition.x += zoomOffset.x;
            finalPosition.y += zoomOffset.y;
            finalPosition.z = usePositionZZoom ? GetMovementZoomZPosition() : CameraTransform.position.z;
            finalPosition.x = CalculateCameraXForScreenAnchor(
                FocusPosition(unit), finalPosition.z, CameraTransform.rotation,
                0.5f, targetSize) + zoomOffset.x;
            finalPosition += GetCombatEdgeCameraOffset(FocusPosition(unit));
            // Do not snap to the unit at the zoom boundary: preserve camera
            // velocity and let normal follow settle smoothly around turns.
            if (useOrthographicSizeZoom)
                targetCamera.orthographicSize = targetSize;
            // Keep tracking the unit after zoom-in, without zooming out at the
            // end of movement. A later attack focus naturally takes ownership.
            zoomFollowTarget = unit;
            zoomFollowVelocity = movementFocusVelocity;
        }
        routine = null;
    }

    private void ApplyMouseParallax()
    {
        if (targetCamera == null)
            return;

        RemoveMouseParallax();

        if (!enableMouseParallax)
        {
            currentMouseParallax = Vector2.zero;
            return;
        }

        Vector2 screenSize = new Vector2(Screen.width, Screen.height);
        Vector2 targetParallax = NormalizeMousePositionForParallax(Input.mousePosition, screenSize);
        float interpolation = GetMouseParallaxInterpolation();
        currentMouseParallax = Vector2.Lerp(currentMouseParallax, targetParallax, interpolation);

        float intensityMultiplier = GetMouseParallaxIntensityMultiplier();
        lastMouseParallaxPositionOffset = CalculateMouseParallaxPositionOffset(
            currentMouseParallax,
            mouseParallaxPositionAmount,
            intensityMultiplier);

        Vector3 eulerOffset = CalculateMouseParallaxEulerOffset(
            currentMouseParallax,
            mouseParallaxRotationAmount,
            intensityMultiplier);

        // 기존 Vector2.y 설정을 보존하면서 Y 회전만 추가로 독립 조절합니다.
        eulerOffset.y *= mouseParallaxYRotationMultiplier;
        lastMouseParallaxRotationOffset = Quaternion.Euler(eulerOffset);

        BattleCameraFrame cameraTransform = CameraTransform;
        cameraTransform.SetPositionAndRotation(
            cameraTransform.position + lastMouseParallaxPositionOffset,
            cameraTransform.rotation * lastMouseParallaxRotationOffset);

        hasAppliedMouseParallax = true;
    }

    private void RemoveMouseParallax()
    {
        if (targetCamera == null || !hasAppliedMouseParallax)
            return;

        BattleCameraFrame cameraTransform = CameraTransform;
        cameraTransform.SetPositionAndRotation(
            cameraTransform.position - lastMouseParallaxPositionOffset,
            cameraTransform.rotation * Quaternion.Inverse(lastMouseParallaxRotationOffset));

        lastMouseParallaxPositionOffset = Vector3.zero;
        lastMouseParallaxRotationOffset = Quaternion.identity;
        hasAppliedMouseParallax = false;
    }

    private void ClearMouseParallaxImmediate()
    {
        RemoveMouseParallax();
        currentMouseParallax = Vector2.zero;
    }

    private float GetMouseParallaxInterpolation()
    {
        float smoothSpeed = Mathf.Max(0f, mouseParallaxSmoothSpeed);

        if (smoothSpeed <= 0f)
            return 1f;

        return 1f - Mathf.Exp(-smoothSpeed * Time.unscaledDeltaTime);
    }

    private float GetMouseParallaxIntensityMultiplier()
    {
        bool isCameraMotionActive =
            routine != null ||
            hasActiveCombatZoom ||
            hasActiveMonsterInfoFocus ||
            (treatGridSelectionAsZoomForParallax && hasActiveGridSelectionFocus) ||
            isImpactHitStopActive ||
            activeImpactOffset.sqrMagnitude > 0.000001f;

        return isCameraMotionActive ? Mathf.Clamp01(mouseParallaxCameraMotionMultiplier) : 1f;
    }

    public static Vector2 NormalizeMousePositionForParallax(Vector2 mousePosition, Vector2 screenSize)
    {
        if (screenSize.x <= 0f || screenSize.y <= 0f)
            return Vector2.zero;

        float normalizedX = (mousePosition.x / screenSize.x - 0.5f) * 2f;
        float normalizedY = (mousePosition.y / screenSize.y - 0.5f) * 2f;

        return new Vector2(
            Mathf.Clamp(normalizedX, -1f, 1f),
            Mathf.Clamp(normalizedY, -1f, 1f));
    }

    public static Vector3 CalculateMouseParallaxPositionOffset(
        Vector2 normalizedMouseOffset,
        Vector2 positionAmount,
        float intensityMultiplier)
    {
        Vector2 clampedOffset = ClampMouseParallaxOffset(normalizedMouseOffset);
        float multiplier = Mathf.Max(0f, intensityMultiplier);

        return new Vector3(
            clampedOffset.x * positionAmount.x * multiplier,
            clampedOffset.y * positionAmount.y * multiplier,
            0f);
    }

    public static Vector3 CalculateMouseParallaxEulerOffset(
        Vector2 normalizedMouseOffset,
        Vector2 rotationAmount,
        float intensityMultiplier)
    {
        Vector2 clampedOffset = ClampMouseParallaxOffset(normalizedMouseOffset);
        float multiplier = Mathf.Max(0f, intensityMultiplier);

        return new Vector3(
            -clampedOffset.y * rotationAmount.x * multiplier,
            clampedOffset.x * rotationAmount.y * multiplier,
            0f);
    }

    private static Vector2 ClampMouseParallaxOffset(Vector2 normalizedMouseOffset)
    {
        return new Vector2(
            Mathf.Clamp(normalizedMouseOffset.x, -1f, 1f),
            Mathf.Clamp(normalizedMouseOffset.y, -1f, 1f));
    }

    // 모든 줌 Z는 Map Position의 Z(defaultPosition.z) 기준 상대값으로 계산합니다.
    private float GetZoomZPosition()
    {
        return defaultPosition.z + zoomZOffset;
    }

    private float GetMeleeZoomZPosition(Transform attacker)
    {
        BattleCharacter character = attacker.GetComponentInParent<BattleCharacter>();
        MonsterUnit monster = character == null ? attacker.GetComponentInParent<MonsterUnit>() : null;
        int gridIndex = character != null ? character.CurrentGridIndex : monster != null ? monster.MainGridIndex : -1;
        if (gridIndex < 0)
            return GetZoomZPosition();

        if (combatEdgeGridManager == null)
            combatEdgeGridManager = FindFirstObjectByType<GridManager>();
        GridManager grid = combatEdgeGridManager;
        if (grid == null || gridIndex >= grid.Width * grid.Height)
            return GetZoomZPosition();

        return defaultPosition.z + BattleCameraPositionPolicy.ResolveMeleeRowZoomOffset(
            gridIndex, grid.Height, zoomZOffset, meleeZoomRowStep);
    }

    private float GetCharacterSelectionFocusZPosition()
    {
        return defaultPosition.z + characterSelectionFocusZOffset;
    }

    private float GetMovementZoomZPosition()
    {
        return defaultPosition.z + movementZoomZOffset;
    }

    private float GetRangedExecutionZoomZPosition()
    {
        return defaultPosition.z + rangedExecutionZoomZOffset;
    }

    private Vector2 GetCharacterSelectionGridFocusOffset(int gridIndex)
    {
        if (!useGridBasedCharacterSelectionFocusOffset || gridIndex < 0)
            return Vector2.zero;

        int columnCount = Mathf.Max(1, characterSelectionFocusGridColumnCount);
        int rowCount = Mathf.Max(1, characterSelectionFocusGridRowCount);
        int maxIndex = columnCount * rowCount - 1;

        if (gridIndex > maxIndex)
            return Vector2.zero;

        int column = gridIndex / rowCount;
        int row = gridIndex % rowCount;

        float horizontalT = columnCount <= 1 ? 0f : Mathf.Clamp01(column / (float)(columnCount - 1));
        float verticalT = rowCount <= 1 ? 0f : Mathf.Clamp01(row / (float)(rowCount - 1));

        Vector2 topOffset = Vector2.Lerp(
            characterSelectionFocusLeftTopOffset,
            characterSelectionFocusRightTopOffset,
            horizontalT);

        Vector2 bottomOffset = Vector2.Lerp(
            characterSelectionFocusLeftBottomOffset,
            characterSelectionFocusRightBottomOffset,
            horizontalT);

        return Vector2.Lerp(topOffset, bottomOffset, verticalT);
    }

    private float EvaluateZoomCurve(float t)
    {
        if (zoomCurve != null)
            return zoomCurve.Evaluate(t);

        return t * t * (3f - 2f * t);
    }

    private float GetImpactDeltaTime()
    {
        float deltaTime = useUnscaledTimeForImpact ? Time.unscaledDeltaTime : Time.deltaTime;

        if (useUnscaledTimeForImpact && isImpactRecoverySpeedActive)
            deltaTime *= Mathf.Max(1f, impactRecoverySpeedMultiplier);

        return BattleConsecutiveActionPresentationContext.ScaleDeltaTime(deltaTime);
    }

    private float GetCameraDeltaTime()
    {
        return BattleConsecutiveActionPresentationContext.ScaleDeltaTime(Time.deltaTime);
    }

    private void RestoreTimeScaleIfNeeded()
    {
        if (!isImpactHitStopActive)
            return;

        Time.timeScale = previousTimeScale;
        // 이번 히트스톱이 이펙트를 멈췄을 때만 다시 재생합니다. (사망 슬로모션은 멈추지 않음)
        if (impactHitStopPausedVfx)
            BattleVfxPlaybackPauseController.ResumeAll();
        impactHitStopPausedVfx = false;
        isImpactHitStopActive = false;

        // 사망 슬로모션 뒤에는 빠르게 복귀하는 가속을 생략합니다.
        bool skipBoost = skipImpactRecoveryBoost;
        skipImpactRecoveryBoost = false;
        if (!skipBoost)
            StartImpactRecoverySpeedBoost(previousTimeScale);
    }

    private void StartImpactRecoverySpeedBoost(float baseTimeScale)
    {
        if (!isActiveAndEnabled ||
            impactRecoverySpeedDuration <= 0f ||
            impactRecoverySpeedMultiplier <= 1f)
        {
            return;
        }

        CancelImpactRecoverySpeedBoost();
        impactRecoverySpeedRoutine = StartCoroutine(PlayImpactRecoverySpeedBoost(baseTimeScale));
    }

    private IEnumerator PlayImpactRecoverySpeedBoost(float baseTimeScale)
    {
        impactRecoveryBaseTimeScale = Mathf.Max(0f, baseTimeScale);
        isImpactRecoverySpeedActive = true;
        Time.timeScale = impactRecoveryBaseTimeScale * Mathf.Max(1f, impactRecoverySpeedMultiplier);

        float elapsed = 0f;

        while (elapsed < impactRecoverySpeedDuration && !isImpactHitStopActive)
        {
            elapsed += BattleConsecutiveActionPresentationContext.ScaleDeltaTime(
                Time.unscaledDeltaTime);
            yield return null;
        }

        impactRecoverySpeedRoutine = null;
        EndImpactRecoverySpeedBoost();
    }

    private void CancelImpactRecoverySpeedBoost()
    {
        if (impactRecoverySpeedRoutine != null)
        {
            StopCoroutine(impactRecoverySpeedRoutine);
            impactRecoverySpeedRoutine = null;
        }

        EndImpactRecoverySpeedBoost();
    }

    private void EndImpactRecoverySpeedBoost()
    {
        if (!isImpactRecoverySpeedActive)
            return;

        Time.timeScale = impactRecoveryBaseTimeScale;
        isImpactRecoverySpeedActive = false;
    }

    private void ClearImpactOffset()
    {
        if (targetCamera == null)
            return;

        if (activeImpactOffset.sqrMagnitude > 0.000001f)
        {
            Vector3 currentPosition = CameraTransform.position;

            if ((currentPosition - lastImpactAppliedPosition).sqrMagnitude < 0.0001f)
                CameraTransform.position = ClampCombatImpactPosition(currentPosition - activeImpactOffset);
        }

        activeImpactOffset = Vector3.zero;
        lastImpactAppliedPosition = CameraTransform.position;
    }

    // 그리드 외곽에서 이미 잡힌 전투 줌 구도가 위치 제한으로 밀리거나
    // 타격 후 반대 방향으로 튀지 않도록, 전투 줌 중에는 위치 보정을 하지 않습니다.
    // 일반 카메라 이동 및 정보 패널의 ClampCameraPosition 설정은 유지합니다.
    private Vector3 ClampCombatImpactPosition(Vector3 position)
    {
        return hasActiveCombatZoom ? position : ClampCameraPosition(position);
    }

    private Vector3 ClampCameraPosition(Vector3 position)
    {
        position.x = Mathf.Clamp(position.x, minCameraPosition.x, maxCameraPosition.x);
        position.y = Mathf.Clamp(position.y, minCameraPosition.y, maxCameraPosition.y);
        return position;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        monsterInfoFocusXMultiplier = Mathf.Max(0f, monsterInfoFocusXMultiplier);
        monsterInfoFocusDuration = Mathf.Max(0f, monsterInfoFocusDuration);
        zoomSize = Mathf.Max(0.1f, zoomSize);
        zoomDuration = Mathf.Max(0f, zoomDuration);
        returnDuration = Mathf.Max(0f, returnDuration);
        battleEffectReturnLeadTime = Mathf.Max(0f, battleEffectReturnLeadTime);
        zoomZOffset = Mathf.Max(0f, zoomZOffset);
        impactZoomAmount = Mathf.Max(0f, impactZoomAmount);
        impactZoomZOffset = Mathf.Max(0f, impactZoomZOffset);
        impactZoomInDuration = Mathf.Max(0f, impactZoomInDuration);
        impactZoomOutDuration = Mathf.Max(0f, impactZoomOutDuration);
        impactShakeDuration = Mathf.Max(0f, impactShakeDuration);
        impactShakeStrength = Mathf.Max(0f, impactShakeStrength);
        impactShakeFrequency = Mathf.Max(1f, impactShakeFrequency);
        lightHitStopDuration = Mathf.Max(0f, lightHitStopDuration);
        mediumHitStopDuration = Mathf.Max(0f, mediumHitStopDuration);
        heavyHitStopDuration = Mathf.Max(0f, heavyHitStopDuration);
        normalKillHitStopDuration = Mathf.Max(0f, normalKillHitStopDuration);
        mediumHitDamage = Mathf.Max(1, mediumHitDamage);
        heavyHitDamage = Mathf.Max(mediumHitDamage, heavyHitDamage);
        impactHitStopTimeScale = Mathf.Clamp01(impactHitStopTimeScale);
        rangedImpactZoomZOffset = Mathf.Max(0f, rangedImpactZoomZOffset);
        rangedImpactZoomInDuration = Mathf.Max(0f, rangedImpactZoomInDuration);
        rangedImpactZoomOutDuration = Mathf.Max(0f, rangedImpactZoomOutDuration);
        impactRecoverySpeedMultiplier = Mathf.Max(1f, impactRecoverySpeedMultiplier);
        impactRecoverySpeedDuration = Mathf.Max(0f, impactRecoverySpeedDuration);
        impactCompressionDistance = Mathf.Max(0f, impactCompressionDistance);
        impactRecoilDistance = Mathf.Max(0f, impactRecoilDistance);
        impactOvershootDistance = Mathf.Max(0f, impactOvershootDistance);
        impactCompressionDuration = Mathf.Max(0f, impactCompressionDuration);
        impactRecoilDuration = Mathf.Max(0f, impactRecoilDuration);
        impactSettleDuration = Mathf.Max(0f, impactSettleDuration);
        characterSelectionFocusGridColumnCount = Mathf.Max(1, characterSelectionFocusGridColumnCount);
        characterSelectionFocusGridRowCount = Mathf.Max(1, characterSelectionFocusGridRowCount);
        mouseParallaxPositionAmount.x = Mathf.Max(0f, mouseParallaxPositionAmount.x);
        mouseParallaxPositionAmount.y = Mathf.Max(0f, mouseParallaxPositionAmount.y);
        mouseParallaxRotationAmount.x = Mathf.Max(0f, mouseParallaxRotationAmount.x);
        mouseParallaxRotationAmount.y = Mathf.Max(0f, mouseParallaxRotationAmount.y);
        mouseParallaxYRotationMultiplier = Mathf.Max(0f, mouseParallaxYRotationMultiplier);
        mouseParallaxSmoothSpeed = Mathf.Max(0f, mouseParallaxSmoothSpeed);
        mouseParallaxCameraMotionMultiplier = Mathf.Clamp01(mouseParallaxCameraMotionMultiplier);
    }
#endif
}
