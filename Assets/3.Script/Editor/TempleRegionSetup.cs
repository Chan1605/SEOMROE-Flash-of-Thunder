using System.Linq;
using UnityEditor;
using UnityEngine;
using static RegionBuilder;

// Tools/Setup/Temple Region — 불 꺼진 절(탐색형 지역) 씬 생성. 배치 값은 TempleMap, 만드는 일은 RegionBuilder
//  씬의 하늘과 빛은 '날이 밝은 뒤'의 모습. 어둠은 실행 중에 RegionDark가 덮음
//  처음 실행하면 테마 · 등지기 무명(데이터 · 공격 · 프리팹)과 헛것 · 등불 검 · 그림자 도포 재질도 만듦. 있는 것은 값을 덮지 않음 (다시 만들려면 지우고 실행)
public static class TempleRegionSetup
{
    const string ZoneFolder = "Assets/11.Data/Zone/", DataFolder = ZoneFolder + "Temple Region", EnemyFolder = "Assets/11.Data/Enemy/", GearFolder = "Assets/Resources/Gear/";
    const string MeshFolder = ZoneFolder + "Forest Look/Structures/", PrefabFolder = "Assets/2.Model/Prefabs/";
    const string BossPrefab = "Swordsman_Keeper", EchoPrefab = "Swordsman_Echo";
    static readonly string[] LowParts = { "bag", "belt", "belt1", "belt2", "fabric", "shirt1", "slips", "trousers1" };

    [MenuItem("Tools/Setup/Temple Region")]
    public static void Run()
    {
        if (!AssetDatabase.IsValidFolder(DataFolder)) AssetDatabase.CreateFolder(ZoneFolder.TrimEnd('/'), "Temple Region");
        EnsureGear();
        EnsureBoss();
        Build(new Plan
        {
            map = TempleMap.Map,
            theme = Theme(),
            data = DataFolder,
            prefix = "Temple",
            root = "Temple_Region",
            seed = 211,
            places = Places,
            boss = BossPrefab,
            fires = new[] { (TempleMap.Gate, -6f, -2f), (TempleMap.OneGate, 1.5f, 7.5f), (TempleMap.Quarters, 4.5f, -7f), (TempleMap.Hall, 9f, -8f) },
            probes = new[] { TempleMap.Village, TempleMap.OneGate, TempleMap.Hall, TempleMap.Yard },
            start = new Vector2(1f, -5f), startYaw = -30f, exit = new Vector2(6.5f, -5f),
            volume = "Forest_Volume",
            sky = new Color(1.15f, 1.06f, 1.08f), equator = new Color(0.86f, 0.77f, 0.72f), floor = new Color(0.4f, 0.34f, 0.3f), shadow = 0.75f,
            barrier = Barrier(),
            bank = 5.5f, bankNoise = 5f, bankWidth = 6f, hill = 6f, hillNoise = 9f, hillWidth = 24f, top = 70f, bottom = 12f,
            rocks = 230, rockGap = 4.6f, banks = 50, nearTrees = 560, farTrees = 300, cover = 620, grass = 0.55f,
        });
    }

