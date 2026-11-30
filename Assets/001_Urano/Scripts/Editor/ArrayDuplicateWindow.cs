using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 選択中のオブジェクトを、一定の間隔・回転でまとめて複製する。
/// 飛び石・階段・螺旋階段・柵の列などを一発で作る用。
/// Tools/Level/並べて複製 から開く。Scene ビューに配置予定位置がプレビューされ、
/// 1個目のハンドルをドラッグすると間隔を直接調整できる。
/// </summary>
public class ArrayDuplicateWindow : EditorWindow
{
    private int count = 5;
    private Vector3 step = new Vector3(2f, 0f, 0f);
    private bool localSpace = true;
    private float gap = 0.5f;
    private float rotateYPerStep;
    private Vector3 randomPosition;
    private float randomRotateY;
    private int seed = 1;

    private Vector2 scroll;

    [MenuItem("Tools/Level/並べて複製")]
    private static void Open()
    {
        GetWindow<ArrayDuplicateWindow>("並べて複製");
    }

    private void OnEnable()
    {
        SceneView.duringSceneGui += OnSceneGUI;
        Selection.selectionChanged += OnSelectionChanged;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        Selection.selectionChanged -= OnSelectionChanged;
        SceneView.RepaintAll();
    }

    private void OnSelectionChanged()
    {
        Repaint();
        SceneView.RepaintAll();
    }

    private void OnGUI()
    {
        Transform source = Selection.activeTransform;

        if (source == null)
        {
            EditorGUILayout.HelpBox("複製元にするオブジェクトをヒエラルキーで選択してください。", MessageType.Info);
            return;
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.LabelField("複製元", source.name, EditorStyles.boldLabel);

        EditorGUI.BeginChangeCheck();

        count = EditorGUILayout.IntSlider("個数", count, 1, 100);
        step = EditorGUILayout.Vector3Field("1個ごとのずらし", step);
        localSpace = EditorGUILayout.Toggle(
            new GUIContent("オブジェクトの向き基準", "ON: 複製元の向き（と累積回転）に沿ってずらす / OFF: ワールド座標でずらす"),
            localSpace);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("サイズから間隔を決める", EditorStyles.boldLabel);
        gap = EditorGUILayout.FloatField("隙間", gap);

        using (new EditorGUILayout.HorizontalScope())
        {
            Bounds bounds = GetBounds(source, out _);

            if (GUILayout.Button("X方向に並べる"))
                step = new Vector3(bounds.size.x + gap, 0f, 0f);
            if (GUILayout.Button("Z方向に並べる"))
                step = new Vector3(0f, 0f, bounds.size.z + gap);
            if (GUILayout.Button("階段(Z+Y)"))
                step = new Vector3(0f, bounds.size.y, bounds.size.z + gap);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("回転・ばらつき", EditorStyles.boldLabel);
        rotateYPerStep = EditorGUILayout.FloatField(
            new GUIContent("1個ごとのY回転", "螺旋階段やカーブした道に"), rotateYPerStep);
        randomPosition = EditorGUILayout.Vector3Field("位置のばらつき(±)", randomPosition);
        randomRotateY = EditorGUILayout.FloatField("Y回転のばらつき(±度)", randomRotateY);

        using (new EditorGUILayout.HorizontalScope())
        {
            seed = EditorGUILayout.IntField("乱数シード", seed);
            if (GUILayout.Button("振り直す", GUILayout.Width(70)))
                seed = Random.Range(1, 100000);
        }

        if (EditorGUI.EndChangeCheck())
            SceneView.RepaintAll();

        EditorGUILayout.Space();

        if (GUILayout.Button("複製する", GUILayout.Height(30)))
            Duplicate(source);

        EditorGUILayout.EndScrollView();
    }

    private List<Pose> CalculatePoses(Transform source)
    {
        var poses = new List<Pose>(count);
        var random = new System.Random(seed);

        Vector3 position = source.position;
        Quaternion rotation = source.rotation;

        for (int i = 0; i < count; i++)
        {
            Vector3 offset = localSpace ? rotation * step : step;
            position += offset;
            rotation = Quaternion.Euler(0f, rotateYPerStep, 0f) * rotation;

            Vector3 jitter = new Vector3(
                RandomRange(random, randomPosition.x),
                RandomRange(random, randomPosition.y),
                RandomRange(random, randomPosition.z));

            Quaternion jitterRotation =
                Quaternion.Euler(0f, RandomRange(random, randomRotateY), 0f);

            poses.Add(new Pose(position + jitter, jitterRotation * rotation));
        }

        return poses;
    }

    private static float RandomRange(System.Random random, float range)
    {
        return ((float)random.NextDouble() * 2f - 1f) * range;
    }

    /// <summary>複製元の向きに揃えた空間での見た目の大きさ（ワールド単位）</summary>
    private static Bounds GetBounds(Transform source, out bool found)
    {
        Quaternion inverse = Quaternion.Inverse(source.rotation);
        Bounds result = new Bounds();
        found = false;

        foreach (Renderer renderer in source.GetComponentsInChildren<Renderer>())
        {
            Bounds b = renderer.bounds;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3(
                    (i & 1) == 0 ? -1 : 1,
                    (i & 2) == 0 ? -1 : 1,
                    (i & 4) == 0 ? -1 : 1));

                Vector3 local = inverse * (corner - source.position);

                if (!found)
                {
                    result = new Bounds(local, Vector3.zero);
                    found = true;
                }
                else
                {
                    result.Encapsulate(local);
                }
            }
        }

        if (!found)
            result = new Bounds(Vector3.zero, Vector3.one);

        return result;
    }

