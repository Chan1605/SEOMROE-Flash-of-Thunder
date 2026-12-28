using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlayerVfxSetup
{
    // [변경] HDR 프리팹 사용 → 밝기가 1을 넘어 블룸으로 빛남 (스타일 값은 PlayerVfx가 덮어씀)
    const string BoltPrefabPath = "Assets/ThirdParty/ProceduralLightning/Prefab/LightningBoltPrefabHDR.prefab";

    [MenuItem("Tools/Setup/Player Vfx")]
    static void Run()
    {
        var combat = Object.FindAnyObjectByType<PlayerCombat>();
        if (combat == null)
        {
            Debug.LogError("[VfxSetup] 씬에 PlayerCombat이 없습니다.");
            return;
        }

        GameObject player = combat.gameObject;
        WeaponHitbox weapon = player.GetComponentInChildren<WeaponHitbox>(true);
        BoxCollider blade = weapon != null ? weapon.GetComponent<BoxCollider>() : null;
        if (blade == null)
        {
            Debug.LogError("[VfxSetup] Player의 WeaponHitbox(BoxCollider)를 찾지 못했습니다.");
            return;
        }

        var boltPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoltPrefabPath);
        if (boltPrefab == null)
            Debug.LogWarning("[VfxSetup] LightningBoltPrefab을 찾지 못해 번개 이펙트 없이 진행합니다. ThirdParty/ProceduralLightning 경로를 확인하세요.");

        SwordTrail trail = blade.GetComponent<SwordTrail>();
        if (trail == null) trail = Undo.AddComponent<SwordTrail>(blade.gameObject);
        var trailSo = new SerializedObject(trail);
        trailSo.FindProperty("blade").objectReferenceValue = blade;
        trailSo.FindProperty("handReference").objectReferenceValue = blade.transform.parent;
        // [변경] 셋업을 다시 돌리면 궤적 모양도 새 기본값으로 맞춤
        trailSo.FindProperty("lifetime").floatValue = 0.1f;
        trailSo.FindProperty("baseRatio").floatValue = 0.65f;
        trailSo.ApplyModifiedProperties();

        PlayerVfx vfx = player.GetComponent<PlayerVfx>();
        if (vfx == null) vfx = Undo.AddComponent<PlayerVfx>(player);
        var vfxSo = new SerializedObject(vfx);
        vfxSo.FindProperty("combat").objectReferenceValue = combat;
        vfxSo.FindProperty("skill").objectReferenceValue = player.GetComponent<PlayerSkill>();
        vfxSo.FindProperty("trail").objectReferenceValue = trail;
        vfxSo.FindProperty("blade").objectReferenceValue = blade;
        vfxSo.FindProperty("boltPrefab").objectReferenceValue = boltPrefab;
        vfxSo.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(player.scene);
        Selection.activeGameObject = player;
        Debug.Log("[VfxSetup] 완료 · 검 궤적, 강공격 검기, 벽력일섬 돌진 번개·낙뢰 연결");
    }
}