    // ===== 장소마다 다른 모습 =====
    static void Places()
    {
        // 재 덮인 어귀
        Torii("Gate_Entrance", 0, TempleMap.Gate, 9.5f, 3.4f, false);
        Struct("Forest_Crate", TempleMap.Gate, 3.6f, 8.6f, 20f);
        Struct("Forest_Barrel", TempleMap.Gate, 5f, 8.2f, 0f);
        Struct("Broken_Torii", TempleMap.Gate, -7f, -7.5f, 40f, 3.5f);
        // 불탄 마을: 길을 가운데 두고 둘러선 집들. 셋은 다 타 버리고 둘은 그을리기만 함
        House(TempleMap.Village, -12.5f, 7f, 115f, true);
        House(TempleMap.Village, -4.5f, 15.5f, 170f, false);
        House(TempleMap.Village, 13f, 10f, 230f, true);
        House(TempleMap.Village, 0f, -15f, 5f, false);
        House(TempleMap.Village, -11f, -14.5f, 35f, true);
        Struct("Forest_Fence", TempleMap.Village, -16.5f, 1f, 90f);
        Struct("Forest_Barrel", TempleMap.Village, -9.5f, 12.5f, 0f);
        Struct("Forest_WoodPile", TempleMap.Village, 8.5f, 15.5f, 60f);
        Struct("Forest_Table", TempleMap.Village, -5f, 5f, 30f);
        // 말라붙은 논
        for (int i = 0; i < 4; i++) Struct("Forest_Scarecrow", TempleMap.Paddy, -9f + i * 6f, 9.5f - (i % 2) * 2.4f, 160f + i * 14f, 1f);
        Struct("Forest_Scarecrow", TempleMap.Paddy, 9f, -2f, 260f, 1f);
        foreach (float x in new[] { -11f, -8.5f }) Struct("Forest_Fence", TempleMap.Paddy, x, -6f - x * 0.3f, 60f);
        // 마른 우물
        Well(TempleMap.Map.spots[TempleMap.Well].at + new Vector2(-3f, -2.5f));
        Struct("Forest_Bench", TempleMap.Well, 8f, 8f, 230f);
        House(TempleMap.Well, 9.5f, -8.5f, 310f, true);
        Struct("Forest_Barrel", TempleMap.Well, -1f, -7f, 0f);
        // 이름 지운 사당
        Struct("Forest_Shrine", TempleMap.Nameless, -8f, 4f, 110f, 4.8f, 5.5f);
        Tablets(TempleMap.Nameless, 22, 6f, 10.5f);
        // 일주문
        MainGate(4, TempleMap.OneGate, 9f);
        Struct("Forest_Bench", TempleMap.OneGate, 8.5f, -4.5f, 290f);
        Struct("Forest_LanternPost", TempleMap.OneGate, -8f, -3f, 60f);
        Struct("Forest_Table", TempleMap.OneGate, 5.5f, 8f, 40f);
        // 종 떨어진 누각
        BellTower(TempleMap.Map.spots[TempleMap.Bell].at + new Vector2(6.5f, 6.5f), 225f);
        Struct("Forest_WoodPile", TempleMap.Bell, -10f, -4f, 80f);
        // 부도밭
        Stupas(TempleMap.Stupa, 13, 5.5f, 12f);
        Pagoda(TempleMap.Map.spots[TempleMap.Stupa].at + new Vector2(-7f, -7f), 3, 1f);
        // 불씨 움막
        Struct("Forest_House", TempleMap.Hut, 5f, -3.5f, 300f, 4.6f, 4.2f);
        Struct("Forest_WoodPile", TempleMap.Hut, -6f, 4f, 40f);
        // 빈 요사채
        House(TempleMap.Quarters, 11f, -0.5f, 270f, false);
        House(TempleMap.Quarters, -9.5f, -2.5f, 85f, false);
        Struct("Forest_Barrel", TempleMap.Quarters, -2f, 10.5f, 0f);
        Struct("Forest_Bench", TempleMap.Quarters, 1f, 10.5f, 180f);
        // 불 없는 법당
        TempleHall(TempleMap.Map.spots[TempleMap.Hall].at + new Vector2(2f, 13.5f), 188f, 1f);
        Pagoda(TempleMap.Map.spots[TempleMap.Hall].at + new Vector2(-11f, 5f), 5, 1.15f);
        Struct("Forest_Fence", TempleMap.Hall, 13f, 2f, 85f);
        // 등불 마당: 큰 법당과 계단
        TempleHall(TempleMap.Map.spots[TempleMap.Yard].at + new Vector2(0f, 20.5f), 180f, 1.35f);
        foreach (float s in new[] { -1f, 1f })
        {
            Pagoda(TempleMap.Map.spots[TempleMap.Yard].at + new Vector2(s * 17.5f, 6f), 5, 1.25f);
            Struct("Forest_LanternPost", TempleMap.Yard, s * 13f, 14.5f, 0f);
        }
    }

    static Vector2 Around(int spot, float from, float to)
    {
        float a = RangeF(0f, Mathf.PI * 2f);
        return TempleMap.Map.spots[spot].at + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * RangeF(from, to);
    }

    static bool OnTrail(Vector2 p)
    {
        TempleMap.Map.Edge(p.x, p.y, out _, out float trail);
        return trail < 1f;
    }

    static bool NearLamp(Vector2 p)
    {
        for (int i = 0; i < TempleMap.Map.lamps.Length; i++) if ((TempleMap.Map.LampAt(i) - p).magnitude < 2.4f) return true;
        return false;
    }

    static Transform Place(string name, Vector2 at, float yaw, float keep, float scale = 1f)
    {
        var t = new GameObject(name).transform;
        t.SetParent(root, false);
        t.SetPositionAndRotation(OnGround(at), Quaternion.Euler(0f, yaw, 0f));
        t.localScale = Vector3.one * scale;
        Block(at, keep * scale);
        return t;
    }

    static void Shape(Transform parent, string name, Mesh mesh, Vector3 pos, Vector3 scale, Material mat, bool collider = false, Vector3 euler = default)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    static Mesh Built(string name) => AssetDatabase.LoadAssetAtPath<Mesh>(MeshFolder + name + ".asset");

