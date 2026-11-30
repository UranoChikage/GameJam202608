using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Scene ビューで床や壁をなぞって小物 Prefab をばらまくブラシ。
/// Tools/Level/小物ブラシ から開く。
///   左クリック/ドラッグ : 置く（カーソル位置に「次に置くもの」がプレビュー表示される）
///   Shift + 左ドラッグ : 消す（このブラシの親の下にある小物だけ）
///   Alt + ドラッグ     : 通常どおりカメラ操作
///   Esc               : ブラシOFF
/// コライダーが無い面でも、見えているメッシュに置ける（メッシュにも当てる ON のとき）。
/// </summary>
public class PropBrushWindow : EditorWindow
{
    private enum SurfaceFilter
    {
        すべて,
        床だけ,
        壁だけ,
        天井だけ,
    }

    private enum AlignMode
    {
        [InspectorName("まっすぐ立てる（ワールド上向き）")]
        WorldUp,
        [InspectorName("面に沿わせる（上 = 面の法線）")]
        SurfaceNormal,
        [InspectorName("面から正面を向ける（前 = 面の法線）")]
        FaceOut,
    }

    [SerializeField] private List<GameObject> prefabs = new List<GameObject>();
    [SerializeField] private Transform parent;

    [SerializeField] private float radius = 1f;
    [SerializeField] private int countPerStamp = 1;
    [SerializeField] private float strokeSpacing = 0.5f;
    [SerializeField] private float minDistance = 0.3f;

    [SerializeField] private SurfaceFilter surfaceFilter = SurfaceFilter.すべて;
    [SerializeField] private AlignMode alignMode = AlignMode.WorldUp;
    [SerializeField] private bool alignBottom = true;
    [SerializeField] private float normalOffset;
    [SerializeField] private float randomRotation = 180f;
    [SerializeField] private Vector2 scaleRange = new Vector2(0.9f, 1.1f);
    [SerializeField] private LayerMask surfaceMask = ~0;
    [SerializeField] private bool hitMeshes = true;
    [SerializeField] private bool showPreview = true;

    private bool brushOn;
    private bool hasHit;
    private RaycastHit currentHit;
    private Vector3 lastStampPosition;
    private int strokeUndoGroup;

    // 次に置くもの（プレビューと同じものが置かれる）
    private int nextPrefabIndex;
    private float nextAngle;
    private float nextScale = 1f;

    private SerializedObject serializedWindow;
    private Vector2 scroll;

    [MenuItem("Tools/Level/小物ブラシ")]
    private static void Open()
    {
        GetWindow<PropBrushWindow>("小物ブラシ");
    }

    private void OnEnable()
    {
        serializedWindow = new SerializedObject(this);
        SceneView.duringSceneGui += OnSceneGUI;
        EditorApplication.hierarchyChanged += MarkMeshTargetsDirty;
        RollNext();
    }

    private void OnDisable()
    {
        SetBrush(false);
        SceneView.duringSceneGui -= OnSceneGUI;
        EditorApplication.hierarchyChanged -= MarkMeshTargetsDirty;
    }

