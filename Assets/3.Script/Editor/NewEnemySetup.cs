using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 궁수 · 자객 · 주술사 (EnemySwordsman.Kinds): 데이터 · 옷 재질 · 손에 든 물건 재질 · 프리팹 Variant를 만들고 두 지역 씬에 연결
//  수치와 재질은 없을 때만 만듦 → 손본 값은 다시 실행해도 그대로
public static class NewEnemySetup
{
    const string DataFolder = "Assets/11.Data/Enemy/", PrefabFolder = "Assets/2.Model/Prefabs/", MatFolder = "Assets/Resources/Enemy/", GearFolder = "Assets/Resources/Gear/";
    static readonly string[] Scenes = { "Assets/1.Scene/SanmunForest.unity", "Assets/1.Scene/ThunderGorge.unity", "Assets/1.Scene/DarkTemple.unity" };
    static readonly string[] LowParts = { "bag", "belt", "belt1", "belt2", "fabric", "shirt1", "slips", "trousers1" };

    [MenuItem("Tools/Setup/New Enemies")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[NewEnemySetup] 플레이 모드가 아닐 때 실행하세요.");
            return;
        }
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Enemy")) AssetDatabase.CreateFolder("Assets/Resources", "Enemy");
        Materials();

        AttackData strike = Strike();
        Make("Archer", EnemyKind.Archer, new Color(1.25f, 1.25f, 1.2f), 0.98f, new[] { "hat", "bag" }, d =>
        {
            F(d, "maxHealth", 48f); F(d, "attackCooldown", 2.3f); F(d, "attackPower", 1.3f); F(d, "runSpeed", 4.4f); F(d, "lightStunTime", 0.4f);
            F(d, "evadeChance", 0.3f); F(d, "evadeDistance", 4.2f); F(d, "evadeTime", 0.4f); F(d, "evadeCooldown", 4.5f); F(d, "counterChance", 0f); F(d, "punishChance", 0f); F(d, "lungeChance", 0f);
            V(d, "keepRange", new Vector2(7.5f, 13f)); F(d, "skillDamage", 13f); F(d, "skillWindup", 1.15f);
            d.FindProperty("firstAttack").objectReferenceValue = null;
            d.FindProperty("xpReward").intValue = 16;
        });
        Make("Shade", EnemyKind.Shade, new Color(1.1f, 1.1f, 1.2f), 0.97f, new string[0], d =>
        {
            F(d, "maxHealth", 44f); F(d, "attackRange", 2.4f); F(d, "windupTime", 0.42f); F(d, "attackCooldown", 1.6f); F(d, "attackPower", 1.3f); F(d, "runSpeed", 5.4f);
            F(d, "evadeChance", 0.5f); F(d, "evadeDistance", 3.4f); F(d, "evadeTime", 0.28f); F(d, "evadeCooldown", 3f); F(d, "counterChance", 0f); F(d, "punishChance", 0f); F(d, "lungeChance", 0f);
            F(d, "exhaustTime", 1.5f); F(d, "chargeCooldown", 1f); F(d, "parryStunTime", 1.5f);
            V(d, "keepRange", new Vector2(4.5f, 7.5f)); F(d, "skillCooldown", 4.5f);
            d.FindProperty("firstAttack").objectReferenceValue = strike;
            d.FindProperty("parryTell").boolValue = true;
            d.FindProperty("xpReward").intValue = 18;
        });
        Make("Shaman", EnemyKind.Shaman, new Color(1.35f, 1.35f, 1.35f), 1f, new[] { "hat" }, d =>
        {
            F(d, "maxHealth", 58f); F(d, "attackCooldown", 4.2f); F(d, "attackPower", 1.3f); F(d, "runSpeed", 3.8f); F(d, "lightStunTime", 0.4f);
            F(d, "evadeChance", 0.15f); F(d, "evadeDistance", 3.6f); F(d, "evadeTime", 0.4f); F(d, "evadeCooldown", 6f); F(d, "counterChance", 0f); F(d, "punishChance", 0f); F(d, "lungeChance", 0f);
            V(d, "keepRange", new Vector2(8f, 14f)); F(d, "skillDamage", 13f); F(d, "skillWindup", 1.25f);
            d.FindProperty("firstAttack").objectReferenceValue = null;
            d.FindProperty("xpReward").intValue = 24;
        });
        AssetDatabase.SaveAssets();
        foreach (string path in Scenes) WireScene(path);
        Debug.Log("[NewEnemySetup] 궁수 · 자객 · 주술사 준비 끝");
    }

    static void F(SerializedObject so, string name, float v) => so.FindProperty(name).floatValue = v;
    static void V(SerializedObject so, string name, Vector2 v) => so.FindProperty(name).vector2Value = v;

    // RegionBuilder가 새 씬을 만들 때도 부름
    public static void Wire(SerializedObject director)
    {
        director.FindProperty("archer").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "Swordsman_Archer.prefab");
        director.FindProperty("shade").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "Swordsman_Shade.prefab");
        director.FindProperty("shaman").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "Swordsman_Shaman.prefab");
    }

    static void WireScene(string path)
    {
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        var director = Object.FindAnyObjectByType<RegionDirector>();
        if (director == null) { Debug.LogError("[NewEnemySetup] RegionDirector 없음: " + path); return; }
        var so = new SerializedObject(director);
        Wire(so);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    // 등 뒤에서 나타나 베는 한 번: 돌격병의 내려베기에서 거리와 넘어뜨리기를 줄임
    static AttackData Strike()
    {
        string path = DataFolder + "Shade_Strike.asset";
        var a = AssetDatabase.LoadAssetAtPath<AttackData>(path);
        if (a != null) return a;
        AssetDatabase.CopyAsset(DataFolder + "Charger_Strike.asset", path);
        a = AssetDatabase.LoadAssetAtPath<AttackData>(path);
        var so = new SerializedObject(a);
        so.FindProperty("damage").floatValue = 17f;
        so.FindProperty("knockDown").boolValue = false;
        so.FindProperty("stepDistance").floatValue = 1.1f;
        so.ApplyModifiedPropertiesWithoutUndo();
        return a;
    }

    static void Make(string name, EnemyKind kind, Color tint, float scale, string[] extra, System.Action<SerializedObject> values)
    {
        string dataPath = DataFolder + "Swordsman_" + name + ".asset";
        var data = AssetDatabase.LoadAssetAtPath<EnemyData>(dataPath);
        if (data == null)
        {
            AssetDatabase.CopyAsset(DataFolder + "Swordsman.asset", dataPath);
            data = AssetDatabase.LoadAssetAtPath<EnemyData>(dataPath);
            var so = new SerializedObject(data);
            so.FindProperty("kind").enumValueIndex = (int)kind;
            values(so);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "Swordsman.prefab"));
        go.name = "Swordsman_" + name;
        go.transform.localScale = Vector3.one * scale;
        var e = new SerializedObject(go.GetComponent<EnemySwordsman>());
        e.FindProperty("data").objectReferenceValue = data;
        e.FindProperty("bodyTint").colorValue = tint;
        e.FindProperty("showWindupTell").boolValue = kind == EnemyKind.Shade;
        e.ApplyModifiedPropertiesWithoutUndo();
        Material top = Load(name + "_Top"), low = Load(name + "_Low");
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name == "hakama" || r.name == "hat") r.sharedMaterial = top;
            else if (System.Array.IndexOf(LowParts, r.name) >= 0) r.sharedMaterial = low;
            if (System.Array.IndexOf(extra, r.name) >= 0) r.gameObject.SetActive(true);
        }
        PrefabUtility.SaveAsPrefabAsset(go, PrefabFolder + go.name + ".prefab");
        Object.DestroyImmediate(go);
    }

    // ===== 재질 =====
    static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>(MatFolder + name + ".mat");

    static void Materials()
    {
        Cloth("Archer", new Color(0.62f, 0.86f, 0.42f), new Color(0.75f, 0.55f, 0.36f)); // 바탕 천이 어두워 밝게 물들임
        Cloth("Shade", new Color(0.62f, 0.5f, 0.74f), new Color(0.4f, 0.35f, 0.48f));
        Cloth("Shaman", new Color(3.2f, 3f, 2.6f), new Color(1.9f, 0.32f, 0.26f));
        Plain("Bow", new Color(0.23f, 0.055f, 0.035f), 0f, 0.62f);
        Plain("Arrow", new Color(0.09f, 0.075f, 0.06f), 0f, 0.3f);
        Plain("Feather", new Color(0.8f, 0.78f, 0.72f), 0f, 0.1f, true);
        Plain("Brass", new Color(0.78f, 0.56f, 0.22f), 0.9f, 0.66f);
        Plain("Scarf", new Color(0.62f, 0.03f, 0.035f), 0f, 0.12f, true);
        if (Load("Glow") == null) AssetDatabase.CreateAsset(new Material(Shader.Find("Universal Render Pipeline/Unlit")), MatFolder + "Glow.mat");
        if (Load("Talisman") != null) return;
        Texture2D paper = Paper();
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        m.SetTexture("_BaseMap", paper);
        m.SetColor("_BaseColor", new Color(1.15f, 1.05f, 0.85f));
        m.SetFloat("_Cull", 0f);
        AssetDatabase.CreateAsset(m, MatFolder + "Talisman.mat");
    }

    static void Cloth(string name, Color top, Color low)
    {
        foreach (bool upper in new[] { true, false })
        {
            string part = upper ? "_Top" : "_Low", path = MatFolder + name + part + ".mat";
            if (Load(name + part) != null) continue;
            AssetDatabase.CopyAsset(GearFolder + "Robe_Iron" + part + ".mat", path);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            m.SetColor("_BaseColor", upper ? top : low);
            EditorUtility.SetDirty(m);
        }
    }

    static void Plain(string name, Color color, float metal, float smooth, bool twoSided = false)
    {
        if (Load(name) != null) return;
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", smooth);
        if (twoSided) { m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; }
        AssetDatabase.CreateAsset(m, MatFolder + name + ".mat");
    }

    // 누런 종이에 붉은 붓글씨 같은 무늬
    static Texture2D Paper()
    {
        const int w = 64, h = 148;
        string path = MatFolder + "Talisman.png";
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var rng = new System.Random(7);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float edge = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y));
                float n = (float)rng.NextDouble() * 0.06f;
                Color c = Color.Lerp(new Color(0.66f, 0.55f, 0.34f), new Color(0.93f, 0.85f, 0.64f), Mathf.Clamp01(edge / 9f)) * (1f - n);
                float u = (x - w * 0.5f) / (w * 0.5f), v = y / (float)h;
                float ink = 0f;
                ink = Mathf.Max(ink, Stroke(u - 0.12f * Mathf.Sin(v * 26f), 0.09f) * Band(v, 0.12f, 0.88f));
                ink = Mathf.Max(ink, Stroke(v - 0.8f - 0.03f * u, 0.022f) * Band(u, -0.62f, 0.62f));
                ink = Mathf.Max(ink, Stroke(v - 0.62f + 0.05f * u, 0.02f) * Band(u, -0.5f, 0.55f));
                ink = Mathf.Max(ink, Stroke(v - 0.4f - 0.1f * u * u, 0.02f) * Band(u, -0.6f, 0.6f));
                ink = Mathf.Max(ink, Stroke(new Vector2(u, (v - 0.2f) * 4.6f).magnitude - 0.42f, 0.09f));
                c = Color.Lerp(c, new Color(0.62f, 0.05f, 0.04f), ink * 0.92f);
                c.a = 1f;
                t.SetPixel(x, y, c);
            }
        System.IO.File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static float Stroke(float d, float half) => Mathf.Clamp01((half - Mathf.Abs(d)) / (half * 0.4f));
    static float Band(float v, float a, float b) => v >= a && v <= b ? 1f : 0f;
}