    static void Ember(Transform parent, Vector3 at, float power)
    {
        Box(parent, "Ember", at, new Vector3(RangeF(0.5f, 0.9f), 0.06f, RangeF(0.4f, 0.7f)), Mat("Ember"), false, PrimitiveType.Cube, new Vector3(RangeF(-8f, 8f), RangeF(0f, 90f), RangeF(-8f, 8f)));
        var l = new GameObject("EmberLight").AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.localPosition = at + Vector3.up * 0.7f;
        l.type = LightType.Point;
        l.color = new Color(1f, 0.36f, 0.14f);
        l.range = 5.5f;
        l.intensity = power;
        l.shadows = LightShadows.None;
    }

    // 집: burnt면 기둥 몇 개와 주저앉은 지붕만 남음, 아니면 그을린 채 서 있음
    static void House(int spot, float x, float z, float yaw, bool burnt)
    {
        Vector2 at = TempleMap.Map.spots[spot].at + new Vector2(x, z);
        if (!burnt)
        {
            GameObject house = StructAt("Forest_House", at, yaw, 5f);
            foreach (Light l in house.GetComponentsInChildren<Light>(true)) l.gameObject.SetActive(false);
            foreach (Renderer r in house.GetComponentsInChildren<Renderer>())
                r.sharedMaterials = r.sharedMaterials.Select(m => m == null ? m : m.name.StartsWith("Plaster") ? Soot() : m.name.StartsWith("Paper") ? Dark() : m).ToArray();
            return;
        }
        Material wood = Mat("Charred"), stone = Mat("Torii_Stone"), roof = Mat("Shrine_Roof");
        Transform t = Place("BurntHouse", at, yaw, 4.6f);
        Box(t, "Foundation", new Vector3(0f, 0.05f, 0f), new Vector3(7.4f, 0.7f, 5.4f), stone, true);
        for (int i = 0; i < 6; i++)
        {
            float px = (i % 3 - 1) * 3.4f, pz = i < 3 ? -2.4f : 2.4f, h = RangeF(0.9f, 3.3f);
            Box(t, "Post", new Vector3(px, 0.3f + h * 0.5f, pz), new Vector3(0.24f, h, 0.24f), wood, true, PrimitiveType.Cube, new Vector3(RangeF(-7f, 7f), RangeF(0f, 30f), RangeF(-7f, 7f)));
        }
        Box(t, "Wall", new Vector3(-0.4f, 1.1f, -2.4f), new Vector3(3f, 1.5f, 0.14f), Soot(), true, PrimitiveType.Cube, new Vector3(-6f, 0f, 3f));
        Box(t, "Wall", new Vector3(3.4f, 0.9f, -0.7f), new Vector3(0.14f, 1.2f, 2.4f), Soot(), true, PrimitiveType.Cube, new Vector3(0f, 0f, -5f));
        Shape(t, "RoofFallen", Built("House_Roof"), new Vector3(-0.7f, -2.95f, 0.5f), new Vector3(0.74f, 1f, 0.78f), roof, true, new Vector3(4f, 7f, -7f));
        for (int i = 0; i < 6; i++)
            Box(t, "Rafter", new Vector3(RangeF(-3f, 3f), RangeF(0.7f, 1.7f), RangeF(-1.6f, 2.6f)), new Vector3(0.17f, 0.17f, RangeF(2.4f, 4.6f)), wood, false, PrimitiveType.Cube, new Vector3(RangeF(-34f, 34f), RangeF(0f, 180f), 0f));
        Ember(t, new Vector3(1.9f, 0.45f, 1.9f), RangeF(2.4f, 4f));
        Ember(t, new Vector3(-2.7f, 0.45f, -1.4f), RangeF(1.6f, 3f));
    }

    static void Well(Vector2 at)
    {
        Material stone = Mat("Torii_Stone"), wood = Mat("Charred");
        Transform t = Place("DryWell", at, 25f, 2.2f);
        Shape(t, "Ring", Lathe("Temple_Well", 20, false, (1.15f, -0.4f), (1.22f, 0.7f), (1.28f, 0.75f), (1.28f, 0.9f), (0.86f, 0.9f), (0.86f, -0.4f)), Vector3.zero, Vector3.one, stone, true);
        Box(t, "Dark", new Vector3(0f, 0.25f, 0f), new Vector3(1.75f, 0.02f, 1.75f), Dark(), false, PrimitiveType.Cylinder);
        Box(t, "Post", new Vector3(-1.35f, 1.3f, 0f), new Vector3(0.18f, 2.7f, 0.18f), wood, true);
        Box(t, "Post", new Vector3(1.35f, 0.8f, 0f), new Vector3(0.18f, 1.6f, 0.18f), wood, true, PrimitiveType.Cube, new Vector3(0f, 0f, -8f));
        Box(t, "Beam", new Vector3(0.1f, 2f, 0f), new Vector3(3.1f, 0.15f, 0.15f), wood, false, PrimitiveType.Cube, new Vector3(0f, 0f, -24f));
        Box(t, "Rope", new Vector3(-0.35f, 1.55f, 0f), new Vector3(0.05f, 0.65f, 0.05f), Mat("Straw_Rope"), false, PrimitiveType.Cylinder);
        Box(t, "Bucket", new Vector3(1.7f, 0.2f, 1.2f), new Vector3(0.45f, 0.22f, 0.45f), Mat("Wood_Natural"), false, PrimitiveType.Cylinder, new Vector3(78f, 30f, 0f));
    }

