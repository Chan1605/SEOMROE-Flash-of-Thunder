using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 마을 바닥의 자잘한 흰 점(자갈 반짝임) 줄이기. 마을 씬이 열릴 때 스스로 생김 (씬 수정 없음)
// 팩 텍스처는 밉맵이 일부러 날카롭게(-1) 들어와 있어 매끈한 캐릭터 옆에서 바닥만 지글거림 → 마을에 있는 동안만 부드럽게
// 같은 텍스처를 던전 · 본편도 쓰므로 씬을 나갈 때 원래 값으로 되돌림
public class VillageGround : MonoBehaviour
{
    const float MipBias = 1f;

    static bool hooked;

    readonly Dictionary<Texture2D, float> original = new Dictionary<Texture2D, float>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        if (!hooked)
        {
            hooked = true;
            SceneManager.sceneLoaded += (scene, mode) => TryInstall(scene);
        }
        TryInstall(SceneManager.GetActiveScene()); // 에디터에서 마을 씬을 바로 Play한 경우
    }

    static void TryInstall(Scene scene)
    {
        if (scene.name != VillagePortal.VillageScene || FindAnyObjectByType<VillageGround>() != null) return;
        new GameObject("VillageGround").AddComponent<VillageGround>();
    }

    void Start() => Soften();

    void OnDestroy()
    {
        foreach (var pair in original)
            if (pair.Key != null) pair.Key.mipMapBias = pair.Value;
        original.Clear();
    }

    void Soften()
    {
        foreach (Terrain terrain in FindObjectsByType<Terrain>(FindObjectsSortMode.None))
        {
            if (terrain.terrainData == null) continue;
            foreach (TerrainLayer layer in terrain.terrainData.terrainLayers)
            {
                Texture2D texture = layer != null ? layer.diffuseTexture : null;
                if (texture == null || original.ContainsKey(texture)) continue;
                original[texture] = texture.mipMapBias;
                texture.mipMapBias = MipBias;
            }
        }
    }
}
