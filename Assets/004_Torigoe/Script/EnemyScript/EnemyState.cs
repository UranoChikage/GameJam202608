using UnityEngine;

// 1. 巡回状態（Patrol）
public class PatrolState : IEnemyState
{
    public void Enter(EnemyAI enemy)
    {
        enemy.agent.speed = enemy.patrolSpeed;
        enemy.StopChaseAnimation();
        enemy.MoveToNextWaypoint();
    }

    public void Update(EnemyAI enemy)
    {
        // プレイヤーを発見したら ➔ 2. 追跡へ
        if (enemy.CanSeePlayer())
        {
            enemy.ChangeState(new ChaseState());
            return;
        }

        // 行き先に到着したら次のポイントへ
        if (enemy.agent.isOnNavMesh &&
            !enemy.agent.pathPending &&
            enemy.agent.remainingDistance < 0.5f)
        {
            enemy.MoveToNextWaypoint();
        }
    }

    public void Exit(EnemyAI enemy) { }
}

// 2. 追跡状態（Chase）
// ChaseState（追跡状態）の Update メソッド部分
public class ChaseState : IEnemyState
{
    private bool isFinding;   // 発見アニメ中（立ち止まっている）
    private float foundTimer;

    /// <summary>true の間は見失っても諦めず、プレイヤーの位置へ向かい続ける（警報など）</summary>
    public bool Relentless { get; set; }

    public ChaseState(bool relentless = false)
    {
        Relentless = relentless;
    }

    public void Enter(EnemyAI enemy)
    {
        enemy.agent.speed = enemy.chaseSpeed;
        enemy.RaiseAlert();               // 見つかるたびに目のライトが1段階明るくなる
        enemy.SetLightColor(Color.red);
        enemy.PlayDetectSound();
        enemy.PlayFoundAnimation();

        // 発見アニメが終わるまでその場で立ち止まる
        isFinding = true;
        foundTimer = enemy.foundStopTime;
        enemy.SetAgentStopped(true);
    }

    public void Update(EnemyAI enemy)
    {
        // 攻撃直後の硬直中は追跡を止める
        if (enemy.IsStopped) return;

        if (isFinding)
        {
            enemy.SetAgentStopped(true);
            enemy.FacePlayer();

            foundTimer -= Time.deltaTime;
            if (foundTimer > 0f)
                return;

            // 待ち終了 ➔ Run トリガーで Running へ、走り出す
            isFinding = false;
            enemy.PlayRunAnimation();
            enemy.SetAgentStopped(false);
        }

        if (Relentless || enemy.CanSeePlayer())
        {
            // 距離チェックはせず、常にプレイヤーへ向かって走らせる（衝突はOnCollisionEnterで検知）
            if (enemy.agent.isOnNavMesh)
            {
                enemy.agent.SetDestination(enemy.player.position);
            }
        }
        else
        {
            enemy.ChangeState(new LostState());
        }
    }

    public void Exit(EnemyAI enemy)
    {
        if (isFinding) enemy.SetAgentStopped(false);
    }
}

// 3. 見失う状態（Lost）
public class LostState : IEnemyState
{
    private float timer;

    public void Enter(EnemyAI enemy)
    {
        enemy.agent.speed = enemy.patrolSpeed;
        enemy.SetLightColor(Color.magenta); // 探索色：紫
        enemy.StopChaseAnimation();
        timer = enemy.searchDuration;       // 探索カウントダウン開始
    }

    public void Update(EnemyAI enemy)
    {
        // 探索中に再びプレイヤーを発見したら ➔ 2. 追跡へ戻る
        if (enemy.CanSeePlayer())
        {
            enemy.ChangeState(new ChaseState());
            return;
        }

        // タイマーカウントダウン
        timer -= Time.deltaTime;
        if (timer <= 0)
        {
            // 時間切れで諦めて ➔ 1. 巡回へ戻る
            enemy.ChangeState(new PatrolState());
        }
    }

    public void Exit(EnemyAI enemy) { }
}