    // 긁힌 위패들
    static void Tablets(int spot, int count, float from, float to)
    {
        var group = new GameObject("Tablets").transform;
        group.SetParent(root, false);
        for (int i = 0, tries = 0; i < count && tries < count * 20; tries++)
        {
            Vector2 p = Around(spot, from, to);
            if (OnTrail(p) || NearLamp(p)) continue;
            i++;
            var s = new GameObject("Tablet").transform;
            s.SetParent(group, false);
            float high = RangeF(0.6f, 1.15f);
            s.SetPositionAndRotation(OnGround(p), Quaternion.Euler(RangeF(-14f, 10f), RangeF(0f, 360f), RangeF(-12f, 12f)));
            Box(s, "Foot", new Vector3(0f, 0.08f, 0f), new Vector3(0.44f, 0.16f, 0.3f), Mat("Torii_Stone"), false);
            Box(s, "Board", new Vector3(0f, high * 0.5f + 0.1f, 0f), new Vector3(0.28f, high, 0.07f), Mat(i % 3 == 0 ? "Charred" : "Wood_Natural"), false);
            for (int k = 0; k < 2; k++) Box(s, "Scratch", new Vector3(RangeF(-0.04f, 0.04f), high * RangeF(0.4f, 0.8f), 0.037f), new Vector3(0.018f, high * 0.4f, 0.01f), Mat("Plaster"), false, PrimitiveType.Cube, new Vector3(0f, 0f, RangeF(-45f, 45f)));
        }
    }

    // 일주문: 두 기둥에 큰 지붕을 인 문. 길을 가로질러 섬
    static void MainGate(int trail, int spot, float radius)
    {
        Vector2 p = TempleMap.Map.EdgeOf(TempleMap.Map.trails[trail], spot, radius, out Vector2 f);
        Transform t = Place("OnePillarGate", p, Yaw(f), 4f);
        Material red = Mat("Torii_Lacquer"), stone = Mat("Torii_Stone"), black = Mat("Torii_Black");
        foreach (float s in new[] { -1f, 1f })
        {
            Box(t, "Base", new Vector3(s * 4f, 0.15f, 0f), new Vector3(1.1f, 0.8f, 1.1f), stone, true);
            Box(t, "Pillar", new Vector3(s * 4f, 2.6f, 0f), new Vector3(0.62f, 2.5f, 0.62f), red, true, PrimitiveType.Cylinder);
            Box(t, "Bracket", new Vector3(s * 4f, 4.7f, 0f), new Vector3(1.3f, 0.3f, 1.3f), black, false);
        }
        Box(t, "Beam", new Vector3(0f, 4.35f, 0f), new Vector3(10f, 0.42f, 0.4f), red, false);
        Box(t, "BeamTop", new Vector3(0f, 5f, 0f), new Vector3(10.4f, 0.3f, 0.9f), black, false);
        Box(t, "Plaque", new Vector3(0f, 4.72f, -0.32f), new Vector3(2.3f, 0.8f, 0.1f), black, false, PrimitiveType.Cube, new Vector3(-10f, 0f, 0f));
        Shape(t, "Roof", Built("House_Roof"), new Vector3(0f, 0.25f, 0f), new Vector3(1.5f, 1.35f, 0.75f), Mat("Shrine_Roof"));
    }

