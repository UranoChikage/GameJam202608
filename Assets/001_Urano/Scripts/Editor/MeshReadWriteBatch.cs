using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// シーンで使っているモデル（FBX など）の Read/Write をまとめて ON にする。
/// 再生中の NavMesh 焼き直し（NavMeshRebaker）は Read/Write が OFF のメッシュを読めずエラーになるため。
///
///   Tools/Level/Read-Write を一括ON（Build Settings のシーン）
///   Tools/Level/Read-Write を一括ON（今開いているシーン）
///
/// ※ Read/Write を ON にしたメッシュは、ゲーム中のメモリを少し多く使う。
/// </summary>
public static class MeshReadWriteBatch
{
    [MenuItem("Tools/Level/Read-Write を一括ON（Build Settings のシーン）")]
    private static void ForBuildScenes()
    {
        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled && !string.IsNullOrEmpty(s.path))
            .Select(s => s.path)
            .ToArray();

        if (scenes.Length == 0)
        {
            EditorUtility.DisplayDialog("Read/Write", "Build Settings にシーンがありません。「今開いているシーン」の方を使ってください。", "OK");
            return;
        }

        Run(scenes);
    }

    [MenuItem("Tools/Level/Read-Write を一括ON（今開いているシーン）")]
    private static void ForOpenScenes()
    {
        var scenes = new List<string>();
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
        {
            string path = EditorSceneManager.GetSceneAt(i).path;
            if (!string.IsNullOrEmpty(path)) scenes.Add(path);
        }

        if (scenes.Count == 0)
        {
            EditorUtility.DisplayDialog("Read/Write", "保存済みのシーンを開いてから実行してください。", "OK");
            return;
        }

        Run(scenes.ToArray());
    }

    private static void Run(string[] scenePaths)
    {
        // シーンが（Prefab 経由も含めて）使っているアセットのうち、Read/Write が OFF のモデル
        List<ModelImporter> targets = AssetDatabase.GetDependencies(scenePaths, true)
            .Where(p => p.StartsWith("Assets/"))
            .Select(p => AssetImporter.GetAtPath(p) as ModelImporter)
            .Where(imp => imp != null && !imp.isReadable)
            .Distinct()
            .ToList();

        // .asset などで保存されたメッシュは Importer では直せないので数だけ数える
        int otherUnreadable = AssetDatabase.GetDependencies(scenePaths, true)
            .Where(p => p.StartsWith("Assets/") && p.EndsWith(".asset"))
            .SelectMany(p => AssetDatabase.LoadAllAssetsAtPath(p).OfType<Mesh>())
            .Count(m => !m.isReadable);

        if (targets.Count == 0)
        {
            EditorUtility.DisplayDialog("Read/Write",
                "Read/Write が OFF のモデルはありませんでした。" +
                (otherUnreadable > 0 ? $"\n（.asset のメッシュで OFF のものが {otherUnreadable} 個あります。それは個別に確認してください）" : ""),
                "OK");
            return;
        }

        string list = string.Join("\n", targets.Take(15).Select(t => "・" + t.assetPath));
        if (targets.Count > 15) list += $"\n…ほか {targets.Count - 15} 個";

        if (!EditorUtility.DisplayDialog("Read/Write を一括ON",
                $"{scenePaths.Length} シーンで使っているモデル {targets.Count} 個の Read/Write を ON にして再インポートします。\n\n{list}",
                "ON にする", "やめる"))
            return;

        try
        {
            AssetDatabase.StartAssetEditing();

            for (int i = 0; i < targets.Count; i++)
            {
                ModelImporter imp = targets[i];
                EditorUtility.DisplayProgressBar("Read/Write を ON", imp.assetPath, (float)i / targets.Count);
                imp.isReadable = true;
                imp.SaveAndReimport();
            }
        }
        finally
        {
            AssetDatabase.StopAssetEditing();
            EditorUtility.ClearProgressBar();
        }

        Debug.Log($"[Read/Write] {targets.Count} 個のモデルを ON にしました。\n" + string.Join("\n", targets.Select(t => t.assetPath)) +
                  (otherUnreadable > 0 ? $"\n※ .asset のメッシュで OFF のものが {otherUnreadable} 個あります（Importer では変更できません）" : ""));
    }
}
