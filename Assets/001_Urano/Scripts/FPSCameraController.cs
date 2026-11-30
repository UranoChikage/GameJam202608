using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(CapsuleCollider))]
public class FPSCameraController : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private DirController dirController;
    [SerializeField] private Transform cameraTransform;

    [Header("移動設定")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private bool rotateBodyWithYaw = true;

    [Header("接地判定")]
    [SerializeField] private Transform groundCheck;
    [SerializeField] private float groundCheckRadius = 0.2f;
    [SerializeField] private LayerMask groundMask;

    [Header("ジャンプ")]
    [SerializeField] private float jumpForce = 5f;
    [Tooltip("地面を離れてからジャンプを受け付ける猶予時間（コヨーテタイム）")]
    [SerializeField, Min(0f)] private float coyoteTime = 0.12f;
    [Tooltip("着地前に押したジャンプを覚えておく時間（先行入力）")]
    [SerializeField, Min(0f)] private float jumpBufferTime = 0.12f;
    [Tooltip("上昇中の重力倍率（上げると最高到達点が下がる）")]
    [SerializeField, Min(0f)] private float riseGravityMultiplier = 1f;
    [Tooltip("落下中の重力倍率（大きいほどストンと落ちる）")]
    [SerializeField, Min(0f)] private float fallGravityMultiplier = 2.5f;
    [Tooltip("上昇中にジャンプボタンを離したときの重力倍率（小ジャンプ用）")]
    [SerializeField, Min(0f)] private float lowJumpGravityMultiplier = 2.5f;
    [Tooltip("最大落下速度")]
    [SerializeField, Min(0f)] private float maxFallSpeed = 25f;

    [Header("空中制御（慣性）")]
    [Tooltip("空中で入力方向へ速度を寄せる加速度（小さいほど慣性が強い）")]
    [SerializeField, Min(0f)] private float airAcceleration = 8f;
    [Tooltip("空中で入力が無いときの減速度（0なら跳んだ勢いを保ったまま）")]
    [SerializeField, Min(0f)] private float airDeceleration = 1f;

    [Header("しゃがみ")]
    [SerializeField] private float crouchHeight = 1f;
    [SerializeField] private float crouchSpeed = 8f;
    [SerializeField] private float crouchMoveSpeed = 2.5f;
    [SerializeField] private float crouchCameraOffset = -0.5f;

    [Header("見た目")]
    [SerializeField] private Transform bodyVisual;
    [SerializeField] private float crouchBodyScaleY = 0.5f;

    [Header("足音")]
    [SerializeField] private AudioClip[] footstepClips;
    [SerializeField] private float footstepInterval = 0.4f;
    [SerializeField] private float footstepIntervalCrouch = 0.6f;

    private float footstepTimer;

    private Rigidbody rb;
    private CapsuleCollider capsuleCollider;

    private Vector3 moveInput;
    private bool isGrounded;
    private bool jumpRequested;
    private bool jumpHeld;
    // 自分のジャンプで上昇中か（ノックバックの打ち上げには小ジャンプ重力をかけない）
    private bool isJumpRising;
    private float coyoteTimer;
    private float jumpBufferTimer;
    // ジャンプ直後は接地判定の球がまだ地面に触れているため、一瞬だけ接地を無視する
    private float groundIgnoreTimer;
    private bool isCrouching;
    private Vector3 knockbackVelocity;
    // 前回Move()で速度に加えたノックバック分（実速度から自力移動分を逆算するため）
    private Vector3 appliedKnockback;
    private IMovingPlatform currentPlatform;

    [Header("ノックバック")]
    [SerializeField, Min(0f)] private float knockbackDamping = 4f;

    private float standingHeight;
    private Vector3 standingCenter;
    private Vector3 standingCameraPosition;
    private Vector3 standingBodyScale;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        capsuleCollider =
            GetComponent<CapsuleCollider>();

        rb.freezeRotation = true;

        // 壁のコーナーに毎フレーム上書きする速度がぶつかると摩擦で引っかかって
        // 止まってしまうため、足場と同様に摩擦をゼロにする
        MovingPlatformFriction.ApplyFrictionless(
            new Collider[] { capsuleCollider }
        );

        // 立っている状態を保存
        standingHeight = capsuleCollider.height;
        standingCenter = capsuleCollider.center;

        if (cameraTransform != null)
        {
            standingCameraPosition =
                cameraTransform.localPosition;
        }

        if (bodyVisual != null)
        {
            standingBodyScale =
                bodyVisual.localScale;
        }
    }

    private void Start()
    {
        if (dirController == null)
        {
            dirController = DirController.Instance;
        }
    }

    private void Update()
    {
        if (dirController == null)
            return;

        Keyboard keyboard = Keyboard.current;

        if (keyboard == null)
            return;

        float horizontal = 0f;
        float vertical = 0f;

        if (keyboard.aKey.isPressed)
            horizontal -= 1f;

        if (keyboard.dKey.isPressed)
            horizontal += 1f;

        if (keyboard.sKey.isPressed)
            vertical -= 1f;

        if (keyboard.wKey.isPressed)
            vertical += 1f;

        Vector3 direction =
            dirController.GetFlatForward() * vertical +
            dirController.GetFlatRight() * horizontal;

        moveInput =
            Vector3.ClampMagnitude(direction, 1f);

        // 接地判定
        if (groundIgnoreTimer > 0f)
            groundIgnoreTimer -= Time.deltaTime;

        isGrounded =
            groundIgnoreTimer <= 0f &&
            groundCheck != null &&
            Physics.CheckSphere(
                groundCheck.position,
                groundCheckRadius,
                groundMask
            );

        // コヨーテタイム：接地中は猶予をリセット、離れたら減らす
        if (isGrounded)
            coyoteTimer = coyoteTime;
        else
            coyoteTimer -= Time.deltaTime;

        // ジャンプ先行入力
        if (keyboard.spaceKey.wasPressedThisFrame)
            jumpBufferTimer = jumpBufferTime;
        else
            jumpBufferTimer -= Time.deltaTime;

        jumpHeld = keyboard.spaceKey.isPressed;

        // ジャンプ
        if (jumpBufferTimer > 0f &&
            coyoteTimer > 0f &&
            !jumpRequested)
        {
            jumpRequested = true;
            jumpBufferTimer = 0f;
            coyoteTimer = 0f;
            groundIgnoreTimer = 0.15f;
            isGrounded = false;
        }

        // 左Ctrlを押している間しゃがむ
        isCrouching =
            keyboard.leftCtrlKey.isPressed;
    }

    private void FixedUpdate()
    {
        ApplyCrouchCollider();
        ApplyPlatformMovement();
        Move();
        Rotate();
        Jump();
        ApplyExtraGravity();
        HandleFootsteps();
    }

    private void HandleFootsteps()
    {
        if (footstepClips == null || footstepClips.Length == 0) return;

        bool isMoving = isGrounded && moveInput.sqrMagnitude > 0.01f;

        if (!isMoving)
        {
            footstepTimer = 0f;
            return;
        }

        footstepTimer -= Time.fixedDeltaTime;

        if (footstepTimer > 0f) return;

        footstepTimer = isCrouching ? footstepIntervalCrouch : footstepInterval;

        AudioClip clip = footstepClips[Random.Range(0, footstepClips.Length)];
        Vector3 position = groundCheck != null ? groundCheck.position : transform.position;

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.PlayFootstep(clip, position);
        }
    }

    private void ApplyPlatformMovement()
    {
        if (currentPlatform == null)
            return;

        rb.position += currentPlatform.DeltaMovement;
    }

    private void OnCollisionStay(Collision collision)
    {
        // 足元（下向き）で接触している場合のみ足場として扱う
        foreach (ContactPoint contact in collision.contacts)
        {
            if (contact.normal.y < 0.5f)
                continue;

            IMovingPlatform platform =
                collision.gameObject.GetComponentInParent<IMovingPlatform>();

            if (platform != null)
            {
                currentPlatform = platform;
                return;
            }
        }
    }

    private void OnCollisionExit(Collision collision)
    {
        IMovingPlatform platform =
            collision.gameObject.GetComponentInParent<IMovingPlatform>();

        if (platform != null && platform == currentPlatform)
        {
            currentPlatform = null;
        }
    }

    private void LateUpdate()
    {
        ApplyPitch();
        ApplyCrouchCamera();
        ApplyCrouchVisual();
    }

    private void Move()
    {
        float currentSpeed =
            isCrouching
                ? crouchMoveSpeed
                : moveSpeed;

        Vector3 targetVelocity =
            moveInput * currentSpeed;

        Vector3 velocity = rb.linearVelocity;

        Vector3 horizontal;

        if (isGrounded)
        {
            // 地上は入力どおりに即座に動く
            horizontal = targetVelocity;
        }
        else
        {
            // 空中は現在の水平速度（壁に当たって止まった分も反映される）から
            // 入力方向へ少しずつ寄せることで、跳んだ勢いを保つ
            horizontal = new Vector3(velocity.x, 0f, velocity.z) - appliedKnockback;

            float rate =
                moveInput.sqrMagnitude > 0.01f
                    ? airAcceleration
                    : airDeceleration;

            horizontal = Vector3.MoveTowards(
                horizontal,
                targetVelocity,
                rate * Time.fixedDeltaTime
            );
        }

        velocity.x = horizontal.x + knockbackVelocity.x;
        velocity.z = horizontal.z + knockbackVelocity.z;

        rb.linearVelocity = velocity;

        appliedKnockback =
            new Vector3(knockbackVelocity.x, 0f, knockbackVelocity.z);

        knockbackVelocity = Vector3.MoveTowards(
            knockbackVelocity,
            Vector3.zero,
            knockbackDamping * Time.fixedDeltaTime);
    }

    public void AddKnockback(Vector3 velocity)
    {
        knockbackVelocity = velocity;

        Vector3 currentVelocity = rb.linearVelocity;
        currentVelocity.y = Mathf.Max(currentVelocity.y, velocity.y);
        rb.linearVelocity = currentVelocity;
    }

    private void Rotate()
    {
        if (!rotateBodyWithYaw ||
            dirController == null)
        {
            return;
        }

        rb.MoveRotation(
            dirController.GetYawRotation()
        );
    }

    private void Jump()
    {
        if (!jumpRequested)
            return;

        jumpRequested = false;

        Vector3 velocity = rb.linearVelocity;
        velocity.y = jumpForce;
        rb.linearVelocity = velocity;

        isJumpRising = true;
    }

    private void ApplyExtraGravity()
    {
        if (isGrounded || !rb.useGravity)
            return;

        float velocityY = rb.linearVelocity.y;

        float multiplier;

        if (velocityY <= 0f)
            isJumpRising = false;

        if (velocityY < 0f)
            multiplier = fallGravityMultiplier;
        else if (isJumpRising && !jumpHeld)
            multiplier = lowJumpGravityMultiplier;
        else
            multiplier = riseGravityMultiplier;

        // Rigidbody標準の重力(1倍)に上乗せする分だけ加える
        rb.AddForce(
            Physics.gravity * (multiplier - 1f),
            ForceMode.Acceleration
        );

        // 落下速度の上限
        if (rb.linearVelocity.y < -maxFallSpeed)
        {
            Vector3 velocity = rb.linearVelocity;
            velocity.y = -maxFallSpeed;
            rb.linearVelocity = velocity;
        }
    }

    private void ApplyPitch()
    {
        if (cameraTransform == null ||
            dirController == null)
        {
            return;
        }

        cameraTransform.localRotation =
            dirController.GetPitchRotation();
    }

    private void ApplyCrouchCollider()
    {
        float targetHeight =
            isCrouching
                ? crouchHeight
                : standingHeight;

        capsuleCollider.height = Mathf.Lerp(
            capsuleCollider.height,
            targetHeight,
            crouchSpeed * Time.fixedDeltaTime
        );

        // 足元の位置を維持
        float standingBottom =
            standingCenter.y -
            standingHeight / 2f;

        Vector3 center = standingCenter;

        center.y =
            standingBottom +
            capsuleCollider.height / 2f;

        capsuleCollider.center = center;
    }

    private void ApplyCrouchCamera()
    {
        if (cameraTransform == null)
            return;

        Vector3 targetPosition =
            standingCameraPosition;

        if (isCrouching)
        {
            targetPosition.y +=
                crouchCameraOffset;
        }

        cameraTransform.localPosition =
            Vector3.Lerp(
                cameraTransform.localPosition,
                targetPosition,
                crouchSpeed * Time.deltaTime
            );
    }

    private void ApplyCrouchVisual()
    {
        if (bodyVisual == null)
            return;

        Vector3 targetScale =
            standingBodyScale;

        if (isCrouching)
        {
            targetScale.y *=
                crouchBodyScaleY;
        }

        bodyVisual.localScale =
            Vector3.Lerp(
                bodyVisual.localScale,
                targetScale,
                crouchSpeed * Time.deltaTime
            );
    }

    public void ApplySpeedBoost(
        float value,
        float time)
    {
        StartCoroutine(
            SpeedBoostCoroutine(value, time)
        );
    }

    private IEnumerator SpeedBoostCoroutine(
        float value,
        float time)
    {
        moveSpeed += value;

        Debug.Log(
            time + "秒間、速度が" +
            value + "上がりました"
        );

        yield return new WaitForSeconds(time);

        moveSpeed -= value;

        Debug.Log("速度アップが終了しました");
    }

    private void OnDrawGizmosSelected()
    {
        if (groundCheck == null)
            return;

        Gizmos.color = Color.yellow;

        Gizmos.DrawWireSphere(
            groundCheck.position,
            groundCheckRadius
        );
    }
}