    // 종 떨어진 누각: 네 기둥과 지붕은 서 있고, 종은 바닥을 뚫고 비스듬히 박힘
    static void BellTower(Vector2 at, float yaw)
    {
        Material red = Mat("Torii_Lacquer"), stone = Mat("Torii_Stone"), black = Mat("Torii_Black");
        Transform t = Place("BellTower", at, yaw, 5f);
        Box(t, "Platform", new Vector3(0f, 0.1f, 0f), new Vector3(7.4f, 1f, 7.4f), stone, true);
        Box(t, "Step", new Vector3(0f, 0.05f, 4f), new Vector3(2.4f, 0.55f, 0.8f), stone, true);
        for (int i = 0; i < 4; i++)
            Box(t, "Post", new Vector3(i % 2 == 0 ? -2.8f : 2.8f, 2.6f, i < 2 ? -2.8f : 2.8f), new Vector3(0.42f, 2.2f, 0.42f), i == 3 ? Mat("Charred") : red, true, PrimitiveType.Cylinder, new Vector3(0f, 0f, i == 3 ? 5f : 0f));
        foreach (float s in new[] { -2.8f, 2.8f })
        {
            Box(t, "Beam", new Vector3(0f, 4.6f, s), new Vector3(6.4f, 0.34f, 0.34f), black, false);
            Box(t, "Beam", new Vector3(s, 4.6f, 0f), new Vector3(0.34f, 0.34f, 6.4f), black, false);
        }
        Box(t, "BrokenBeam", new Vector3(0.9f, 1.6f, -0.4f), new Vector3(0.36f, 0.36f, 4.6f), Mat("Charred"), true, PrimitiveType.Cube, new Vector3(33f, 62f, 0f));
        Shape(t, "Roof", Built("Forest_Shrine_Roof"), new Vector3(0f, -0.1f, 0f), new Vector3(1.22f, 1.12f, 1.22f), Mat("Shrine_Roof"), false, new Vector3(0f, 0f, 2.5f));
        Mesh bell = Lathe("Temple_Bell", 28, true, (0.94f, 0f), (1.02f, 0.03f), (1.02f, 0.2f), (0.95f, 0.26f), (0.92f, 0.9f), (0.86f, 1.5f), (0.9f, 1.54f), (0.9f, 1.66f), (0.8f, 1.72f), (0.55f, 1.98f), (0f, 2.06f));
        Shape(t, "Bell", bell, new Vector3(-0.5f, 0.35f, 0.5f), Vector3.one * 1.25f, Bronze(), true, new Vector3(16f, 20f, -11f));
    }

    // 돌탑: 층마다 몸돌 + 지붕돌, 갈수록 작아짐
    static void Pagoda(Vector2 at, int floors, float scale)
    {
        Material stone = Mat("Torii_Stone");
        Mesh cap = Built("Lantern_Cap");
        Transform t = Place("Pagoda", at, RangeF(-4f, 4f), 2.2f, scale);
        Box(t, "Base", new Vector3(0f, 0.05f, 0f), new Vector3(2.6f, 0.7f, 2.6f), stone, true);
        Box(t, "Base2", new Vector3(0f, 0.6f, 0f), new Vector3(2f, 0.5f, 2f), stone, true);
        float y = 0.85f, w = 1.45f;
        for (int i = 0; i < floors; i++)
        {
            float h = i == 0 ? 1.15f : 0.55f * Mathf.Pow(0.93f, i);
            Box(t, "Body", new Vector3(0f, y + h * 0.5f, 0f), new Vector3(w, h, w), stone, true);
            y += h;
            Box(t, "Eave", new Vector3(0f, y + 0.05f, 0f), new Vector3(w * 1.55f, 0.1f, w * 1.55f), stone, false);
            Shape(t, "Cap", cap, new Vector3(0f, y + 0.1f, 0f), new Vector3(w * 1.75f, 1.05f, w * 1.75f), stone);
            y += 0.34f;
            w *= 0.84f;
        }
        Shape(t, "Finial", Lathe("Temple_Finial", 14, true, (0.16f, 0f), (0.2f, 0.12f), (0.09f, 0.2f), (0.17f, 0.32f), (0.08f, 0.42f), (0.12f, 0.54f), (0f, 0.8f)), new Vector3(0f, y, 0f), Vector3.one, stone);
    }

    // 부도: 연꽃 받침 위의 종 모양 돌
    static void Stupas(int spot, int count, float from, float to)
    {
        Material stone = Mat("Torii_Stone");
        Mesh body = Lathe("Temple_Stupa", 18, true, (0.62f, 0f), (0.62f, 0.2f), (0.46f, 0.28f), (0.6f, 0.44f), (0.44f, 0.52f), (0.58f, 0.85f), (0.52f, 1.3f), (0.3f, 1.55f), (0.62f, 1.62f), (0.56f, 1.74f), (0.2f, 1.92f), (0.15f, 2.05f), (0.2f, 2.18f), (0f, 2.36f));
        for (int i = 0, tries = 0; i < count && tries < count * 30; tries++)
        {
            Vector2 p = Around(spot, from, to);
            if (OnTrail(p) || NearLamp(p) || (p - TempleMap.Map.spots[spot].at - new Vector2(-7f, -7f)).magnitude < 4f || (p - TempleMap.Map.spots[spot].at - new Vector2(-9f, 6f)).magnitude < 2.6f) continue;
            i++;
            float size = RangeF(0.75f, 1.15f);
            Transform t = Place("Stupa", p, RangeF(0f, 360f), 1.1f, size);
            Shape(t, "Body", body, new Vector3(0f, -0.06f, 0f), Vector3.one, stone, false, new Vector3(RangeF(-5f, 5f), 0f, RangeF(-5f, 5f)));
            var c = t.gameObject.AddComponent<CapsuleCollider>();
            c.radius = 0.55f;
            c.height = 2.3f;
            c.center = Vector3.up * 1.1f;
        }
    }

