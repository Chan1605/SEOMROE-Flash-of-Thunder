using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 어둠 시제품(DarkYard): 숲의 석등으로 켜고 끌 수 있는 석등 프리팹을 만들고 연습장 씬의 TrainingMode에 연결
//  연습장 씬을 새로 만들었으면(Tools/Setup/Training Scene) 이것도 다시 실행
public static class DarkYardSetup
{
    const string Scene = "Assets/1.Scene/Training.unity", Source = "Assets/11.Data/Zone/Forest Look/Structures/Forest_StoneLantern.prefab";
    const string Prefabs = "Assets/2.Model/Prefabs/", LampPath = Prefabs + "Dark_Lamp.prefab";

    [MenuItem("Tools/Setup/Dark Yard")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogError("[DarkYardSetup] 플레이 모드가 아닐 때 실행하세요.");
            return;
        }
        GameObject lamp = Lamp();
        var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
        var mode = Object.FindAnyObjectByType<TrainingMode>();
        if (mode == null) { Debug.LogError("[DarkYardSetup] TrainingMode 없음"); return; }
        var so = new SerializedObject(mode);
        so.FindProperty("archerPrefab").objectReferenceValue = Load("Swordsman_Archer");
        so.FindProperty("shadePrefab").objectReferenceValue = Load("Swordsman_Shade");
        so.FindProperty("shamanPrefab").objectReferenceValue = Load("Swordsman_Shaman");
        so.FindProperty("lampPrefab").objectReferenceValue = lamp;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[DarkYardSetup] 연습장 F2 준비 끝");
    }

    static GameObject Load(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + name + ".prefab");

    static GameObject Lamp()
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Source));
        go.name = "Dark_Lamp";
        GameObjectUtility.SetStaticEditorFlags(go, 0);
        foreach (Transform t in go.GetComponentsInChildren<Transform>()) GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); // 불빛이 바뀌므로 묶지 않음
        var reach = go.AddComponent<CapsuleCollider>(); // 칼이 닿는 범위: 기둥이 가늘어 바싹 붙으면 칼날이 지나쳐 버림. 몸은 막지 않음
        reach.isTrigger = true;
        reach.center = new Vector3(0f, 1.1f, 0f);
        reach.radius = 0.75f;
        reach.height = 2.4f;
        var so = new SerializedObject(go.AddComponent<DarkLamp>());
        SerializedProperty windows = so.FindProperty("windows");
        windows.arraySize = 2;
        windows.GetArrayElementAtIndex(0).objectReferenceValue = go.transform.Find("Window_Z").GetComponent<Renderer>();
        windows.GetArrayElementAtIndex(1).objectReferenceValue = go.transform.Find("Window_X").GetComponent<Renderer>();
        so.FindProperty("glow").objectReferenceValue = go.GetComponentInChildren<Light>(true);
        so.ApplyModifiedPropertiesWithoutUndo();
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, LampPath);
        Object.DestroyImmediate(go);
        return saved;
    }
}
