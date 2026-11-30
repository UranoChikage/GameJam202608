using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Enemy.prefab をすっきりした構造に組み直す。Tools/Enemy/Prefab組み直し から1回実行。
///
///   Enemy   スケール1・回転0。NavMeshAgent(BaseOffset 0) / EnemyAI / Rigidbody(Kinematic) / CapsuleCollider(Trigger)
///   └ Model  TIMIDOROKUMA を新しく置き直す（均一スケール・回転なし・足裏が Y=0・中の子はいじらない）
///
/// 今の見た目の高さ・当たり判定の大きさ・NavMeshAgent のサイズは、組み直す前の実寸から引き継ぐ。
/// 古いモデル(kuma_ob)・非表示 Cube・ルートの MeshFilter は削除する。
/// </summary>
public static class EnemyPrefabRebuild
{
    private const string EnemyPrefabPath = "Assets/_Prefabs/Enemy.prefab";
    private const string EnemyModelPath = "Assets/004_Torigoe/Enemy0808/TIMIDOROKUMA_Tpse (2).fbx";

    [MenuItem("Tools/Enemy/Prefab組み直し")]
    private static void Rebuild()
    {
        if (!EditorUtility.DisplayDialog("Enemy.prefab 組み直し",
                "Enemy.prefab の構造を作り直します（元に戻すには事前のバックアップが必要です）。続けますか？",
                "組み直す", "やめる"))
            return;

        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyModelPath);
        if (modelAsset == null)
        {
            Debug.LogError($"[EnemyPrefabRebuild] {EnemyModelPath} が見つかりません。");
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(EnemyPrefabPath);

        try
        {
            Transform rootT = root.transform;

            GameObject oldModel = FindInstanceOf(root, EnemyModelPath);
            if (oldModel == null)
            {
                Debug.LogError("[EnemyPrefabRebuild] 今のモデル (TIMIDOROKUMA) が見つかりません。中止します。");
                return;
            }

            // ---- 1. 組み直す前の実寸を測る（ルートからの相対・ワールド単位） ----
            Vector3 origin = rootT.position;
            Bounds visual = MeasureRenderers(oldModel, origin);
            float groundY = visual.min.y; // 今の足裏の高さ = 新しい地面

            Collider oldTrigger = root.GetComponentsInChildren<Collider>(true)
                .FirstOrDefault(c => c.isTrigger && c.transform != rootT);
            Bounds hit = oldTrigger != null ? Shift(oldTrigger.bounds, -origin) : visual;
            if (hit.size.sqrMagnitude < 0.0001f) hit = visual; // bounds が取れなかったら見た目で代用

            Vector3 lossy = Abs(rootT.lossyScale);
            NavMeshAgent agent = root.GetComponent<NavMeshAgent>();
            float agentRadius = agent.radius * Mathf.Max(lossy.x, lossy.z);
            float agentHeight = agent.height * lossy.y;

            Animator oldAnimator = oldModel.GetComponent<Animator>();
            RuntimeAnimatorController controller = oldAnimator != null ? oldAnimator.runtimeAnimatorController : null;
            Material[][] oldMaterials = oldModel.GetComponentsInChildren<Renderer>(true)
                .Select(r => r.sharedMaterials).ToArray();

            // ---- 2. 余計なものを消す ----
            foreach (Transform child in rootT.Cast<Transform>().ToArray())
                Object.DestroyImmediate(child.gameObject);

            MeshFilter rootFilter = root.GetComponent<MeshFilter>();
            if (rootFilter != null) Object.DestroyImmediate(rootFilter);

            // ---- 3. ルートを素直な形に ----
            rootT.localRotation = Quaternion.identity;
            rootT.localScale = Vector3.one;

            agent.baseOffset = 0f;
            agent.radius = agentRadius;
            agent.height = agentHeight;

            Rigidbody body = root.GetComponent<Rigidbody>();
            if (body != null)
            {
                body.isKinematic = true; // 移動は NavMeshAgent 任せ。トリガー検知用に残す
                body.useGravity = false;
            }

            var capsule = root.GetComponent<CapsuleCollider>();
            if (capsule == null) capsule = root.AddComponent<CapsuleCollider>();
            capsule.isTrigger = true;
            capsule.direction = 1;
            capsule.center = new Vector3(hit.center.x, hit.center.y - groundY, hit.center.z);
            capsule.radius = Mathf.Max(hit.extents.x, hit.extents.z);
            capsule.height = Mathf.Max(hit.size.y, capsule.radius * 2f);

            // ---- 4. モデルを置き直す ----
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, rootT);
            model.name = "Model";
            Transform modelT = model.transform;
            modelT.localPosition = Vector3.zero;
            modelT.localRotation = Quaternion.identity;
            modelT.localScale = Vector3.one;

            // 前向きが -Z のモデルなら 180° 回す（つま先が足首より前にある方を正面とする）
            Animator animator = model.GetComponent<Animator>();
            if (animator == null) animator = model.AddComponent<Animator>();
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(EnemyModelPath).OfType<Avatar>().FirstOrDefault();
            animator.avatar = avatar;

            if (avatar != null && avatar.isHuman)
            {
                Transform foot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
                Transform toe = animator.GetBoneTransform(HumanBodyBones.LeftToes);
                if (foot != null && toe != null && (toe.position - foot.position).z < 0f)
                    modelT.localRotation = Quaternion.Euler(0f, 180f, 0f);
            }

            // 高さを今の見た目に合わせて、足裏を Y=0 へ
            Bounds fresh = MeasureRenderers(model, rootT.position);
            float scale = fresh.size.y > 0.0001f ? visual.size.y / fresh.size.y : 1f;
            modelT.localScale = Vector3.one * scale;

            fresh = MeasureRenderers(model, rootT.position);
            // 横方向はモデル原点（Mixamo なら腰の真下）をエージェント中心に合わせる
            modelT.localPosition = new Vector3(0f, -fresh.min.y, 0f);

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            // マテリアルの上書きを引き継ぐ
            Renderer[] newRenderers = model.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < newRenderers.Length && i < oldMaterials.Length; i++)
                newRenderers[i].sharedMaterials = oldMaterials[i];

