using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// 규칙 기반 구역 생성: ZoneTheme 값으로 지형·바위 벽·나무·문·분위기를 만든다.
// 생성물은 <구역>/Generated 아래에만 두고 다시 생성할 때 통째로 교체 → 직접 배치한 오브젝트는 <구역> 아래 다른 자식에 두면 유지됨
// 구역들은 한 씬에서 북쪽(+Z)으로 지형 크기만큼 이어 붙임. 입구(남)·출구(북) 길이 그대로 구역 사이 연결 길이 됨
public static class ZoneGenerator
{
    const string DataFolder = "Assets/11.Data/Zone";
    const string Zone1ThemePath = DataFolder + "/Zone1_Sanmun.asset";
    const string Zone2ThemePath = DataFolder + "/Zone2_Forest.asset";
    const string Zone3ThemePath = DataFolder + "/Zone3_Trial.asset"; // 시련의 터 (끝없는 웨이브)
    const string TempleThemePath = DataFolder + "/Zone3_Temple.asset";
    const string BossThemePath = DataFolder + "/Zone4_Boss.asset"; // 보스 구역 (폐사찰과 시련의 터 사이) // 구역 3 폐사찰 (시련의 터 앞에 끼움)
    const string ElitePrefabPath = "Assets/2.Model/Prefabs/Swordsman_Elite.prefab";
    const string GuardianPrefabPath = "Assets/2.Model/Prefabs/Swordsman_Guardian.prefab";
    const string ChargerPrefabPath = "Assets/2.Model/Prefabs/Swordsman_Charger.prefab";
    const string PackRoot = "Assets/ThirdParty/Toon Fantasy Nature/";
    const string MaterialFolder = "Assets/6.Materials";
    const string GeneratedName = "Generated";
    const string EnemyPrefabPath = "Assets/2.Model/Prefabs/Swordsman.prefab"; // 웨이브 기본 적
    // 이웃 구역과 맞닿는 지형 가장자리 높이. 모든 구역이 같은 값을 써야 이음새가 안 생김
    const float SeamHeight = 8f;
    const float SeamBand = 8f;

    // 구역 순서 = 배치 순서 (구역 3·보스는 테마만 추가하면 됨)
    // waves: 웨이브별 검병 수 (기획서 20번: 구역 1은 2웨이브, 2·3은 3웨이브). ZoneArena의 웨이브가 비어 있을 때만 채움
    // number·title: HUD 구역 배너 문구 (테마에 비어 있을 때만 채움)
    static readonly (string path, System.Func<ZoneTheme> create, int[] waves, string number, string title)[] Zones =
    {
        (Zone1ThemePath, CreateZone1Theme, new[] { 2, 3 }, "구역 1", "산문"),
        (Zone2ThemePath, CreateZone2Theme, new[] { 2, 3, 3 }, "구역 2", "안개 낀 숲길"),
        (TempleThemePath, CreateTempleTheme, new[] { 2, 2, 1 }, "구역 3", "폐사찰"), // 방패병·돌격병은 ConfigureTemple이 추가
        (BossThemePath, CreateBossTheme, new int[0], "최종", "흑뢰의 제단"), // 웨이브는 ConfigureBoss가 보스 1명으로
        (Zone3ThemePath, CreateZone3Theme, new int[0], "시련", "시련의 터"), // 웨이브는 ZoneArena가 끝없이 생성
    };

    static System.Random rng;
    static Vector3 origin; // 지금 생성 중인 구역의 중심
    static readonly Dictionary<GameObject, Bounds> boundsCache = new Dictionary<GameObject, Bounds>();

    // 구역 메뉴: 전체 / 개별. 어느 쪽이든 먼저 전체 위치를 다시 계산함
    [MenuItem("Tools/Map/Generate All Zones")]
    public static void GenerateAll() // Polish Pass에서도 호출
    {
        ZoneTheme[] themes = LoadAllThemes();
        if (themes == null) return;
        for (int i = 0; i < themes.Length; i++)
        {
            Generate(themes[i], i == 0, i == 0, i == themes.Length - 1, Zones[i].waves);
            Configure(Zones[i].path, themes[i]);
        }
    }

    // 구역별 추가 설정
    static void Configure(string path, ZoneTheme theme)
    {
        if (path == Zone3ThemePath) ConfigureTrial(theme);
        else if (path == TempleThemePath) ConfigureTemple(theme);
        else if (path == BossThemePath) ConfigureBoss(theme);
    }

    [MenuItem("Tools/Map/Generate Zone 1 (Sanmun)")]
    static void GenerateZone1() => GenerateSingle(0);

    [MenuItem("Tools/Map/Generate Zone 2 (Forest)")]
    static void GenerateZone2() => GenerateSingle(1);

    [MenuItem("Tools/Map/Generate Zone 3 (Temple)")]
    static void GenerateZone3() => GenerateSingle(2);

    [MenuItem("Tools/Map/Generate Boss Zone")]
    static void GenerateBoss() => GenerateSingle(3);

    [MenuItem("Tools/Map/Generate Trial")]
    static void GenerateTrial() => GenerateSingle(4); // 시련의 터는 보스 구역 뒤로

