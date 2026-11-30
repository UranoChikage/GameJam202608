using System.Collections;
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class EnemyAI : MonoBehaviour
{
    [Header("参照設定")]
    public Transform player;
    public Transform[] waypoints;
    public Light eyeLight;
    public AudioSource audioSource;
    public AudioClip detectSound;
    public Animator animator; // 空なら子から自動で探す

    [Header("移動・視界パラメータ")]
    public float patrolSpeed = 2.0f;
    public float chaseSpeed = 5.5f;
    public float viewDistance = 10.0f;
    [Range(0, 360)] public float viewAngle = 120.0f;
    [Tooltip("視線を遮るレイヤー（壁・床・箱など）。プレイヤーのレイヤーも含めておくこと")]
    public LayerMask sightBlockMask = ~(1 << 2); // Ignore Raycast 以外すべて
    [Tooltip("目の高さ（Enemy の位置から上へ）")]
    public float eyeHeight = 1.0f;
    private Collider playerCollider;
    public float searchDuration = 3.0f;
    public float foundStopTime = 1.5f;    // 発見してから走り出すまで立ち止まる時間（終わったら Run トリガー）
    public float foundTurnSpeed = 8.0f;   // 発見中にプレイヤーの方を向く速さ

    [Header("攻撃設定")]
    public int attackDamage = 1;       // ダメージ量
    public float attackCooldown = 1.0f; // 攻撃後に敵が止まる時間（秒）

    // Eye Light に自動で付く「見つかるほど明るくなる」制御（設定は DangerLight 側）
    private DangerLight dangerLight;

    [HideInInspector] public NavMeshAgent agent;
    private IEnemyState currentState;
    private int currentWaypointIndex = 0;
    private bool isStopped = false; // 硬直中フラグ

    public bool IsStopped => isStopped;

    // Animator パラメーター
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int IsChasingHash = Animator.StringToHash("IsChasing");
    private static readonly int FoundHash = Animator.StringToHash("Found");
    private static readonly int RunHash = Animator.StringToHash("Run");

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        dangerLight = DangerLight.For(eyeLight);

        if (player == null)
        {
            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null) player = playerObj.transform;
        }

        ChangeState(new PatrolState());
    }

    void Update()
    {
        // 実際の移動速度をアニメーションに渡す（Idle ⇔ Patroll の切り替え用）
        if (animator != null && agent != null)
            animator.SetFloat(SpeedHash, agent.velocity.magnitude);

        // 今の状態をライトに知らせる（色は全員の状態から DangerLight が決める）
        if (dangerLight != null)
        {
            DangerLight.Mode mode =
                currentState is ChaseState ? DangerLight.Mode.Chase :
                currentState is LostState ? DangerLight.Mode.Search :
                DangerLight.Mode.Calm;
            dangerLight.Report(this, mode);
        }

        // 攻撃直後の硬直中は追跡や移動の処理を行わない
        if (isStopped) return;

        currentState?.Update(this);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            if (isStopped) return;

            PlayerScript playerScript = other.GetComponent<PlayerScript>();

            if (playerScript != null)
            {
                // ダメージ
                playerScript.TakeDamage(attackDamage, transform.position);

                // 攻撃後に敵を停止
                StartCoroutine(StopMovementRoutine(attackCooldown));
            }
        }
    }
    // 攻撃後にエネミーの足を止める処理
    public IEnumerator StopMovementRoutine(float stopTime)
    {
        isStopped = true;

        if (agent != null && agent.isOnNavMesh)
        {
            agent.isStopped = true;       // NavMeshAgentの移動停止
            agent.velocity = Vector3.zero; // 慣性を切る
        }

        yield return new WaitForSeconds(stopTime);

        if (agent != null && agent.isOnNavMesh)
        {
            agent.isStopped = false;      // 移動再開
        }

        isStopped = false;
    }

    /// <summary>
    /// 警報：見えていなくてもプレイヤーへ向かわせ、見失っても諦めない。
    /// 既に追跡中ならそのまま「諦めない」に切り替えるだけ（発見アニメをやり直さない）。
    /// </summary>
    public void AlertToPlayer()
    {
        if (player == null)
        {
            GameObject playerObj = GameObject.FindWithTag("Player");
            if (playerObj != null) player = playerObj.transform;
        }

        if (player == null) return;

        if (currentState is ChaseState chase)
        {
            chase.Relentless = true;
            return;
        }

        ChangeState(new ChaseState(relentless: true));
    }

    public void ChangeState(IEnemyState newState)
    {
        currentState?.Exit(this);
        currentState = newState;
        currentState.Enter(this);
    }

    public bool CanSeePlayer()
    {
        if (player == null) return false;

        Vector3 dirToPlayer = (player.position - transform.position).normalized;
        float distanceToPlayer = Vector3.Distance(transform.position, player.position);

        if (distanceToPlayer > viewDistance) return false;

        if (Vector3.Angle(transform.forward, dirToPlayer) >= viewAngle / 2f) return false;

        return HasLineOfSight();
    }

    /// <summary>
    /// 目からプレイヤーの体の中心まで、視線を遮る物（壁・床・箱など）が無いか。
    /// 最初に当たった物がプレイヤーなら見えている。トリガーは無視する。
    /// </summary>
    private bool HasLineOfSight()
    {
        Vector3 eye = transform.position + Vector3.up * eyeHeight;
        Vector3 targetPoint = PlayerCenter();
        Vector3 toTarget = targetPoint - eye;
        float distance = toTarget.magnitude;

        if (distance < 0.01f) return true;

        RaycastHit[] hits = Physics.RaycastAll(eye, toTarget / distance, distance, sightBlockMask, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            // 自分の体は無視
            if (hit.transform.IsChildOf(transform)) continue;

            // 最初に当たったのがプレイヤーなら見えている、それ以外なら遮られている
            return hit.transform.IsChildOf(player);
        }

        // 何にも当たらなかった（プレイヤーにコライダーが無い等）＝遮る物は無い
        return true;
    }

    private Vector3 PlayerCenter()
    {
        if (playerCollider == null && player != null)
            playerCollider = player.GetComponentInChildren<Collider>();

        return playerCollider != null ? playerCollider.bounds.center : player.position + Vector3.up;
    }

    public void MoveToNextWaypoint()
    {
        if (waypoints == null || waypoints.Length == 0) return;
        if (agent == null || !agent.isOnNavMesh) return;

        // 空(None)の枠は飛ばす。全部空なら何もしない
        for (int i = 0; i < waypoints.Length; i++)
        {
            Transform target = waypoints[currentWaypointIndex];
            currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Length;

            if (target != null)
            {
                agent.SetDestination(target.position);
                return;
            }
        }
    }

    public void SetLightColor(Color color)
    {
        // DangerLight があるときは色は全員の状態から決まるので、ここでは変えない
        if (dangerLight == null && eyeLight != null) eyeLight.color = color;
    }

    /// <summary>発見されるたびに呼ぶ：Eye Light を1段階明るくする</summary>
    public void RaiseAlert()
    {
        if (dangerLight != null) dangerLight.OnFound(this);
    }

    // 発見した: Found を再生 → 終わったら Running
    public void PlayFoundAnimation()
    {
        if (animator == null) return;
        animator.SetBool(IsChasingHash, true);
        animator.SetTrigger(FoundHash);
    }

    // 発見の待ちが終わった: Found → Running
    public void PlayRunAnimation()
    {
        if (animator == null) return;
        animator.SetTrigger(RunHash);
    }

    // その場でプレイヤーの方へ向く（発見中用）
    public void FacePlayer()
    {
        if (player == null) return;

        Vector3 dir = player.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;

        transform.rotation = Quaternion.Slerp(
            transform.rotation, Quaternion.LookRotation(dir), foundTurnSpeed * Time.deltaTime);
    }

    // 立ち止まる / 動き出す（攻撃後の硬直とは別）
    public void SetAgentStopped(bool stopped)
    {
        if (agent == null || !agent.isOnNavMesh) return;

        agent.isStopped = stopped;
        if (stopped) agent.velocity = Vector3.zero;
    }

    // 追跡をやめた: Running → Idle（動いていれば Patroll）
    public void StopChaseAnimation()
    {
        if (animator == null) return;
        animator.SetBool(IsChasingHash, false);
        animator.ResetTrigger(FoundHash);
        animator.ResetTrigger(RunHash);
    }

    public void PlayDetectSound()
    {
        if (audioSource != null && detectSound != null)
        {
            audioSource.PlayOneShot(detectSound);
        }
    }
}