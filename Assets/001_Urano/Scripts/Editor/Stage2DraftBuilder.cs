using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Stage2 設計案を Stage2_Draft.unity に組む。Tools/Stage2/設計案を組む（Stage2_Draft）から実行。
/// 元の Stage2.unity は変更しない。消すものは削除せず非アクティブにする。
/// 新しく作ったものは「_Stage2Draft」の下にまとまる。
/// </summary>
public static class Stage2DraftBuilder
{
    private const string SourcePath = "Assets/Scenes/Stage2.unity";
    private const string DraftPath = "Assets/Scenes/Stage2_Draft.unity";
    private const string PipePrefabPath = "Assets/_Prefabs/Pipe1m.prefab";

    private const float PipeDiameter = 0.7f;

    private static Transform draftRoot;
    private static GameObject pipePrefab;
    private static readonly List<string> log = new List<string>();

    [MenuItem("Tools/Stage2/設計案を組む（Stage2_Draft）")]
    private static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(DraftPath) != null &&
            !EditorUtility.DisplayDialog("Stage2_Draft", "Stage2_Draft.unity を作り直します（今の Draft は上書き）。", "作り直す", "やめる"))
            return;

        AssetDatabase.DeleteAsset(DraftPath);
        if (!AssetDatabase.CopyAsset(SourcePath, DraftPath))
        {
            Debug.LogError("[Stage2Draft] Stage2.unity のコピーに失敗しました。");
            return;
        }

        Scene scene = EditorSceneManager.OpenScene(DraftPath, OpenSceneMode.Single);
        pipePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PipePrefabPath);
        log.Clear();

        draftRoot = new GameObject("_Stage2Draft").transform;

        WestRoom();
        CarRoomPractice();
        Shortcut();
        Door7Wall();
        SouthRoom();
        CrossRoom();
        Items();
        Enemies();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);

        Debug.Log("[Stage2Draft] 完了。NavMesh Surface の Bake を押してから遊んでください。\n" + string.Join("\n", log));
    }

    // ---------------- A. 西の部屋：大砲の台を高くして配管で上がる ----------------

    private static void WestRoom()
    {
        Transform group = Group("A_西の部屋");

        GameObject platform = Find("Cube (2)");
        GameObject cannon = Find("Cannon (1)");
        const float raise = 0.6f; // 台の上面 2.0 → 2.6（ジャンプ 2.2 では届かない）

        if (platform != null)
        {
            Vector3 s = platform.transform.localScale;
            platform.transform.localScale = new Vector3(s.x, s.y + raise, s.z);
            platform.transform.position += Vector3.up * raise / 2f;
        }

        if (cannon != null)
            cannon.transform.position += Vector3.up * raise;

        Pipe(group, new Vector3(-31.3f, 0, -5f), new Vector3(-28.3f, 0, -5f), 1.0f);
        Pipe(group, new Vector3(-31.3f, 0, -7f), new Vector3(-28.3f, 0, -7f), 1.9f);
        log.Add("A: 大砲の台 Cube (2) を 0.6 上げ（上面 2.6）、Cannon (1) も 0.6 上げ。配管2本で上がる。射線が壁に当たるか要確認");
    }

    // ---------------- B. 車の部屋：低い配管の練習 ----------------

    private static void CarRoomPractice()
    {
        Transform group = Group("B_配管の練習");
        float[,] xs = { { -31f, -33.5f }, { -35f, -37.5f }, { -39f, -41.5f } };

        for (int i = 0; i < xs.GetLength(0); i++)
            Pipe(group, new Vector3(xs[i, 0], 0, -25.6f), new Vector3(xs[i, 1], 0, -25.6f), 0.9f);

        log.Add("B: 車の部屋の北側（z -25.6）に高さ 0.9 の配管3本");
    }

    // ---------------- B'. 近道：壁を抜いて高さ6の台へ ----------------

    private static void Shortcut()
    {
        Transform group = Group("B'_近道");

        GameObject wall = Find("Wall_Short (3)");
        if (wall != null)
        {
            StretchClone(wall, group, new Vector3(-26f, 0, -19.4f), new Vector3(-26f, 0, -25f));
            StretchClone(wall, group, new Vector3(-26f, 0, -31f), new Vector3(-26f, 0, -34.4f));
            wall.SetActive(false);
        }

        Pipe(group, new Vector3(-28.5f, 0, -26.2f), new Vector3(-28.5f, 0, -28.2f), 1.5f);
        Pipe(group, new Vector3(-27.0f, 0, -29.0f), new Vector3(-27.0f, 0, -31.0f), 3.0f);
        Pipe(group, new Vector3(-25.2f, 0, -26.0f), new Vector3(-25.2f, 0, -28.0f), 4.5f);
        log.Add("B': Wall_Short (3) を z -25〜-31 で抜いた（元は非アクティブ）。高さ 1.5/3.0/4.5 の配管で Cube (11)（上面6）へ");
    }

    // ---------------- C. 扉7に壁を足す ----------------

    private static void Door7Wall()
    {
        Transform group = Group("C_扉7の壁");
        GameObject template = Find("Wall_Short (6)");
        if (template == null) return;

        StretchClone(template, group, new Vector3(17f, 0, -24.2f), new Vector3(17f, 0, -27.4f));
        StretchClone(template, group, new Vector3(17f, 0, -31.2f), new Vector3(17f, 0, -41.5f));
        log.Add("C: x=17 に壁（z -24.2〜-27.4 と -31.2〜-41.5）。z -41.5 より南は Cannon (1) の射線と Cube (12) があるので開けたまま。柱から降りられるなら要対応");
    }

    // ---------------- E. 南の部屋：床を外して配管で台へ ----------------

    private static void SouthRoom()
    {
        Transform group = Group("E_配管の本番");

        foreach (string n in new[] { "Plane (5)", "Plane (6)", "Plane (7)" })
        {
            GameObject p = Find(n);
            if (p != null) p.SetActive(false);
        }

        Pipe(group, new Vector3(35.6f, 0, -52.2f), new Vector3(35.6f, 0, -55.2f), 0.0f);
        Pipe(group, new Vector3(35.6f, 0, -56.7f), new Vector3(35.6f, 0, -59.2f), 0.7f);
        Pipe(group, new Vector3(34.4f, 0, -60.7f), new Vector3(34.4f, 0, -63.2f), 1.4f);
        log.Add("E: Plane (5)(6)(7) を非アクティブ。扉から配管3本で Cube (16)（上面2）へ");
    }

    // ---------------- F. 十字の部屋 ----------------

    private static void CrossRoom()
    {
        Transform group = Group("F_十字の部屋");

        // 床を分割：西の翼・東の翼の中ほどを穴にする
        GameObject floor = Find("Plane (1)");
        if (floor != null)
        {
            Floor(floor, group, 14.4f, -75.8f, 38.6f, -113.8f);   // 十字の部屋・ゴール
            Floor(floor, group, 38.6f, -93f, 56.2f, -113.8f);     // 南東
            Floor(floor, group, -0.8f, -93f, 14.4f, -113.8f);     // 南西
            Floor(floor, group, 11f, -75.8f, 14.4f, -93f);        // 西の翼の入口
            Floor(floor, group, -0.8f, -85f, 3.2f, -93f);         // 西の翼の奥（鍵①・玉）
            Floor(floor, group, 38.6f, -75.8f, 41.5f, -93f);      // 東の翼の入口
            Floor(floor, group, 51f, -75.8f, 56.2f, -93f);        // 東の翼の奥（鍵②・玉）
            floor.SetActive(false);
        }

        GameObject death = Find("Death");
        if (death != null)
        {
            DeathZone(death, group, new Vector3(5.5f, -2.5f, -84.5f), new Vector3(18f, 0.2f, 19f));
            DeathZone(death, group, new Vector3(46.3f, -2.5f, -84.5f), new Vector3(11f, 0.2f, 19f));
        }

        // 西の翼：配管
        Pipe(group, new Vector3(10f, 0, -81f), new Vector3(8f, 0, -81f), 0.5f);
        Pipe(group, new Vector3(6f, 0, -83f), new Vector3(6f, 0, -85f), 1.2f);
        Pipe(group, new Vector3(7.5f, 0, -87.5f), new Vector3(5.5f, 0, -87.5f), 0.8f);

        // 東の翼：動く床＋振り子
        GameObject mover = Find("floor");
        if (mover != null)
        {
            MovingFloor(mover, group, new Vector3(44.5f, 0, -84.5f));
            MovingFloor(mover, group, new Vector3(48.5f, 0, -82.5f));
        }

        GameObject pendulum = Find("GameObject (2)");
        if (pendulum != null)
        {
            GameObject p = Clone(pendulum, group);
            p.transform.position = new Vector3(46.5f, 4.5f, -84.5f);
        }

        // 安全地帯：北東の角の台（上面 2.6）＋配管2本
        GameObject cubeTemplate = Find("Cube (20)");
        if (cubeTemplate != null)
        {
            GameObject perch = Clone(cubeTemplate, group);
            perch.name = "SafePerch";
            perch.transform.SetPositionAndRotation(new Vector3(34.5f, 1.3f, -79.5f), Quaternion.identity);
            perch.transform.localScale = new Vector3(4f, 2.6f, 4f);
        }

        Pipe(group, new Vector3(30.5f, 0, -80.5f), new Vector3(30.5f, 0, -82.5f), 0.9f);
        Pipe(group, new Vector3(32f, 0, -84f), new Vector3(34f, 0, -84f), 1.8f);

        // 使わない大砲・余分な玉
        Deactivate("Cannon (5)");
        Deactivate("CannonBall (6)");

        // 二重の扉：南の壊せる壁の奥に短い通路＋扉2枚
        GameObject wallTemplate = Find("Wall_Short (6)");
        if (wallTemplate != null)
        {
            StretchClone(wallTemplate, group, new Vector3(23.3f, 0, -93f), new Vector3(23.3f, 0, -96.5f));
            StretchClone(wallTemplate, group, new Vector3(28.6f, 0, -93f), new Vector3(28.6f, 0, -96.5f));
        }

        GameObject door = Find("door1 (1)");
        if (door != null)
        {
            foreach (float z in new[] { -94.0f, -95.6f })
            {
                GameObject d = Clone(door, group);
                d.transform.position = new Vector3(26f, door.transform.position.y, z);
            }
        }

        log.Add("F: 床を分割して西・東の翼に穴（元の Plane (1) は非アクティブ）、下に DeathZone。西=配管3本、東=動く床2枚＋振り子");
        log.Add("F: 安全地帯は北東の角（34.5, -79.5）高さ2.6の台。大砲は床のまま（台に上げると壁の上を越える恐れ）");
        log.Add("F: Cannon (5)・CannonBall (6) を非アクティブ。ゴール前に扉2枚（鍵ID 1）");
    }

    // ---------------- アイテム ----------------

    private static void Items()
    {
        Transform group = Group("Items");

        GameObject key = Find("Key_1 (1)");
        if (key != null)
        {
            GameObject key2 = Clone(key, group);
            key2.transform.position = new Vector3(53f, key.transform.position.y, -90.5f);
            key.transform.position = new Vector3(1.5f, key.transform.position.y, -90.5f);
        }

        GameObject ball = Find("CannonBall (5)");
        if (ball != null)
        {
            Clone(ball, group).transform.position = new Vector3(1.5f, 0.3f, -88f);
            Clone(ball, group).transform.position = new Vector3(54.5f, 0.3f, -88f);
        }

        foreach (string n in new[] { "HealingItem", "HealingItem (1)", "HealingItem (2)", "HealingItem (3)" })
            Deactivate(n);

        GameObject drink = Find("EnergyDrink");
        if (drink != null)
        {
            Clone(drink, group).transform.position = new Vector3(13f, drink.transform.position.y, -79f);
            Clone(drink, group).transform.position = new Vector3(40f, drink.transform.position.y, -79f);
        }

        log.Add("Items: 鍵①=Key_1 (1) を西の翼の奥へ移動、鍵②と玉2個を複製。回復4個を非アクティブ、スピードアップ2個を追加");
    }

    // ---------------- 敵 ----------------

    private static void Enemies()
    {
        GameObject west = Find("Enemy");
        if (west == null) return;

        RevertOverride(west, "patrolSpeed");

        Transform group = Group("Enemy_十字");
        GameObject enemy = Clone(west, group);
        enemy.name = "Enemy (Cross)";
        enemy.transform.position = new Vector3(26f, west.transform.position.y, -80f);

        var corners = new[]
        {
            new Vector3(17.5f, 0, -78.5f), new Vector3(35.5f, 0, -78.5f),
            new Vector3(35.5f, 0, -90.5f), new Vector3(17.5f, 0, -90.5f),
        };

        var so = new SerializedObject(enemy.GetComponent<EnemyAI>());
        SerializedProperty wps = so.FindProperty("waypoints");
        wps.arraySize = corners.Length;

        for (int i = 0; i < corners.Length; i++)
        {
            var wp = new GameObject($"WP_Cross_{i + 1}").transform;
            wp.SetParent(group, false);
            wp.position = corners[i];
            wps.GetArrayElementAtIndex(i).objectReferenceValue = wp;
        }

        so.ApplyModifiedPropertiesWithoutUndo();
        log.Add("Enemy: 西の Enemy の Patrol Speed 上書き(4)を外してプレハブ値に。十字の部屋に1体追加（四隅を巡回）。視野 200° の上書きはそのまま");
    }

    // ================= ヘルパー =================

    private static Transform Group(string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(draftRoot, false);
        return t;
    }

    private static GameObject Find(string name)
    {
        GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();

        // ルート優先（"Enemy" "floor" "Death" など、子にも同名がありうる名前のため）
        foreach (GameObject root in roots)
            if (root.name == name) return root;

        foreach (GameObject root in roots)
        {
            if (root.name == "_Stage2Draft") continue;
            Transform found = FindDeep(root.transform, name);
            if (found != null) return found.gameObject;
        }

        Debug.LogWarning($"[Stage2Draft] 「{name}」が見つからないのでスキップ");
        return null;
    }

    private static Transform FindDeep(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
            Transform found = FindDeep(child, name);
            if (found != null) return found;
        }
        return null;
    }

    private static void Deactivate(string name)
    {
        GameObject go = Find(name);
        if (go != null) go.SetActive(false);
    }

    private static GameObject Clone(GameObject src, Transform parent)
    {
        GameObject copy;

        if (PrefabUtility.IsAnyPrefabInstanceRoot(src))
        {
            var asset = PrefabUtility.GetCorrespondingObjectFromSource(src);
            copy = (GameObject)PrefabUtility.InstantiatePrefab(asset, src.scene);
            PrefabUtility.SetPropertyModifications(copy, PrefabUtility.GetPropertyModifications(src));
        }
        else
        {
            copy = Object.Instantiate(src);
        }

        copy.name = src.name + " (Draft)";
        copy.SetActive(true);
        copy.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
        Vector3 lossy = src.transform.lossyScale;
        copy.transform.SetParent(parent, true);
        copy.transform.localScale = lossy;
        return copy;
    }

    private static void RevertOverride(GameObject instance, string property)
    {
        var ai = instance.GetComponent<EnemyAI>();
        if (ai == null) return;

        var so = new SerializedObject(ai);
        SerializedProperty prop = so.FindProperty(property);
        if (prop != null && prop.prefabOverride)
            PrefabUtility.RevertPropertyOverride(prop, InteractionMode.AutomatedAction);
    }

    /// <summary>壁などを複製して a〜b の長さに伸縮（XかZに沿った線分のみ）</summary>
    private static void StretchClone(GameObject template, Transform parent, Vector3 a, Vector3 b)
    {
        GameObject copy = Clone(template, parent);
        Transform t = copy.transform;

        Vector3 dir = (b - a);
        bool alongZ = Mathf.Abs(dir.z) > Mathf.Abs(dir.x);
        Vector3 worldAxis = alongZ ? Vector3.forward : Vector3.right;

        Bounds bounds = RendererBounds(copy);
        float current = alongZ ? bounds.size.z : bounds.size.x;
        float target = dir.magnitude;
        if (current < 0.001f) return;

        // ワールド軸に一番近いローカル軸を伸ばす
        float dx = Mathf.Abs(Vector3.Dot(t.right, worldAxis));
        float dy = Mathf.Abs(Vector3.Dot(t.up, worldAxis));
        float dz = Mathf.Abs(Vector3.Dot(t.forward, worldAxis));
        Vector3 s = t.localScale;
        float f = target / current;
        if (dx >= dy && dx >= dz) s.x *= f; else if (dy >= dz) s.y *= f; else s.z *= f;
        t.localScale = s;

        // 中心を a〜b の中点に合わせる（高さはそのまま）
        bounds = RendererBounds(copy);
        Vector3 mid = (a + b) / 2f;
        t.position += new Vector3(mid.x - bounds.center.x, 0, mid.z - bounds.center.z);
    }

    private static void Floor(GameObject template, Transform parent, float x0, float z0, float x1, float z1)
    {
        GameObject copy = Object.Instantiate(template, template.transform.parent);
        copy.name = "Floor (Draft)";
        copy.transform.position = new Vector3((x0 + x1) / 2f, template.transform.position.y, (z0 + z1) / 2f);
        copy.transform.rotation = template.transform.rotation;
        Vector3 s = template.transform.localScale;
        copy.transform.localScale = new Vector3(Mathf.Abs(x1 - x0) / 10f, s.y, Mathf.Abs(z1 - z0) / 10f);
        copy.transform.SetParent(parent, true);
    }

    private static void DeathZone(GameObject template, Transform parent, Vector3 pos, Vector3 size)
    {
        GameObject copy = Clone(template, parent);
        copy.transform.SetPositionAndRotation(pos, Quaternion.identity);
        copy.transform.localScale = size;
    }

    private static void MovingFloor(GameObject template, Transform parent, Vector3 pos)
    {
        GameObject copy = Clone(template, parent);
        copy.transform.position = pos;
        Vector3 s = copy.transform.localScale;
        copy.transform.localScale = new Vector3(3f, s.y, 3f);

        // 上面が y=0 になるように
        Bounds b = RendererBounds(copy);
        copy.transform.position += Vector3.up * (pos.y - b.max.y);
    }

    /// <summary>a〜b（水平）に配管を1本置く。topY = 乗る面の高さ。当たり判定は箱で付ける</summary>
    private static void Pipe(Transform parent, Vector3 a, Vector3 b, float topY)
    {
        if (pipePrefab == null)
        {
            Debug.LogError("[Stage2Draft] Pipe1m.prefab が見つかりません。");
            return;
        }

        var holder = new GameObject("Pipe (Draft)");
        holder.transform.SetParent(parent, false);

        var pipe = (GameObject)PrefabUtility.InstantiatePrefab(pipePrefab, holder.scene);
        pipe.transform.SetParent(holder.transform, false);

        // 一番長い軸を holder の Z に向ける
        Bounds bnd = RendererBounds(pipe);
        Vector3 size = bnd.size;
        Vector3 longAxis = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
        Quaternion toZ = Quaternion.FromToRotation(longAxis, Vector3.forward);
        pipe.transform.localRotation = toZ * pipe.transform.localRotation;
        pipe.transform.localPosition = toZ * pipe.transform.localPosition;

        bnd = RendererBounds(pipe);
        pipe.transform.localPosition -= bnd.center;
        float length = bnd.size.z;
        float diameter = Mathf.Max(bnd.size.x, bnd.size.y);

        var col = holder.AddComponent<BoxCollider>();
        col.center = Vector3.zero;
        col.size = new Vector3(diameter, diameter, length);

        Vector3 dir = b - a;
        dir.y = 0;
        float thick = PipeDiameter / Mathf.Max(diameter, 0.001f);
        holder.transform.localScale = new Vector3(thick, thick, dir.magnitude / Mathf.Max(length, 0.001f));
        holder.transform.SetPositionAndRotation(
            new Vector3((a.x + b.x) / 2f, topY - PipeDiameter / 2f, (a.z + b.z) / 2f),
            Quaternion.LookRotation(dir.normalized, Vector3.up));
    }

    private static Bounds RendererBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);

        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }
}