            PrefabUtility.SaveAsPrefabAsset(root, EnemyPrefabPath);

            Debug.Log(
                "[EnemyPrefabRebuild] 組み直し完了。" +
                $" モデル高さ {visual.size.y:0.00}m / モデルスケール {scale:0.###}" +
                $" / 当たり判定 半径 {capsule.radius:0.00} 高さ {capsule.height:0.00}" +
                $" / Agent 半径 {agent.radius:0.00} 高さ {agent.height:0.00}");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static GameObject FindInstanceOf(GameObject root, string assetPath)
    {
        return root.GetComponentsInChildren<Transform>(true)
            .Select(t => t.gameObject)
            .FirstOrDefault(go =>
                PrefabUtility.IsAnyPrefabInstanceRoot(go) &&
                AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(go)) == assetPath);
    }

    /// <summary>見た目の頂点から実寸を測る（origin を原点にしたワールド単位）</summary>
    private static Bounds MeasureRenderers(GameObject go, Vector3 origin)
    {
        bool found = false;
        Bounds result = new Bounds();

        void Add(Vector3 p)
        {
            p -= origin;
            if (!found) { result = new Bounds(p, Vector3.zero); found = true; }
            else result.Encapsulate(p);
        }

        foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null) continue;

            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            Matrix4x4 m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            foreach (Vector3 v in baked.vertices) Add(m.MultiplyPoint3x4(v));
            Object.DestroyImmediate(baked);
        }

        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null || mf.GetComponent<MeshRenderer>() == null) continue;

            Matrix4x4 m = mf.transform.localToWorldMatrix;
            foreach (Vector3 v in mf.sharedMesh.vertices) Add(m.MultiplyPoint3x4(v));
        }

        return found ? result : new Bounds(Vector3.zero, Vector3.one);
    }

    private static Bounds Shift(Bounds b, Vector3 offset) => new Bounds(b.center + offset, b.size);

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
}
