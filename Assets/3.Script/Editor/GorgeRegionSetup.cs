using System.Linq;
using UnityEditor;
using UnityEngine;
using static RegionBuilder;

// Tools/Setup/Gorge Region — 뇌운 협곡(탐색형 지역) 씬 생성. 배치 값은 GorgeMap, 만드는 일은 RegionBuilder
//  처음 실행하면 협곡 테마 · 철벽 강우(데이터 · 공격 · 프리팹) · 벼락맞이 도포 재질도 만듦. 있는 것은 값을 덮지 않음 (다시 만들려면 지우고 실행)
public static class GorgeRegionSetup
{
    const string ZoneFolder = "Assets/11.Data/Zone/", EnemyFolder = "Assets/11.Data/Enemy/", GearFolder = "Assets/Resources/Gear/";
    const string BossPrefab = "Swordsman_Storm";

    [MenuItem("Tools/Setup/Gorge Region")]
    public static void Run()
    {
        EnsureBoss();
        EnsureRobe();
        Build(new Plan
        {
            map = GorgeMap.Map,
            theme = Theme(),
            data = ZoneFolder + "Gorge Region",
            prefix = "Gorge",
            root = "Gorge_Region",
            seed = 131,
            places = Places,
            boss = BossPrefab,
            fires = new[] { (GorgeMap.Gate, 4f, 0f), (GorgeMap.Shade, 0f, 2f), (GorgeMap.Pass, 6.5f, 6f) },
            probes = new[] { GorgeMap.Field, GorgeMap.Shade, GorgeMap.Watch, GorgeMap.Ridge, GorgeMap.Altar },
            start = new Vector2(-4f, -3f), startYaw = 62f, exit = new Vector2(-6.5f, 2f),
            volume = "Forest_Volume_Night",
            sky = new Color(1.05f, 1.22f, 1.65f), equator = new Color(0.74f, 0.85f, 1.12f), floor = new Color(0.36f, 0.38f, 0.46f), shadow = 0.8f,
            rock = Rock("Gorge_Rock", new Color(1.05f, 1.06f, 1.1f)), stone = Rock("Gorge_ThunderStone", new Color(0.26f, 0.29f, 0.38f)), crags = 620, spires = 150,
            barrier = Barrier(),
            bank = 9f, bankNoise = 7f, bankWidth = 5f, hill = 8f, hillNoise = 11f, hillWidth = 20f, top = 84f, bottom = 14f,
            rocks = 330, rockGap = 3.7f, banks = 40, nearTrees = 150, farTrees = 130, cover = 260, grass = 0.45f, bare = true,
        });
    }

