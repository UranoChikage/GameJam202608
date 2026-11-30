using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Splines;

[ExecuteAlways]
[RequireComponent(typeof(Rigidbody))]
// DeltaMovementを参照するFPSCameraControllerより先にFixedUpdateを実行させるため、実行順序を明示する。
[DefaultExecutionOrder(-100)]
public class SplineFollower : MonoBehaviour, IMovingPlatform
{
    [SerializeField]
    SplineContainer container;
    [SerializeField, Range(0, 1)]
    float t = 0;
    [SerializeField]
    float duration = 5f; // 1周にかかる秒数（再生中のみ使用）

    [Tooltip("スプラインからのずらし（ワールド座標）。普通はレールから少し浮かせる Y だけ")]
    [SerializeField]
    Vector3 offset = Vector3.zero;

    [SerializeField]
    float rotationSmoothSpeed = 5f; // 大きいほど素早く目標回転に追従する

    Rigidbody rb;
    Vector3 targetPosition;
    Quaternion targetRotation;
    bool hasTargetRotation;
    Vector3 previousPosition;

    /// <summary>直前のFixedUpdateからの移動量。乗っているプレイヤー等に加算するために使う。</summary>
    public Vector3 DeltaMovement { get; private set; }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true; // Splineに沿って直接動かすため物理演算(重力等)の影響は受けない
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        previousPosition = transform.position;

        // 接触摩擦による押し出しとDeltaMovementの手動加算が二重に効くのを防ぐ
        MovingPlatformFriction.ApplyFrictionless(
            GetComponentsInChildren<Collider>()
        );
    }

    void Update()
    {
        //Splineや追従オブジェクトの失効などを検知してエラー防止
        if (container == null) return;
        if (container.CalculateLength() == 0f) return;

        if (Application.isPlaying)
        {
            // 再生中は自動でtを進めてループさせる
            t += Time.deltaTime / duration;
            t %= 1f;
        }
        else
        {
            //編集中はInspectorでの手動スクラブ用にクランプのみ
            t = math.saturate(t);
        }

        // Splineの計算をする核心部分
        // SplineContainer.Evaluate はコンテナの位置・回転・スケールを反映したワールド座標を返す
        // （container[0].Evaluate はローカル座標なので、SLを動かす・回すとレールから外れていた）
        container.Evaluate(0, t, out float3 pos, out float3 tangent, out float3 up);

        targetPosition = (Vector3)pos + offset;

        if (math.any(tangent))
        {
            targetRotation = Quaternion.LookRotation((Vector3)tangent, (Vector3)up);
            hasTargetRotation = true;
        }

        if (!Application.isPlaying)
        {
            // 編集中はRigidbodyを介さず即反映してスクラブ操作を分かりやすくする
            transform.position = targetPosition;
            if (hasTargetRotation) transform.rotation = targetRotation;
        }
    }

    void FixedUpdate()
    {
        if (!Application.isPlaying) return;

        // KinematicなRigidbodyをMovePositionで動かすと、PhysXが物理的な接触・摩擦として
        // 正しく扱ってくれるため、上に乗っているPlayerも自然に一緒に運ばれる
        rb.MovePosition(targetPosition);

        // 回転の反映（急なタンジェント変化でカクつかないようSlerpで滑らかに追従）
        if (hasTargetRotation)
        {
            Quaternion rotation = Quaternion.Slerp(rb.rotation, targetRotation, Time.deltaTime * rotationSmoothSpeed);
            rb.MoveRotation(rotation);
        }

        DeltaMovement = targetPosition - previousPosition;
        previousPosition = targetPosition;
    }
}
