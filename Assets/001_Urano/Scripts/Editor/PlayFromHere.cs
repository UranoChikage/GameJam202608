using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.ShortcutManagement;
using UnityEngine;

/// <summary>
/// Scene ビューでマウスを置いた場所からプレイを始める。
///   Shift + P              : マウス位置の地面から開始
///   Tools/Level/ここからプレイ : Scene カメラ正面の地面から開始
/// 普通に Play（Ctrl+P）したときはいつもどおり StartPoint から始まる。
/// </summary>
[InitializeOnLoad]
public static class PlayFromHere
{
    // 地面からどれだけ浮かせて置くか（埋まり防止）
    private const float SpawnHeight = 1f;

    private static bool hasMouseHit;
    private static Vector3 mouseHitPoint;

    static PlayFromHere()
    {
        SceneView.duringSceneGui += OnSceneGUI;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode)
                PlayFromHereOverride.Clear();
        };
    }

    private static void OnSceneGUI(SceneView sceneView)
    {
        Event e = Event.current;

        if (e.type != EventType.MouseMove && e.type != EventType.MouseDrag)
            return;

        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        hasMouseHit = RaycastGround(ray, out mouseHitPoint);
    }

    [Shortcut("Level Tools/Play From Mouse Position", typeof(SceneView), KeyCode.P, ShortcutModifiers.Shift)]
    private static void PlayFromMouse()
    {
        if (!hasMouseHit)
        {
            Debug.LogWarning("[PlayFromHere] マウスの下にコライダーがありません。地面にマウスを置いてから押してください。");
            return;
        }

        StartPlay(mouseHitPoint);
    }

    [MenuItem("Tools/Level/ここからプレイ（Sceneカメラ正面）")]
    private static void PlayFromCamera()
    {
        SceneView sceneView = SceneView.lastActiveSceneView;

        if (sceneView == null)
            return;

        Transform cam = sceneView.camera.transform;

        if (!RaycastGround(new Ray(cam.position, cam.forward), out Vector3 point))
        {
            // 正面に何も無ければ真下を探す
            if (!RaycastGround(new Ray(cam.position, Vector3.down), out point))
            {
                Debug.LogWarning("[PlayFromHere] カメラの正面・真下に地面が見つかりません。");
                return;
            }
        }

        StartPlay(point);
    }

    private static bool RaycastGround(Ray ray, out Vector3 point)
    {
        Physics.SyncTransforms();

        if (Physics.Raycast(ray, out RaycastHit hit, 1000f, ~0, QueryTriggerInteraction.Ignore))
        {
            point = hit.point;
            return true;
        }

        point = Vector3.zero;
        return false;
    }

    private static void StartPlay(Vector3 groundPoint)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        SceneView sceneView = SceneView.lastActiveSceneView;
        float yaw = sceneView != null ? sceneView.rotation.eulerAngles.y : 0f;

        string scenePath = EditorSceneManager.GetActiveScene().path;

        PlayFromHereOverride.Set(scenePath, groundPoint + Vector3.up * SpawnHeight, yaw);
        EditorApplication.EnterPlaymode();
    }
}