    private void OnSceneGUI(SceneView sceneView)
    {
        Transform source = Selection.activeTransform;

        if (source == null)
            return;

        Bounds bounds = GetBounds(source, out _);
        List<Pose> poses = CalculatePoses(source);

        Handles.color = new Color(0.3f, 0.9f, 1f, 0.9f);

        foreach (Pose pose in poses)
        {
            using (new Handles.DrawingScope(Matrix4x4.TRS(pose.position, pose.rotation, Vector3.one)))
            {
                Handles.DrawWireCube(bounds.center, bounds.size);
            }
        }

        // 1個目の位置をドラッグして間隔を調整する（ばらつきは除いた位置で扱う）
        if (count > 0)
        {
            Vector3 firstOffset = localSpace ? source.rotation * step : step;
            Vector3 firstPosition = source.position + firstOffset;

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.PositionHandle(firstPosition, source.rotation);

            if (EditorGUI.EndChangeCheck())
            {
                Vector3 delta = moved - source.position;
                step = localSpace ? Quaternion.Inverse(source.rotation) * delta : delta;
                Repaint();
            }
        }
    }

    private void Duplicate(Transform source)
    {
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();

        var created = new List<Object> { source.gameObject };

        foreach (Pose pose in CalculatePoses(source))
        {
            GameObject copy = CreateCopy(source.gameObject);

            Undo.RegisterCreatedObjectUndo(copy, "並べて複製");

            copy.transform.SetParent(source.parent, false);
            copy.transform.SetPositionAndRotation(pose.position, pose.rotation);
            copy.transform.localScale = source.localScale;
            copy.name = GameObjectUtility.GetUniqueNameForSibling(source.parent, source.name);

            created.Add(copy);
        }

        Undo.CollapseUndoOperations(group);
        Undo.SetCurrentGroupName("並べて複製");

        Selection.objects = created.ToArray();
    }

    /// <summary>Prefab のインスタンスなら Prefab のつながりを保ったまま複製する</summary>
    private static GameObject CreateCopy(GameObject source)
    {
        if (PrefabUtility.GetOutermostPrefabInstanceRoot(source) == source)
        {
            GameObject asset = PrefabUtility.GetCorrespondingObjectFromSource(source);

            if (asset != null)
            {
                var copy = (GameObject)PrefabUtility.InstantiatePrefab(asset, source.scene);
                PrefabUtility.SetPropertyModifications(copy, PrefabUtility.GetPropertyModifications(source));
                return copy;
            }
        }

        GameObject clone = Instantiate(source);
        SceneManagementMove(clone, source);
        return clone;
    }

    private static void SceneManagementMove(GameObject clone, GameObject source)
    {
        if (clone.scene != source.scene)
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(clone, source.scene);
    }
}
