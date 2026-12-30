using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// 탐색형 지역 씬 생성 공용 부분. 지역마다 Plan(값)과 장소 꾸미기만 다름: ForestRegionSetup(산문 숲) · GorgeRegionSetup(뇌운 협곡)
//  배치 값은 전부 RegionMap. 여기는 그 값으로 지형 · 나무와 바위 · 소품 · 결계 · 적이 다닐 길(NavMesh)을 만들고 진행기를 연결
//  걸을 수 있는 곳 = Edge <= 0. 바깥은 가파른 둑 → 언덕, 둑 위 3.6m에 투명 벽. 다시 실행해도 됨 (본편 InGame은 복사만 하고 안 건드림)
public static class RegionBuilder
{
    public class Plan
    {
        public RegionMap map;
        public ZoneTheme theme;
        public string data, prefix;              // 지형 · 벽 · 길 데이터를 넣는 폴더와 이름 앞머리
        public string root;
        public int seed = 77;
        public Action places;                    // 장소마다 다른 모습
        public (int spot, float x, float z)[] fires;
        public string boss;                      // 전용 보스 프리팹
        public int[] probes;
        public Vector2 start = new Vector2(0f, -4f), exit = new Vector2(-6f, -5f);
        public float startYaw;
        public string volume = "Forest_Volume";
        public Color sky = new Color(0.86f, 0.98f, 1.06f), equator = new Color(0.62f, 0.68f, 0.64f), floor = new Color(0.32f, 0.28f, 0.22f);
        // 둑과 언덕: 높이(밑값 · 노이즈) · 폭
        public float bank = 4.5f, bankNoise = 5f, bankWidth = 6.5f, hill = 3f, hillNoise = 7f, hillWidth = 26f;
        public float top = 48f, bottom = 10f;    // 지형 높이 범위 · 0보다 아래로 파는 깊이
        public int rocks = 260, banks = 60, nearTrees = 780, farTrees = 420, cover = 1000;
        public float rockGap = 4.4f, grass = 1f;
        public Material barrier;                 // 보스 결계 (없으면 본편과 같은 것)
        public Material rock, stone;             // 바위 재질 바꾸기 (이끼 없는 마른 바위) · 뇌석 몸
        public int crags, spires;                // 절벽 면에 박힌 바위 · 언덕 위 돌기둥
        public float shadow = 1f;                // 달빛 그림자 세기
        public bool bare;                        // 잎 없는 나무 (벼락 맞은 협곡)
    }

    const string Structures = "Assets/11.Data/Zone/Forest Look/Structures/";
    const string PrefabFolder = "Assets/2.Model/Prefabs/";
    const float WallAt = 3.6f, Cell = 40f;
    const float Extent = 260f, Half = Extent * 0.5f;
    const int GridRes = 261; // 1m 간격

    static Plan plan;
    static RegionMap map;
    static System.Random rng;
    static ZoneTheme theme;
    static Terrain terrain;
    public static Transform root { get; private set; }
    static float[,] edge, spotEdge, trailEdge, ground; // [z, x]
    static readonly Dictionary<GameObject, Bounds> sizes = new Dictionary<GameObject, Bounds>();
    static readonly Dictionary<string, Transform> cells = new Dictionary<string, Transform>();
    static readonly List<Vector3> blocked = new List<Vector3>(); // 구조물 자리 (x, z, 반지름)