    // 법당: 돌 기단 · 붉은 기둥 · 두 겹 지붕. 문은 닫혀 있고 창살 안이 캄캄함
    static void TempleHall(Vector2 at, float yaw, float scale)
    {
        Material red = Mat("Torii_Lacquer"), stone = Mat("Torii_Stone"), black = Mat("Torii_Black"), wood = Mat("Wood_Natural"), roof = Mat("Shrine_Roof");
        Transform t = Place("TempleHall", at, yaw, 7.4f, scale);
        Box(t, "Platform", new Vector3(0f, 0f, 0f), new Vector3(13f, 2f, 9f), stone, true);
        for (int i = 0; i < 3; i++) Box(t, "Step", new Vector3(0f, 0.1f + 0.25f * (2 - i) - 0.25f, 4.75f + i * 0.4f), new Vector3(3.6f, 0.75f, 0.42f), stone, true);
        Box(t, "Body", new Vector3(0f, 2.75f, -0.5f), new Vector3(9.6f, 3.5f, 5.6f), Soot(), true);
        for (int i = 0; i < 6; i++)
        {
            float x = -5.25f + i * 2.1f;
            Box(t, "Pillar", new Vector3(x, 2.75f, 3.1f), new Vector3(0.42f, 1.8f, 0.42f), red, true, PrimitiveType.Cylinder);
            if (i == 5) break;
            Box(t, "Door", new Vector3(x + 1.05f, 2.35f, 2.33f), new Vector3(1.62f, 2.7f, 0.08f), Dark(), false);
            for (int k = 0; k < 4; k++) Box(t, "Lattice", new Vector3(x + 0.42f + k * 0.42f, 2.35f, 2.39f), new Vector3(0.05f, 2.7f, 0.05f), wood, false);
            foreach (float y in new[] { 1.4f, 2.4f, 3.4f }) Box(t, "Lattice", new Vector3(x + 1.05f, y, 2.39f), new Vector3(1.62f, 0.05f, 0.05f), wood, false);
        }
        Box(t, "Beam", new Vector3(0f, 4.6f, 3.1f), new Vector3(11.3f, 0.36f, 0.36f), black, false);
        Box(t, "BeamBack", new Vector3(0f, 4.6f, -0.5f), new Vector3(10.6f, 0.3f, 6.2f), black, false);
        Mesh tiles = Built("House_Roof");
        Shape(t, "Roof", tiles, new Vector3(0f, 0.35f, 0.3f), new Vector3(1.72f, 1.38f, 1.62f), roof);
        Box(t, "Upper", new Vector3(0f, 6.7f, 0.2f), new Vector3(6.4f, 1.3f, 3.4f), red, false);
        Shape(t, "RoofUpper", tiles, new Vector3(0f, 1.95f, 0.2f), new Vector3(1.15f, 1.62f, 1.05f), roof);
        Box(t, "Ridge", new Vector3(0f, 9.75f, 0.2f), new Vector3(5.6f, 0.34f, 0.4f), black, false);
        foreach (float s in new[] { -2.8f, 2.8f }) Box(t, "RidgeEnd", new Vector3(s, 9.95f, 0.2f), new Vector3(0.36f, 0.7f, 0.42f), black, false, PrimitiveType.Cube, new Vector3(0f, 0f, s > 0f ? -18f : 18f));
        Box(t, "Plaque", new Vector3(0f, 4.95f, 3.45f), new Vector3(2.6f, 0.95f, 0.1f), black, false, PrimitiveType.Cube, new Vector3(12f, 0f, 0f));
    }

    // 옆모습(반지름, 높이)을 돌려 만든 그릇 모양. 꺾인 곳은 각지게 보이도록 면마다 점을 따로 둠
    static Mesh Lathe(string name, int around, bool closed, params (float r, float y)[] line)
    {
        string path = DataFolder + "/" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        var verts = new System.Collections.Generic.List<Vector3>();
        var normals = new System.Collections.Generic.List<Vector3>();
        var uvs = new System.Collections.Generic.List<Vector2>();
        var tris = new System.Collections.Generic.List<int>();
        for (int s = 0; s + 1 < line.Length; s++)
        {
            Vector2 d = new Vector2(line[s + 1].r - line[s].r, line[s + 1].y - line[s].y).normalized;
            int at = verts.Count;
            for (int i = 0; i <= around; i++)
            {
                float a = i * Mathf.PI * 2f / around, c = Mathf.Cos(a), n = Mathf.Sin(a);
                foreach (int k in new[] { s, s + 1 })
                {
                    verts.Add(new Vector3(c * line[k].r, line[k].y, n * line[k].r));
                    normals.Add(new Vector3(c * d.y, -d.x, n * d.y));
                    uvs.Add(new Vector2(i * 3f / around, line[k].y + line[k].r * 0.5f));
                }
                if (i == around) break;
                int v = at + i * 2;
                tris.AddRange(new[] { v, v + 1, v + 2, v + 2, v + 1, v + 3 });
            }
        }
        mesh = new Mesh { name = name };
        mesh.SetVertices(verts);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    // ===== 재질 · 테마 =====
    static Material Made(string folder, string name, System.Func<Material> make)
    {
        string path = folder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        AssetDatabase.CreateAsset(make(), path);
        return AssetDatabase.LoadAssetAtPath<Material>(path);
    }

    static Material Flat(Color color, float metal, float smooth)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", smooth);
        return m;
    }

