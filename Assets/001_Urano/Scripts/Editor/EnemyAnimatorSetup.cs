using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Enemy のアニメーション再生環境を一発で整える。Tools/Enemy/Animatorセットアップ から実行。
///   1. Enemy モデル FBX の Rig を Humanoid にする（Mixamo ボーン → 自動マッピング）
///   2. Running.fbx も Humanoid + ループ + ルートを固定（移動は NavMeshAgent 任せ）
///   3. Animator Controller（Idle / 発見 / Running、遷移なし）を作る。既にあれば触らない
///   4. Enemy.prefab のモデルに Animator を付けて Controller と Avatar をセット
/// 何回実行しても大丈夫。
/// </summary>
public static class EnemyAnimatorSetup
{
    private const string EnemyModelPath = "Assets/004_Torigoe/Enemy0808/TIMIDOROKUMA_Tpse (2).fbx";
    private const string RunningPath = "Assets/_Model/Running.fbx";
    private const string ControllerPath = "Assets/004_Torigoe/Enemy0808/EnemyAnimator.controller";
    private const string EnemyPrefabPath = "Assets/_Prefabs/Enemy.prefab";

    [MenuItem("Tools/Enemy/Animatorセットアップ")]
    private static void Setup()
    {
        // 1. Enemy モデル
        if (!MakeHumanoid(EnemyModelPath, false))
            return;

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(EnemyModelPath).OfType<Avatar>().FirstOrDefault();

        if (avatar == null || !avatar.isHuman || !avatar.isValid)
        {
            Debug.LogError($"[EnemyAnimatorSetup] Humanoid Avatar の作成に失敗しました。{EnemyModelPath} の Rig タブで Configure を確認してください。");
            return;
        }

        // 2. アニメーション
        MakeHumanoid(RunningPath, true);
        AnimationClip running = LoadClip(RunningPath);

        // 3. Controller
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            AnimatorState idle = sm.AddState("Idle", new Vector3(300, 0, 0));
            sm.AddState("発見", new Vector3(300, 100, 0));
            AnimatorState run = sm.AddState("Running", new Vector3(300, 200, 0));
            run.motion = running;

            sm.defaultState = idle;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log($"[EnemyAnimatorSetup] {ControllerPath} を作成しました（Idle / 発見 / Running）。");
        }
        else
        {
            Debug.Log($"[EnemyAnimatorSetup] {ControllerPath} は既にあるので変更しません。");
        }

        // 4. Prefab
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(EnemyPrefabPath);

        try
        {
            GameObject model = prefabRoot.GetComponentsInChildren<Transform>(true)
                .Select(t => t.gameObject)
                .FirstOrDefault(go =>
                    PrefabUtility.IsAnyPrefabInstanceRoot(go) &&
                    AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(go)) == EnemyModelPath);

            if (model == null)
            {
                Debug.LogError($"[EnemyAnimatorSetup] {EnemyPrefabPath} の中に {EnemyModelPath} のモデルが見つかりません。");
                return;
            }

            Animator animator = model.GetComponent<Animator>();
            if (animator == null)
                animator = model.AddComponent<Animator>();

            animator.runtimeAnimatorController = controller;
            animator.avatar = avatar;
            animator.applyRootMotion = false; // 移動は NavMeshAgent が担当

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, EnemyPrefabPath);
            Debug.Log($"[EnemyAnimatorSetup] {EnemyPrefabPath} の「{model.name}」に Animator をセットしました。");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static bool MakeHumanoid(string path, bool isLoopClip)
    {
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;

        if (importer == null)
        {
            Debug.LogError($"[EnemyAnimatorSetup] {path} が見つかりません。");
            return false;
        }

        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;

        if (isLoopClip)
        {
            importer.importAnimation = true;

            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
                clips = importer.defaultClipAnimations;

            foreach (ModelImporterClipAnimation clip in clips)
            {
                clip.loopTime = true;
                // その場で再生させる（ルートの移動・回転・高さをポーズに焼き込む）
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
            }

            importer.clipAnimations = clips;
        }

        importer.SaveAndReimport();
        return true;
    }

    private static AnimationClip LoadClip(string path)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }
}
