using UnityEngine;

/// <summary>Adapts existing camera choreography to the battle view's right/up/depth axes.</summary>
public sealed class BattleCameraFrame
{
    private readonly Transform target;
    private readonly BattleBoardPresentation board;
    private Quaternion appliedFrame = Quaternion.identity;
    private readonly Quaternion activeRotation;

    public BattleCameraFrame(Transform target, BattleBoardPresentation board)
        : this(target, board, Quaternion.identity, board != null ? board.ViewRotation : Quaternion.identity)
    {
    }

    /// <param name="activeRotation">보드 연출이 켜져 있을 때 사용할 카메라 기준 회전입니다.</param>
    public BattleCameraFrame(Transform target, BattleBoardPresentation board, Quaternion initialFrame, Quaternion activeRotation)
    {
        this.target = target;
        this.board = board;
        appliedFrame = initialFrame;
        this.activeRotation = activeRotation;
    }

    private Quaternion Frame
    {
        get
        {
            // 보드 연출이 켜져 있으면 카메라 기준 회전(씬에 설정한 Main Camera 회전)을 사용합니다.
            Quaternion next = board != null && board.IsPresentationActive ? activeRotation : Quaternion.identity;
            if (Quaternion.Angle(next, appliedFrame) > 0.001f)
            {
                Quaternion change = next * Quaternion.Inverse(appliedFrame);
                target.SetPositionAndRotation(change * target.position, change * target.rotation);
                appliedFrame = next;
            }
            return appliedFrame;
        }
    }

    public Vector3 ToFramePoint(Vector3 world) => Quaternion.Inverse(Frame) * world;
    public Vector3 ToWorldPoint(Vector3 point) => Frame * point;
    public Quaternion ToFrameRotation(Quaternion world) => Quaternion.Inverse(Frame) * world;
    public Vector3 position
    {
        get { Quaternion frame = Frame; return Quaternion.Inverse(frame) * target.position; }
        set { target.position = Frame * value; }
    }
    public Vector3 localPosition { get => position; set => position = value; }
    public Quaternion rotation
    {
        get { Quaternion frame = Frame; return Quaternion.Inverse(frame) * target.rotation; }
        set { target.rotation = Frame * value; }
    }
    public Vector3 eulerAngles => rotation.eulerAngles;
    public void SetPositionAndRotation(Vector3 point, Quaternion orientation)
    {
        Quaternion frame = Frame;
        target.SetPositionAndRotation(frame * point, frame * orientation);
    }
}
