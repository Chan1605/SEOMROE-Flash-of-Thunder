using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static RegionBuilder;

// Tools/Setup/Altar Region — 흑뢰의 제단(마지막 결전장) 씬 생성. 배치 값은 AltarMap, 만드는 일은 RegionBuilder, 싸움의 하늘은 BlackAltar
//  처음 실행하면 테마 · 흑뢰(데이터 · 프리팹) · 검붉은 결 재질도 만듦. 있는 것은 값을 덮지 않음 (다시 만들려면 지우고 실행). 예전 본편의 흑뢰(Swordsman_Boss)는 그대로 둠
public static class AltarRegionSetup
{
    const string ZoneFolder = "Assets/11.Data/Zone/", DataFolder = ZoneFolder + "Altar Region", EnemyFolder = "Assets/11.Data/Enemy/", Look = ZoneFolder + "Forest Look/";
    const string BossPrefab = "Swordsman_BlackThunder";

    [MenuItem("Tools/Setup/Altar Region")]
    public static void Run()
    {
        if (!AssetDatabase.IsValidFolder(DataFolder)) AssetDatabase.CreateFolder(ZoneFolder.TrimEnd('/'), "Altar Region");
        EnsureBoss();
        Build(new Plan
        {
            map = AltarMap.Map,
            theme = Theme(),
            data = DataFolder,
            prefix = "Altar",
            root = "Altar_Region",
            seed = 307,
            places = Places,
            boss = BossPrefab,
            fires = new[] { (AltarMap.Fire, 3.5f, 1f) },
            probes = new[] { AltarMap.Fire, AltarMap.Yard },
            start = new Vector2(1f, -4f), startYaw = -20f, exit = new Vector2(6f, -4.5f),
            volume = "Forest_Volume_Night",
            sky = new Color(1.12f, 1.16f, 1.6f), equator = new Color(0.82f, 0.82f, 1.1f), floor = new Color(0.4f, 0.38f, 0.46f), shadow = 0.8f,
            rock = GorgeRegionSetup.Rock("Gorge_Rock", Color.white), stone = GorgeRegionSetup.Rock("Gorge_ThunderStone", Color.white), crags = 420, spires = 170,
            barrier = Colored("Altar_Barrier", "Assets/6.Materials/Zone_Barrier.mat", new Color(0.3f, 0.03f, 0.05f, 0.5f), null),
            bank = 8f, bankNoise = 6f, bankWidth = 5f, hill = 9f, hillNoise = 12f, hillWidth = 22f, top = 84f, bottom = 14f,
            rocks = 260, rockGap = 3.9f, banks = 30, nearTrees = 110, farTrees = 110, cover = 200, grass = 0.3f, bare = true,
        });

        // 싸움 진행 · 새벽 하늘
        var director = Object.FindAnyObjectByType<RegionDirector>();
        if (director == null) return;
        BlackAltar altar = director.GetComponent<BlackAltar>();
        if (altar == null) altar = director.gameObject.AddComponent<BlackAltar>();
        var so = new SerializedObject(altar);
        so.FindProperty("dawnSky").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(Look + "Forest_Sky_Dusk.mat");
        so.FindProperty("dawnGrade").objectReferenceValue = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Look + "Forest_Volume.asset");
        so.FindProperty("grade").objectReferenceValue = GameObject.Find("ForestLook").GetComponent<Volume>();
        so.ApplyModifiedPropertiesWithoutUndo();
        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void Places()
    {
        GorgeRegionSetup.land = AltarMap.Map;
        // 검은 산마루: 길가에 꽂힌 칼 = 먼저 오른 자들
        Torii("Gate_Entrance", 0, AltarMap.Gate, 9f, 3.4f, false);
        Struct("Forest_StoneLantern", AltarMap.Gate, 6.5f, 3f, 0f);
        GorgeRegionSetup.Swords(AltarMap.Gate, 9, 4.5f, 8f);
        // 오르막: 붉은 문이 이어지고 갈수록 칼이 빽빽해짐
        Gates(0, 0.34f, 0.6f);
        Struct("Forest_Bench", AltarMap.Fire, 6f, -1.5f, 280f);
        Struct("Forest_WoodPile", AltarMap.Fire, 6f, 4.5f, 30f);
        Struct("Forest_LanternPost", AltarMap.Fire, -6.5f, -3f, 90f);
        GorgeRegionSetup.Swords(AltarMap.Fire, 16, 5f, 8.5f);
        Gates(1, 0.38f, 0.55f, 0.72f);
        // 제단
        Struct("Boss_Altar", AltarMap.Yard, 0f, 17.5f, 180f, 4.4f);
        GorgeRegionSetup.Swords(AltarMap.Yard, 46, 15.5f, 20.5f);
        GorgeRegionSetup.Stakes(AltarMap.Yard, 7, 18.5f, 21f);
        Fang(new Vector2(0f, 23.5f), 22f, 7f, new Vector3(4f, 20f, 3f), 5);
        Fang(new Vector2(-6f, 23f), 15f, 5.4f, new Vector3(3f, 80f, 12f), 0);
        Fang(new Vector2(6.2f, 23f), 13.5f, 5f, new Vector3(4f, -30f, -13f), 6);
    }

