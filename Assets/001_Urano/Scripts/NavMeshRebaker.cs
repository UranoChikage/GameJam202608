using Unity.AI.Navigation;
using UnityEngine;

/// <summary>
/// NavMesh をその場で焼き直す。扉（TestDoor）の On Opened に Rebake を登録すると、
/// 扉が消えたあとの形で NavMesh が作り直され、Enemy が扉の先へ入れるようになる。
///
/// ・Surfaces が空ならシーン内の NavMeshSurface を全部焼き直す
/// ・焼き直しは一瞬止まることがある（広いステージほど重い）
/// ・保存済みの NavMesh アセットは書き換えない（再生中だけの変更）
/// </summary>
public class NavMeshRebaker : MonoBehaviour
{
    [Tooltip("焼き直す NavMeshSurface。空ならシーン内の全部")]
    [SerializeField] private NavMeshSurface[] surfaces;

    public void Rebake()
    {
        NavMeshSurface[] targets =
            surfaces != null && surfaces.Length > 0
                ? surfaces
                : FindObjectsByType<NavMeshSurface>(FindObjectsSortMode.None);

        foreach (NavMeshSurface surface in targets)
        {
            if (surface != null && surface.isActiveAndEnabled)
                surface.BuildNavMesh(); // 新しい NavMeshData を作って差し替える
        }
    }
}