    // 크래시 원인: 소품 2,287개를 정적 배칭하면 플레이 시작 때 나무마다 정점을 월드 좌표로 복제해 합친 거대한 메시가 생겨
    // GPU 공유 메모리(16GB)를 다 써서 D3D12 장치가 끊김 → 정적 배칭을 쓰지 않고, 이미 붙은 표시는 이 메뉴로 지움
    [MenuItem("Tools/Map/Clear Generated Static")]
    static void ClearAllStatic()
    {
        int total = 0;
        foreach (var (path, _, _, _, _) in Zones)
        {
            var theme = AssetDatabase.LoadAssetAtPath<ZoneTheme>(path);
            GameObject root = theme != null ? GameObject.Find(theme.zoneName) : null;
            Transform generated = root != null ? root.transform.Find(GeneratedName) : null;
            if (generated == null) continue;
            foreach (Transform t in generated.GetComponentsInChildren<Transform>(true))
            {
                StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                if ((flags & StaticEditorFlags.BatchingStatic) == 0) continue;
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, flags & ~StaticEditorFlags.BatchingStatic);
                total++;
            }
            EditorSceneManager.MarkSceneDirty(root.scene);
        }
        Debug.Log($"[ZoneGenerator] 정적 배칭 표시 해제 {total}개 · 씬을 저장한 뒤 플레이하세요");
    }

    [MenuItem("Tools/Map/Clear All Generated")]
    static void ClearAll()
    {
        foreach (var (path, _, _, _, _) in Zones)
        {
            var theme = AssetDatabase.LoadAssetAtPath<ZoneTheme>(path);
            GameObject root = theme != null ? GameObject.Find(theme.zoneName) : null;
            Transform generated = root != null ? root.transform.Find(GeneratedName) : null;
            if (generated != null) Undo.DestroyObjectImmediate(generated.gameObject);
        }
    }

    // 씬의 기본 분위기(하늘·안개·해)는 구역 1 것으로 둠. 나머지 구역은 플레이 중 ZoneArena가 다가갈 때 전환
    static void GenerateSingle(int index)
    {
        ZoneTheme[] themes = LoadAllThemes();
        if (themes == null) return;
        Generate(themes[index], index == 0, index == 0, index == themes.Length - 1, Zones[index].waves);
        Configure(Zones[index].path, themes[index]);
    }

    // 폐사찰: 웨이브에 추가 적이 하나도 없을 때만 기본 구성을 넣음 (인스펙터 튜닝 보존)
    // 1웨이브 검병 2 + 방패병 1 / 2웨이브 검병 2 + 돌격병 2 / 3웨이브 검병 1 + 방패병 1 + 돌격병 1 + 정예 1
    static void ConfigureTemple(ZoneTheme theme)
    {
        GameObject root = GameObject.Find(theme.zoneName);
        ZoneArena arena = root != null ? root.GetComponent<ZoneArena>() : null;
        if (arena == null) return;

        var guardian = AssetDatabase.LoadAssetAtPath<GameObject>(GuardianPrefabPath);
        var charger = AssetDatabase.LoadAssetAtPath<GameObject>(ChargerPrefabPath);
        if (guardian == null || charger == null)
        {
            Debug.LogWarning("[ZoneGenerator] 방패병·돌격병 프리팹이 없어 폐사찰 웨이브가 검병뿐입니다. Tools/Setup/Zone 3 Enemies를 실행한 뒤 다시 생성하세요.");
            return;
        }

        var so = new SerializedObject(arena);
        SerializedProperty waves = so.FindProperty("waves");
        if (waves.arraySize < 3) return;
        for (int i = 0; i < waves.arraySize; i++)
            if (waves.GetArrayElementAtIndex(i).FindPropertyRelative("extras").arraySize > 0) return;

        SetExtras(waves.GetArrayElementAtIndex(0), (guardian, 1));
        SetExtras(waves.GetArrayElementAtIndex(1), (charger, 2));
        SetExtras(waves.GetArrayElementAtIndex(2), (guardian, 1), (charger, 1));
        SerializedProperty last = waves.GetArrayElementAtIndex(2);
        last.FindPropertyRelative("elitePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(ElitePrefabPath);
        if (last.FindPropertyRelative("elitePrefab").objectReferenceValue != null) last.FindPropertyRelative("eliteCount").intValue = 1;
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(root.scene);
    }

    // 보스 구역: 웨이브가 비어 있을 때만 보스 1명 (등장 직후 잠깐 멈춤 → 등장 모션)
    static void ConfigureBoss(ZoneTheme theme)
    {
        GameObject root = GameObject.Find(theme.zoneName);
        ZoneArena arena = root != null ? root.GetComponent<ZoneArena>() : null;
        if (arena == null) return;

        var boss = AssetDatabase.LoadAssetAtPath<GameObject>(BossSetup.BossPrefab);
        if (boss == null)
        {
            Debug.LogWarning("[ZoneGenerator] 보스 프리팹이 없어 보스 구역 웨이브가 비어 있습니다. Tools/Setup/Boss를 실행한 뒤 다시 생성하세요.");
            return;
        }

        var so = new SerializedObject(arena);
        so.FindProperty("quickRetry").boolValue = true; // 보스전은 결계 안에서 바로 재도전
        so.ApplyModifiedProperties();
        SerializedProperty waves = so.FindProperty("waves");
        if (waves.arraySize > 0) return;
        waves.arraySize = 1;
        SerializedProperty wave = waves.GetArrayElementAtIndex(0);
        wave.FindPropertyRelative("enemyPrefab").objectReferenceValue = boss;
        wave.FindPropertyRelative("count").intValue = 1;
        wave.FindPropertyRelative("elitePrefab").objectReferenceValue = null;
        wave.FindPropertyRelative("eliteCount").intValue = 0;
        wave.FindPropertyRelative("extras").arraySize = 0;
        so.FindProperty("firstWaveDelay").floatValue = 1.2f;
        so.FindProperty("spawnRadius").floatValue = 11f;
        so.FindProperty("spawnHold").floatValue = 1f;
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(root.scene);
    }

    static void SetExtras(SerializedProperty wave, params (GameObject prefab, int count)[] groups)
    {
        SerializedProperty list = wave.FindPropertyRelative("extras");
        list.arraySize = groups.Length;
        for (int i = 0; i < groups.Length; i++)
        {
            list.GetArrayElementAtIndex(i).FindPropertyRelative("prefab").objectReferenceValue = groups[i].prefab;
            list.GetArrayElementAtIndex(i).FindPropertyRelative("count").intValue = groups[i].count;
        }
    }

    // 시련의 터: 끝없는 웨이브 켜고 기본 적·정예 프리팹 연결 (수치는 ZoneArena 인스펙터에서 조절)
    static void ConfigureTrial(ZoneTheme theme)
    {
        GameObject root = GameObject.Find(theme.zoneName);
        ZoneArena arena = root != null ? root.GetComponent<ZoneArena>() : null;
        if (arena == null) return;

        var so = new SerializedObject(arena);
        so.FindProperty("endless").boolValue = true;
        so.FindProperty("xpPerWave").floatValue = 0.05f;
        so.FindProperty("endlessEnemy").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
        so.FindProperty("endlessElite").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(ElitePrefabPath);
        // 시련 3웨이브부터 방패병·돌격병이 섞여 나옴 (프리팹이 있을 때만)
        SerializedProperty specials = so.FindProperty("endlessSpecials");
        GameObject[] extra = { AssetDatabase.LoadAssetAtPath<GameObject>(GuardianPrefabPath), AssetDatabase.LoadAssetAtPath<GameObject>(ChargerPrefabPath) };
        extra = extra.Where(p => p != null).ToArray();
        specials.arraySize = extra.Length;
        for (int i = 0; i < extra.Length; i++) specials.GetArrayElementAtIndex(i).objectReferenceValue = extra[i];
        so.ApplyModifiedProperties();

        if (so.FindProperty("endlessElite").objectReferenceValue == null)
            Debug.LogWarning("[ZoneGenerator] 정예 프리팹이 없어 시련에 정예가 나오지 않습니다. Tools/Setup/Elite Swordsman을 먼저 실행하세요.");
        EditorSceneManager.MarkSceneDirty(root.scene);
    }

    static ZoneTheme[] LoadAllThemes()
    {
        var themes = new ZoneTheme[Zones.Length];
        for (int i = 0; i < Zones.Length; i++)
        {
            themes[i] = AssetDatabase.LoadAssetAtPath<ZoneTheme>(Zones[i].path);
            if (themes[i] == null) themes[i] = Zones[i].create();
            if (themes[i] == null) return null;


            if (string.IsNullOrEmpty(themes[i].displayName))
            {
                themes[i].displayNumber = Zones[i].number;
                themes[i].displayName = Zones[i].title;
                EditorUtility.SetDirty(themes[i]);
            }
        }

        // 앞 구역 지형 끝에 다음 구역 지형이 바로 붙도록 중심을 계산
        for (int i = 1; i < themes.Length; i++)
        {
            ZoneTheme prev = themes[i - 1];
            Vector3 next = prev.origin + Vector3.forward * (prev.terrainSize * 0.5f + themes[i].terrainSize * 0.5f);
            if (themes[i].origin == next) continue;
            themes[i].origin = next;
            EditorUtility.SetDirty(themes[i]);
        }
        AssetDatabase.SaveAssets();
        return themes;
    }

    // capSouth/capNorth: 이웃 구역이 없는 쪽 길 끝만 막음 (구역 사이 길은 열어 둠)
    public static void Generate(ZoneTheme theme, bool applyAtmosphere = true, bool capSouth = true, bool capNorth = true, int[] defaultWaves = null)
    {
        rng = new System.Random(theme.seed);
        boundsCache.Clear();
        origin = theme.origin;

        GameObject root = GameObject.Find(theme.zoneName);
        if (root == null)
        {
            root = new GameObject(theme.zoneName);
            Undo.RegisterCreatedObjectUndo(root, "Create Zone");
        }
        Undo.RecordObject(root.transform, "Zone Origin");
        root.transform.position = origin;

        Transform old = root.transform.Find(GeneratedName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        var generated = new GameObject(GeneratedName);
        Undo.RegisterCreatedObjectUndo(generated, "Generate Zone");
        generated.transform.SetParent(root.transform, false);

        // 예전 테스트용 평면 바닥은 지형과 겹치므로 끔 (지우지 않음)
        GameObject oldGround = GameObject.Find("Ground");
        if (oldGround != null && oldGround.transform.root != root.transform)
        {
            Undo.RecordObject(oldGround, "Disable Ground");
            oldGround.SetActive(false);
        }

        Terrain terrain = BuildTerrain(theme, generated.transform);
        BuildInvisibleWall(theme, generated.transform, capSouth, capNorth);
        (GameObject entrance, GameObject exit) = BuildGates(theme, generated.transform, terrain);
        Transform respawn = BuildRespawnPoint(theme, generated.transform, terrain);

        Transform wallGroup = Group(generated, "WallRocks");
        int wallRocks = PlaceWallRocks(theme, wallGroup, terrain) + PlaceSlopeRocks(theme, wallGroup, terrain); // 비탈 절벽 바위
        Transform innerGroup = Group(generated, "InnerRocks");
        int innerRocks = PlaceInnerRocks(theme, innerGroup, terrain) + PlacePathEdge(theme, innerGroup, terrain); // 길가 바위 · 고사리
        int trees = PlaceTrees(theme, Group(generated, "Trees"), terrain);
        int cover = PlaceCover(theme, Group(generated, "Cover"), terrain);
        int stones = PlacePathStones(theme, Group(generated, "PathStones"), terrain);
        PlaceLandmarks(theme, Group(generated, "Landmarks"), terrain);
        PlacePonds(theme, Group(generated, "Water"), terrain);
        PlaceParticles(theme, Group(generated, "Particles"), terrain);
        EnsureProbe(theme, generated.transform);
        if (applyAtmosphere) ApplyAtmosphere(theme);

        ZoneArena arena = root.GetComponent<ZoneArena>();
        if (arena == null) arena = Undo.AddComponent<ZoneArena>(root);
        var so = new SerializedObject(arena);
        so.FindProperty("radius").floatValue = theme.combatRadius;
        so.FindProperty("entranceBarrier").objectReferenceValue = entrance;
        so.FindProperty("exitBarrier").objectReferenceValue = exit;
        so.FindProperty("theme").objectReferenceValue = theme;
        so.FindProperty("atmosphereRadius").floatValue = theme.wallRadius + 10f;
        so.FindProperty("respawnPoint").objectReferenceValue = respawn;
        FillDefaultWaves(so.FindProperty("waves"), defaultWaves);
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log($"[ZoneGenerator] {theme.zoneName} 완료 · 벽 바위 {wallRocks}, 안쪽 바위 {innerRocks}, 나무 {trees}, 풀·덤불 {cover}, 돌길 {stones} (seed {theme.seed})");
    }

    // 지형 높이 · 문 · 결계 · 벽 · 랜드마크는 그대로 두고 바위 · 나무 · 풀 · 돌길 · 파티클 묶음과 지형 질감만 다시 만듦
    // 셋업 스크립트가 Generated 안의 결계 · 부활 지점을 다른 오브젝트에 연결해 둔 씬(던전 · 마을 · 수련장 · 연습장)용
    public static bool RebuildProps(ZoneTheme theme)
    {
        GameObject root = GameObject.Find(theme.zoneName);
        Transform generated = root != null ? root.transform.Find(GeneratedName) : null;
        Terrain terrain = generated != null ? generated.GetComponentInChildren<Terrain>(true) : null;
        if (terrain == null)
        {
            Debug.LogWarning($"[ZoneGenerator] {theme.zoneName}/Generated 지형이 없어 건너뜀");
            return false;
        }

        rng = new System.Random(theme.seed);
        boundsCache.Clear();
        origin = theme.origin;

        Undo.RegisterCompleteObjectUndo(terrain.terrainData, "Repaint Zone");
        Undo.RecordObject(terrain.transform, "Terrain Base");
        terrain.transform.position = new Vector3(terrain.transform.position.x, origin.y - GroundBase(theme), terrain.transform.position.z); // 연못을 팔 만큼 지형을 내림
        WriteHeights(theme, terrain.terrainData); // 골짜기 · 비탈 등 높이도 다시 (공터 · 길 중심 높이는 그대로 0)
        PaintLayers(theme, terrain.terrainData);
        PaintDetails(theme, terrain.terrainData);
        ConfigureTerrain(terrain, theme);
        RebuildInvisibleWall(theme, generated);
        RestyleGates(theme, generated); // 결계는 그대로 두고 문 모양만 새로
        EditorUtility.SetDirty(terrain.terrainData);

        Transform wallGroup = Regroup(generated, "WallRocks");
        int wallRocks = PlaceWallRocks(theme, wallGroup, terrain) + PlaceSlopeRocks(theme, wallGroup, terrain);
        Transform innerGroup = Regroup(generated, "InnerRocks");
        int innerRocks = PlaceInnerRocks(theme, innerGroup, terrain) + PlacePathEdge(theme, innerGroup, terrain);
        int trees = PlaceTrees(theme, Regroup(generated, "Trees"), terrain);
        int cover = PlaceCover(theme, Regroup(generated, "Cover"), terrain);
        int stones = PlacePathStones(theme, Regroup(generated, "PathStones"), terrain);
        PlaceLandmarks(theme, Regroup(generated, "Landmarks"), terrain); // 카툰 정자 → 테마 랜드마크
        PlacePonds(theme, Regroup(generated, "Water"), terrain);
        PlaceParticles(theme, Regroup(generated, "Particles"), terrain);
        EnsureProbe(theme, generated);

        EditorSceneManager.MarkSceneDirty(root.scene);
        Debug.Log($"[ZoneGenerator] {theme.zoneName} 소품만 다시 생성 · 벽 바위 {wallRocks}, 안쪽 바위 {innerRocks}, 나무 {trees}, 풀·덤불 {cover}, 돌길 {stones}");
        return true;
    }

    // 길 양옆 투명 벽이 새 지형에 맞게 생기도록 다시 만듦 (끝 막이 여부는 기존 것을 따름)
    static void RebuildInvisibleWall(ZoneTheme t, Transform generated)
    {
        Transform old = generated.Find("InvisibleWall");
        bool capSouth = old != null && old.Find("Wall_SouthEnd") != null;
        bool capNorth = old != null && old.Find("Wall_NorthEnd") != null;
        int index = old != null ? old.GetSiblingIndex() : -1;
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        BuildInvisibleWall(t, generated, capSouth, capNorth);
        Transform wall = generated.Find("InvisibleWall");
        Undo.RegisterCreatedObjectUndo(wall.gameObject, "Rebuild Invisible Wall");
        if (index >= 0) wall.SetSiblingIndex(index);
    }

    // 같은 이름 묶음을 지우고 같은 순서 자리에 빈 묶음을 새로 만듦
    static Transform Regroup(Transform generated, string name)
    {
        Transform old = generated.Find(name);
        int index = old != null ? old.GetSiblingIndex() : -1;
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        Transform group = Group(generated.gameObject, name);
        Undo.RegisterCreatedObjectUndo(group.gameObject, "Rebuild Zone Props");
        if (index >= 0) group.SetSiblingIndex(index);
        return group;
    }

    // ===== 지형 =====
    // 아레나와 문 앞 길은 평평하게, 벽 바깥은 언덕으로 솟아 "산 속 공터" 느낌
    static float Height(ZoneTheme t, float x, float z)
    {
        float r = Mathf.Sqrt(x * x + z * z);
        float flat = t.wallRadius + 2f;
        float width = t.hillWidth;
        float k = Mathf.Clamp01(t.hillRoughness);
        if (k > 0f) // 공터 가장자리를 방향마다 다르게 물리고, 언덕 폭도 곳곳 다르게
        {
            float a = Mathf.Atan2(z, x);
            flat += Mathf.PerlinNoise(Mathf.Cos(a) * 1.4f + t.seed * 3.3f, Mathf.Sin(a) * 1.4f + t.seed * 1.7f) * 7f * k;
            width *= Mathf.Lerp(1f, 0.6f + 0.8f * Mathf.PerlinNoise(x * 0.025f + t.seed * 5.1f, z * 0.025f + t.seed * 2.9f), k);
        }
        float rise = Mathf.Clamp01((r - flat) / width);
        rise = rise * rise * (3f - 2f * rise);

        float noise = Mathf.PerlinNoise(x * 0.045f + t.seed * 13.1f, z * 0.045f + t.seed * 7.3f);
        float h = rise * (t.hillHeight + noise * t.hillNoise);
        if (k > 0f) // 봉우리 · 골짜기 (큰 노이즈) + 잔굴곡 (작은 노이즈, 공터 밖에서만)
        {
            float big = Mathf.PerlinNoise(x * 0.018f + t.seed * 2.1f, z * 0.018f + t.seed * 4.7f);
            h = rise * (t.hillHeight * Mathf.Lerp(1f, 0.55f + 0.95f * big, k) + noise * t.hillNoise);
            float bumps = (Mathf.PerlinNoise(x * 0.16f + t.seed * 9.7f, z * 0.16f + t.seed * 6.1f) - 0.5f) * 1.6f * k;
            h += bumps * Mathf.Clamp01((r - t.wallRadius - 1f) / 4f);
            h = Mathf.Max(0f, h);
        }

        // 길가 둑 폭을 곳곳 다르게(평행한 둑 방지) + 길 주변 언덕을 낮춰 골짜기처럼
        float plainFade = Mathf.Max(1f, t.corridorFade);
        float fade = plainFade;
        if (k > 0f) fade *= Mathf.Lerp(1f, 0.6f + 0.8f * Mathf.PerlinNoise(x * 0.05f + t.seed * 8.3f, z * 0.05f + t.seed * 3.9f), k);
        h = Cut(t, x, z, h, fade);

        // 핵심: 이음매는 길 · 골짜기까지 다 깎은 뒤 마지막에 맞춤. 노이즈 없는 같은 규칙으로 깎은 높이로 모아야
        // 이웃 구역(시드 · 로컬 좌표가 다름)과 경계가 정확히 같아져 틈이 안 생김
        float toEdge = t.terrainSize * 0.5f - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
        float seam = Cut(t, x, z, SeamHeight, plainFade);
        return Mathf.Lerp(seam, h, Mathf.Clamp01(toEdge / SeamBand)) - PondDent(t, x, z); // 연못은 구역 안쪽이라 이음매와 무관
    }

    // ===== 연못 =====
    // 0 = 연못 중심, 1 = 물가. 방향마다 물가 반지름을 0.85~1.15배로 흔들어 둥근 접시 모양을 피함
    static float PondDistance(ZoneTheme t, float x, float z)
    {
        float best = 99f;
        if (t.ponds == null) return best;
        for (int i = 0; i < t.ponds.Length; i++)
        {
            ZoneTheme.Pond p = t.ponds[i];
            if (p.radius <= 0f) continue;
            float dx = x - p.position.x, dz = z - p.position.y;
            float a = Mathf.Atan2(dz, dx);
            float shape = 0.85f + 0.3f * Mathf.PerlinNoise(Mathf.Cos(a) * 1.3f + t.seed * 0.7f + i * 5.1f, Mathf.Sin(a) * 1.3f + i * 3.3f);
            best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz) / (p.radius * shape));
        }
        return best;
    }

    static float PondDent(ZoneTheme t, float x, float z)
    {
        if (!HasPonds(t)) return 0f;
        float d = PondDistance(t, x, z);
        return t.pondDepth * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.15f, d))); // 바닥은 평평 · 가장자리는 완만
    }

    static bool HasPonds(ZoneTheme t) => t.ponds != null && t.ponds.Length > 0 && t.pondDepth > 0f;

    // 연못을 파려면 지형 바닥이 공터(0)보다 낮아야 함 → 높이 값을 이만큼 올리고 지형을 이만큼 내림 (실제 높이는 그대로)
    static float GroundBase(ZoneTheme t) => HasPonds(t) ? t.pondDepth + 0.3f : 0f;

    static bool InPond(ZoneTheme t, Vector3 pos, float margin) =>
        HasPonds(t) && t.ponds.Any(p => p.radius > 0f && new Vector2(pos.x - p.position.x, pos.z - p.position.y).magnitude < p.radius * 1.2f + margin);

    // 물면(원판 메시) + 물가를 따라 듬성듬성 돌 · 풀. 물면은 물가보다 넓게 깔고 지형이 가장자리를 덮음
    const float WaterLevel = -0.12f;

    static void PlacePonds(ZoneTheme t, Transform parent, Terrain terrain)
    {
        if (!HasPonds(t)) return;
        Mesh disc = WaterDisc();
        for (int i = 0; i < t.ponds.Length; i++)
        {
            ZoneTheme.Pond p = t.ponds[i];
            if (p.radius <= 0f) continue;
            Vector3 center = new Vector3(p.position.x, 0f, p.position.y);

            var water = new GameObject($"Pond_{i}");
            water.transform.SetParent(parent, false);
            water.transform.position = origin + center + Vector3.up * WaterLevel;
            water.transform.localScale = Vector3.one * p.radius * 1.45f;
            water.AddComponent<MeshFilter>().sharedMesh = disc;
            var mr = water.AddComponent<MeshRenderer>();
            mr.sharedMaterial = t.waterMaterial;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            water.AddComponent<PlanarWaterReflection>(); // 거울 반사

            // 물가 = 방향마다 PondDistance가 1이 되는 거리
            int stones = Mathf.RoundToInt(Mathf.PI * 2f * p.radius / 1.1f); // 더 촘촘 · 크게
            for (int s = 0; s < stones && t.pondStones != null && t.pondStones.Length > 0; s++)
            {
                if (RangeF(0f, 1f) < 0.3f) continue; // 틈을 둬서 자연스럽게
                float a = (s + RangeF(-0.3f, 0.3f)) / stones * Mathf.PI * 2f;
                Vector3 pos = center + ShoreOffset(t, center, a) * RangeF(0.98f, 1.12f);
                float size = RangeF(0f, 1f) < 0.15f ? RangeF(2f, 3f) : RangeF(0.7f, 1.7f);
                GameObject go = Spawn(Pick(t.pondStones), parent, terrain, pos, size, false, size * 0.2f, true);
                if (go != null) go.transform.rotation = Quaternion.Euler(RangeF(-12f, 12f), RangeF(0f, 360f), RangeF(-12f, 12f));
            }
            int plants = Mathf.RoundToInt(p.radius * 4.5f);
            for (int s = 0; s < plants && t.pondPlants != null && t.pondPlants.Length > 0; s++)
            {
                float a = RangeF(0f, Mathf.PI * 2f);
                Vector3 pos = center + ShoreOffset(t, center, a) * RangeF(1.05f, 1.35f);
                Spawn(Pick(t.pondPlants), parent, terrain, pos, 0f, false, 0f, false);
            }
        }
    }

    // 연못 중심에서 a 방향 물가까지 (PondDistance 기준 이분 탐색)
    static Vector3 ShoreOffset(ZoneTheme t, Vector3 center, float a)
    {
        Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
        float lo = 0f, hi = 30f;
        for (int k = 0; k < 18; k++)
        {
            float mid = (lo + hi) * 0.5f;
            Vector3 q = center + dir * mid;
            if (PondDistance(t, q.x, q.z) < 1f) lo = mid; else hi = mid;
        }
        return dir * lo;
    }

    // 반지름 1 원판 (가운데 촘촘한 고리 5겹 · 둘레 48칸)
    internal static Mesh WaterDisc()
    {
        string path = $"{DataFolder}/Water_Disc.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh != null) return mesh;
        mesh = new Mesh { name = "Water_Disc" };
        const int seg = 48, rings = 5;
        var verts = new List<Vector3> { Vector3.zero };
        var tris = new List<int>();
        for (int r = 1; r <= rings; r++)
        for (int s = 0; s < seg; s++)
        {
            float a = s * Mathf.PI * 2f / seg;
            verts.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r / (float)rings));
        }
        for (int s = 0; s < seg; s++) { tris.Add(0); tris.Add(1 + (s + 1) % seg); tris.Add(1 + s); }
        for (int r = 1; r < rings; r++)
        for (int s = 0; s < seg; s++)
        {
            int a0 = 1 + (r - 1) * seg + s, a1 = 1 + (r - 1) * seg + (s + 1) % seg;
            int b0 = a0 + seg, b1 = a1 + seg;
            tris.AddRange(new[] { a0, a1, b1, a0, b1, b0 });
        }
        mesh.SetVertices(verts);
        mesh.SetNormals(verts.Select(_ => Vector3.up).ToList());
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    static float Cut(ZoneTheme t, float x, float z, float h, float fade)
    {
        if (t.valleyWidth > 0f)
        {
            float valley = GateStrip(t, x, z, t.gateHalfWidth + fade * 0.5f, t.valleyWidth);
            valley = valley * valley * (3f - 2f * valley);
            h *= Mathf.Lerp(1f, 0.3f, valley);
        }
        return h * (1f - GateStrip(t, x, z, t.gateHalfWidth, fade)); // 열린 문 방향으로만 길
    }

    static void WriteHeights(ZoneTheme t, TerrainData data)
    {
        int res = t.hillRoughness > 0f ? 257 : 129; // 잔굴곡이 보이게 해상도 올림
        float bottom = GroundBase(t);
        float maxHeight = Mathf.Max(t.hillHeight * (t.hillRoughness > 0f ? 1.5f : 1f) + t.hillNoise + 1f, SeamHeight) + 2f + bottom;
        data.heightmapResolution = res;
        data.size = new Vector3(t.terrainSize, maxHeight, t.terrainSize);

        float half = t.terrainSize * 0.5f;
        var heights = new float[res, res];
        for (int iz = 0; iz < res; iz++)
        for (int ix = 0; ix < res; ix++)
        {
            float x = ix / (float)(res - 1) * t.terrainSize - half;
            float z = iz / (float)(res - 1) * t.terrainSize - half;
            heights[iz, ix] = (Height(t, x, z) + bottom) / maxHeight;
        }
        data.SetHeights(0, 0, heights);
    }

    static Terrain BuildTerrain(ZoneTheme t, Transform parent)
    {
        if (!AssetDatabase.IsValidFolder(DataFolder)) AssetDatabase.CreateFolder("Assets/11.Data", "Zone");

        string dataPath = $"{DataFolder}/{t.zoneName}_Terrain.asset";
        var data = AssetDatabase.LoadAssetAtPath<TerrainData>(dataPath);
        if (data == null)
        {
            data = new TerrainData();
            AssetDatabase.CreateAsset(data, dataPath);
        }

        WriteHeights(t, data); // 소품만 다시 만들 때도 쓰도록 분리
        PaintLayers(t, data);
        PaintDetails(t, data);
        float half = t.terrainSize * 0.5f;
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssets();

        GameObject go = Terrain.CreateTerrainGameObject(data);
        ConfigureTerrain(go.GetComponent<Terrain>(), t);
        go.name = "Terrain";
        go.transform.SetParent(parent, false);
        go.transform.position = origin + new Vector3(-half, -GroundBase(t), -half);
        return go.GetComponent<Terrain>();
    }

    // 레이어 0 풀, 1 아레나 흙 마당, 2 문 앞 길
    static void PaintLayers(ZoneTheme t, TerrainData data)
    {
        var list = new List<TerrainLayer> { t.groundLayer, t.arenaLayer, t.roadLayer };
        int extraIndex = -1, slopeIndex = -1; // 4 · 5번째 질감은 있을 때만
        if (t.extraLayer != null && t.extraAmount > 0f) { extraIndex = list.Count; list.Add(t.extraLayer); }
        if (t.slopeLayer != null) { slopeIndex = list.Count; list.Add(t.slopeLayer); }
        int pondIndex = -1; // 물가 젖은 흙
        if (t.pondLayer != null && HasPonds(t)) { pondIndex = list.Count; list.Add(t.pondLayer); }
        var layers = list.ToArray();
        if (layers.Any(l => l == null))
        {
            Debug.LogWarning("[ZoneGenerator] Terrain Layer가 비어 있어 칠하기를 건너뜁니다.");
            return;
        }
        data.terrainLayers = layers;

        const int res = 128;
        data.alphamapResolution = res;
        float half = t.terrainSize * 0.5f;
        var maps = new float[res, res, layers.Length];
        float flat = t.wallRadius + 2f;
        for (int iz = 0; iz < res; iz++)
        for (int ix = 0; ix < res; ix++)
        {
            float x = (ix + 0.5f) / res * t.terrainSize - half;
            float z = (iz + 0.5f) / res * t.terrainSize - half;
            float r = Mathf.Sqrt(x * x + z * z);

            float arena = 1f - Mathf.Clamp01((r - (t.combatRadius - 1f)) / 3f);
            float road = GateStrip(t, x, z, t.gateHalfWidth - 1f, 2f) * (1f - arena);
            float grass = Mathf.Max(0f, 1f - arena - road);

            // 바깥 땅 일부를 4번째 질감으로: 얼룩 노이즈 + 언덕으로 갈수록 많이
            float extra = 0f;
            if (extraIndex >= 0)
            {
                float patch = Mathf.PerlinNoise(x * 0.07f + t.seed * 3.7f, z * 0.07f + t.seed * 5.1f);
                float hill = Mathf.Clamp01((r - flat) / Mathf.Max(1f, t.hillWidth));
                extra = grass * Mathf.Clamp01((patch - 0.5f) * 3f + hill * 0.6f) * Mathf.Clamp01(t.extraAmount);
                grass -= extra;
            }
            float sum = arena + road + grass + extra;

            // 가파른 곳(25°~40°)은 돌 질감으로 덮음 → 비탈에 늘어진 낙엽 질감이 안 보이게
            float slope = 0f;
            if (slopeIndex >= 0)
                slope = Mathf.Clamp01((data.GetSteepness((ix + 0.5f) / res, (iz + 0.5f) / res) - 25f) / 15f);
            float wet = pondIndex >= 0 ? 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 1.6f, PondDistance(t, x, z))) : 0f;
            slope *= 1f - wet;
            float keep = (1f - slope - wet) / sum;

            maps[iz, ix, 0] = grass * keep;
            maps[iz, ix, 1] = arena * keep;
            maps[iz, ix, 2] = road * keep;
            if (extraIndex >= 0) maps[iz, ix, extraIndex] = extra * keep;
            if (slopeIndex >= 0) maps[iz, ix, slopeIndex] = slope;
            if (pondIndex >= 0) maps[iz, ix, pondIndex] = wet;
        }
        data.SetAlphamaps(0, 0, maps);
    }

    // ===== 경계 =====
    // 보이지 않는 원형 벽: 바위 사이 틈으로 빠져나가지 않게. 문 자리는 비우고 결계가 막음
    static void BuildInvisibleWall(ZoneTheme t, Transform parent, bool capSouth, bool capNorth)
    {
        var wall = new GameObject("InvisibleWall");
        wall.transform.SetParent(parent, false);

        const int segments = 64;
        float r = t.wallRadius - 0.5f;
        float length = 2f * Mathf.PI * r / segments * 1.1f;
        for (int i = 0; i < segments; i++)
        {
            float a = (i + 0.5f) * Mathf.PI * 2f / segments;
            Vector3 pos = new Vector3(Mathf.Cos(a) * r, 3f, Mathf.Sin(a) * r);
            if (InGate(t, pos, 0f)) continue;

            var seg = new GameObject($"Wall_{i:00}");
            seg.transform.SetParent(wall.transform, false);
            seg.transform.localPosition = pos;
            seg.transform.localRotation = Quaternion.LookRotation(-new Vector3(pos.x, 0f, pos.z).normalized, Vector3.up);
            seg.AddComponent<BoxCollider>().size = new Vector3(length, 6f, 1f);
        }

        // 길 비탈이 완만하면(corridorFade > 6) 길가 언덕으로 올라가 지형 밖으로 나갈 수 있어 길 양옆을 굽은 길 따라 막음
        if (t.corridorFade > 6f || t.valleyWidth > 0f) BuildCorridorWalls(t, wall.transform); // 골짜기도 오를 수 있어 막음

        // 문 밖 길 끝은 지형 가장자리라 떨어지지 않게 막음
        float end = t.terrainSize * 0.5f - 3f;
        foreach (float side in new[] { -1f, 1f })
        {
            if (side < 0f ? !capSouth : !capNorth) continue;
            var cap = new GameObject(side < 0f ? "Wall_SouthEnd" : "Wall_NorthEnd");
            cap.transform.SetParent(wall.transform, false);
            cap.transform.localPosition = new Vector3(0f, 3f, side * end);
            cap.AddComponent<BoxCollider>().size = new Vector3(t.gateHalfWidth * 2f + 12f, 6f, 1f);
        }
    }

    // 남쪽 입구, 북쪽 출구에 붉은 문 + 결계(콜라이더). 결계 열고 닫기는 ZoneArena 담당
    // 동 · 서 문도 만들 수 있음 (Gate_East · Gate_West). 입구 = 남쪽(없으면 처음 찾은 문), 출구 = 남쪽 입구가 있을 때의 북쪽 문
    static (GameObject entrance, GameObject exit) BuildGates(ZoneTheme t, Transform parent, Terrain terrain)
    {
        Material gateMat = GetOrCreateMaterial("Zone_Gate", false, t.gateColor);
        Material barrierMat = GetOrCreateMaterial("Zone_Barrier", true, t.barrierColor);

        GameObject south = t.gateSouth ? BuildGate("Gate_Entrance", Vector3.back, t, parent, terrain, gateMat, barrierMat) : null;
        GameObject north = t.gateNorth ? BuildGate("Gate_Exit", Vector3.forward, t, parent, terrain, gateMat, barrierMat) : null;
        GameObject east = t.gateEast ? BuildGate("Gate_East", Vector3.right, t, parent, terrain, gateMat, barrierMat) : null;
        GameObject west = t.gateWest ? BuildGate("Gate_West", Vector3.left, t, parent, terrain, gateMat, barrierMat) : null;
        if (south != null) return (south, north);
        return (north ?? east ?? west, null);
    }

    // 입구 방향 (부활 위치 기준): 남쪽 문이 있으면 남, 없으면 처음 찾은 문
    static void BuildCorridorWalls(ZoneTheme t, Transform parent)
    {
        const float step = 3f;
        float end = t.terrainSize * 0.5f;
        float offset = t.gateHalfWidth + 3f;
        var dirs = new List<Vector3>();
        if (t.gateSouth) dirs.Add(Vector3.back);
        if (t.gateNorth) dirs.Add(Vector3.forward);
        if (t.gateEast) dirs.Add(Vector3.right);
        if (t.gateWest) dirs.Add(Vector3.left);
        foreach (Vector3 dir in dirs)
        {
            Vector3 side = Side(dir);
            float r = t.wallRadius - 0.5f;
            float start = Mathf.Sqrt(Mathf.Max(0f, r * r - offset * offset)); // 원형 투명 벽과 맞닿는 지점부터 (틈 없게)
            for (float d = start; d < end; d += step)
            {
                Vector3 a = dir * d + side * Meander(t, d);
                Vector3 b = dir * (d + step) + side * Meander(t, d + step);
                Vector3 tangent = (b - a).normalized;
                Vector3 normal = Side(tangent);
                foreach (float s in new[] { -1f, 1f })
                {
                    var seg = new GameObject("Wall_Path");
                    seg.transform.SetParent(parent, false);
                    seg.transform.localPosition = (a + b) * 0.5f + normal * (offset * s) + Vector3.up * 3f;
                    seg.transform.localRotation = Quaternion.LookRotation(tangent, Vector3.up);
                    seg.AddComponent<BoxCollider>().size = new Vector3(1f, 8f, step * 1.15f);
                }
            }
        }
    }

    static Vector3 EntranceDir(ZoneTheme t) =>
        t.gateSouth ? Vector3.back : t.gateNorth ? Vector3.forward : t.gateEast ? Vector3.right : t.gateWest ? Vector3.left : Vector3.back;

    // 핵심: 열린 문 방향의 길 띠 안이면 1 (가장자리 fade 폭만큼 부드럽게). 남북 문만 있으면 예전 계산과 같음
    static float GateStrip(ZoneTheme t, float x, float z, float halfWidth, float fade)
    {
        float v = 0f;
        // 길 중심선이 Meander만큼 옆(문 기준 side 방향)으로 굽음. 북 +x · 남 -x · 동 -z · 서 +z → 이웃 구역과 이어지면 S자
        if (t.gateNorth && z >= 0f) v = Mathf.Max(v, Strip(x - Meander(t, z), halfWidth, fade));
        if (t.gateSouth && z <= 0f) v = Mathf.Max(v, Strip(x + Meander(t, -z), halfWidth, fade));
        if (t.gateEast && x >= 0f) v = Mathf.Max(v, Strip(z + Meander(t, x), halfWidth, fade));
        if (t.gateWest && x <= 0f) v = Mathf.Max(v, Strip(z - Meander(t, -x), halfWidth, fade));
        return v;
    }

    static float Strip(float lateral, float halfWidth, float fade) => 1f - Mathf.Clamp01((Mathf.Abs(lateral) - halfWidth) / fade);

    // 문(벽 반지름)과 지형 끝(이음매)에서 0, 그 사이에서 반원처럼 옆으로 휨
    static float Meander(ZoneTheme t, float d)
    {
        if (t.pathMeander <= 0f || d <= t.wallRadius) return 0f;
        float span = Mathf.Max(1f, t.terrainSize * 0.5f - t.wallRadius);
        return t.pathMeander * Mathf.Sin(Mathf.PI * Mathf.Clamp01((d - t.wallRadius) / span));
    }

    static Vector3 Side(Vector3 dir) => new Vector3(dir.z, 0f, -dir.x);

    static bool InGate(ZoneTheme t, Vector3 pos, float margin) => GateStrip(t, pos.x, pos.z, t.gateHalfWidth + margin, 0.0001f) > 0.5f;

    static GameObject BuildGate(string name, Vector3 dir, ZoneTheme t, Transform parent, Terrain terrain, Material gateMat, Material barrierMat)
    {
        var gate = new GameObject(name);
        gate.transform.SetParent(parent, false);
        Vector3 basePos = dir * t.wallRadius;
        basePos.y = GroundY(terrain, origin + basePos);
        gate.transform.localPosition = basePos;
        gate.transform.localRotation = Quaternion.LookRotation(dir, Vector3.up); // 동서 문은 옆으로 돌림

        float w = t.gateHalfWidth;
        if (t.gateMaterial != null) BuildTorii(gate.transform, t);
        else
        {
            Part(gate.transform, "Pillar_L", new Vector3(-(w + 0.4f), 2.75f, 0f), new Vector3(0.5f, 5.5f, 0.5f), gateMat, true);
            Part(gate.transform, "Pillar_R", new Vector3(w + 0.4f, 2.75f, 0f), new Vector3(0.5f, 5.5f, 0.5f), gateMat, true);
            Part(gate.transform, "Beam_Top", new Vector3(0f, 5.7f, 0f), new Vector3(w * 2f + 2.4f, 0.45f, 0.7f), gateMat, false);
            Part(gate.transform, "Beam_Low", new Vector3(0f, 4.9f, 0f), new Vector3(w * 2f + 0.9f, 0.3f, 0.45f), gateMat, false);
        }

        GameObject barrier = Part(gate.transform, "Barrier", new Vector3(0f, 2.5f, 0f), new Vector3(w * 2f, 5f, 0.3f), barrierMat, true);
        if (t.gateMaterial != null) FitBarrier(barrier.transform, t); // 도리이 관목 아래로
        barrier.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        return barrier;
    }

    // 부활 위치: 입구 문 바깥 길 위, 아레나(북쪽)를 바라봄
    static Transform BuildRespawnPoint(ZoneTheme t, Transform parent, Terrain terrain)
    {
        var point = new GameObject("RespawnPoint");
        point.transform.SetParent(parent, false);
        Vector3 dir = EntranceDir(t); // 입구가 동 · 서 · 북이어도 그 문 바깥
        Vector3 local = dir * (t.wallRadius + 3f) + Side(dir) * Meander(t, t.wallRadius + 3f); // 굽은 길 위
        local.y = GroundY(terrain, origin + local) + 0.1f;
        point.transform.localPosition = local;
        point.transform.localRotation = Quaternion.LookRotation(-dir, Vector3.up);
        return point.transform;
    }

    // 웨이브는 인스펙터에서 조절하는 값이라 비어 있을 때만 기본값을 넣음 (다시 생성해도 덮어쓰지 않음)
    static void FillDefaultWaves(SerializedProperty list, int[] counts)
    {
        if (list == null || list.arraySize > 0 || counts == null) return;

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnemyPrefabPath);
        if (prefab == null) Debug.LogWarning($"[ZoneGenerator] {EnemyPrefabPath}가 없어 웨이브 적 프리팹을 비워 둡니다. Swordsman 셋업을 먼저 실행하세요.");

        list.arraySize = counts.Length;
        for (int i = 0; i < counts.Length; i++)
        {
            SerializedProperty wave = list.GetArrayElementAtIndex(i);
            wave.FindPropertyRelative("enemyPrefab").objectReferenceValue = prefab;
            wave.FindPropertyRelative("count").intValue = counts[i];
        }
    }

    static GameObject Part(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // ===== 배치 =====
    // 원을 따라 각도를 조금씩 넘기며 바위를 놓음. 다음 바위까지 간격은 이번 바위 크기에 비례
    static int PlaceWallRocks(ZoneTheme t, Transform parent, Terrain terrain)
    {
        if (!HasAny(t.wallRocks, "Wall Rocks")) return 0;

        int count = 0;
        float angle = 0f;
        while (angle < Mathf.PI * 2f)
        {
            float size = Range(t.wallRockSize);
            float r = t.wallRadius + size * 0.2f;
            Vector3 pos = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
            angle += size * t.wallRockSpacing / t.wallRadius;

            if (InGate(t, pos, 1.2f)) continue;
            Spawn(Pick(t.wallRocks), parent, terrain, pos, size, false, size * 0.15f, true);
            count++;
        }
        return count;
    }

    // 명신 도리이: 받침돌 위 둥근 기둥 2 · 관목(누키) · 현판 · 시마키 · 끝이 들린 검은 갓(가사기)
    internal static void BuildTorii(Transform gate, ZoneTheme t)
    {
        Material red = t.gateMaterial;
        Material black = t.gateTrimMaterial != null ? t.gateTrimMaterial : red;
        Material stone = t.gateBaseMaterial != null ? t.gateBaseMaterial : black;
        float x = t.gateHalfWidth + 0.5f;
        foreach (float s in new[] { -1f, 1f })
        {
            Prim(gate, s < 0f ? "Pillar_L" : "Pillar_R", PrimitiveType.Cylinder, new Vector3(s * x, 2.85f, 0f), new Vector3(0.62f, 2.85f, 0.62f), 0f, red, true);
            Prim(gate, "Kamebara", PrimitiveType.Cylinder, new Vector3(s * x, 0.3f, 0f), new Vector3(0.92f, 0.3f, 0.92f), 0f, black, false);
            Prim(gate, "BaseStone", PrimitiveType.Cube, new Vector3(s * x, -0.2f, 0f), new Vector3(1.4f, 0.6f, 1.4f), 0f, stone, false);
            Prim(gate, "Daiwa", PrimitiveType.Cylinder, new Vector3(s * x, 5.42f, 0f), new Vector3(0.74f, 0.06f, 0.74f), 0f, black, false);
        }
        Prim(gate, "Nuki", PrimitiveType.Cube, new Vector3(0f, 4.55f, 0f), new Vector3(x * 2f + 1.7f, 0.34f, 0.26f), 0f, red, false);
        Prim(gate, "Plaque", PrimitiveType.Cube, new Vector3(0f, 5.05f, 0f), new Vector3(0.85f, 1.05f, 0.3f), 0f, black, false);
        Prim(gate, "Shimaki", PrimitiveType.Cube, new Vector3(0f, 5.66f, 0f), new Vector3(x * 2f + 2.5f, 0.34f, 0.5f), 0f, red, false);
        float half = x + 1.55f;
        Prim(gate, "Kasagi", PrimitiveType.Cube, new Vector3(0f, 6.05f, 0f), new Vector3(half * 2f, 0.44f, 0.64f), 0f, black, false);
        foreach (float s in new[] { -1f, 1f })
            Prim(gate, "Kasagi_End", PrimitiveType.Cube, new Vector3(s * (half + 0.62f), 6.16f, 0f), new Vector3(1.4f, 0.42f, 0.62f), s * 9f, black, false);
    }

    static GameObject Prim(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 scale, float roll, Material mat, bool keepCollider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0f, 0f, roll);
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // 다른 씬(결계가 진행기 · 포탈에 연결됨)용: 문 오브젝트 · 결계는 그대로, 모양 부품만 새로
    static void RestyleGates(ZoneTheme t, Transform generated)
    {
        if (t.gateMaterial == null) return;
        foreach (Transform gate in generated)
        {
            if (!gate.name.StartsWith("Gate_")) continue;
            for (int i = gate.childCount - 1; i >= 0; i--)
                if (gate.GetChild(i).name != "Barrier") Undo.DestroyObjectImmediate(gate.GetChild(i).gameObject);
            BuildTorii(gate, t);
            Transform barrier = gate.Find("Barrier");
            if (barrier != null) { Undo.RecordObject(barrier, "Fit Barrier"); FitBarrier(barrier, t); }
        }
    }

    // 결계를 관목(누키, 4.4m) 아래 · 기둥 안쪽에 맞추고 바닥에 살짝 묻음 → 도리이 · 울퉁불퉁한 지형과 겹쳐 보이지 않게
    static void FitBarrier(Transform barrier, ZoneTheme t)
    {
        const float bottom = -0.3f, top = 4.3f;
        barrier.localPosition = new Vector3(0f, (bottom + top) * 0.5f, 0f);
        barrier.localScale = new Vector3((t.gateHalfWidth + 0.15f) * 2f, top - bottom, 0.3f);
    }

    // 지형 그리기 설정: 먼 곳 LOD로 이웃 지형과 어긋나 틈이 보이지 않게 + 디테일(풀) 보이는 거리
    static void ConfigureTerrain(Terrain terrain, ZoneTheme t)
    {
        terrain.heightmapPixelError = 1f;
        terrain.detailObjectDistance = t.detailDistance;
        terrain.detailObjectDensity = 1f;
        PrepareForBakedLight(terrain); // 다시 생성해도 간접광 굽기 설정 유지
    }

    // 간접광(APV) 굽기용: 지형이 빛 반사에 참여(Contribute GI)하고, 받는 쪽은 라이트맵 대신 프로브로 → 굽기 빠르고 데이터 작음
    // GPU 인스턴싱으로 지형 그리기 (드로우콜 감소)
    public static void PrepareForBakedLight(Terrain terrain)
    {
        terrain.drawInstanced = true;
        GameObjectUtility.SetStaticEditorFlags(terrain.gameObject,
            GameObjectUtility.GetStaticEditorFlags(terrain.gameObject) | StaticEditorFlags.ContributeGI);
        var so = new SerializedObject(terrain);
        SerializedProperty receive = so.FindProperty("m_ReceiveGI");
        if (receive != null) receive.intValue = (int)ReceiveGI.LightProbes;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // 핵심: 지형 디테일 풀. 공터 가운데 · 길 · 가파른 곳은 비우고, 공터 가장자리부터 바깥으로 무리 지어 깔림
    // 칸(약 0.9m)마다 0~3포기 · GPU 인스턴싱 → 프리팹 수백 개보다 훨씬 가볍게 수만 포기
    static void PaintDetails(ZoneTheme t, TerrainData data)
    {
        var protos = new List<GameObject>();
        if (t.detailDensity > 0f && t.detailGrass != null) protos.AddRange(t.detailGrass.Where(p => p != null));
        int grassCount = protos.Count;
        if (t.detailDensity > 0f && t.detailPlants != null) protos.AddRange(t.detailPlants.Where(p => p != null));

        const int res = 128;
        data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
        data.SetDetailResolution(res, 16);
        data.detailPrototypes = protos.Select(p => new DetailPrototype
        {
            prototype = p,
            usePrototypeMesh = true,
            useInstancing = true,
            renderMode = DetailRenderMode.VertexLit,
            minWidth = 0.8f, maxWidth = 1.3f,
            minHeight = 0.75f, maxHeight = 1.3f,
            noiseSpread = 0.4f,
            healthyColor = Color.white,
            dryColor = new Color(0.85f, 0.8f, 0.68f),
        }).ToArray();
        if (protos.Count == 0) return;

        var random = new System.Random(t.seed * 31 + 7); // 다른 배치 순서에 영향 없게 따로
        var layers = new int[protos.Count][,];
        for (int i = 0; i < layers.Length; i++) layers[i] = new int[res, res];
        float half = t.terrainSize * 0.5f;
        for (int iz = 0; iz < res; iz++)
        for (int ix = 0; ix < res; ix++)
        {
            float x = (ix + 0.5f) / res * t.terrainSize - half;
            float z = (iz + 0.5f) / res * t.terrainSize - half;
            float r = Mathf.Sqrt(x * x + z * z);
            float edge = Mathf.Clamp01((r - (t.combatRadius - 2f)) / 4f);
            float road = GateStrip(t, x, z, t.gateHalfWidth - 0.5f, 1.5f);
            float steep = data.GetSteepness((ix + 0.5f) / res, (iz + 0.5f) / res);
            float flatK = 1f - Mathf.Clamp01((steep - 32f) / 10f);
            float patch = Mathf.PerlinNoise(x * 0.11f + t.seed * 1.3f, z * 0.11f + t.seed * 2.7f);
            float w = edge * (1f - road) * flatK * Mathf.Clamp01(patch * 1.7f - 0.25f) * t.detailDensity;
            if (HasPonds(t)) w *= Mathf.InverseLerp(1.15f, 1.5f, PondDistance(t, x, z)); // 물 속 · 물가는 비움
            if (w <= 0.02f) continue;

            if (grassCount > 0)
            {
                float pick = Mathf.PerlinNoise(x * 0.05f + t.seed * 4.1f, z * 0.05f + t.seed * 0.7f);
                int gi = Mathf.Min(grassCount - 1, (int)(pick * grassCount));
                layers[gi][iz, ix] = Mathf.Clamp(Mathf.RoundToInt(w * 3f + (float)random.NextDouble() * 0.6f - 0.3f), 0, 3);
            }
            if (protos.Count > grassCount && r > t.wallRadius - 1f && random.NextDouble() < w * 0.35f)
                layers[grassCount + random.Next(protos.Count - grassCount)][iz, ix] = 1;
        }
        for (int i = 0; i < layers.Length; i++) data.SetDetailLayer(0, 0, i, layers[i]);
    }

    // 가파른 비탈(26° 이상)에 흙벽 · 절벽 바위를 박아 매끈한 비탈을 가림. 비탈 아래쪽을 바라보게
    static int PlaceSlopeRocks(ZoneTheme t, Transform parent, Terrain terrain)
    {
        if (t.slopeRockCount <= 0 || !HasAny(t.slopeRocks, "Slope Rocks")) return 0;
        TerrainData d = terrain.terrainData;
        Vector3 tp = terrain.transform.position;
        float half = t.terrainSize * 0.5f - 6f;
        int count = 0;
        for (int attempt = 0; attempt < t.slopeRockCount * 60 && count < t.slopeRockCount; attempt++)
        {
            Vector3 pos = new Vector3(RangeF(-half, half), 0f, RangeF(-half, half));
            if (new Vector2(pos.x, pos.z).magnitude < t.wallRadius + 3f || InGate(t, pos, 4f)) continue;
            float nx = (origin.x + pos.x - tp.x) / d.size.x, nz = (origin.z + pos.z - tp.z) / d.size.z;
            if (d.GetSteepness(nx, nz) < 26f) continue;

            GameObject go = Spawn(Pick(t.slopeRocks), parent, terrain, pos, 0f, false, 0.4f, true);
            go.transform.localScale *= RangeF(0.8f, 1.3f);
            Vector3 n = d.GetInterpolatedNormal(nx, nz);
            n.y = 0f;
            if (n.sqrMagnitude > 0.001f) go.transform.rotation = Quaternion.LookRotation(n.normalized, Vector3.up) * Quaternion.Euler(0f, RangeF(-25f, 25f), 0f);
            count++;
        }
        return count;
    }

    // 구역마다 실시간 반사 프로브 1개 (시작할 때 한 번만 굽힘) → 바위 · 잎 · 칠한 나무가 덜 납작해 보임
    static void EnsureProbe(ZoneTheme t, Transform generated)
    {
        Transform old = generated.Find("ReflectionProbe");
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        if (!t.reflectionProbe) return;

        var go = new GameObject("ReflectionProbe");
        go.transform.SetParent(generated, false);
        go.transform.position = origin + Vector3.up * 6f;
        var probe = go.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
        probe.resolution = 128;
        probe.size = new Vector3(t.terrainSize, 40f, t.terrainSize);
        probe.farClipPlane = 150f;
        probe.hdr = true;
        Undo.RegisterCreatedObjectUndo(go, "Reflection Probe");
    }

    // 길가를 따라 불규칙한 간격으로 작은 바위 · 고사리 (곧은 둑 대신 숲길 가장자리처럼)
    static int PlacePathEdge(ZoneTheme t, Transform parent, Terrain terrain)
    {
        if (t.valleyWidth <= 0f) return 0;
        bool rocks = t.wallRocks != null && t.wallRocks.Length > 0;
        bool ferns = t.outerCover != null && t.outerCover.Length > 0;
        if (!rocks && !ferns) return 0;

        int count = 0;
        float end = t.terrainSize * 0.5f - 4f;
        var dirs = new List<Vector3>();
        if (t.gateSouth) dirs.Add(Vector3.back);
        if (t.gateNorth) dirs.Add(Vector3.forward);
        if (t.gateEast) dirs.Add(Vector3.right);
        if (t.gateWest) dirs.Add(Vector3.left);
        foreach (Vector3 dir in dirs)
        {
            Vector3 side = Side(dir);
            foreach (float s in new[] { -1f, 1f })
            {
                for (float d = t.wallRadius + 2f + RangeF(0f, 3f); d < end; d += RangeF(2.5f, 6f))
                {
                    Vector3 pos = dir * d + side * (Meander(t, d) + s * (t.gateHalfWidth + RangeF(0.8f, 2.8f)));
                    if (rocks && (!ferns || RangeF(0f, 1f) < 0.55f))
                        Spawn(Pick(t.wallRocks), parent, terrain, pos, RangeF(1.5f, 3.5f), false, 0.15f, true);
                    else
                        Spawn(Pick(t.outerCover), parent, terrain, pos, 0f, false, 0f, false);
                    count++;
                }
            }
        }
        return count;
    }

    static int PlaceInnerRocks(ZoneTheme t, Transform parent, Terrain terrain)
    {
        if (!HasAny(t.innerRocks, "Inner Rocks")) return 0;

        int count = 0;
        for (int attempt = 0; attempt < t.innerRockCount * 10 && count < t.innerRockCount; attempt++)
        {
            Vector3 pos = RandomInRing(t.combatRadius + 0.5f, t.wallRadius - 1f);
            if (InGate(t, pos, 1f) || InPond(t, pos, 1f)) continue;
            Spawn(Pick(t.innerRocks), parent, terrain, pos, Range(t.innerRockSize), false, 0.1f, true);
            count++;
        }
        return count;
    }

    // 벽 바깥 띠에만 심고, 서로 최소 거리를 둠 (단순 거부 샘플링)
    static int PlaceTrees(ZoneTheme t, Transform parent, Terrain terrain)
    {
        if (!HasAny(t.trees, "Trees")) return 0;

        var placed = new List<Vector3>();
        float half = t.terrainSize * 0.5f - 4f;
        float minSqr = t.treeMinDistance * t.treeMinDistance;

        for (int attempt = 0; attempt < t.treeMaxCount * 20 && placed.Count < t.treeMaxCount; attempt++)
        {
            Vector3 pos = new Vector3(RangeF(-half, half), 0f, RangeF(-half, half));
            float r = new Vector2(pos.x, pos.z).magnitude;
            if (r < t.wallRadius + 2.5f || InPond(t, pos, 3f)) continue;
            if (InGate(t, pos, t.valleyWidth > 0f ? 4f : 2.5f)) continue; // 골짜기면 투명 벽 바로 뒤부터 숲
            if (placed.Any(p => (p - pos).sqrMagnitude < minSqr)) continue;

            placed.Add(pos);
            Spawn(Pick(t.trees), parent, terrain, pos, Range(t.treeHeight), true, 0.2f, true);
        }

        // 전투 공간 가장자리 ~ 벽 사이 큰 나무: 줄기는 싸움을 안 막고 가지가 공터 위를 덮어 그늘을 만듦
        int inner = 0;
        float innerMinSqr = 16f;
        for (int attempt = 0; attempt < t.innerTreeCount * 30 && inner < t.innerTreeCount; attempt++)
        {
            Vector3 pos = RandomInRing(t.combatRadius + 1.2f, t.wallRadius - 0.3f);
            if (InGate(t, pos, 2.5f) || InPond(t, pos, 2f)) continue;
            if (placed.Any(p => (p - pos).sqrMagnitude < innerMinSqr)) continue;
            placed.Add(pos);
            Spawn(Pick(t.trees), parent, terrain, pos, Range(t.treeHeight), true, 0.2f, true);
            inner++;
        }
        return placed.Count;
    }

    // 풀·덤불은 콜라이더를 떼서 이동·회피·일섬을 막지 않게
    static int PlaceCover(ZoneTheme t, Transform parent, Terrain terrain)
    {
        int count = 0;
        if (t.arenaCover != null && t.arenaCover.Length > 0)
        {
            for (int i = 0; i < t.arenaCoverCount; i++)
            {
                Vector3 pos = RandomInRing(1.5f, t.combatRadius - 0.5f);
                if (InPond(t, pos, 0.3f)) continue;
                Spawn(Pick(t.arenaCover), parent, terrain, pos, 0f, false, 0f, false);
                count++;
            }
        }

        if (t.outerCover != null && t.outerCover.Length > 0)
        {
            for (int attempt = 0; attempt < t.outerCoverCount * 5 && count < t.arenaCoverCount + t.outerCoverCount; attempt++)
            {
                Vector3 pos = RandomInRing(t.wallRadius + 0.5f, t.wallRadius + Mathf.Max(1f, t.outerCoverReach)); // 띠 폭을 테마에서
                if (InGate(t, pos, 0.5f) || InPond(t, pos, 0.3f)) continue;
                Spawn(Pick(t.outerCover), parent, terrain, pos, 0f, false, 0f, false);
                count++;
            }
        }
        return count;
    }

    // 벽 바깥 대각선 네 곳 (문이 있는 남북 축을 피함). 콜라이더 유지 → 벽 너머 배경
    static void PlaceLandmarks(ZoneTheme t, Transform parent, Terrain terrain)
    {
        if (t.landmarks == null || t.landmarks.Length == 0) return;
        float r = t.wallRadius + t.landmarkDistance;
        for (int i = 0; i < 4; i++)
        {
            float a = (45f + 90f * i) * Mathf.Deg2Rad;
            GameObject prefab = t.landmarks[i % t.landmarks.Length];
            if (prefab == null) continue;
            GameObject go = Spawn(prefab, parent, terrain, new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r, t.landmarkSize, false, 0.1f, true);
            Vector3 look = origin - go.transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) go.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);

            // 랜드마크 앞(공터 쪽)에 돌계단
            if (t.landmarkStairs != null && t.landmarkStairs.Length > 0 && look.sqrMagnitude > 0.01f)
            {
                GameObject stairPrefab = Pick(t.landmarkStairs);
                if (stairPrefab == null) continue;
                Vector3 front = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (r - t.landmarkSize * 0.5f - t.stairSize * 0.4f);
                GameObject stair = Spawn(stairPrefab, parent, terrain, front, t.stairSize, false, 0.15f, true);
                stair.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up) * Quaternion.Euler(0f, t.stairYaw, 0f);
            }
        }
        PlaceBridges(t, parent, terrain);
    }

    // 핵심: 북쪽 길 중간(굽은 길 위)에 길을 가로지르는 나무다리. 양 끝은 길가 언덕에 걸치고, 가운데는 길 위 bridgeClearance 이상
    // 프리팹마다 긴 축(X/Z) · 피벗이 달라서 경계 상자로 방향 · 중심 · 바닥을 맞춤. 장식이라 콜라이더 뗌
    static void PlaceBridges(ZoneTheme t, Transform parent, Terrain terrain)
    {
        if (!t.placeBridges || t.bridges == null || t.bridges.Length == 0 || !t.gateNorth) return; // 켜야 놓음
        GameObject prefab = Pick(t.bridges);
        if (prefab == null) return;

        float span = t.terrainSize * 0.5f - t.wallRadius;
        float d = t.wallRadius + span * 0.55f;
        Vector3 center = Vector3.forward * d + Side(Vector3.forward) * Meander(t, d);
        Vector3 ahead = Vector3.forward * (d + 1f) + Side(Vector3.forward) * Meander(t, d + 1f);
        Vector3 tangent = (ahead - center).normalized;
        Vector3 across = Side(tangent);

        Bounds b = PrefabBounds(prefab);
        bool longX = b.size.x >= b.size.z;
        float scale = t.bridgeSpan / Mathf.Max(0.01f, longX ? b.size.x : b.size.z);
        Quaternion rot = Quaternion.LookRotation(longX ? tangent : across, Vector3.up);

        float half = t.bridgeSpan * 0.5f;
        float endY = Mathf.Min(GroundY(terrain, origin + center + across * half), GroundY(terrain, origin + center - across * half));
        float pathY = GroundY(terrain, origin + center);
        float bottom = Mathf.Max(endY - 0.3f, pathY + t.bridgeClearance);

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.rotation = rot;
        go.transform.localScale = Vector3.one * scale;
        Vector3 offset = rot * (b.center * scale);
        Vector3 pos = origin + center - new Vector3(offset.x, 0f, offset.z);
        pos.y = bottom - b.min.y * scale;
        go.transform.position = pos;
        foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
    }

    static int PlacePathStones(ZoneTheme t, Transform parent, Terrain terrain)
    {
        if (!HasAny(t.pathStones, "Path Stones")) return 0;

        int count = 0;
        float end = t.terrainSize * 0.5f - 6f;
        var dirs = new List<Vector3>(); // 열린 문 방향마다 돌길
        if (t.gateSouth) dirs.Add(Vector3.back);
        if (t.gateNorth) dirs.Add(Vector3.forward);
        if (t.gateEast) dirs.Add(Vector3.right);
        if (t.gateWest) dirs.Add(Vector3.left);
        foreach (Vector3 dir in dirs)
        {
            Vector3 side = Side(dir); // 길 가로 방향으로 살짝 흔듦
            for (float d = t.wallRadius + 1.5f; d < end; d += t.pathStoneSpacing)
            {
                Vector3 pos = dir * d + side * (Meander(t, d) + RangeF(-0.6f, 0.6f)); // 굽은 길 따라
                Spawn(Pick(t.pathStones), parent, terrain, pos, t.pathStoneSize, false, 0.08f, true); // [변경] 밟고 지나가게 충돌 유지
                count++;
            }
        }
        return count;
    }

    static void PlaceParticles(ZoneTheme t, Transform parent, Terrain terrain)
    {
        if (t.groundParticles != null && t.groundParticles.Length > 0)
        {
            for (int i = 0; i < t.groundParticleCount; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / t.groundParticleCount;
                Vector3 pos = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (t.wallRadius + 6f);
                Spawn(Pick(t.groundParticles), parent, terrain, pos, 0f, false, 0f, true);
            }
        }

        if (t.overheadParticles != null)
        {
            foreach (GameObject prefab in t.overheadParticles.Where(p => p != null))
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                go.transform.position = origin + new Vector3(0f, 9f, 0f);
            }
        }
    }

    // size > 0이면 크기를 맞춤 (byHeight: 높이 기준, 아니면 가장 긴 변). sink: 땅에 묻는 깊이
    static GameObject Spawn(GameObject prefab, Transform parent, Terrain terrain, Vector3 pos, float size, bool byHeight, float sink, bool keepColliders)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);

        float scale = 1f;
        if (size > 0f)
        {
            Bounds b = PrefabBounds(prefab);
            float source = byHeight ? b.size.y : Mathf.Max(b.size.x, b.size.y, b.size.z);
            if (source > 0.001f) scale = size / source;
        }

        pos += origin; // 배치 계산은 구역 중심 기준, 실제 위치는 월드
        pos.y = GroundY(terrain, pos) - sink;
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, RangeF(0f, 360f), 0f);
        go.transform.localScale = Vector3.one * scale;

        if (!keepColliders)
            foreach (Collider c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        return go;
    }

    // 프리팹마다 원본 크기를 한 번만 잼 (LOD가 여러 개라도 전체 렌더러 범위)
    static Bounds PrefabBounds(GameObject prefab)
    {
        if (boundsCache.TryGetValue(prefab, out Bounds cached)) return cached;

        var temp = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        temp.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        temp.transform.localScale = Vector3.one;

        Renderer[] renderers = temp.GetComponentsInChildren<Renderer>();
        Bounds b = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Vector3.zero, Vector3.one);
        foreach (Renderer r in renderers) b.Encapsulate(r.bounds);

        Object.DestroyImmediate(temp);
        boundsCache[prefab] = b;
        return b;
    }

    static float GroundY(Terrain terrain, Vector3 pos) => terrain != null ? terrain.SampleHeight(pos) + terrain.transform.position.y : 0f;

    // ===== 분위기 =====
    public static void ApplyAtmosphere(ZoneTheme t) // 구역 없는 씬(수련장 · 연습장)의 분위기를 숲 메뉴에서 저장
    {
        if (t.skybox != null)
        {
            RenderSettings.skybox = t.skybox;
            RenderSettings.ambientMode = AmbientMode.Skybox;
        }

        RenderSettings.fog = t.fog;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = t.fogColor;
        RenderSettings.fogDensity = t.fogDensity;

        Light sun = RenderSettings.sun;
        if (sun == null) sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
        if (sun != null)
        {
            Undo.RecordObject(sun, "Zone Sun");
            Undo.RecordObject(sun.transform, "Zone Sun");
            sun.color = t.sunColor;
            sun.transform.rotation = Quaternion.Euler(t.sunEuler);
        }

        DynamicGI.UpdateEnvironment();
    }

    // ===== 공용 =====
    static Transform Group(GameObject parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        return go.transform;
    }

    static Material GetOrCreateMaterial(string name, bool transparent, Color color)
    {
        string path = $"{MaterialFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;

        Shader shader = Shader.Find(transparent ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
        mat = new Material(shader) { name = name };
        mat.SetColor("_BaseColor", color);
        if (transparent)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }
        else
        {
            mat.SetFloat("_Smoothness", 0.2f);
        }

        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    static bool HasAny(GameObject[] list, string label)
    {
        if (list != null && list.Any(p => p != null)) return true;
        Debug.LogWarning($"[ZoneGenerator] {label} 목록이 비어 있어 건너뜁니다.");
        return false;
    }

    static GameObject Pick(GameObject[] list)
    {
        GameObject[] valid = list.Where(p => p != null).ToArray();
        return valid[rng.Next(valid.Length)];
    }

    static float RangeF(float min, float max) => min + (float)rng.NextDouble() * (max - min);
    static float Range(Vector2 range) => RangeF(range.x, range.y);

    static Vector3 RandomInRing(float inner, float outer)
    {
        float a = RangeF(0f, Mathf.PI * 2f);
        float r = Mathf.Sqrt(RangeF(inner * inner, outer * outer)); // 면적 기준 균등 분포
        return new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
    }

    // ===== 구역별 기본값 (에셋이 없을 때 한 번만 만듦) =====
    // 공통 준비를 분리
    static ZoneTheme NewTheme(string zoneName)
    {
        if (AssetDatabase.LoadAssetAtPath<Object>(PackRoot.TrimEnd('/')) == null)
        {
            Debug.LogError($"[ZoneGenerator] {PackRoot} 폴더가 없습니다. Toon Fantasy Nature(URP)를 ThirdParty에 임포트하세요.");
            return null;
        }
        if (!AssetDatabase.IsValidFolder(DataFolder)) AssetDatabase.CreateFolder("Assets/11.Data", "Zone");

        var theme = ScriptableObject.CreateInstance<ZoneTheme>();
        theme.zoneName = zoneName;
        return theme;
    }

    static ZoneTheme SaveTheme(ZoneTheme theme, string path)
    {
        AssetDatabase.CreateAsset(theme, path);
        AssetDatabase.SaveAssets();
        Debug.Log($"[ZoneGenerator] 테마 생성: {path}");
        return theme;
    }

    static ZoneTheme CreateZone1Theme()
    {
        ZoneTheme theme = NewTheme("Zone_1_Sanmun");
        if (theme == null) return null;

        theme.groundLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Grass_1A_D.terrainlayer");
        theme.arenaLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Earth_1A_D.terrainlayer");
        theme.roadLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Dirt_Road_1A_D.terrainlayer");

        theme.wallRocks = Prefabs("Rocks", "TFF_Rock_Large_");
        theme.innerRocks = Prefabs("Rocks", "TFF_Rock_Medium_").Concat(Prefabs("Rocks", "TFF_Rock_Small_")).ToArray();
        theme.trees = Prefabs("Vegetation/Trees", "TFF_Pine_Tree_");
        theme.arenaCover = Prefabs("Vegetation/Plants", "TFF_Grass_Patch_");
        theme.outerCover = Prefabs("Vegetation/Plants", "TFF_Bush_0").Concat(Prefabs("Vegetation/Plants", "TFF_Fern_")).ToArray();
        theme.pathStones = Prefabs("Rocks", "TFF_Stone_Slab_");

        theme.skybox = Load<Material>("Skyboxes/TFF_Skybox_Day_01A.mat");
        theme.groundParticles = new[] { Load<GameObject>("Particles/TFF_Fog_01A.prefab") };
        theme.overheadParticles = new[] { Load<GameObject>("Particles/TFF_Falling_Leaves_01A.prefab") };

        return SaveTheme(theme, Zone1ThemePath);
    }

    // 구역 2: 안개 낀 소나무 숲길. 나무를 빽빽하게, 안개를 진하게, 해는 낮고 차갑게
    static ZoneTheme CreateZone2Theme()
    {
        ZoneTheme theme = NewTheme("Zone_2_Forest");
        if (theme == null) return null;

        theme.seed = 2;
        theme.terrainSize = 110f;
        theme.hillHeight = 12f;
        theme.hillNoise = 5f;
        theme.hillWidth = 18f;

        theme.groundLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Grass_2A_D.terrainlayer");
        theme.arenaLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Earth_2A_D.terrainlayer");
        theme.roadLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Dirt_Road_1A_D.terrainlayer");

        theme.wallRocks = Prefabs("Rocks", "TFF_Rock_Large_");
        theme.wallRockSize = new Vector2(3.5f, 5.5f);
        theme.innerRocks = Prefabs("Rocks", "TFF_Rock_Medium_").Concat(Prefabs("Vegetation/Trees", "TFF_Tree_Trunk_")).ToArray();
        theme.innerRockCount = 10;
        theme.trees = Prefabs("Vegetation/Trees", "TFF_Pine_Tree_");
        theme.treeHeight = new Vector2(12f, 19f);
        theme.treeMinDistance = 3.2f;
        theme.treeMaxCount = 320;
        theme.arenaCover = Prefabs("Vegetation/Plants", "TFF_Grass_Patch_").Concat(Prefabs("Vegetation/Plants", "TFF_Fern_")).ToArray();
        theme.arenaCoverCount = 50;
        theme.outerCover = Prefabs("Vegetation/Plants", "TFF_Fern_")
            .Concat(Prefabs("Vegetation/Trees", "TFF_Branch_Fallen_"))
            .Concat(Prefabs("Vegetation/Trees", "TFF_Tree_Log_")).ToArray();
        theme.outerCoverCount = 110;
        theme.pathStones = Prefabs("Rocks", "TFF_Stone_Slab_");

        theme.skybox = Load<Material>("Skyboxes/TFF_Skybox_Day_01A.mat");
        theme.fogColor = new Color(0.6f, 0.68f, 0.7f);
        theme.fogDensity = 0.02f;
        theme.sunColor = new Color(0.85f, 0.9f, 1f);
        theme.sunEuler = new Vector3(28f, 20f, 0f);
        theme.groundParticles = new[] { Load<GameObject>("Particles/TFF_Fog_01A.prefab") };
        theme.groundParticleCount = 10;
        theme.overheadParticles = new[]
        {
            Load<GameObject>("Particles/TFF_Falling_Leaves_01A.prefab"),
            Load<GameObject>("Particles/TFF_Sun_Shaft_01A.prefab")
        };

        return SaveTheme(theme, Zone2ThemePath);
    }

    // 시련의 터: 해 질 녘 붉은 하늘 아래 넓게 트인 바위 분지. 나무는 성기게, 안쪽 바위는 적게(다수전 공간 확보)
    static ZoneTheme CreateZone3Theme()
    {
        ZoneTheme theme = NewTheme("Zone_3_Trial");
        if (theme == null) return null;

        theme.seed = 3;
        theme.terrainSize = 110f;
        theme.combatRadius = 18f;
        theme.wallRadius = 21f;
        theme.hillHeight = 14f;
        theme.hillNoise = 6f;
        theme.hillWidth = 16f;

        theme.groundLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Grass_2A_D.terrainlayer");
        theme.arenaLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Dirt_Road_1A_D.terrainlayer");
        theme.roadLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Earth_1A_D.terrainlayer");

        theme.wallRocks = Prefabs("Rocks", "TFF_Rock_Large_");
        theme.wallRockSize = new Vector2(5f, 8f);
        theme.innerRocks = Prefabs("Rocks", "TFF_Rock_Small_");
        theme.innerRockCount = 4;
        theme.trees = Prefabs("Vegetation/Trees", "TFF_Pine_Tree_");
        theme.treeMinDistance = 6f;
        theme.treeMaxCount = 120;
        theme.arenaCover = Prefabs("Vegetation/Plants", "TFF_Grass_Patch_");
        theme.arenaCoverCount = 20;
        theme.outerCover = Prefabs("Vegetation/Plants", "TFF_Bush_0");
        theme.outerCoverCount = 60;
        theme.pathStones = Prefabs("Rocks", "TFF_Stone_Slab_");

        theme.skybox = Load<Material>("Skyboxes/TFF_Skybox_Day_01A.mat");
        theme.fogColor = new Color(0.62f, 0.42f, 0.42f);
        theme.fogDensity = 0.014f;
        theme.sunColor = new Color(1f, 0.62f, 0.42f);
        theme.sunEuler = new Vector3(14f, -60f, 0f);
        theme.groundParticles = new[] { Load<GameObject>("Particles/TFF_Fog_01A.prefab") };
        theme.groundParticleCount = 6;
        theme.overheadParticles = new GameObject[0];
        theme.gateColor = new Color(0.35f, 0.12f, 0.45f);
        theme.barrierColor = new Color(0.7f, 0.45f, 1f, 0.35f);

        return SaveTheme(theme, Zone3ThemePath);
    }

    // 구역 3 폐사찰: 해 질 녘 잿빛 안개, 마른 나무와 부러진 나무, 무너진 정자·기둥·울타리 잔해
    static ZoneTheme CreateTempleTheme()
    {
        ZoneTheme theme = NewTheme("Zone_3_Temple");
        if (theme == null) return null;

        theme.seed = 4;
        theme.terrainSize = 110f;
        theme.hillHeight = 11f;
        theme.hillNoise = 5f;
        theme.hillWidth = 18f;

        theme.groundLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Earth_2A_D.terrainlayer");
        theme.arenaLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Dirt_Road_1A_D.terrainlayer");
        theme.roadLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Earth_1A_D.terrainlayer");

        theme.wallRocks = Prefabs("Rocks", "TFF_Rock_Large_");
        theme.wallRockSize = new Vector2(4f, 6.5f);
        theme.innerRocks = Prefabs("Structures", "TFF_Wooden_Pole_").Concat(Prefabs("Rocks", "TFF_Rock_Medium_")).ToArray();
        theme.innerRockCount = 10;
        theme.innerRockSize = new Vector2(1.5f, 3.5f);
        theme.trees = Prefabs("Vegetation/Trees", "TFF_Birch_Tree_Dry_")
            .Concat(Prefabs("Vegetation/Trees", "TFF_Oak_Tree_"))
            .Concat(Prefabs("Vegetation/Trees", "TFF_Tree_Broken_")).ToArray();
        theme.treeHeight = new Vector2(8f, 14f);
        theme.treeMinDistance = 4.5f;
        theme.treeMaxCount = 170;
        theme.arenaCover = Prefabs("Decals", "TFF_Fallen_Leaves_").Concat(Prefabs("Decals", "TFF_Decal_Debris_")).ToArray();
        theme.arenaCoverCount = 30;
        theme.outerCover = Prefabs("Props", "TFF_Debris_")
            .Concat(Prefabs("Props", "TFF_Wood_Stack_"))
            .Concat(Prefabs("Props", "TFF_Gas_Lamp_"))
            .Concat(Prefabs("Structures", "TFF_Wooden_Fence_")).ToArray();
        theme.outerCoverCount = 70;
        theme.landmarks = Prefabs("Structures", "TFF_Wooden_Pavilion_");
        theme.pathStones = Prefabs("Rocks", "TFF_Stone_Slab_");

        theme.skybox = Load<Material>("Skyboxes/TFF_Skybox_Day_01A.mat");
        theme.fogColor = new Color(0.55f, 0.52f, 0.6f);
        theme.fogDensity = 0.018f;
        theme.sunColor = new Color(0.9f, 0.78f, 0.7f);
        theme.sunEuler = new Vector3(20f, 140f, 0f);
        theme.groundParticles = new[] { Load<GameObject>("Particles/TFF_Fog_01A.prefab") };
        theme.groundParticleCount = 8;
        theme.overheadParticles = new[] { Load<GameObject>("Particles/TFF_Falling_Leaves_01A.prefab") };
        theme.gateColor = new Color(0.55f, 0.4f, 0.12f);
        theme.barrierColor = new Color(1f, 0.8f, 0.4f, 0.35f);

        return SaveTheme(theme, TempleThemePath);
    }

    // 보스 구역 흑뢰의 제단: 넓고 비운 원형 분지(도약 내려찍기 공간), 먹구름 낀 검붉은 하늘빛, 부러진 나무와 기둥 잔해
    static ZoneTheme CreateBossTheme()
    {
        ZoneTheme theme = NewTheme("Zone_4_Boss");
        if (theme == null) return null;

        theme.seed = 5;
        theme.terrainSize = 120f;
        theme.combatRadius = 20f;
        theme.wallRadius = 23f;
        theme.hillHeight = 16f;
        theme.hillNoise = 6f;
        theme.hillWidth = 16f;

        theme.groundLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Earth_2A_D.terrainlayer");
        theme.arenaLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Earth_1A_D.terrainlayer");
        theme.roadLayer = Load<TerrainLayer>("Terrain/Layer_TFF_Terrain_Dirt_Road_1A_D.terrainlayer");

        theme.wallRocks = Prefabs("Rocks", "TFF_Rock_Large_");
        theme.wallRockSize = new Vector2(5.5f, 8.5f);
        theme.innerRocks = Prefabs("Rocks", "TFF_Rock_Small_");
        theme.innerRockCount = 0; // 가운데는 비워 둠
        theme.trees = Prefabs("Vegetation/Trees", "TFF_Tree_Broken_").Concat(Prefabs("Vegetation/Trees", "TFF_Birch_Tree_Dry_")).ToArray();
        theme.treeHeight = new Vector2(9f, 15f);
        theme.treeMinDistance = 5f;
        theme.treeMaxCount = 120;
        theme.arenaCover = Prefabs("Decals", "TFF_Decal_Debris_");
        theme.arenaCoverCount = 16;
        theme.outerCover = Prefabs("Props", "TFF_Debris_").Concat(Prefabs("Structures", "TFF_Wooden_Pole_")).ToArray();
        theme.outerCoverCount = 50;
        theme.landmarks = Prefabs("Structures", "TFF_Wooden_Pavilion_");
        theme.pathStones = Prefabs("Rocks", "TFF_Stone_Slab_");

        theme.skybox = Load<Material>("Skyboxes/TFF_Skybox_Day_01A.mat");
        theme.fogColor = new Color(0.32f, 0.22f, 0.28f);
        theme.fogDensity = 0.022f;
        theme.sunColor = new Color(0.85f, 0.4f, 0.38f);
        theme.sunEuler = new Vector3(12f, 200f, 0f);
        theme.groundParticles = new[] { Load<GameObject>("Particles/TFF_Fog_01A.prefab") };
        theme.groundParticleCount = 10;
        theme.overheadParticles = new GameObject[0];
        theme.gateColor = new Color(0.4f, 0.06f, 0.08f);
        theme.barrierColor = new Color(1f, 0.25f, 0.25f, 0.35f);

        return SaveTheme(theme, BossThemePath);
    }

    static T Load<T>(string relative) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(PackRoot + relative);
        if (asset == null) Debug.LogWarning($"[ZoneGenerator] {PackRoot + relative}를 찾지 못했습니다.");
        return asset;
    }

    static GameObject[] Prefabs(string folder, string prefix)
    {
        return AssetDatabase.FindAssets("t:Prefab", new[] { PackRoot + "Prefabs/" + folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => System.IO.Path.GetFileName(p).StartsWith(prefix))
            .Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p))
            .Where(p => p != null)
            .ToArray();
    }
}
