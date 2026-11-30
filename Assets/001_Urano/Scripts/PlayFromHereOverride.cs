using UnityEngine;

/// <summary>
/// Editor の「ここからプレイ」で指定された開始位置を受け渡すための仲介役。
/// ビルドでは常に「指定なし」を返す。
/// </summary>
public static class PlayFromHereOverride
{
#if UNITY_EDITOR
    private const string ScenePathKey = "PlayFromHere.ScenePath";
    private const string PositionKey = "PlayFromHere.Position";
    private const string YawKey = "PlayFromHere.Yaw";

    public static void Set(string scenePath, Vector3 position, float yaw)
    {
        UnityEditor.SessionState.SetString(ScenePathKey, scenePath);
        UnityEditor.SessionState.SetVector3(PositionKey, position);
        UnityEditor.SessionState.SetFloat(YawKey, yaw);
    }

    public static void Clear()
    {
        UnityEditor.SessionState.EraseString(ScenePathKey);
        UnityEditor.SessionState.EraseVector3(PositionKey);
        UnityEditor.SessionState.EraseFloat(YawKey);
    }
#endif

    /// <summary>指定シーンに開始位置の上書きがあれば取得する（Play中ずっと有効。リトライしても同じ場所から）</summary>
    public static bool TryGet(string scenePath, out Vector3 position, out float yaw)
    {
#if UNITY_EDITOR
        string stored = UnityEditor.SessionState.GetString(ScenePathKey, "");

        if (!string.IsNullOrEmpty(stored) && stored == scenePath)
        {
            position = UnityEditor.SessionState.GetVector3(PositionKey, Vector3.zero);
            yaw = UnityEditor.SessionState.GetFloat(YawKey, 0f);
            return true;
        }
#endif
        position = Vector3.zero;
        yaw = 0f;
        return false;
    }
}
