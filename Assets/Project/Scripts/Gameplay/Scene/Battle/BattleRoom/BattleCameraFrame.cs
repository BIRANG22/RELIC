using UnityEngine;

/// <summary>Adapts existing camera choreography to the battle view's right/up/depth axes.</summary>
public sealed class BattleCameraFrame
{
    private readonly Transform target;
    private readonly BattleBoardPresentation board;
    private Quaternion appliedFrame = Quaternion.identity;

    public BattleCameraFrame(Transform target, BattleBoardPresentation board)
        : this(target, board, Quaternion.identity)
    {
    }

    public BattleCameraFrame(Transform target, BattleBoardPresentation board, Quaternion initialFrame)
    {
        this.target = target;
        this.board = board;
        appliedFrame = initialFrame;
    }

    private Quaternion Frame
    {
        get
        {
            Quaternion next = board != null && board.IsPresentationActive ? board.ViewRotation : Quaternion.identity;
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