    static Material Tinted(Material source, Color color)
    {
        var m = new Material(source);
        m.SetColor("_BaseColor", color);
        return m;
    }

    static Material Soot() => Made(DataFolder, "Temple_Soot", () => Tinted(Mat("Plaster"), new Color(0.3f, 0.27f, 0.25f)));
    static Material Dark() => Made(DataFolder, "Temple_Dark", () => Flat(new Color(0.012f, 0.011f, 0.011f), 0f, 0.15f));
    static Material Bronze() => Made(DataFolder, "Temple_Bronze", () => Flat(new Color(0.2f, 0.27f, 0.2f), 0.75f, 0.42f));

    static Material Barrier() => Made(DataFolder, "Temple_Barrier", () => Tinted(AssetDatabase.LoadAssetAtPath<Material>("Assets/6.Materials/Zone_Barrier.mat"), new Color(0.24f, 0.05f, 0.05f, 0.5f)));

    static ZoneTheme Theme()
    {
        const string path = ZoneFolder + "Temple.asset";
        var t = AssetDatabase.LoadAssetAtPath<ZoneTheme>(path);
        if (t != null) return t;
        AssetDatabase.CopyAsset(ZoneFolder + "Zone3_Temple.asset", path);
        t = AssetDatabase.LoadAssetAtPath<ZoneTheme>(path);
        t.zoneName = "Temple";
        t.displayNumber = "";
        t.displayName = "불 꺼진 절";
        t.overheadParticles = new GameObject[0];
        t.groundParticles = new GameObject[0]; // 빛을 안 받는 안개 조각이라 어둠 속에서 회색 덩어리로 보임
        t.treeHeight = new Vector2(11f, 18f);
        t.waterMaterial = AssetDatabase.LoadAssetAtPath<ZoneTheme>(ZoneFolder + "Zone2_Forest.asset").waterMaterial;
        // 새벽: 낮은 해와 옅은 안개
        t.skybox = AssetDatabase.LoadAssetAtPath<Material>(ZoneFolder + "Forest Look/Forest_Sky_Dusk.mat");
        t.fogColor = new Color(0.66f, 0.55f, 0.52f);
        t.fogDensity = 0.011f;
        t.sunColor = new Color(1f, 0.79f, 0.6f);
        t.sunEuler = new Vector3(24f, -68f, 0f);
        EditorUtility.SetDirty(t);
        AssetDatabase.SaveAssets();
        return t;
    }

