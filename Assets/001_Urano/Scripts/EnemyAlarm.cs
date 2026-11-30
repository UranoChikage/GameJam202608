using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 警報：Trigger() を呼ぶと、対象の Enemy が一斉にプレイヤーへ向かう（見失っても諦めない）。
///
/// 使い方：
///   1. 空の GameObject に付ける。
///   2. 対象を決める：
///        - Enemies に直接入れる、または
///        - BoxCollider を付けて部屋を囲む → 発動した瞬間にその範囲にいる Enemy 全員
///          ※ BoxCollider は左上のチェックを外して無効にしておく（範囲として使うだけ。
///            有効だと調べる・拾うのレイを遮ってしまう）
///   3. 扉（TestDoor）の On Opened に、この GameObject の EnemyAlarm.Trigger を登録する。
/// </summary>
public class EnemyAlarm : MonoBehaviour
{
    [Tooltip("一斉に向かわせる Enemy。空なら、この GameObject の BoxCollider の範囲にいる Enemy 全員")]
    [SerializeField] private List<EnemyAI> enemies = new List<EnemyAI>();

    [Tooltip("1回だけ発動する")]
    [SerializeField] private bool once = true;

    private bool triggered;

    public void Trigger()
    {
        if (once && triggered) return;
        triggered = true;

        foreach (EnemyAI enemy in CollectTargets())
        {
            if (enemy != null && enemy.isActiveAndEnabled)
                enemy.AlertToPlayer();
        }
    }

    private IEnumerable<EnemyAI> CollectTargets()
    {
        if (enemies.Count > 0)
            return enemies;

        var result = new List<EnemyAI>();
        var area = GetComponent<BoxCollider>();

        if (area == null)
        {
            Debug.LogWarning("[EnemyAlarm] Enemies が空で BoxCollider も無いため、誰も動きません。", this);
            return result;
        }

        foreach (EnemyAI enemy in FindObjectsByType<EnemyAI>(FindObjectsSortMode.None))
        {
            if (IsInside(area, enemy.transform.position))
                result.Add(enemy);
        }

        return result;
    }

    private static bool IsInside(BoxCollider box, Vector3 worldPoint)
    {
        Vector3 local = box.transform.InverseTransformPoint(worldPoint) - box.center;
        Vector3 half = box.size * 0.5f;
        return Mathf.Abs(local.x) <= half.x && Mathf.Abs(local.y) <= half.y && Mathf.Abs(local.z) <= half.z;
    }

    private void OnDrawGizmosSelected()
    {
        var area = GetComponent<BoxCollider>();
        if (area == null) return;

        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.25f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawCube(area.center, area.size);
    }
}