    // ===== 장소마다 다른 모습 =====
    static void Places()
    {
        RegionMap map = land = GorgeMap.Map;
        Torii("Gate_Entrance", 0, GorgeMap.Gate, 9.5f, 3.4f, false);
        Struct("Forest_StoneLantern", GorgeMap.Gate, 1f, 7f, 0f);
        Struct("Forest_Crate", GorgeMap.Gate, 7f, -3.5f, 20f);
        Struct("Forest_Barrel", GorgeMap.Gate, 6f, -5f, 0f);
        // 벼락 들: 부러진 문 둘, 그을린 말뚝
        Struct("Broken_Torii", GorgeMap.Field, -8f, -8f, 210f, 4f);
        Struct("Broken_Torii", GorgeMap.Field, 9f, 8f, 60f, 4f);
        Stakes(GorgeMap.Field, 9, 6f, 12.5f);
        // 검은 여울
        Struct("Forest_StoneLantern", GorgeMap.Stream, 5f, 8.5f, 0f);
        Struct("Forest_Bench", GorgeMap.Stream, 9.5f, 2f, 260f);
        // 이름 없는 무덤: 빼곡히 꽂힌 칼과 작은 사당
        Struct("Forest_Shrine", GorgeMap.Grave, 9f, -5f, 300f, 4.8f, 5.5f);
        Swords(GorgeMap.Grave, 34, 4.5f, 12f);
        // 바위 그늘: 쉼터
        Struct("Forest_Bench", GorgeMap.Shade, -4.5f, 1.5f, 90f);
        Struct("Forest_WoodPile", GorgeMap.Shade, -7f, 5f, 30f);
        Struct("Forest_LanternPost", GorgeMap.Shade, 6.5f, -6f, 330f);
        Struct("Forest_Table", GorgeMap.Shade, 7f, 5f, 40f);
        // 뇌석 고개
        Struct("Forest_StoneLantern", GorgeMap.Stones, 9f, -8f, 0f);
        Stakes(GorgeMap.Stones, 4, 9f, 12f);
        // 무너진 망루
        Tower(map.spots[GorgeMap.Watch].at + new Vector2(8f, 6f), 215f);
        Struct("Forest_Crate", GorgeMap.Watch, 3.5f, 10f, 15f);
        Struct("Forest_Barrel", GorgeMap.Watch, 4.8f, 10.5f, 0f);
        Struct("Forest_WoodPile", GorgeMap.Watch, -9f, 6f, 60f);
        Struct("Forest_Fence", GorgeMap.Watch, -7f, -9f, 35f);
        Struct("Forest_Fence", GorgeMap.Watch, -9f, -7f, 60f);
        // 벼락 맞은 신목
        HolyTree(map.spots[GorgeMap.Tree].at + new Vector2(3f, 2.5f));
        // 벼락 능선
        Stakes(GorgeMap.Ridge, 11, 5f, 12.5f);
        Struct("Broken_Torii", GorgeMap.Ridge, 9f, 8f, 140f, 4f);
        // 칼바람 목
        Struct("Forest_StoneLantern", GorgeMap.Pass, -8f, -6f, 0f);
        Struct("Forest_StoneLantern", GorgeMap.Pass, -9f, 7f, 0f);
        Swords(GorgeMap.Pass, 7, 8f, 11f);
        // 천둥 제단
        Struct("Boss_Altar", GorgeMap.Altar, 0f, 16f, 180f, 4.4f);
        foreach (float s in new[] { -1f, 1f })
        {
            Struct("Forest_StoneLantern", GorgeMap.Altar, s * 6f, 14.5f, 0f);
            Struct("Forest_StoneLantern", GorgeMap.Altar, s * 15f, 8f, 0f);
            Struct("Forest_StoneLantern", GorgeMap.Altar, s * 15.5f, -6f, 0f);
        }
        Swords(GorgeMap.Altar, 12, 15f, 17.5f);
    }

    internal static RegionMap land; // 꽂힌 칼 · 말뚝을 세울 지역 (흑뢰의 제단도 씀)

    static Vector2 Around(int spot, float from, float to)
    {
        float a = RangeF(0f, Mathf.PI * 2f);
        return land.spots[spot].at + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * RangeF(from, to);
    }

    // 길 위에는 두지 않음 (안쪽 장식은 충돌이 없어 발에 걸리지 않음)
    static bool OnTrail(Vector2 p)
    {
        land.Edge(p.x, p.y, out _, out float trail);
        return trail < 0.8f;
    }

    // 꽂힌 칼: 날 · 날밑 · 자루. 기운 정도와 깊이가 저마다 다름
    internal static void Swords(int spot, int count, float from, float to)
    {
        Material steel = Mat("Iron_Dark"), grip = Mat("Rope_Dark");
        var group = new GameObject("Swords").transform;
        group.SetParent(root, false);
        for (int i = 0, tries = 0; i < count && tries < count * 20; tries++)
        {
            Vector2 p = Around(spot, from, to);
            if (OnTrail(p)) continue;
            i++;
            var s = new GameObject("Sword").transform;
            s.SetParent(group, false);
            s.SetPositionAndRotation(OnGround(p) - Vector3.up * RangeF(0.05f, 0.3f), Quaternion.Euler(RangeF(-20f, 20f), RangeF(0f, 360f), RangeF(-20f, 20f)));
            Box(s, "Blade", new Vector3(0f, 0.42f, 0f), new Vector3(0.05f, 0.9f, 0.012f), steel, false);
            Box(s, "Guard", new Vector3(0f, 0.88f, 0f), new Vector3(0.13f, 0.02f, 0.1f), steel, false);
            Box(s, "Grip", new Vector3(0f, 1.04f, 0f), new Vector3(0.042f, 0.3f, 0.034f), grip, false);
        }
    }