    static void Copy(string from, string to, Color color, Color? glow = null)
    {
        string path = GearFolder + to + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null) return;
        AssetDatabase.CopyAsset(GearFolder + from + ".mat", path);
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        m.SetColor("_BaseColor", color);
        if (glow != null)
        {
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor("_EmissionColor", glow.Value);
        }
        EditorUtility.SetDirty(m);
    }

    static void EnsureGear()
    {
        Copy("Sword_Storm", "Sword_Lamp", new Color(1f, 0.72f, 0.45f), new Color(1.5f, 0.5f, 0.12f));
        Copy("Robe_Iron_Top", "Robe_Shade_Top", new Color(0.3f, 0.24f, 0.4f));
        Copy("Robe_Iron_Low", "Robe_Shade_Low", new Color(0.18f, 0.15f, 0.24f));
        Copy("Robe_Iron_Top", "Robe_Keeper_Top", new Color(1.9f, 1.75f, 1.5f)); // 재 묻은 승복 (보스 전용)
        Copy("Robe_Iron_Low", "Robe_Keeper_Low", new Color(0.62f, 0.4f, 0.28f));
    }

    // ===== 보스 =====
    static AttackData Attack(string name, string source, AttackData next, float damage, System.Action<SerializedObject> more = null)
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
        if (fresh)
        {
            so.FindProperty("damage").floatValue = damage;
            more?.Invoke(so);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        return data;
    }

    static EnemyData Data(string name, string source, System.Action<SerializedObject> values)
    {
        string path = EnemyFolder + name + ".asset";
        var data = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
        if (data != null) return data;
        AssetDatabase.CopyAsset(EnemyFolder + source + ".asset", path);
        data = AssetDatabase.LoadAssetAtPath<EnemyData>(path);
        var so = new SerializedObject(data);
        values(so);
        so.ApplyModifiedPropertiesWithoutUndo();
        return data;
    }

    static void F(SerializedObject so, string name, float v) => so.FindProperty(name).floatValue = v;

    static GameObject Body(string name, string source, EnemyData data, System.Action<SerializedObject> values)
    {
        GameObject made = Prefab(name);
        if (made != null) return made;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefab(source));
        go.name = name;
        go.transform.localScale = Prefab("Swordsman_Boss").transform.localScale * 0.94f; // 흑뢰보다 조금 작고, 헛것과 같은 키
        var e = new SerializedObject(go.GetComponent<EnemySwordsman>());
        e.FindProperty("data").objectReferenceValue = data;
        e.FindProperty("bodyTint").colorValue = new Color(1.1f, 1.08f, 1.05f);
        values(e);
        e.ApplyModifiedPropertiesWithoutUndo();
        var top = AssetDatabase.LoadAssetAtPath<Material>(GearFolder + "Robe_Keeper_Top.mat");
        var low = AssetDatabase.LoadAssetAtPath<Material>(GearFolder + "Robe_Keeper_Low.mat");
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (r.name == "hakama" || r.name == "hat") r.sharedMaterial = top;
            else if (System.Array.IndexOf(LowParts, r.name) >= 0) r.sharedMaterial = low;
            if (r.name == "hat" || r.name == "fabric") r.gameObject.SetActive(true); // 삿갓을 눌러쓴 스님
        }
        made = PrefabUtility.SaveAsPrefabAsset(go, PrefabFolder + name + ".prefab");
        Object.DestroyImmediate(go);
        return made;
    }

    static void EnsureBoss()
    {
        AttackData third = Attack("Keeper_3", "Boss_Combo_4", null, 24f, a => a.FindProperty("knockDown").boolValue = true);
        AttackData second = Attack("Keeper_2", "Elite_Attack_2", third, 14f);
        AttackData one = Attack("Keeper_1", "Elite_Attack_1", second, 15f);
        AttackData slash = Attack("Echo_Slash", "Shade_Strike", null, 13f);

        EnemyData echo = Data(EchoPrefab, "Swordsman", d =>
        {
            F(d, "maxHealth", 10f); F(d, "attackPower", 1.2f); F(d, "runSpeed", 5f); F(d, "detectRange", 40f); F(d, "attackRange", 2.6f);
            F(d, "windupTime", 0.55f); F(d, "attackCooldown", 1.8f); F(d, "evadeChance", 0f); F(d, "punishChance", 0f); F(d, "lungeChance", 0.7f);
            d.FindProperty("firstAttack").objectReferenceValue = slash;
            d.FindProperty("parryTell").boolValue = true;
            d.FindProperty("xpReward").intValue = 0;
        });
        EnemyData boss = Data(BossPrefab, "Swordsman_Boss", d =>
        {
            d.FindProperty("displayName").stringValue = "등지기 무명";
            d.FindProperty("lampkeeper").boolValue = true;
            d.FindProperty("introPortal").boolValue = false;
            d.FindProperty("grabAttack").objectReferenceValue = null;
            d.FindProperty("leapAttack").objectReferenceValue = null;
            d.FindProperty("firstAttack").objectReferenceValue = one;
            d.FindProperty("dashCount").intValue = 0;
            d.FindProperty("rainCount").intValue = 0;
            F(d, "maxHealth", 1050f); F(d, "phase2Ratio", 0.75f); F(d, "maxPosture", 120f); F(d, "evadeChance", 0f);
            F(d, "runSpeed", 5.2f); F(d, "walkSpeed", 2.1f); F(d, "windupTime", 0.45f); F(d, "attackCooldown", 1.15f);
            F(d, "waveCooldown", 7f); F(d, "waveMinDistance", 6f); F(d, "waveDamage", 15f);
        });
        Body(EchoPrefab, "Swordsman", echo, e => e.FindProperty("showWindupTell").boolValue = false);
        GameObject keeper = Prefab(BossPrefab);
        if (keeper == null)
            Body(BossPrefab, "Swordsman_Boss", boss, e =>
            {
                e.FindProperty("phase2Tint").colorValue = new Color(1.25f, 0.92f, 0.7f);
                e.FindProperty("echoPrefab").objectReferenceValue = Prefab(EchoPrefab);
            });
        AssetDatabase.SaveAssets();
    }
}