    public static void Build(Plan p)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (p.theme == null) { Debug.LogError("[Region] 지역 테마가 없습니다."); return; }
        plan = p;
        map = p.map;
        theme = p.theme;
        string path = $"Assets/1.Scene/{map.scene}.unity";
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null && !AssetDatabase.CopyAsset(TutorialSceneSetup.SourceScenePath, path))
        {
            Debug.LogError("[Region] 본편 씬을 복사하지 못했습니다.");
            return;
        }
        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        if (scene.path != path) return;
        if (!AssetDatabase.IsValidFolder(plan.data)) AssetDatabase.CreateFolder("Assets/11.Data/Zone", plan.data.Substring(plan.data.LastIndexOf('/') + 1));

        rng = new System.Random(plan.seed);
        sizes.Clear();
        cells.Clear();
        blocked.Clear();
        ClearScene(scene);
        root = new GameObject(plan.root).transform;

        Sample();
        BuildTerrain();
        BuildWall();
        BuildPond();
        RegionDirector director = BuildPlaces();
        PlantForest();
        ClearTrails();
        Atmosphere();
        Bake(director);
        PlaceStart();
        PlaceExit();
        TutorialSceneSetup.EnsureRecordingMode();
        AddToBuild(path);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Region] {map.title} 생성 완료 · 장소 {map.spots.Length} · 길 {map.trails.Length} · 소품 칸 {cells.Count} → {path}");
    }

    static void ClearScene(Scene scene)
    {
        TutorialSceneSetup.RemoveMainContent("");
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == plan.root || go.name == "Forest_Region" || go.name == "Shrines" || go.name == "DungeonEntrance" || go.name == "ProbeVolumePerSceneData") Object.DestroyImmediate(go);
        Lightmapping.lightingDataAsset = null; // 본편 지형에 맞춘 간접광은 쓰지 않음
    }

    // ===== 지형 =====
    static void Sample()
    {
        edge = new float[GridRes, GridRes];
        spotEdge = new float[GridRes, GridRes];
        trailEdge = new float[GridRes, GridRes];
        ground = new float[GridRes, GridRes];
        for (int z = 0; z < GridRes; z++)
        for (int x = 0; x < GridRes; x++)
        {
            edge[z, x] = map.Edge(x - Half, z - Half, out spotEdge[z, x], out trailEdge[z, x]);
            ground[z, x] = map.Ground(x - Half, z - Half);
        }
    }

    static float Read(float[,] grid, float x, float z)
    {
        float fx = Mathf.Clamp(x + Half, 0f, GridRes - 1.001f), fz = Mathf.Clamp(z + Half, 0f, GridRes - 1.001f);
        int ix = (int)fx, iz = (int)fz;
        float a = Mathf.Lerp(grid[iz, ix], grid[iz, ix + 1], fx - ix), b = Mathf.Lerp(grid[iz + 1, ix], grid[iz + 1, ix + 1], fx - ix);
        return Mathf.Lerp(a, b, fz - iz);
    }

    static float EdgeAt(Vector2 p) => Read(edge, p.x, p.y);

    static float Height(float x, float z)
    {
        float e = Read(edge, x, z), h = Read(ground, x, z);
        float n = Mathf.PerlinNoise(x * 0.045f + 7.1f, z * 0.045f + 3.9f);
        float pond = map.pondRadius > 0f ? (new Vector2(x, z) - map.pondCenter).magnitude / map.pondRadius : 9f;
        h -= map.pondDepth * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.15f, pond)));
        h += (Mathf.PerlinNoise(x * 0.3f + 50f, z * 0.3f + 9f) - 0.5f) * 0.1f;
        if (e <= 0f) return h;
        h += (plan.bank + n * plan.bankNoise) * Mathf.SmoothStep(0f, 1f, e / plan.bankWidth);                             // 길가 둑
        h += (plan.hill + n * plan.hillNoise) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(plan.bankWidth + 0.5f, plan.hillWidth, e)); // 그 뒤 언덕
        float rim = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
        return h + 5f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Half - 14f, Half, rim)); // 지형 끝은 솟아서 안 보이게
    }

    static void BuildTerrain()
    {
        string path = plan.data + "/" + plan.prefix + "_Terrain.asset";
        var data = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
        if (data == null)
        {
            data = new TerrainData();
            AssetDatabase.CreateAsset(data, path);
        }
        const int res = 513;
        float top = plan.top;
        data.heightmapResolution = res;
        data.size = new Vector3(Extent, top, Extent);
        var heights = new float[res, res];
        for (int z = 0; z < res; z++)
        for (int x = 0; x < res; x++)
            heights[z, x] = Mathf.Clamp01((Height(x / (res - 1f) * Extent - Half, z / (res - 1f) * Extent - Half) + plan.bottom) / top);
        data.SetHeights(0, 0, heights);
        Paint(data);
        Grass(data);
        EditorUtility.SetDirty(data);

        GameObject go = Terrain.CreateTerrainGameObject(data);
        go.name = "Terrain";
        go.transform.SetParent(root, false);
        go.transform.position = new Vector3(-Half, -plan.bottom, -Half);
        terrain = go.GetComponent<Terrain>();
        terrain.heightmapPixelError = 2f;
        terrain.detailObjectDistance = 48f; // 지역이 넓어 구역(70m)보다 짧게
        ZoneGenerator.PrepareForBakedLight(terrain);
    }

    static void Paint(TerrainData data)
    {
        var layers = new List<TerrainLayer> { theme.groundLayer, theme.arenaLayer, theme.roadLayer };
        int extra = -1, slope = -1, wet = -1;
        if (theme.extraLayer != null) { extra = layers.Count; layers.Add(theme.extraLayer); }
        if (theme.slopeLayer != null) { slope = layers.Count; layers.Add(theme.slopeLayer); }
        if (theme.pondLayer != null) { wet = layers.Count; layers.Add(theme.pondLayer); }
        data.terrainLayers = layers.ToArray();
        const int res = 256;
        data.alphamapResolution = res;
        var maps = new float[res, res, layers.Count];
        for (int iz = 0; iz < res; iz++)
        for (int ix = 0; ix < res; ix++)
        {
            float u = (ix + 0.5f) / res, v = (iz + 0.5f) / res, x = u * Extent - Half, z = v * Extent - Half;
            float road = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.6f, 0.2f, Read(trailEdge, x, z)));
            float yard = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-4.5f, -0.5f, Read(spotEdge, x, z)));
            yard *= Mathf.Lerp(0.35f, 1f, Mathf.PerlinNoise(x * 0.12f + 4f, z * 0.12f + 8f));
            road *= 1f - yard;
            float moss = 0f, grass = 1f - road - yard;
            if (extra >= 0)
            {
                moss = grass * Mathf.Clamp01((Mathf.PerlinNoise(x * 0.07f + 7.4f, z * 0.07f + 10.2f) - 0.4f) * 3f) * theme.extraAmount;
                grass -= moss;
            }
            float steep = slope >= 0 ? Mathf.Clamp01((data.GetSteepness(u, v) - 30f) / 15f) : 0f;
            float mud = wet >= 0 ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 1.6f, (new Vector2(x, z) - map.pondCenter).magnitude / map.pondRadius)) : 0f;
            steep *= 1f - mud;
            float keep = 1f - steep - mud;
            maps[iz, ix, 0] = grass * keep;
            maps[iz, ix, 1] = yard * keep;
            maps[iz, ix, 2] = road * keep;
            if (extra >= 0) maps[iz, ix, extra] = moss * keep;
            if (slope >= 0) maps[iz, ix, slope] = steep;
            if (wet >= 0) maps[iz, ix, wet] = mud;
        }
        data.SetAlphamaps(0, 0, maps);
    }

    // 풀: 길 · 빈터 가운데는 비우고 가장자리부터. 숨은 길은 풀로 덮어 눈에 덜 띄게
    static void Grass(TerrainData data)
    {
        var protos = theme.detailGrass.Where(p => p != null).ToList();
        int grasses = protos.Count;
        protos.AddRange(theme.detailPlants.Where(p => p != null));
        const int res = 288;
        data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
        data.SetDetailResolution(res, 16);
        data.detailPrototypes = protos.Select(p => new DetailPrototype
        {
            prototype = p, usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit,
            minWidth = 0.8f, maxWidth = 1.3f, minHeight = 0.75f, maxHeight = 1.3f, noiseSpread = 0.4f,
            healthyColor = Color.white, dryColor = new Color(0.85f, 0.8f, 0.68f),
        }).ToArray();
        var layers = protos.Select(_ => new int[res, res]).ToArray();
        for (int iz = 0; iz < res; iz++)
        for (int ix = 0; ix < res; ix++)
        {
            float u = (ix + 0.5f) / res, v = (iz + 0.5f) / res, x = u * Extent - Half, z = v * Extent - Half;
            float e = Read(edge, x, z);
            if (e > 22f) continue; // 안 보이는 숲 속은 비움
            float w = Mathf.InverseLerp(-3f, 0.5f, Read(spotEdge, x, z)) * Mathf.InverseLerp(-1.4f, 0.4f, Read(trailEdge, x, z));
            if (HiddenTrail(x, z)) w = Mathf.Max(w, 0.7f);
            w *= 1f - Mathf.Clamp01((data.GetSteepness(u, v) - 38f) / 12f);
            w *= Mathf.Clamp01(Mathf.PerlinNoise(x * 0.11f + 2.6f, z * 0.11f + 5.4f) * 1.7f - 0.2f);
            w *= plan.grass * Mathf.InverseLerp(1.15f, 1.5f, (new Vector2(x, z) - map.pondCenter).magnitude / map.pondRadius);
            if (w <= 0.02f) continue;
            int kind = Mathf.Clamp((int)(Mathf.PerlinNoise(x * 0.05f + 8.2f, z * 0.05f + 1.4f) * grasses), 0, grasses - 1);
            layers[kind][iz, ix] = Mathf.Clamp(Mathf.RoundToInt(w * 3f + RangeF(-0.3f, 0.3f)), 0, 3);
            if (protos.Count > grasses && e > -0.5f && rng.NextDouble() < w * 0.35f) layers[grasses + rng.Next(protos.Count - grasses)][iz, ix] = 1;
        }
        for (int i = 0; i < layers.Length; i++) data.SetDetailLayer(0, 0, i, layers[i]);
    }

    static bool HiddenTrail(float x, float z)
    {
        if (Read(trailEdge, x, z) > 0.5f || Read(spotEdge, x, z) < 1f) return false;
        var p = new Vector2(x, z);
        float best = float.MaxValue;
        bool hidden = false;
        foreach (RegionMap.Trail t in map.trails)
            for (int i = 0; i <= 40; i++)
            {
                float d = (map.PointOn(t, i / 40f, out _) - p).sqrMagnitude;
                if (d >= best) continue;
                best = d;
                hidden = t.hidden;
            }
        return hidden;
    }

    // 핵심: Edge = WallAt 등고선을 따라 세운 투명 벽 (칸마다 가장자리 교차점 두 개를 이은 세로판)
    static void BuildWall()
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int z = 0; z < GridRes - 1; z++)
        for (int x = 0; x < GridRes - 1; x++)
        {
            var cross = new List<Vector2>();
            void Side(int x0, int z0, int x1, int z1)
            {
                float a = edge[z0, x0] - WallAt, b = edge[z1, x1] - WallAt;
                if (a > 0f == b > 0f) return;
                float k = a / (a - b);
                cross.Add(new Vector2(Mathf.Lerp(x0, x1, k) - Half, Mathf.Lerp(z0, z1, k) - Half));
            }
            Side(x, z, x + 1, z);
            Side(x + 1, z, x + 1, z + 1);
            Side(x + 1, z + 1, x, z + 1);
            Side(x, z + 1, x, z);
            for (int i = 0; i + 1 < cross.Count; i += 2)
            {
                float low = Mathf.Min(Height(cross[i].x, cross[i].y), Height(cross[i + 1].x, cross[i + 1].y)) - 3f;
                int n = verts.Count;
                verts.Add(new Vector3(cross[i].x, low, cross[i].y));
                verts.Add(new Vector3(cross[i + 1].x, low, cross[i + 1].y));
                verts.Add(new Vector3(cross[i].x, low + 11.5f + plan.bank, cross[i].y));
                verts.Add(new Vector3(cross[i + 1].x, low + 11.5f + plan.bank, cross[i + 1].y));
                tris.AddRange(new[] { n, n + 2, n + 1, n + 1, n + 2, n + 3, n, n + 1, n + 2, n + 1, n + 3, n + 2 }); // 양면
            }
        }
        string path = plan.data + "/" + plan.prefix + "_Wall.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool fresh = mesh == null;
        if (fresh) mesh = new Mesh { name = plan.prefix + "_Wall" };
        mesh.Clear();
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        if (fresh) AssetDatabase.CreateAsset(mesh, path);
        EditorUtility.SetDirty(mesh);
        var wall = new GameObject("InvisibleWall");
        wall.transform.SetParent(root, false);
        wall.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    static void BuildPond()
    {
        if (map.pondRadius <= 0f) return;
        Vector2 c = map.pondCenter;
        float level = map.Ground(c.x, c.y) - 0.16f;
        var water = new GameObject("Pond");
        water.transform.SetParent(root, false);
        water.transform.position = new Vector3(c.x, level, c.y);
        water.transform.localScale = Vector3.one * map.pondRadius * 1.3f;
        water.AddComponent<MeshFilter>().sharedMesh = ZoneGenerator.WaterDisc();
        var r = water.AddComponent<MeshRenderer>();
        r.sharedMaterial = theme.waterMaterial;
        r.shadowCastingMode = ShadowCastingMode.Off;
        water.AddComponent<PlanarWaterReflection>();
        for (int i = 0; i < 26; i++)
        {
            float a = i / 26f * Mathf.PI * 2f + RangeF(-0.1f, 0.1f);
            Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * map.pondRadius * RangeF(1f, 1.15f);
            if (rng.NextDouble() < 0.6 && theme.pondStones.Length > 0) Spawn(Pick(theme.pondStones), p, RangeF(0.6f, 1.5f), false, 0.2f, true);
            else if (theme.pondPlants.Length > 0) Spawn(Pick(theme.pondPlants), p, 0f, false, 0f, false, true);
        }
    }

    // ===== 장소마다 다른 모습 =====
    static RegionDirector BuildPlaces()
    {
        plan.places();
        var director = root.gameObject.AddComponent<RegionDirector>();
        var so = new SerializedObject(director);
        so.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(TutorialSceneSetup.BodyFontPath);
        so.FindProperty("swordsman").objectReferenceValue = Prefab("Swordsman");
        so.FindProperty("charger").objectReferenceValue = Prefab("Swordsman_Charger");
        so.FindProperty("guardian").objectReferenceValue = Prefab("Swordsman_Guardian");
        so.FindProperty("elite").objectReferenceValue = Prefab("Swordsman_Elite");
        NewEnemySetup.Wire(so);
        if (plan.boss != null) so.FindProperty("regionBoss").objectReferenceValue = Prefab(plan.boss);

        // 보스 마당: 들어오는 길마다 문과 결계
        var barriers = so.FindProperty("bossBarriers");
        int n = 0;
        barriers.arraySize = map.trails.Count(t => t.from == map.bossYard || t.to == map.bossYard);
        for (int t = 0; t < map.trails.Length; t++)
        {
            RegionMap.Trail trail = map.trails[t];
            if (trail.from != map.bossYard && trail.to != map.bossYard) continue;
            barriers.GetArrayElementAtIndex(n).objectReferenceValue = Torii($"Gate_Boss_{n++}", t, map.bossYard, map.spots[map.bossYard].radius + 0.5f, trail.half + 0.4f, true);
        }

        so.FindProperty("door").objectReferenceValue = Door();
        var shrines = so.FindProperty("shrines");
        shrines.arraySize = plan.fires.Length;
        for (int i = 0; i < plan.fires.Length; i++) shrines.GetArrayElementAtIndex(i).objectReferenceValue = Campfire(plan.fires[i].spot, plan.fires[i].x, plan.fires[i].z);
        var chests = so.FindProperty("chests");
        chests.arraySize = map.chests.Length;
        for (int i = 0; i < map.chests.Length; i++) chests.GetArrayElementAtIndex(i).objectReferenceValue = Chest(i);
        so.ApplyModifiedPropertiesWithoutUndo();
        for (int i = 0; i < map.stones.Length; i++) ThunderPillar(i);
        if (map.lamps.Length > 0) Lamps();
        return director;
    }

    // 어두운 지역의 석등. 켜고 꺼지는 일은 DarkLamp, 지역 전체의 어둠은 RegionDark
    static void Lamps()
    {
        var so = new SerializedObject(root.gameObject.AddComponent<RegionDark>());
        var list = so.FindProperty("lamps");
        list.arraySize = map.lamps.Length;
        for (int i = 0; i < map.lamps.Length; i++)
        {
            Vector2 at = map.LampAt(i);
            var lamp = (GameObject)PrefabUtility.InstantiatePrefab(Prefab("Dark_Lamp"), root);
            lamp.name = $"Lamp_{i}";
            lamp.transform.SetPositionAndRotation(OnGround(at), Quaternion.Euler(0f, i * 37f, 0f));
            blocked.Add(new Vector3(at.x, at.y, 1.6f));
            list.GetArrayElementAtIndex(i).objectReferenceValue = lamp.GetComponent<DarkLamp>();
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // 뇌석: 비스듬히 솟은 검은 돌기둥 세 개 + 새겨진 번개 결. 빛나고 터지는 일은 ThunderStone
    static void ThunderPillar(int index)
    {
        RegionMap.Stone s = map.stones[index];
        Vector2 at = map.spots[s.spot].at + s.offset;
        var stone = new GameObject($"ThunderStone_{index}").transform;
        stone.SetParent(root, false);
        stone.SetPositionAndRotation(OnGround(at), Quaternion.Euler(0f, index * 67f, 0f));
        blocked.Add(new Vector3(at.x, at.y, 2f));
        Material rune = Mat("Thunder_Rune");
        var veins = new List<Renderer>();
        void Pillar(Vector3 foot, Vector3 lean, float high, float wide, int shape)
        {
            GameObject source = theme.wallRocks[shape % theme.wallRocks.Length];
            var rock = (GameObject)PrefabUtility.InstantiatePrefab(source, stone);
            foreach (Collider c in rock.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            Bounds b = Size(source);
            rock.transform.localScale = new Vector3(wide / b.size.x, high / b.size.y, wide / b.size.z); // 바위를 길게 늘여 기둥으로
            rock.transform.localRotation = Quaternion.Euler(lean);
            rock.transform.localPosition = foot + Quaternion.Euler(lean) * -Vector3.Scale(new Vector3(b.center.x, b.min.y, b.center.z), rock.transform.localScale);
            foreach (Renderer r in rock.GetComponentsInChildren<Renderer>()) r.sharedMaterial = plan.stone;
            veins.AddRange(Veins(stone, rock, $"Stone{index}_{shape}", stone.TransformPoint(foot), Quaternion.Euler(0f, index * 67f, 0f) * Quaternion.Euler(lean) * Vector3.up, 0.35f, high * 0.9f, wide, 4, 0.045f, rune));
        }
        Pillar(new Vector3(0f, -0.4f, 0f), new Vector3(3f, 40f * index, -4f), 3.7f, 1.7f, 5);
        Pillar(new Vector3(0.8f, -0.35f, 0.25f), new Vector3(8f, 35f, -16f), 2.2f, 1.05f, 0);
        Pillar(new Vector3(-0.7f, -0.35f, -0.5f), new Vector3(-13f, -20f, 13f), 1.7f, 0.95f, 6);
        var body = stone.gameObject.AddComponent<CapsuleCollider>();
        body.radius = 0.75f;
        body.height = 3f;
        body.center = Vector3.up * 1.4f;
        var glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(stone, false);
        glow.transform.localPosition = new Vector3(0f, 1.7f, 0f);
        glow.type = LightType.Point;
        glow.color = new Color(0.45f, 0.72f, 1f);
        glow.range = 8f;
        glow.intensity = 5f;
        glow.shadows = LightShadows.None;
        var logic = stone.gameObject.AddComponent<ThunderStone>();
        var so = new SerializedObject(logic);
        var list = so.FindProperty("veins");
        list.arraySize = veins.Count;
        for (int i = 0; i < veins.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = veins[i];
        so.FindProperty("glow").objectReferenceValue = glow;
        so.FindProperty("recharge").floatValue = s.spot == map.bossYard ? 40f : 22f; // 보스 마당에서는 벼락을 끌어와 채우는 편이 빠름
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static GameObject Prefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + name + ".prefab");
    public static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(Structures + name + ".mat");
    public static float Yaw(Vector2 dir) => Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;

    public static void Struct(string name, int spot, float x, float z, float yaw, float keep = 1f, float size = 0f) =>
        StructAt(name, map.spots[spot].at + new Vector2(x, z), yaw, keep, size);

    public static GameObject StructAt(string name, Vector2 at, float yaw, float keep, float size = 0f)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Structures + name + ".prefab");
        if (prefab == null) { Debug.LogWarning($"[Region] {name} 프리팹이 없습니다."); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
        go.transform.SetPositionAndRotation(OnGround(at), Quaternion.Euler(0f, yaw, 0f));
        if (size > 0f) go.transform.localScale = Vector3.one * (size / Mathf.Max(1f, Size(prefab).size.y));
        if (keep > 0f) blocked.Add(new Vector3(at.x, at.y, keep));
        return go;
    }

    public static void Block(Vector2 at, float keep) => blocked.Add(new Vector3(at.x, at.y, keep));

    // 길이 장소로 들어오는 자리에 세운 붉은 문. barrier면 결계(닫힌 모습)를 만들어 꺼 둔 채 돌려줌
    public static GameObject Torii(string name, int trail, int spot, float radius, float half, bool barrier)
    {
        Vector2 p = map.EdgeOf(map.trails[trail], spot, radius, out Vector2 f);
        var gate = new GameObject(name).transform;
        gate.SetParent(root, false);
        gate.SetPositionAndRotation(OnGround(p), Quaternion.Euler(0f, Yaw(f), 0f));
        ZoneTheme copy = Object.Instantiate(theme);
        copy.gateHalfWidth = half;
        ZoneGenerator.BuildTorii(gate, copy);
        Object.DestroyImmediate(copy);
        blocked.Add(new Vector3(p.x, p.y, 2f));
        if (!barrier) return null;
        GameObject b = Box(gate, "Barrier", new Vector3(0f, 2f, 0f), new Vector3(half * 2f + 0.3f, 4.6f, 0.3f), BarrierMaterial(), true);
        b.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        b.GetComponent<BoxCollider>().size = new Vector3(2.2f, 2f, 1f); // 문 옆 둑까지 막음
        b.SetActive(false);
        return b;
    }

    static Material BarrierMaterial()
    {
        if (plan.barrier != null) return plan.barrier;
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/6.Materials/Zone_Barrier.mat");
        return m != null ? m : Mat("Thunder_Rune");
    }

    public static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider, PrimitiveType type = PrimitiveType.Cube, Vector3 euler = default)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // 지름길 문: 골짜기 쪽(뒤, 로컬 -z)에 빗장. 여는 일은 RegionDirector
    static GameObject Door()
    {
        if (map.shortcutTrail < 0) return null;
        RegionMap.Trail t = map.trails[map.shortcutTrail];
        Vector2 p = map.PointOn(t, map.shortcutAt, out Vector2 f);
        var door = new GameObject("ShortcutDoor").transform;
        door.SetParent(root, false);
        door.SetPositionAndRotation(OnGround(p), Quaternion.Euler(0f, Yaw(f), 0f));
        blocked.Add(new Vector3(p.x, p.y, 3f));
        Material wood = Mat("Wood_Natural"), iron = Mat("Iron_Dark");
        float w = t.half + 1.2f;
        Box(door, "Post_L", new Vector3(-w, 1.7f, 0f), new Vector3(0.4f, 4.4f, 0.4f), wood, true);
        Box(door, "Post_R", new Vector3(w, 1.7f, 0f), new Vector3(0.4f, 4.4f, 0.4f), wood, true);
        Box(door, "Beam", new Vector3(0f, 3.7f, 0f), new Vector3(w * 2f + 1f, 0.35f, 0.45f), wood, false);
        foreach (float s in new[] { -1f, 1f })
        {
            var leaf = new GameObject(s < 0f ? "Leaf_L" : "Leaf_R").transform; // 기둥 쪽을 축으로 열림
            leaf.SetParent(door, false);
            leaf.localPosition = new Vector3(s * (w - 0.2f), 0f, 0f);
            float width = w - 0.22f;
            for (int i = 0; i < 5; i++)
                Box(leaf, "Plank", new Vector3(-s * width * (i + 0.5f) / 5f, 1.55f + RangeF(-0.06f, 0.06f), 0f), new Vector3(width / 5f - 0.03f, 3.3f, 0.12f), wood, false);
            foreach (float y in new[] { 0.7f, 2.5f })
                Box(leaf, "Band", new Vector3(-s * width * 0.5f, y, 0f), new Vector3(width, 0.18f, 0.2f), iron, false);
        }
        Box(door, "Bar", new Vector3(0f, 1.5f, -0.22f), new Vector3(w * 1.4f, 0.24f, 0.18f), wood, false);
        var block = new GameObject("Block");
        block.transform.SetParent(door, false);
        block.transform.localPosition = new Vector3(0f, 2.5f, 0f);
        block.AddComponent<BoxCollider>().size = new Vector3(w * 2f + 8f, 7f, 0.5f);
        var obstacle = block.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = new Vector3(w * 2f + 8f, 7f, 0.8f);
        obstacle.carving = true;
        return door.gameObject;
    }

    static Shrine Campfire(int spot, float x, float z)
    {
        Vector2 at = map.spots[spot].at + new Vector2(x, z);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefab("Shrine"), root);
        go.name = $"Shrine_{map.spots[spot].name}";
        go.transform.SetPositionAndRotation(OnGround(at), Quaternion.Euler(0f, 180f, 0f));
        blocked.Add(new Vector3(at.x, at.y, 2f));
        return go.GetComponentInChildren<Shrine>();
    }

    static RegionChest Chest(int index)
    {
        RegionMap.Chest c = map.chests[index];
        Vector2 at = map.spots[c.spot].at + c.offset;
        var chest = new GameObject($"Chest_{index}").transform;
        chest.SetParent(root, false);
        chest.SetPositionAndRotation(OnGround(at), Quaternion.Euler(0f, Yaw(-c.offset), 0f)); // 빈터 가운데를 바라봄
        blocked.Add(new Vector3(at.x, at.y, 1.6f));
        Material wood = Mat("Wood_Natural"), iron = Mat("Iron_Dark"), red = Mat("Torii_Lacquer");
        Box(chest, "Body", new Vector3(0f, 0.3f, 0f), new Vector3(1.15f, 0.6f, 0.72f), red, true);
        foreach (float s in new[] { -0.42f, 0.42f }) Box(chest, "Band", new Vector3(s, 0.3f, 0f), new Vector3(0.1f, 0.63f, 0.76f), iron, false);
        Box(chest, "Foot", new Vector3(0f, 0.03f, 0f), new Vector3(1.25f, 0.1f, 0.82f), wood, false);
        var lid = new GameObject("Lid").transform;
        lid.SetParent(chest, false);
        lid.localPosition = new Vector3(0f, 0.6f, -0.36f);
        Box(lid, "Top", new Vector3(0f, 0.1f, 0.36f), new Vector3(1.2f, 0.2f, 0.78f), red, false);
        foreach (float s in new[] { -0.42f, 0.42f }) Box(lid, "Band", new Vector3(s, 0.11f, 0.36f), new Vector3(0.1f, 0.22f, 0.82f), iron, false);
        Box(lid, "Lock", new Vector3(0f, 0f, 0.77f), new Vector3(0.18f, 0.22f, 0.06f), iron, false);
        var glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(chest, false);
        glow.transform.localPosition = new Vector3(0f, 1.1f, 0.5f);
        glow.type = LightType.Point;
        glow.color = c.gear != GearId.None ? new Color(1f, 0.8f, 0.45f) : new Color(0.55f, 0.8f, 1f);
        glow.range = 5f;
        glow.intensity = 2.5f;
        glow.shadows = LightShadows.None;
        var chestLogic = chest.gameObject.AddComponent<RegionChest>();
        var so = new SerializedObject(chestLogic);
        so.FindProperty("index").intValue = index;
        so.FindProperty("lid").objectReferenceValue = lid;
        so.FindProperty("glow").objectReferenceValue = glow;
        so.ApplyModifiedPropertiesWithoutUndo();
        return chestLogic;
    }

    // ===== 숲 =====
    static void PlantForest()
    {
        // 길 디딤돌: 숨은 길에는 깔지 않음
        for (int i = 0; i < map.trails.Length; i++)
        {
            RegionMap.Trail t = map.trails[i];
            map.PointOn(t, 0f, out _);
            if (t.hidden) continue;
            float a = map.spots[t.from].radius - 2f, b = t.length - map.spots[t.to].radius + 2f;
            for (float d = a; d < b; d += theme.pathStoneSpacing)
            {
                Vector2 p = map.PointOn(t, d / t.length, out Vector2 f) + new Vector2(f.y, -f.x) * RangeF(-0.6f, 0.6f);
                if (Free(p, 0.6f)) Pave(Spawn(Pick(theme.pathStones), p, theme.pathStoneSize, false, 0f, false, true));
            }
        }
        // 둑을 따라 큰 바위, 그 뒤로 비탈 바위
        Scatter(plan.rocks, plan.rockGap, 1.1f, 3.6f, p => Settle(Spawn(Pick(theme.wallRocks), p, Mathf.Min(Range(theme.wallRockSize), EdgeAt(p) / 0.42f), false, 0.45f, true))); // 길로 삐져나오지 않게 길가일수록 작게
        // 협곡: 절벽 면에 반쯤 박힌 바위와 언덕 위로 솟은 돌기둥 (매끈한 비탈을 깨 줌)
        Scatter(plan.crags, 3.4f, 1.4f, 7.5f, p =>
        {
            GameObject go = Spawn(Pick(theme.wallRocks), p, Mathf.Min(RangeF(3f, 8f), EdgeAt(p) * 1.9f + 0.6f), false, 0f, false);
            go.transform.rotation = Quaternion.Euler(RangeF(-35f, 35f), RangeF(0f, 360f), RangeF(-35f, 35f));
            Vector3 n = terrain.terrainData.GetInterpolatedNormal((p.x + Half) / Extent, (p.y + Half) / Extent);
            Bounds b = go.GetComponentInChildren<Renderer>().bounds;
            go.transform.position += OnGround(p) - b.center - n * Mathf.Min(b.extents.x, b.extents.y, b.extents.z) * 0.45f; // 면에 절반 넘게 묻음
        });
        Scatter(plan.spires, 8f, 6.5f, 26f, p =>
        {
            GameObject go = Spawn(Pick(theme.wallRocks), p, RangeF(5f, 9f), false, 1.5f, false);
            go.transform.rotation = Quaternion.Euler(RangeF(-9f, 9f), RangeF(0f, 360f), RangeF(-9f, 9f));
            go.transform.localScale = Vector3.Scale(go.transform.localScale, new Vector3(0.75f, RangeF(2.2f, 3.8f), 0.75f));
        });
        GameObject[] banks = theme.slopeRocks.Where(r => !r.name.Contains("scarp")).ToArray(); // scarp는 얇은 처마 모양이라 비탈에서 떠 보임
        Scatter(plan.banks, 9f, 3.5f, 6f, p =>
        {
            GameObject go = Spawn(Pick(banks), p, 0f, false, 0.4f, true);
            float nx = (p.x + Half) / Extent, nz = (p.y + Half) / Extent;
            Vector3 n = terrain.terrainData.GetInterpolatedNormal(nx, nz);
            n.y = 0f;
            if (n.sqrMagnitude > 0.001f) go.transform.rotation = Quaternion.LookRotation(n.normalized) * Quaternion.Euler(0f, RangeF(-25f, 25f), 0f);
            Settle(go);
        });
        // 나무: 길가는 촘촘히, 깊은 숲은 성기게
        Scatter(plan.nearTrees, theme.treeMinDistance, 1.6f, 14f, p => Spawn(Pick(theme.trees), p, Range(theme.treeHeight), true, Root(p), true));
        Scatter(plan.farTrees, 5.5f, 14f, 60f, p => Spawn(Pick(theme.trees), p, Range(theme.treeHeight), true, Root(p), true));
        // 빈터 안 가장자리의 작은 바위 · 통나무 (숨고 돌아갈 거리)
        Scatter(46, 5f, -3.5f, -1f, p => { if (Read(spotEdge, p.x, p.y) < 0f && Read(trailEdge, p.x, p.y) > 1.5f) Spawn(Pick(theme.innerRocks), p, Range(theme.innerRockSize), false, 0.15f, true); });
        Scatter(plan.cover, 1.5f, -0.2f, 9f, p => Spawn(Pick(theme.outerCover), p, 0f, false, 0f, false, true));

        foreach (RegionMap.Spot s in map.spots)
        {
            if (theme.groundParticles != null && theme.groundParticles.Length > 0)
                for (int i = 0; i < 2; i++)
                    Spawn(Pick(theme.groundParticles), s.at + new Vector2(i * 2 - 1, RangeF(-0.6f, 0.6f)) * (s.radius + 2f), 0f, false, 0f, true);
            if (theme.overheadParticles == null) continue;
            foreach (GameObject prefab in theme.overheadParticles.Where(p => p != null))
                ((GameObject)PrefabUtility.InstantiatePrefab(prefab, CellOf(s.at))).transform.position = OnGround(s.at) + Vector3.up * 9f;
        }
    }

    // 통나무 · 뿌리는 중심이 한쪽에 치우쳐 있어 거리만으로는 못 거름 → 길을 따라 훑으며 걸리는 소품을 치움
    static void ClearTrails()
    {
        Physics.SyncTransforms();
        int removed = 0;
        foreach (RegionMap.Trail t in map.trails)
        {
            map.PointOn(t, 0f, out _);
            float side = Mathf.Max(0.6f, t.half - 1.1f);
            for (float d = 0f; d <= t.length; d += 0.7f)
            foreach (float s in new[] { -side, 0f, side })
            {
                Vector2 p = map.PointOn(t, d / t.length, out Vector2 f) + new Vector2(f.y, -f.x) * s;
                foreach (Collider c in Physics.OverlapSphere(OnGround(p) + Vector3.up * 0.9f, 0.8f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (c == null) continue;
                    GameObject prop = PrefabUtility.GetOutermostPrefabInstanceRoot(c.gameObject);
                    if (prop == null || prop.transform.parent == null || !prop.transform.parent.name.StartsWith("Cell_")) continue;
                    Object.DestroyImmediate(prop);
                    removed++;
                }
            }
        }
        Debug.Log($"[Region] 길을 막던 소품 {removed}개를 치웠습니다.");
    }


    static void Scatter(int count, float gap, float from, float to, System.Action<Vector2> put)
    {
        var mine = new List<Vector2>();
        for (int attempt = 0; attempt < count * 60 && mine.Count < count; attempt++)
        {
            var p = new Vector2(RangeF(-Half + 3f, Half - 3f), RangeF(-Half + 3f, Half - 3f));
            float e = EdgeAt(p);
            if (e < from || e > to || !Free(p, 1f)) continue;
            float g = gap * gap;
            if (mine.Any(q => (q - p).sqrMagnitude < g)) continue;
            mine.Add(p);
            put(p);
        }
    }

    static bool Free(Vector2 p, float margin)
    {
        if ((p - map.pondCenter).magnitude < map.pondRadius * 1.25f) return false;
        foreach (Vector3 b in blocked)
            if ((new Vector2(b.x, b.y) - p).magnitude < b.z + margin) return false;
        return true;
    }

    static Transform CellOf(Vector2 p, bool small = false)
    {
        string key = $"{(small ? "Small" : "Cell")}_{Mathf.FloorToInt((p.x + Half) / Cell)}_{Mathf.FloorToInt((p.y + Half) / Cell)}";
        if (cells.TryGetValue(key, out Transform t)) return t;
        t = new GameObject(key).transform;
        t.SetParent(root, false);
        return cells[key] = t;
    }

    static GameObject Spawn(GameObject prefab, Vector2 at, float size, bool byHeight, float sink, bool colliders, bool small = false)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, CellOf(at, small));
        if (small) // 작은 것은 그림자를 끔 (티는 안 나는데 비용은 큼)
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        float scale = 1f;
        if (size > 0f)
        {
            Vector3 b = Size(prefab).size;
            scale = size / Mathf.Max(0.001f, byHeight ? b.y : Mathf.Max(b.x, b.y, b.z));
        }
        go.transform.SetPositionAndRotation(OnGround(at) - Vector3.up * sink, Quaternion.Euler(0f, RangeF(0f, 360f), 0f));
        if (scale != 1f) go.transform.localScale = Vector3.one * scale;
        if (plan.bare && byHeight) Strip(go);
        if (plan.rock != null)
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("M_beech_forest_stones")) r.sharedMaterial = plan.rock;
        if (!colliders)
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        return go;
    }

    // 겉면을 따라 기어오르는 번개 결: 축을 향해 바깥에서 광선을 쏘아 닿은 자리에 가는 띠를 붙임 (돌 · 나무 모양 그대로)
    public static List<Renderer> Veins(Transform parent, GameObject body, string name, Vector3 foot, Vector3 up, float from, float to, float reach, int count, float width, Material material)
    {
        var made = new List<Renderer>();
        var surface = new List<MeshCollider>();
        LODGroup group = body.GetComponentInChildren<LODGroup>();
        foreach (MeshFilter f in group != null ? group.GetLODs()[0].renderers.Where(r => r != null).Select(r => r.GetComponent<MeshFilter>()) : body.GetComponentsInChildren<MeshFilter>())
        {
            var c = f.gameObject.AddComponent<MeshCollider>();
            c.sharedMesh = f.sharedMesh;
            surface.Add(c);
        }
        Physics.SyncTransforms();
        up.Normalize();
        for (int v = 0; v < count; v++)
        {
            var verts = new List<Vector3>();
            var normals = new List<Vector3>();
            var tris = new List<int>();
            float angle = v * 360f / count + RangeF(-18f, 18f);
            const int Steps = 13;
            for (int i = 0; i <= Steps; i++)
            {
                float k = i / (float)Steps;
                angle += (i % 2 == 0 ? 1f : -1f) * RangeF(9f, 24f);
                Vector3 axis = foot + up * Mathf.Lerp(from, to, k), away = Vector3.ProjectOnPlane(Quaternion.AngleAxis(angle, up) * Vector3.right, up).normalized;
                var ray = new Ray(axis + away * reach * 2f, -away);
                float best = reach * 2f;
                Vector3 at = Vector3.zero, normal = away;
                foreach (MeshCollider c in surface) if (c.Raycast(ray, out RaycastHit hit, best)) { best = hit.distance; at = hit.point; normal = hit.normal; }
                if (at == Vector3.zero) { if (verts.Count > 3) break; verts.Clear(); normals.Clear(); tris.Clear(); continue; }
                Vector3 side = Vector3.Cross(normal, up).normalized * width * Mathf.Lerp(1f, 0.25f, k);
                int n = verts.Count;
                foreach (float s in new[] { -1f, 1f })
                {
                    verts.Add(parent.InverseTransformPoint(at + normal * 0.02f + side * s));
                    normals.Add(parent.InverseTransformDirection(normal));
                }
                if (n > 0) tris.AddRange(new[] { n - 2, n - 1, n, n, n - 1, n + 1, n - 2, n, n - 1, n, n + 1, n - 1 });
            }
            if (verts.Count < 6) continue;
            string path = $"{plan.data}/Veins/{name}_{v}.asset";
            if (!AssetDatabase.IsValidFolder(plan.data + "/Veins")) AssetDatabase.CreateFolder(plan.data, "Veins");
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = mesh == null;
            if (fresh) mesh = new Mesh();
            else mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            if (fresh) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            var go = new GameObject("Vein", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            made.Add(r);
        }
        foreach (MeshCollider c in surface) Object.DestroyImmediate(c);
        return made;
    }

    // 나무에서 잎을 걷어 냄: 줄기 재질만 남기고, 잎이 그려진 먼 거리용 판(마지막 LOD)은 뺌
    public static void Strip(GameObject go, Material bark = null)
    {
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            if (r.sharedMaterials.Length > 1 || bark != null) r.sharedMaterials = new[] { bark != null ? bark : r.sharedMaterials[0] };
        var group = go.GetComponentInChildren<LODGroup>();
        if (group == null) return;
        LOD[] lods = group.GetLODs();
        if (lods.Length < 2) return;
        foreach (Renderer r in lods[lods.Length - 1].renderers) if (r != null) r.gameObject.SetActive(false);
        lods[lods.Length - 2].screenRelativeTransitionHeight = lods[lods.Length - 1].screenRelativeTransitionHeight;
        Array.Resize(ref lods, lods.Length - 1);
        for (int i = 0; i < lods.Length; i++) lods[i].screenRelativeTransitionHeight = Mathf.Min(lods[i].screenRelativeTransitionHeight, 0.99f - i * 0.3f); // 1을 넘으면 거절당함
        group.SetLODs(lods);
    }

    // 비탈에서는 가운데 높이에 두면 아래쪽이 공중에 뜸 → 발밑에서 가장 낮은 땅에 맞춤
    static void Settle(GameObject go)
    {
        Renderer[] all = go.GetComponentsInChildren<Renderer>();
        if (all.Length == 0) return;
        Bounds b = all[0].bounds;
        foreach (Renderer r in all) b.Encapsulate(r.bounds);
        float low = float.MaxValue;
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
            low = Mathf.Min(low, OnGround(new Vector2(b.center.x + b.extents.x * 0.75f * x, b.center.z + b.extents.z * 0.75f * z)).y);
        float bottom = b.min.y + b.size.y * 0.12f; // 밑동 조금은 묻음
        if (bottom > low) go.transform.position += Vector3.down * (bottom - low);
    }

    // 나무를 묻는 깊이: 비탈 아래쪽 뿌리가 드러나지 않을 만큼
    static float Root(Vector2 p)
    {
        float low = OnGround(p).y, y = low;
        for (int i = 0; i < 4; i++) low = Mathf.Min(low, OnGround(p + new Vector2(i < 2 ? 0.6f : -0.6f, i % 2 == 0 ? 0.6f : -0.6f)).y);
        return 0.2f + (y - low);
    }

    // 디딤돌은 높이가 1m 넘는 돌무더기도 있어 그대로 두면 길을 막음 → 윗면만 살짝 나오게 묻고 충돌은 땅에 맡김
    static void Pave(GameObject go)
    {
        float top = go.GetComponentsInChildren<Renderer>().Max(r => r.bounds.max.y);
        go.transform.position += Vector3.up * (go.transform.position.y + 0.1f - top);
    }

    static Bounds Size(GameObject prefab)
    {
        if (sizes.TryGetValue(prefab, out Bounds b)) return b;
        var temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Renderer[] all = temp.GetComponentsInChildren<Renderer>();
        b = all.Length > 0 ? all[0].bounds : new Bounds(Vector3.zero, Vector3.one);
        foreach (Renderer r in all) b.Encapsulate(r.bounds);
        Object.DestroyImmediate(temp);
        return sizes[prefab] = b;
    }

    public static Vector3 OnGround(Vector2 p)
    {
        var at = new Vector3(p.x, 0f, p.y);
        at.y = terrain.SampleHeight(at) + terrain.transform.position.y;
        return at;
    }

    static GameObject Pick(GameObject[] list) => list[rng.Next(list.Length)];
    public static float RangeF(float a, float b) => a + (float)rng.NextDouble() * (b - a);
    static float Range(Vector2 r) => RangeF(r.x, r.y);

    // ===== 마무리 =====
    static void Atmosphere()
    {
        ZoneGenerator.ApplyAtmosphere(theme);
        RenderSettings.ambientMode = AmbientMode.Trilight; // 간접광을 굽지 않으면 하늘 주변광이 비어 그늘이 새까매짐 → 색을 직접 정함
        RenderSettings.ambientSkyColor = plan.sky;
        RenderSettings.ambientEquatorColor = plan.equator;
        RenderSettings.ambientGroundColor = plan.floor;
        if (plan.shadow < 1f)
            foreach (Light sun in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (sun.type == LightType.Directional) sun.shadowStrength = plan.shadow;
        ForestPackSetup.EnsureWind();
        var volume = new GameObject("ForestLook").AddComponent<Volume>();
        volume.transform.SetParent(root, false);
        volume.isGlobal = true;
        volume.priority = 5f;
        volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>($"Assets/11.Data/Zone/Forest Look/{plan.volume}.asset");
        foreach (int spot in plan.probes)
        {
            var probe = new GameObject($"ReflectionProbe_{spot}").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(root, false);
            probe.transform.position = OnGround(map.spots[spot].at) + Vector3.up * 6f;
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.resolution = 128;
            probe.size = new Vector3(100f, 60f, 100f);
            probe.farClipPlane = 120f;
            probe.hdr = true;
        }
    }

    // 적이 다닐 길: 콜라이더(지형 · 바위 · 나무 · 구조물) 기준으로 구움. 문과 결계는 빼고 (문은 장애물 컴포넌트가 막음)
    static void Bake(RegionDirector director)
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null) player.SetActive(false);
        Transform block = root.Find("ShortcutDoor/Block");
        if (block != null) block.gameObject.SetActive(false);
        var surface = root.gameObject.AddComponent<NavMeshSurface>();
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.collectObjects = CollectObjects.Children;
        surface.BuildNavMesh();
        if (block != null) block.gameObject.SetActive(true);
        if (player != null) player.SetActive(true);
        string path = plan.data + "/" + plan.prefix + "_NavMesh.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(surface.navMeshData, path);
    }

    static void PlaceStart()
    {
        var start = new GameObject("RegionStart").transform;
        start.SetParent(root, false);
        start.SetPositionAndRotation(OnGround(map.spots[map.gate].at + plan.start), Quaternion.Euler(0f, plan.startYaw, 0f));
        TutorialSceneSetup.MovePlayer(start);
    }

    static void PlaceExit()
    {
        var go = new GameObject("RegionExit");
        go.transform.SetParent(root, false);
        go.transform.position = OnGround(map.spots[map.gate].at + plan.exit);
    }

    static void AddToBuild(string path)
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (scenes.Any(s => s.path == path)) return;
        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