    private void SetBrush(bool on)
    {
        brushOn = on;
        Tools.hidden = on;

        if (on)
        {
            prefabInfoCache.Clear();
            MarkMeshTargetsDirty();
        }

        Repaint();
        SceneView.RepaintAll();
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        GUI.backgroundColor = brushOn ? new Color(0.5f, 1f, 0.5f) : Color.white;
        if (GUILayout.Button(brushOn ? "ブラシ ON（Escで終了）" : "ブラシ OFF", GUILayout.Height(32)))
            SetBrush(!brushOn);
        GUI.backgroundColor = Color.white;

        EditorGUILayout.HelpBox(
            "左クリック/ドラッグ: 置く / Shift+左ドラッグ: 消す / Alt+ドラッグ: カメラ操作",
            MessageType.None);

        serializedWindow.Update();
        EditorGUI.BeginChangeCheck();

        EditorGUILayout.LabelField("置くもの", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("prefabs"), new GUIContent("Prefab（ランダムに選ぶ）"), true);

        if (GUILayout.Button("Projectで選択中のPrefabを追加"))
            AddSelectedPrefabs();

        EditorGUILayout.PropertyField(serializedWindow.FindProperty("parent"),
            new GUIContent("まとめる親", "空なら「Props」を自動で作る。消しゴムはこの親の下だけを消す"));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("ブラシ", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("radius"), new GUIContent("半径"));
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("countPerStamp"),
            new GUIContent("1回で置く数", "1 のときはプレビューどおりの位置・向きに置かれる"));
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("strokeSpacing"), new GUIContent("なぞるときの間隔"));
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("minDistance"), new GUIContent("小物同士の最小距離"));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("置き方", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("surfaceFilter"), new GUIContent("置ける面"));
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("alignMode"), new GUIContent("向き"));
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("alignBottom"),
            new GUIContent("底面を面に合わせる", "ピボットではなく見た目の底を面に接地させる（めり込み・浮き防止）"));
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("normalOffset"), new GUIContent("面からの浮かせ"));
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("randomRotation"),
            new GUIContent("ランダム回転(±度)", "立てる/沿わせる: 上向き軸まわり、正面を向ける: 法線まわり"));
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("scaleRange"), new GUIContent("スケール(最小,最大)"));
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("surfaceMask"), new GUIContent("置けるレイヤー"));
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("hitMeshes"),
            new GUIContent("メッシュにも当てる", "コライダーが無いオブジェクトの面にも置けるようにする"));

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("プレビュー", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(serializedWindow.FindProperty("showPreview"), new GUIContent("ゴースト表示"));

        bool changed = EditorGUI.EndChangeCheck();
        serializedWindow.ApplyModifiedProperties();

        radius = Mathf.Max(0.01f, radius);
        countPerStamp = Mathf.Max(1, countPerStamp);
        strokeSpacing = Mathf.Max(0.01f, strokeSpacing);
        minDistance = Mathf.Max(0f, minDistance);
        if (scaleRange.y < scaleRange.x)
            scaleRange.y = scaleRange.x;

        GameObject next = GetNextPrefab();
        EditorGUILayout.LabelField("次に置くもの", next != null ? next.name : "（なし）");

        if (GUILayout.Button("次に置くものを振り直す"))
            RollNext();

        if (changed)
        {
            prefabInfoCache.Clear();
            RollNext();
        }

        EditorGUILayout.EndScrollView();
    }

    private void AddSelectedPrefabs()
    {
        Undo.RecordObject(this, "Prefab追加");

        foreach (GameObject go in Selection.gameObjects)
        {
            if (PrefabUtility.IsPartOfPrefabAsset(go) && !prefabs.Contains(go))
                prefabs.Add(go);
        }

        serializedWindow.Update();
        RollNext();
    }

    // ---------------- 次に置くもの ----------------

    private void RollNext()
    {
        int valid = prefabs.FindAll(p => p != null).Count;
        nextPrefabIndex = valid > 0 ? Random.Range(0, valid) : 0;
        nextAngle = Random.Range(-randomRotation, randomRotation);
        nextScale = Random.Range(scaleRange.x, scaleRange.y);
        SceneView.RepaintAll();
    }

    private GameObject GetNextPrefab()
    {
        var valid = prefabs.FindAll(p => p != null);

        if (valid.Count == 0)
            return null;

        return valid[Mathf.Clamp(nextPrefabIndex, 0, valid.Count - 1)];
    }

    // ---------------- Scene ビュー ----------------

    private void OnSceneGUI(SceneView sceneView)
    {
        if (!brushOn)
            return;

        Event e = Event.current;

        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
        {
            SetBrush(false);
            e.Use();
            return;
        }

        int controlId = GUIUtility.GetControlID(FocusType.Passive);

        // Alt を押している間はカメラ操作に譲る
        if (e.alt)
            return;

        if (e.type == EventType.Layout)
            HandleUtility.AddDefaultControl(controlId);

        if (e.type == EventType.MouseMove || e.type == EventType.MouseDrag || e.type == EventType.MouseDown)
        {
            Physics.SyncTransforms();
            hasHit = RaycastSurface(HandleUtility.GUIPointToWorldRay(e.mousePosition), out currentHit);
            sceneView.Repaint();
        }

        if (hasHit && e.type == EventType.Repaint)
        {
            DrawBrush(e.shift);

            if (!e.shift && showPreview)
                DrawPreview(sceneView.camera);
        }

        if (e.button != 0)
            return;

        switch (e.type)
        {
            case EventType.MouseDown:
                GUIUtility.hotControl = controlId;
                Undo.IncrementCurrentGroup();
                strokeUndoGroup = Undo.GetCurrentGroup();

                if (hasHit)
                {
                    Apply(e.shift);
                    lastStampPosition = currentHit.point;
                }

                e.Use();
                break;

            case EventType.MouseDrag:
                if (GUIUtility.hotControl != controlId)
                    break;

                if (hasHit && Vector3.Distance(currentHit.point, lastStampPosition) >= strokeSpacing)
                {
                    Apply(e.shift);
                    lastStampPosition = currentHit.point;
                }

                e.Use();
                break;

            case EventType.MouseUp:
                if (GUIUtility.hotControl != controlId)
                    break;

                GUIUtility.hotControl = 0;
                Undo.CollapseUndoOperations(strokeUndoGroup);
                Undo.SetCurrentGroupName("小物ブラシ");
                e.Use();
                break;
        }
    }

    private void DrawBrush(bool erasing)
    {
        bool allowed = erasing || IsAllowedSurface(currentHit.normal);

        Handles.color = erasing
            ? new Color(1f, 0.3f, 0.3f, 1f)
            : allowed ? new Color(0.3f, 1f, 0.4f, 1f) : new Color(0.6f, 0.6f, 0.6f, 1f);

        Handles.DrawWireDisc(currentHit.point, currentHit.normal, radius);
        Handles.DrawLine(currentHit.point, currentHit.point + currentHit.normal * radius * 0.5f);

        Handles.color = new Color(Handles.color.r, Handles.color.g, Handles.color.b, 0.1f);
        Handles.DrawSolidDisc(currentHit.point, currentHit.normal, radius);
    }

    private void DrawPreview(Camera camera)
    {
        GameObject prefab = GetNextPrefab();

        if (prefab == null)
            return;

        PrefabInfo info = GetPrefabInfo(prefab);
        ComputePose(currentHit, info, nextAngle, nextScale, out Vector3 position, out Quaternion rotation);

        Matrix4x4 rootMatrix = Matrix4x4.TRS(position, rotation, Vector3.one * nextScale);

        foreach (PreviewPart part in info.parts)
        {
            Matrix4x4 matrix = rootMatrix * part.local;
            int subMeshCount = part.mesh.subMeshCount;

            for (int s = 0; s < subMeshCount; s++)
            {
                Material material = part.materials.Length > 0
                    ? part.materials[Mathf.Min(s, part.materials.Length - 1)]
                    : null;

                if (material != null)
                    Graphics.DrawMesh(part.mesh, matrix, material, 0, camera, s);
            }
        }

        // 置けるかどうかを枠の色で示す
        Transform root = parent != null ? parent : FindDefaultParent();
        bool ok = IsAllowedSurface(currentHit.normal) && (root == null || !IsTooClose(root, currentHit.point));

        Handles.color = ok ? new Color(0.3f, 1f, 0.4f, 0.8f) : new Color(1f, 0.35f, 0.3f, 0.8f);
        using (new Handles.DrawingScope(Handles.color, rootMatrix))
        {
            Handles.DrawWireCube(info.bounds.center, info.bounds.size);
        }
    }

    private void Apply(bool erasing)
    {
        if (erasing)
            Erase(currentHit.point);
        else
            Stamp(currentHit);
    }

    // ---------------- 置く ----------------

    private void Stamp(RaycastHit center)
    {
        var validPrefabs = prefabs.FindAll(p => p != null);

        if (validPrefabs.Count == 0)
        {
            Debug.LogWarning("[小物ブラシ] Prefab が登録されていません。");
            SetBrush(false);
            return;
        }

        Transform root = GetOrCreateParent();

        if (countPerStamp == 1)
        {
            // プレビューと同じものを同じ姿勢で置く
            if (IsAllowedSurface(center.normal) && !IsTooClose(root, center.point))
            {
                PlaceProp(GetNextPrefab(), root, center, nextAngle, nextScale);
                RollNext();
            }

            return;
        }

        for (int i = 0; i < countPerStamp; i++)
        {
            // 円の中のランダムな点から、面に向かってレイを撃ち直す
            Vector2 disc = Random.insideUnitCircle * radius;
            Vector3 tangent = Vector3.Cross(center.normal, Mathf.Abs(center.normal.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
            Vector3 bitangent = Vector3.Cross(center.normal, tangent);
            Vector3 origin = center.point + tangent * disc.x + bitangent * disc.y + center.normal * radius;

            if (!RaycastSurface(new Ray(origin, -center.normal), out RaycastHit hit, radius * 2f))
                continue;

            if (!IsAllowedSurface(hit.normal))
                continue;

            if (IsTooClose(root, hit.point))
                continue;

            GameObject prefab = validPrefabs[Random.Range(0, validPrefabs.Count)];
            PlaceProp(prefab, root, hit,
                Random.Range(-randomRotation, randomRotation),
                Random.Range(scaleRange.x, scaleRange.y));
        }

        RollNext();
    }

    private void PlaceProp(GameObject prefab, Transform root, RaycastHit hit, float angle, float scale)
    {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.gameObject.scene);
        Undo.RegisterCreatedObjectUndo(instance, "小物ブラシ");

        ComputePose(hit, GetPrefabInfo(prefab), angle, scale, out Vector3 position, out Quaternion rotation);

        instance.transform.SetParent(root, false);
        instance.transform.SetPositionAndRotation(position, rotation);
        instance.transform.localScale = prefab.transform.localScale * scale;
    }

    /// <summary>面に置いたときの位置と向き。底面合わせが ON なら見た目の底が面に接するようにずらす</summary>
    private void ComputePose(RaycastHit hit, PrefabInfo info, float angle, float scale,
        out Vector3 position, out Quaternion rotation)
    {
        Vector3 localUp;

        switch (alignMode)
        {
            case AlignMode.SurfaceNormal:
                rotation =
                    Quaternion.AngleAxis(angle, hit.normal) *
                    Quaternion.FromToRotation(Vector3.up, hit.normal);
                localUp = Vector3.up;
                break;

            case AlignMode.FaceOut:
                Vector3 up = Mathf.Abs(hit.normal.y) > 0.99f ? Vector3.forward : Vector3.up;
                rotation =
                    Quaternion.AngleAxis(angle, hit.normal) *
                    Quaternion.LookRotation(hit.normal, up);
                localUp = Vector3.forward;
                break;

            default:
                rotation = Quaternion.Euler(0f, angle, 0f);
                localUp = Vector3.up;
                break;
        }

        position = hit.point + hit.normal * normalOffset;

        if (alignBottom && info.hasBounds)
        {
            float bottom = Vector3.Dot(info.bounds.min, localUp) * scale;
            position -= rotation * localUp * bottom;
        }
    }

    private bool IsTooClose(Transform root, Vector3 point)
    {
        if (minDistance <= 0f || root == null)
            return false;

        float sqr = minDistance * minDistance;

        foreach (Transform child in root)
        {
            if ((child.position - point).sqrMagnitude < sqr)
                return true;
        }

        return false;
    }

    // ---------------- 消す ----------------

    private void Erase(Vector3 point)
    {
        Transform root = parent != null ? parent : FindDefaultParent();

        if (root == null)
            return;

        float sqr = radius * radius;
        var targets = new List<GameObject>();

        foreach (Transform child in root)
        {
            if ((child.position - point).sqrMagnitude <= sqr)
                targets.Add(child.gameObject);
        }

        foreach (GameObject target in targets)
            Undo.DestroyObjectImmediate(target);
    }

    // ---------------- Prefab の形（プレビュー・底面合わせ用） ----------------

    private class PreviewPart
    {
        public Mesh mesh;
        public Matrix4x4 local;
        public Material[] materials;
    }

    private class PrefabInfo
    {
        public readonly List<PreviewPart> parts = new List<PreviewPart>();
        public Bounds bounds = new Bounds(Vector3.zero, Vector3.one);
        public bool hasBounds;
    }

    private readonly Dictionary<GameObject, PrefabInfo> prefabInfoCache = new Dictionary<GameObject, PrefabInfo>();

    private PrefabInfo GetPrefabInfo(GameObject prefab)
    {
        if (prefabInfoCache.TryGetValue(prefab, out PrefabInfo cached))
            return cached;

        var info = new PrefabInfo();
        Transform rootTransform = prefab.transform;

        // ルートの位置・回転だけ打ち消した空間（スケールは含める = 置いたときの見た目そのまま）
        Matrix4x4 rootInverse = Matrix4x4.TRS(rootTransform.position, rootTransform.rotation, Vector3.one).inverse;

        foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy)
                continue;

            Mesh mesh = null;

            if (renderer is MeshRenderer)
            {
                MeshFilter filter = renderer.GetComponent<MeshFilter>();
                mesh = filter != null ? filter.sharedMesh : null;
            }
            else if (renderer is SkinnedMeshRenderer skinned)
            {
                mesh = skinned.sharedMesh;
            }

            if (mesh == null)
                continue;

            Matrix4x4 local = rootInverse * renderer.transform.localToWorldMatrix;

            info.parts.Add(new PreviewPart
            {
                mesh = mesh,
                local = local,
                materials = renderer.sharedMaterials,
            });

            Bounds b = mesh.bounds;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = local.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3(
                    (i & 1) == 0 ? -1 : 1,
                    (i & 2) == 0 ? -1 : 1,
                    (i & 4) == 0 ? -1 : 1)));

                if (!info.hasBounds)
                {
                    info.bounds = new Bounds(corner, Vector3.zero);
                    info.hasBounds = true;
                }
                else
                {
                    info.bounds.Encapsulate(corner);
                }
            }
        }

        prefabInfoCache[prefab] = info;
        return info;
    }

    // ---------------- レイキャスト ----------------

    private static readonly MethodInfo IntersectRayMeshMethod = typeof(HandleUtility).GetMethod(
        "IntersectRayMesh", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, null,
        new[] { typeof(Ray), typeof(Mesh), typeof(Matrix4x4), typeof(RaycastHit).MakeByRefType() }, null);

    private readonly List<MeshFilter> meshTargets = new List<MeshFilter>();
    private bool meshTargetsDirty = true;

    private void MarkMeshTargetsDirty()
    {
        meshTargetsDirty = true;
    }

    private void RefreshMeshTargets()
    {
        if (!meshTargetsDirty)
            return;

        meshTargets.Clear();
        meshTargets.AddRange(FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
        meshTargetsDirty = false;
    }

    private bool RaycastSurface(Ray ray, out RaycastHit result, float maxDistance = 1000f)
    {
        Transform root = parent != null ? parent : FindDefaultParent();

        result = default;
        bool found = false;
        float best = maxDistance;

        // 1. コライダー
        RaycastHit[] hits = Physics.RaycastAll(ray, maxDistance, surfaceMask, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            // 自分で置いた小物の上には置かない（積み重なり防止）
            if (root != null && hit.transform.IsChildOf(root))
                continue;

            result = hit;
            best = hit.distance;
            found = true;
            break;
        }

        // 2. コライダーの無い見た目のメッシュ（より手前に当たればそちらを使う）
        if (hitMeshes && IntersectRayMeshMethod != null)
        {
            RefreshMeshTargets();
            var args = new object[4];

            foreach (MeshFilter filter in meshTargets)
            {
                if (filter == null || filter.sharedMesh == null)
                    continue;

                GameObject go = filter.gameObject;

                if (!go.activeInHierarchy || (surfaceMask.value & (1 << go.layer)) == 0)
                    continue;

                if (root != null && filter.transform.IsChildOf(root))
                    continue;

                Renderer renderer = filter.GetComponent<Renderer>();

                if (renderer == null || !renderer.enabled)
                    continue;

                if (!renderer.bounds.IntersectRay(ray, out float boundsDistance) || boundsDistance > best)
                    continue;

                args[0] = ray;
                args[1] = filter.sharedMesh;
                args[2] = filter.transform.localToWorldMatrix;
                args[3] = null;

                if (!(bool)IntersectRayMeshMethod.Invoke(null, args))
                    continue;

                var meshHit = (RaycastHit)args[3];

                if (meshHit.distance < best)
                {
                    // 裏面に当たったときは法線をこちら向きにする
                    if (Vector3.Dot(meshHit.normal, ray.direction) > 0f)
                        meshHit.normal = -meshHit.normal;

                    result = meshHit;
                    best = meshHit.distance;
                    found = true;
                }
            }
        }

        return found;
    }

    private bool IsAllowedSurface(Vector3 normal)
    {
        switch (surfaceFilter)
        {
            case SurfaceFilter.床だけ: return normal.y > 0.7f;
            case SurfaceFilter.壁だけ: return Mathf.Abs(normal.y) < 0.3f;
            case SurfaceFilter.天井だけ: return normal.y < -0.7f;
            default: return true;
        }
    }

    private const string DefaultParentName = "Props";

    private static Transform FindDefaultParent()
    {
        GameObject found = GameObject.Find(DefaultParentName);
        return found != null ? found.transform : null;
    }

    private Transform GetOrCreateParent()
    {
        if (parent != null)
            return parent;

        Transform found = FindDefaultParent();

        if (found != null)
            return found;

        var go = new GameObject(DefaultParentName);
        Undo.RegisterCreatedObjectUndo(go, "小物ブラシ");
        return go.transform;
    }
}
