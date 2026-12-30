using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Tools/Setup/Village Town — 지금 마을 씬에 대장간 · 의뢰판 · 산문 숲으로 가는 남쪽 문을 더함. 다시 실행하면 이 셋만 새로 만듦
//  마을의 다른 것(지형 · 집 · 등불 · 북쪽과 서쪽 포탈)은 건드리지 않음. 사람 모습(Resources/Village/Villager)도 여기서 만듦
public static class VillageTownSetup
{
    const string ScenePath = "Assets/1.Scene/Village.unity";
    const string Structures = "Assets/11.Data/Zone/Forest Look/Structures/";
    const string RootName = "VillageTown", PortalName = "Portal_Forest", GateName = "Gate_Forest";
    const string AnimRoot = "Assets/ThirdParty/SwordAnimationPack/Animation/Humanoid/";
    const string VillagerFolder = "Assets/Resources/Village", VillagerPath = VillagerFolder + "/Villager.prefab", VillagerController = "Assets/5.Animation/Villager.controller";

    static readonly Vector3 ForgeAt = new Vector3(10f, 0f, -12.5f), BoardAt = new Vector3(-6.5f, 0f, -14.5f), GateAt = new Vector3(0f, 0f, -26.2f);

    [MenuItem("Tools/Setup/Village Town")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        BuildVillager();
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Build();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Village] 대장간 · 의뢰판 · 산문 숲 문을 놓았습니다.");
    }

    // ===== 사람 =====
    static void BuildVillager()
    {
        if (!AssetDatabase.IsValidFolder(VillagerFolder)) AssetDatabase.CreateFolder("Assets/Resources", "Village");
        AssetDatabase.DeleteAsset(VillagerController);
        var controller = AnimatorController.CreateAnimatorControllerAtPath(VillagerController);
        AnimatorControllerLayer[] layers = controller.layers;
        layers[0].iKPass = true; // 대장장이 팔(VillagerArm)
        controller.layers = layers;
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        sm.defaultState = State(sm, "Idle", "01_Idle/Idle.anim", 1f);
        State(sm, "Walk", "03_Walk/01_Walk_RM/01_Walk_F_0_RM/Walk_Loop_F_0_RM.anim", 1f);
        State(sm, "Kneel", null, 0f, "Knock_Down_End");
        State(sm, "Stand", null, 1f, "Knock_Down_End");

        var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/2.Model/Prefabs/Swordsman.prefab");
        var root = new GameObject("Villager");
        GameObject model = Object.Instantiate(source.transform.Find("Model").gameObject, root.transform);
        model.name = "Model";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        foreach (MonoBehaviour m in model.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(m);
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true).ToArray())
            if (t != null && (t.name == "SamuraiKatana" || t.name == "katanaCase1" || t.name == "katana" || t.name == "bow")) Object.DestroyImmediate(t.gameObject); // 칼은 차지 않음
        var animator = model.GetComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        var body = root.AddComponent<CapsuleCollider>();
        body.height = 1.8f;
        body.radius = 0.32f;
        body.center = Vector3.up * 0.9f;
        root.AddComponent<Villager>();
        PrefabUtility.SaveAsPrefabAsset(root, VillagerPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
    }

    static AnimatorState State(AnimatorStateMachine sm, string name, string path, float speed, string find = null)
    {
        AnimationClip clip = path != null ? AssetDatabase.LoadAssetAtPath<AnimationClip>(AnimRoot + path) : null;
        if (clip == null)
            clip = AssetDatabase.FindAssets((find ?? System.IO.Path.GetFileNameWithoutExtension(path)) + " t:AnimationClip").Select(AssetDatabase.GUIDToAssetPath).Where(p => p.Contains("/Humanoid/"))
                .Select(AssetDatabase.LoadAssetAtPath<AnimationClip>).FirstOrDefault(c => c != null && c.name == (find ?? System.IO.Path.GetFileNameWithoutExtension(path)));
        if (clip == null) Debug.LogWarning($"[Village] {name} 클립이 없습니다.");
        AnimatorState s = sm.AddState(name);
        s.motion = clip;
        s.speed = speed;
        return s;
    }

    // ===== 마을 =====
    static Terrain terrain;

    static void Build()
    {
        foreach (GameObject go in SceneManager.GetActiveScene().GetRootGameObjects().Where(g => g.name == RootName).ToArray()) Object.DestroyImmediate(go);
        Transform portals = SceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == "VillagePortals").transform;
        Transform old = portals.Find(PortalName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        terrain = Object.FindAnyObjectByType<Terrain>();

        var town = new GameObject(RootName).AddComponent<VillageTown>();
        Transform root = town.transform;
        Font font = AssetDatabase.LoadAssetAtPath<Font>(TutorialSceneSetup.BodyFontPath);
        var so = new SerializedObject(town);
        so.FindProperty("font").objectReferenceValue = font;
        Forge(root, so);
        Board(root, so);
        so.ApplyModifiedPropertiesWithoutUndo();
        Gate(root, portals, font);
    }

    static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(Structures + name + ".mat");

    static Transform Node(Transform parent, string name, Vector3 at, float yaw)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        return t;
    }

    static Vector3 Ground(Vector3 p)
    {
        p.y = TutorialSceneSetup.GroundY(terrain, p);
        return p;
    }

    static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider = false, PrimitiveType type = PrimitiveType.Cube, Vector3 euler = default)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.transform.localScale = scale;
        if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static void Prop(Transform parent, string name, Vector3 local, float yaw)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Structures + name + ".prefab");
        if (prefab == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    // 대장간: 앞이 트인 지붕, 뒤쪽 화덕, 가운데 모루. 로컬 +z가 광장 쪽
    static void Forge(Transform root, SerializedObject so)
    {
        Transform f = Node(root, "Forge", Ground(ForgeAt), -52f);
        Material wood = Mat("Wood_Natural"), iron = Mat("Iron_Dark"), stone = Mat("Torii_Stone"), charred = Mat("Charred"), ember = Mat("Fire_Embers"), roof = Mat("Shrine_Roof");
        foreach (float x in new[] { -2.3f, 2.3f })
        {
            Box(f, "Post", new Vector3(x, 1.45f, 1.5f), new Vector3(0.2f, 3.3f, 0.2f), wood, true);
            Box(f, "Post", new Vector3(x, 1.25f, -2f), new Vector3(0.2f, 2.9f, 0.2f), wood, true);
            Box(f, "Side", new Vector3(x, 2.84f, -0.25f), new Vector3(0.16f, 0.16f, 3.9f), wood, false, PrimitiveType.Cube, new Vector3(-6.5f, 0f, 0f));
        }
        Box(f, "Beam_Front", new Vector3(0f, 3.05f, 1.5f), new Vector3(5.3f, 0.22f, 0.2f), wood);
        Box(f, "Beam_Back", new Vector3(0f, 2.65f, -2f), new Vector3(5.3f, 0.2f, 0.2f), wood);
        for (int i = 0; i < 9; i++) // 널지붕: 앞이 높고 뒤로 기움
            Box(f, "Roof", new Vector3(-2.6f + i * 0.65f, 3.02f, -0.25f), new Vector3(0.62f, 0.09f, 4.9f), i % 2 == 0 ? roof : wood, false, PrimitiveType.Cube, new Vector3(-6.5f, 0f, i % 2 == 0 ? 0.6f : -0.6f));
        for (int i = 0; i < 8; i++) // 뒷벽
            Box(f, "Wall", new Vector3(-2.05f + i * 0.586f, 1.2f, -2.05f), new Vector3(0.56f, 2.6f, 0.08f), wood, i == 0);
        // 화덕
        Box(f, "Hearth", new Vector3(-0.9f, 0.42f, -1.25f), new Vector3(1.9f, 0.95f, 1.2f), stone, true);
        Box(f, "Hearth_Rim", new Vector3(-0.9f, 0.93f, -1.25f), new Vector3(1.6f, 0.08f, 0.92f), charred);
        var rng = new System.Random(11);
        for (int i = 0; i < 46; i++) // 숯: 검은 덩이 사이로 불씨
        {
            float s = 0.09f + (float)rng.NextDouble() * 0.1f;
            Box(f, "Coal", new Vector3(-1.52f + (float)rng.NextDouble() * 1.24f, 0.97f + (float)rng.NextDouble() * 0.05f, -1.56f + (float)rng.NextDouble() * 0.62f), new Vector3(s, s * 0.8f, s * 1.1f), i % 3 == 0 ? ember : charred, false,
                PrimitiveType.Cube, new Vector3((float)rng.NextDouble() * 90f, (float)rng.NextDouble() * 90f, (float)rng.NextDouble() * 90f));
        }
        Clear(f, 2.9f, -2.4f, 2.3f);
        Box(f, "Hood", new Vector3(-0.9f, 2.1f, -1.55f), new Vector3(1.5f, 1.2f, 0.75f), stone);
        Box(f, "Chimney", new Vector3(-0.9f, 3.4f, -1.6f), new Vector3(0.7f, 1.7f, 0.6f), stone);
        // 모루: 통나무 받침 · 허리 · 윗면 · 뿔
        Transform anvil = Node(f, "Anvil", f.TransformPoint(new Vector3(0.5f, 0f, 0.75f)), -52f);
        Box(anvil, "Stump", new Vector3(0f, 0.24f, 0f), new Vector3(0.62f, 0.26f, 0.62f), wood, true, PrimitiveType.Cylinder);
        Box(anvil, "Waist", new Vector3(0f, 0.59f, 0f), new Vector3(0.28f, 0.2f, 0.2f), iron);
        Box(anvil, "Foot", new Vector3(0f, 0.52f, 0f), new Vector3(0.46f, 0.08f, 0.3f), iron);
        Box(anvil, "Face", new Vector3(0f, 0.76f, 0f), new Vector3(0.66f, 0.17f, 0.25f), iron);
        Box(anvil, "Horn", new Vector3(0.44f, 0.77f, 0f), new Vector3(0.15f, 0.17f, 0.15f), iron, false, PrimitiveType.Capsule, new Vector3(0f, 0f, 90f));
        Box(anvil, "Blade", new Vector3(-0.12f, 0.862f, 0f), new Vector3(0.86f, 0.022f, 0.05f), ember, false, PrimitiveType.Cube, new Vector3(0f, 14f, 0f)); // 달군 칼날
        var light = new GameObject("ForgeLight").AddComponent<Light>();
        light.transform.SetParent(f, false);
        light.transform.localPosition = new Vector3(-0.6f, 1.5f, -0.3f);
        light.type = LightType.Point;
        light.color = new Color(1f, 0.52f, 0.22f);
        light.range = 9f;
        light.intensity = 5f;
        light.shadows = LightShadows.None;
        Prop(f, "Forest_Barrel", new Vector3(1.75f, 0f, -1.35f), 0f);
        Prop(f, "Forest_WoodPile", new Vector3(3.2f, 0f, -0.9f), 90f);
        Prop(f, "Forest_Crate", new Vector3(-2.9f, 0f, 0.4f), 20f);
        for (int i = 0; i < 3; i++) // 뒷벽에 건 칼
            Box(f, "Hung_Blade", new Vector3(0.75f + i * 0.42f, 1.65f, -1.97f), new Vector3(0.05f, 1f, 0.03f), iron, false, PrimitiveType.Cube, new Vector3(0f, 0f, 4f));

        so.FindProperty("anvil").objectReferenceValue = anvil;
        so.FindProperty("smithSpot").objectReferenceValue = Node(f, "SmithSpot", f.TransformPoint(new Vector3(0.5f, 0f, -0.13f)), -52f);
        so.FindProperty("apprenticeSpot").objectReferenceValue = Node(f, "ApprenticeSpot", Ground(f.TransformPoint(new Vector3(-3.1f, 0f, 2f))), -30f);
        so.FindProperty("forgeLight").objectReferenceValue = light;
    }

    // 바닥을 뚫고 올라오는 장식 풀만 끔 (나무 · 돌은 그대로)
    static void Clear(Transform around, float halfWidth, float back, float front)
    {
        GameObject dressing = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "Dressing");
        if (dressing == null) return;
        foreach (Transform t in dressing.transform)
        {
            if (!t.name.Contains("fern") && !t.name.Contains("plant") && !t.name.Contains("grass") && !t.name.Contains("shaggy")) continue;
            Vector3 p = around.InverseTransformPoint(t.position);
            if (Mathf.Abs(p.x) < halfWidth && p.z > back && p.z < front) t.gameObject.SetActive(false);
        }
    }

    static Material NoticePaper()
    {
        const string path = "Assets/6.Materials/Village_Notice.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.68f, 0.61f, 0.48f) };
        m.SetFloat("_Smoothness", 0.05f);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // 의뢰판: 지붕 달린 게시판에 종이 여섯 장
    static void Board(Transform root, SerializedObject so)
    {
        Transform b = Node(root, "QuestBoard", Ground(BoardAt), 25f);
        Material wood = Mat("Wood_Natural"), dark = Mat("Charred"), paper = NoticePaper(), roof = Mat("Shrine_Roof");
        foreach (float x in new[] { -1.35f, 1.35f }) Box(b, "Post", new Vector3(x, 1.2f, 0f), new Vector3(0.18f, 2.8f, 0.18f), wood, true);
        for (int i = 0; i < 5; i++) Box(b, "Plank", new Vector3(0f, 0.95f + i * 0.31f, 0f), new Vector3(2.55f, 0.29f, 0.07f), wood, i == 2);
        foreach (float s in new[] { -1f, 1f }) Box(b, "Roof", new Vector3(0f, 2.68f, s * 0.27f), new Vector3(3.3f, 0.07f, 0.68f), roof, false, PrimitiveType.Cube, new Vector3(s * 26f, 0f, 0f));
        Box(b, "Ridge", new Vector3(0f, 2.85f, 0f), new Vector3(3.4f, 0.12f, 0.14f), dark);
        for (int i = 0; i < 6; i++)
            Box(b, "Notice", new Vector3(-0.8f + i % 3 * 0.8f, 1.27f + i / 3 * 0.64f, 0.05f), new Vector3(0.5f, 0.52f, 0.012f), paper, false, PrimitiveType.Cube, new Vector3(0f, 0f, new[] { 3f, -2f, 4f, -3f, 2f, -4f }[i]));
        var lamp = new GameObject("BoardLight").AddComponent<Light>();
        lamp.transform.SetParent(b, false);
        lamp.transform.localPosition = new Vector3(0f, 2.4f, 1.1f);
        lamp.type = LightType.Point;
        lamp.color = new Color(1f, 0.72f, 0.4f);
        lamp.range = 5f;
        lamp.intensity = 2.4f;
        lamp.shadows = LightShadows.None;
        so.FindProperty("board").objectReferenceValue = Node(b, "BoardFront", b.TransformPoint(new Vector3(0f, 0f, 0.9f)), 25f);
        so.FindProperty("herbalistSpot").objectReferenceValue = Node(b, "HerbalistSpot", Ground(b.TransformPoint(new Vector3(4.6f, 0f, 1.4f))), 5f);
    }

    // 남쪽 붉은 문 → 산문 숲. 문 앞 울타리 두어 칸은 비워 둠
    static void Gate(Transform root, Transform portals, Font font)
    {
        var theme = AssetDatabase.LoadAssetAtPath<ZoneTheme>("Assets/11.Data/Zone/Village_Square.asset");
        Transform gate = Node(root, GateName, Ground(GateAt), 180f);
        ZoneTheme copy = Object.Instantiate(theme);
        copy.gateHalfWidth = 2.6f;
        ZoneGenerator.BuildTorii(gate, copy);
        Object.DestroyImmediate(copy);
        GameObject barrier = Box(gate, "Barrier", new Vector3(0f, 2f, 0f), new Vector3(5.5f, 4.6f, 0.3f), AssetDatabase.LoadAssetAtPath<Material>("Assets/6.Materials/Zone_Barrier.mat"), true);
        barrier.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        ScriptableObject nav = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/11.Data/Navigation/Nav_Objective.asset");
        VillageSceneSetup.PortalAt(portals, terrain, gate.position, Vector3.back, barrier, PortalName, ForestMap.SceneName, "산문 숲",
            VillagePortal.When.AfterTutorial, VillagePortal.When.OnJourney, font, nav);
        VillageRoadSetup.Apply(portals);
    }
}
