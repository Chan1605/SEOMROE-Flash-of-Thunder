using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tools/Setup/Village Road — 마을 문 둘의 역할을 정함: 남쪽 = 여정의 문(산문 숲 → … → 흑뢰의 제단), 북쪽 산문 = 흑뢰를 벤 뒤의 시련의 터
//  값만 바꾸고 씬의 다른 것은 건드리지 않음. Village Scene · Village Town을 다시 실행하면 거기서도 부름
public static class VillageRoadSetup
{
    const string ScenePath = "Assets/1.Scene/Village.unity";

    [MenuItem("Tools/Setup/Village Road")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Apply(GameObject.Find("VillagePortals").transform);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Village] 남쪽 문을 여정의 문으로, 북쪽 산문을 시련의 터로 바꿨습니다.");
    }

    internal static void Apply(Transform portals)
    {
        Set(portals.Find("Portal_Forest"), VillagePortal.When.AfterTutorial, VillagePortal.When.OnJourney, null, null, null);
        Set(portals.Find("Portal_Sanmun"), VillagePortal.When.AfterClear, VillagePortal.When.Never,
            "흑뢰를 벤 뒤에 열립니다", "산문은 닫혀 있다", "흑뢰를 베면 시련의 터로 가는 길이 열립니다  ·  길은 남쪽 문에서 시작됩니다");
    }

    static void Set(Transform t, VillagePortal.When unlock, VillagePortal.When guide, string hint, string title, string sub)
    {
        if (t == null) return;
        var so = new SerializedObject(t.GetComponent<VillagePortal>());
        so.FindProperty("unlock").enumValueIndex = (int)unlock;
        so.FindProperty("guide").enumValueIndex = (int)guide;
        if (hint != null)
        {
            so.FindProperty("lockedHint").stringValue = hint;
            so.FindProperty("lockedTitle").stringValue = title;
            so.FindProperty("lockedSub").stringValue = sub;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