    // 벼락 맞은 말뚝
    internal static void Stakes(int spot, int count, float from, float to)
    {
        Material burnt = Mat("Charred"), rope = Mat("Straw_Rope");
        var group = new GameObject("Stakes").transform;
        group.SetParent(root, false);
        for (int i = 0, tries = 0; i < count && tries < count * 20; tries++)
        {
            Vector2 p = Around(spot, from, to);
            if (OnTrail(p)) continue;
            i++;
            Block(p, 0.6f);
            if (i % 2 == 0) // 말뚝 사이사이 타 죽은 어린나무
            {
                GameObject[] trees = Theme().trees;
                var tree = (GameObject)PrefabUtility.InstantiatePrefab(trees[i / 2 % trees.Length], group);
                foreach (Collider c in tree.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                tree.transform.SetPositionAndRotation(OnGround(p) - Vector3.up * 0.1f, Quaternion.Euler(RangeF(-8f, 8f), RangeF(0f, 360f), RangeF(-8f, 8f)));
                tree.transform.localScale = new Vector3(1.5f, 1f, 1.5f) * RangeF(0.17f, 0.27f);
                Strip(tree, burnt);
                continue;
            }
            float high = RangeF(1f, 2.1f);
            var s = new GameObject("Stake").transform;
            s.SetParent(group, false);
            s.SetPositionAndRotation(OnGround(p), Quaternion.Euler(RangeF(-13f, 13f), RangeF(0f, 360f), RangeF(-13f, 13f)));
            Box(s, "Post", new Vector3(0f, high * 0.45f, 0f), new Vector3(0.22f, high * 0.55f, 0.22f), burnt, true, PrimitiveType.Cylinder);
            Box(s, "Tip", new Vector3(0.03f, high, 0f), new Vector3(0.13f, 0.34f, 0.12f), burnt, false, PrimitiveType.Cube, new Vector3(0f, 20f, 14f));
            if (i % 3 == 0) Box(s, "Rope", new Vector3(0f, high * 0.72f, 0f), new Vector3(0.27f, 0.07f, 0.27f), rope, false, PrimitiveType.Cylinder);
        }
    }

    // 반쯤 무너진 망루: 네 기둥 중 하나가 부러지고 바닥이 기울어 있음
    static void Tower(Vector2 at, float yaw)
    {
        Material wood = Mat("Wood_Natural"), burnt = Mat("Charred"), roof = Mat("Shrine_Roof");
        var t = new GameObject("Watchtower").transform;
        t.SetParent(root, false);
        t.SetPositionAndRotation(OnGround(at), Quaternion.Euler(0f, yaw, 0f));
        Block(at, 4f);
        for (int i = 0; i < 4; i++)
        {
            float x = i % 2 == 0 ? -1.7f : 1.7f, z = i < 2 ? -1.7f : 1.7f, h = i == 1 ? 3.1f : 7.4f;
            Box(t, "Post", new Vector3(x, h * 0.5f - 0.3f, z), new Vector3(0.34f, h, 0.34f), i == 1 ? burnt : wood, true, PrimitiveType.Cube, new Vector3(i == 1 ? 6f : 0f, 0f, i == 1 ? -5f : 0f));
        }
        foreach (float y in new[] { 1.9f, 3.7f })
        foreach (float s in new[] { -1.7f, 1.7f })
        {
            Box(t, "Brace", new Vector3(0f, y, s), new Vector3(3.9f, 0.16f, 0.14f), wood, false, PrimitiveType.Cube, new Vector3(0f, 0f, y > 3f ? 24f : -24f));
            Box(t, "Brace", new Vector3(s, y, 0f), new Vector3(0.14f, 0.16f, 3.9f), wood, false, PrimitiveType.Cube, new Vector3(y > 3f ? 24f : -24f, 0f, 0f));
        }
        var deck = new GameObject("Deck").transform;
        deck.SetParent(t, false);
        deck.localPosition = new Vector3(-0.2f, 5.2f, 0.2f);
        deck.localRotation = Quaternion.Euler(7f, 0f, -9f);
        for (int i = 0; i < 7; i++) if (i != 5) Box(deck, "Plank", new Vector3(-1.95f + i * 0.65f, 0f, RangeF(-0.2f, 0.2f)), new Vector3(0.58f, 0.1f, 4.4f), i == 4 ? burnt : wood, false);
        Box(deck, "Rail", new Vector3(-2.1f, 0.9f, 0f), new Vector3(0.12f, 0.12f, 4.2f), wood, false);
        Box(t, "Roof", new Vector3(-0.3f, 7.7f, 0.4f), new Vector3(5.2f, 0.16f, 2.9f), roof, false, PrimitiveType.Cube, new Vector3(24f, 0f, -6f));
        Box(t, "RoofFallen", new Vector3(3.2f, 0.9f, -2.6f), new Vector3(4.6f, 0.16f, 2.6f), roof, true, PrimitiveType.Cube, new Vector3(18f, 40f, 32f));
        Box(t, "Beam", new Vector3(2.6f, 0.4f, -0.6f), new Vector3(0.3f, 0.3f, 4.8f), burnt, true, PrimitiveType.Cube, new Vector3(9f, 28f, 0f));
        // 봉화
        Box(t, "Brazier", new Vector3(-3.4f, 0.55f, -2.6f), new Vector3(0.9f, 0.5f, 0.9f), Mat("Iron_Dark"), true, PrimitiveType.Cylinder);
        Box(t, "Coals", new Vector3(-3.4f, 1.06f, -2.6f), new Vector3(0.74f, 0.05f, 0.74f), Mat("Ember"), false, PrimitiveType.Cylinder);
        var fire = new GameObject("BrazierLight").AddComponent<Light>();
        fire.transform.SetParent(t, false);
        fire.transform.localPosition = new Vector3(-3.4f, 2f, -2.6f);
        fire.type = LightType.Point;
        fire.color = new Color(1f, 0.55f, 0.25f);
        fire.range = 12f;
        fire.intensity = 9f;
        fire.shadows = LightShadows.None;
    }

    // 벼락 맞은 신목: 잎이 타 버린 아름드리 + 금줄 + 갈라진 틈의 번개 결
    static void HolyTree(Vector2 at)
    {
        ZoneTheme theme = Theme();
        var tree = (GameObject)PrefabUtility.InstantiatePrefab(theme.trees[1], root);
        tree.name = "HolyTree";
        tree.transform.SetPositionAndRotation(OnGround(at) - Vector3.up * 0.5f, Quaternion.Euler(0f, 40f, 7f));
        tree.transform.localScale = new Vector3(1.5f, 0.95f, 1.5f);
        Strip(tree, Mat("Charred"));
        Block(at, 3f);
        var deco = new GameObject("HolyTree_Deco").transform;
        deco.SetParent(root, false);
        deco.position = OnGround(at);
        Veins(deco, tree, "HolyTree", tree.transform.position, tree.transform.up, 0.8f, 9f, 2f, 5, 0.05f, Mat("Thunder_Rune"));
        for (int i = 0; i < 3; i++) // 줄기에 감긴 금줄
            Box(deco, "Rope", tree.transform.position - deco.position + tree.transform.up * (2.2f + i * 0.13f), new Vector3(1.32f, 0.06f, 1.32f), Mat("Straw_Rope"), false, PrimitiveType.Cylinder, tree.transform.eulerAngles);
        var glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(deco, false);
        glow.transform.localPosition = new Vector3(0f, 2f, -1.8f);
        glow.type = LightType.Point;
        glow.color = new Color(0.45f, 0.72f, 1f);
        glow.range = 11f;
        glow.intensity = 6f;
        glow.shadows = LightShadows.None;
    }

    // ===== 데이터 =====
    // 밤에는 본편 결계가 유리창처럼 튀어 보임 → 어두운 남색으로
    static Material Barrier()
    {
        const string path = ZoneFolder + "Gorge Region/Gorge_Barrier.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        AssetDatabase.CopyAsset("Assets/6.Materials/Zone_Barrier.mat", path);
        m = AssetDatabase.LoadAssetAtPath<Material>(path);
        m.SetColor("_BaseColor", new Color(0.05f, 0.1f, 0.26f, 0.5f));
        EditorUtility.SetDirty(m);
        return m;
    }

    // 이끼를 걷어 낸 마른 바위
    internal static Material Rock(string name, Color color)
    {
        string path = ZoneFolder + "Gorge Region/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        if (!AssetDatabase.IsValidFolder(ZoneFolder + "Gorge Region")) AssetDatabase.CreateFolder(ZoneFolder.TrimEnd('/'), "Gorge Region");
        m = new Material(Theme().wallRocks[0].GetComponentInChildren<Renderer>().sharedMaterial);
        m.SetTexture("_BaseColorMap", DryTexture(m.GetTexture("_BaseColorMap")));
        m.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static ZoneTheme Theme()
    {
        const string path = ZoneFolder + "Gorge.asset";
        var t = AssetDatabase.LoadAssetAtPath<ZoneTheme>(path);
        if (t != null) return t;
        AssetDatabase.CopyAsset(ZoneFolder + "Dungeon_Hub.asset", path);
        t = AssetDatabase.LoadAssetAtPath<ZoneTheme>(path);
        var forest = AssetDatabase.LoadAssetAtPath<ZoneTheme>(ZoneFolder + "Zone2_Forest.asset");
        t.zoneName = "Gorge";
        t.displayNumber = "";
        // 낙엽 덮인 바위와 이끼 통나무를 빼고 맨 바위만, 더 크게
        t.wallRocks = t.wallRocks.Where(r => r.name.Contains("stones") && !r.name.EndsWith("Leaves")).ToArray();
        t.innerRocks = t.wallRocks;
        t.wallRockSize = new Vector2(5f, 10.5f);
        t.outerCover = t.outerCover.Where(r => r.name.Contains("bough") || r.name.Contains("branch") || r.name.Contains("dead_log")).ToArray();
        t.detailPlants = new GameObject[0];
        t.overheadParticles = new GameObject[0];
        t.groundParticles = t.groundParticles.Where(g => g.name.Contains("Fog")).ToArray();
        t.slopeRocks = forest.slopeRocks;
        t.waterMaterial = forest.waterMaterial;
        t.pondLayer = forest.pondLayer;
        t.pondStones = t.wallRocks;
        t.pondPlants = new GameObject[0];
        t.fogColor = new Color(0.1f, 0.125f, 0.18f);
        t.fogDensity = 0.013f;
        t.sunColor = new Color(0.55f, 0.66f, 0.95f);
        t.sunEuler = new Vector3(42f, 30f, 0f);
        EditorUtility.SetDirty(t);
        AssetDatabase.SaveAssets();
        return t;
    }

    // 이끼가 바위 그림에 칠해져 있음 → 색을 거의 뺀 사본 (알파의 매끈함은 그대로)
    static Texture2D DryTexture(Texture source)
    {
        const string path = ZoneFolder + "Gorge Region/Gorge_Rock.png";
        var made = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (made != null) return made;
        const int Res = 1024;
        RenderTexture rt = RenderTexture.GetTemporary(Res, Res, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB), before = RenderTexture.active;
        Graphics.Blit(source, rt);
        RenderTexture.active = rt;
        var t = new Texture2D(Res, Res, TextureFormat.RGBA32, false);
        t.ReadPixels(new Rect(0, 0, Res, Res), 0, 0);
        RenderTexture.active = before;
        RenderTexture.ReleaseTemporary(rt);
        Color32[] px = t.GetPixels32();
        for (int i = 0; i < px.Length; i++)
        {
            float g = px[i].r * 0.35f + px[i].g * 0.4f + px[i].b * 0.25f;
            px[i] = new Color32((byte)Mathf.Lerp(px[i].r, g, 0.9f), (byte)Mathf.Lerp(px[i].g, g, 0.9f), (byte)Mathf.Lerp(px[i].b, g, 0.9f), px[i].a);
        }
        t.SetPixels32(px);
        System.IO.File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void EnsureRobe()
    {
        foreach (string part in new[] { "_Top", "_Low" })
        {
            string path = GearFolder + "Robe_Storm" + part + ".mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) continue;
            AssetDatabase.CopyAsset(GearFolder + "Robe_Iron" + part + ".mat", path);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            m.SetColor("_BaseColor", part == "_Top" ? new Color(0.26f, 0.3f, 0.62f) : new Color(0.16f, 0.18f, 0.36f));
            EditorUtility.SetDirty(m);
        }
    }

    static AttackData Attack(string name, string source, AttackData next, System.Action<SerializedObject> first)
    {
        string path = EnemyFolder + name + ".asset";
        var data = AssetDatabase.LoadAssetAtPath<AttackData>(path);
        bool fresh = data == null;
        if (fresh)
        {
            AssetDatabase.CopyAsset(EnemyFolder + source + ".asset", path);
            data = AssetDatabase.LoadAssetAtPath<AttackData>(path);
        }
        var so = new SerializedObject(data);
        so.FindProperty("nextLight").objectReferenceValue = next;
        if (fresh) first(so);
        so.ApplyModifiedPropertiesWithoutUndo();
        return data;
    }

    static void EnsureBoss()
    {
        AttackData third = Attack("Storm_3", "Boss_Combo_4", null, a => { a.FindProperty("damage").floatValue = 26f; a.FindProperty("knockDown").boolValue = true; });
        AttackData second = Attack("Storm_2", "Boss_Combo_3", third, a => a.FindProperty("damage").floatValue = 17f);
        AttackData one = Attack("Storm_1", "Guardian_Attack", second, a => { a.FindProperty("damage").floatValue = 17f; a.FindProperty("stepDistance").floatValue = 1.1f; });

        string path = EnemyFolder + BossPrefab + ".asset";
        var data = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
        if (data == null)
        {
            AssetDatabase.CopyAsset(EnemyFolder + "Swordsman_Boss.asset", path);
            data = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
            var so = new SerializedObject(data);
            void F(string name, float v) => so.FindProperty(name).floatValue = v;
            so.FindProperty("displayName").stringValue = "철벽 강우";
            so.FindProperty("ironWall").boolValue = true;
            so.FindProperty("introPortal").boolValue = false;
            so.FindProperty("grabAttack").objectReferenceValue = null;
            so.FindProperty("waveAttack").objectReferenceValue = null;
            so.FindProperty("firstAttack").objectReferenceValue = one;
            F("maxHealth", 1000f);
            F("phase2Ratio", 0.7f);
            F("evadeChance", 0f);
            F("runSpeed", 3.6f);
            F("walkSpeed", 1.7f);
            F("windupTime", 0.5f);
            F("attackCooldown", 1.4f);
            F("guardAngle", 80f);
            F("maxPosture", 130f);
            F("leapCooldown", 11f);
            F("leapRadius", 3.6f);
            F("leapRecovery", 1.6f);
            // 천둥 부름
            so.FindProperty("rainCount").intValue = 5;
            F("rainCastTime", 1.3f);
            F("rainInterval", 1.15f);
            F("rainDelay", 1.15f);
            F("rainRadius", 2.4f);
            F("rainDamage", 17f);
            F("rainCooldown", 17f);
            // 철벽 돌진 (2페이즈): 한 번, 느리지만 넓게
            so.FindProperty("dashCount").intValue = 1;
            F("dashWindup", 0.85f);
            F("dashSpeed", 19f);
            F("dashWidth", 1.7f);
            F("dashDamage", 26f);
            F("dashRecovery", 1.8f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        string prefabPath = $"Assets/2.Model/Prefabs/{BossPrefab}.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) != null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefab("Swordsman_Boss"));
        go.name = BossPrefab;
        var e = new SerializedObject(go.GetComponent<EnemySwordsman>());
        e.FindProperty("data").objectReferenceValue = data;
        e.FindProperty("bodyTint").colorValue = new Color(0.62f, 0.6f, 0.58f);
        e.FindProperty("phase2Tint").colorValue = new Color(0.95f, 0.78f, 0.45f);
        e.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(go, prefabPath);
        Object.DestroyImmediate(go);
        AssetDatabase.SaveAssets();
    }
}