    // 길 위의 붉은 문들
    static void Gates(int trail, params float[] at)
    {
        RegionMap map = AltarMap.Map;
        foreach (float t in at)
        {
            Vector2 p = map.PointOn(map.trails[trail], t, out Vector2 f);
            var gate = new GameObject("PathGate").transform;
            gate.SetParent(root, false);
            gate.SetPositionAndRotation(OnGround(p), Quaternion.Euler(0f, Yaw(f), 0f));
            ZoneTheme copy = Object.Instantiate(Theme());
            copy.gateHalfWidth = map.trails[trail].half + 0.1f;
            ZoneGenerator.BuildTorii(gate, copy);
            Object.DestroyImmediate(copy);
            Block(p, 2f);
        }
    }

    // 제단 뒤로 솟은 검은 바위 송곳니: 틈마다 검붉은 번개가 비침
    static void Fang(Vector2 offset, float high, float wide, Vector3 lean, int shape)
    {
        Vector2 at = AltarMap.Map.spots[AltarMap.Yard].at + offset;
        var fang = new GameObject("Fang").transform;
        fang.SetParent(root, false);
        Vector3 foot = OnGround(at);
        foot.y = OnGround(AltarMap.Map.spots[AltarMap.Yard].at).y - 3.5f; // 둑이 아니라 마당 높이에서 솟음 (바위 밑동은 땅속으로)
        fang.position = foot;
        Block(at, 3.5f);
        ZoneTheme theme = Theme();
        GameObject source = theme.wallRocks[shape % theme.wallRocks.Length];
        var rock = (GameObject)PrefabUtility.InstantiatePrefab(source, fang);
        Bounds b = Measure(rock);
        Quaternion turn = Quaternion.Euler(lean);
        rock.transform.localScale = new Vector3(wide / b.size.x, high / b.size.y, wide / b.size.z);
        rock.transform.localRotation = turn;
        rock.transform.localPosition = turn * -Vector3.Scale(new Vector3(b.center.x, b.min.y, b.center.z), rock.transform.localScale);
        foreach (Renderer r in rock.GetComponentsInChildren<Renderer>()) r.sharedMaterial = GorgeRegionSetup.Rock("Gorge_ThunderStone", Color.white);
        Veins(fang, rock, "Fang" + shape, fang.position, turn * Vector3.up, 4f, high * 0.92f, wide, 6, 0.09f, Rune());
        var glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(fang, false);
        glow.transform.localPosition = new Vector3(0f, high * 0.45f, -wide * 0.8f);
        glow.type = LightType.Point;
        glow.color = new Color(1f, 0.25f, 0.2f);
        glow.range = 13f;
        glow.intensity = 5f;
        glow.shadows = LightShadows.None;
    }

    static Bounds Measure(GameObject go)
    {
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        go.transform.localScale = Vector3.one;
        go.transform.position = Vector3.zero;
        Bounds b = default;
        bool any = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (any) b.Encapsulate(r.bounds);
            else b = r.bounds;
            any = true;
        }
        return b;
    }

    // ===== 데이터 =====
    static Material Colored(string name, string source, Color color, Color? glow)
    {
        string path = $"{DataFolder}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        AssetDatabase.CopyAsset(source, path);
        m = AssetDatabase.LoadAssetAtPath<Material>(path);
        m.SetColor("_BaseColor", color);
        if (glow != null) m.SetColor("_EmissionColor", glow.Value);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Rune() => Colored("Altar_Rune", Look + "Structures/Thunder_Rune.mat", new Color(0.3f, 0.02f, 0.02f), new Color(3.4f, 0.13f, 0.08f));

    static ZoneTheme Theme()
    {
        const string path = ZoneFolder + "Altar.asset";
        var t = AssetDatabase.LoadAssetAtPath<ZoneTheme>(path);
        if (t != null) return t;
        AssetDatabase.CopyAsset(ZoneFolder + "Gorge.asset", path);
        t = AssetDatabase.LoadAssetAtPath<ZoneTheme>(path);
        t.zoneName = "Altar";
        t.displayName = "흑뢰의 제단";
        t.fogColor = new Color(0.125f, 0.115f, 0.185f);
        t.fogDensity = 0.012f;
        t.sunColor = new Color(0.66f, 0.66f, 0.98f);
        t.sunEuler = new Vector3(40f, 24f, 0f);
        EditorUtility.SetDirty(t);
        AssetDatabase.SaveAssets();
        return t;
    }

    static void EnsureBoss()
    {
        string path = EnemyFolder + BossPrefab + ".asset";
        var data = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
        if (data == null)
        {
            AssetDatabase.CopyAsset(EnemyFolder + "Swordsman_Boss.asset", path);
            data = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
            var so = new SerializedObject(data);
            void F(string name, float v) => so.FindProperty(name).floatValue = v;
            so.FindProperty("displayName").stringValue = "흑뢰";
            so.FindProperty("threeActs").boolValue = true;
            F("maxHealth", 900f); // 막마다 가득 → 모두 합쳐 세 번
            F("phase2Ratio", 1f);
            // 벼락 부름 (2막)
            so.FindProperty("rainCount").intValue = 6;
            F("rainCastTime", 1.1f);
            F("rainInterval", 0.95f);
            F("rainDelay", 1.05f);
            F("rainRadius", 2.5f);
            F("rainDamage", 18f);
            F("rainCooldown", 12f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        string prefabPath = $"Assets/2.Model/Prefabs/{BossPrefab}.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefab("Swordsman_Boss"));
        go.name = BossPrefab;
        var e = new SerializedObject(go.GetComponent<EnemySwordsman>());
        e.FindProperty("data").objectReferenceValue = data;
        e.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);
        AssetDatabase.SaveAssets();
    }
}
