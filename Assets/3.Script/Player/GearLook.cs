using System.Collections.Generic;
using UnityEngine;

// 장비의 모습: 사무라이 모델의 부위(갓 · 겉옷 · 안옷 · 칼)마다 재질을 바꾸고, 꺼져 있던 부위(허리띠 · 가방 · 천)를 켬
//  플레이어(PlayerGear)와 그 장비를 지닌 강적(StealArena)이 같이 씀 → 강적이 입은 모습 그대로 떨어짐
//  재질은 Resources/Gear (Samurai 팩의 색 변형 텍스처)
//  칼을 손 · 칼집 사이에서 바꾸는 것(SheathedSwordVisual)과 몸 숨기기는 forceRenderingOff · enabled를 쓰므로 겹치지 않음
public class GearLook
{
    static readonly string[] SwordParts = { "katana", "katanaCase1" };
    static readonly string[] LowParts = { "bag", "belt", "belt1", "belt2", "fabric", "shirt1", "slips", "trousers1" };
    const string HandSword = "SamuraiKatana"; // 손에 든 칼 (이 아래 Mesh)

    class Part
    {
        public Renderer renderer;
        public Material material;
        public bool active;
    }

    readonly List<Part> parts = new List<Part>();

    public GearLook(Component model)
    {
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            if (!IsSword(r) && !IsHat(r) && !IsTop(r) && !IsLow(r)) continue;
            parts.Add(new Part { renderer = r, material = r.sharedMaterial, active = r.gameObject.activeSelf });
        }
    }

    static bool IsSword(Renderer r) => System.Array.IndexOf(SwordParts, r.name) >= 0 || r.transform.parent != null && r.transform.parent.name == HandSword;
    static bool IsHat(Renderer r) => r.name == "hat";
    static bool IsTop(Renderer r) => r.name.StartsWith("hakama"); // 실행 중에 나눈 자락(hakama_Hem) 포함
    static bool IsLow(Renderer r) => System.Array.IndexOf(LowParts, r.name) >= 0;

    // 원래 모습으로 되돌린 뒤 하나씩 덧입힘
    public void Reset()
    {
        foreach (Part p in parts)
        {
            if (p.renderer == null) continue;
            p.renderer.sharedMaterial = p.material;
            if (CanToggle(p.renderer)) p.renderer.gameObject.SetActive(p.active);
        }
    }

    // 칼과 자락은 다른 스크립트가 켜고 끔
    static bool CanToggle(Renderer r) => IsHat(r) || IsLow(r);

    // level: 벼림 · 각성이면 칼날의 빛이 더 밝아짐 (강적은 늘 0)
    public void Dress(Gear.Def def, int level = 0)
    {
        if (def == null || string.IsNullOrEmpty(def.look)) return;
        Material main = Load(def.slot == GearSlot.Robe ? def.look + "_Top" : def.look);
        if (def.slot == GearSlot.Sword && level > 0) main = Bright(main, level);
        Material low = def.slot == GearSlot.Robe ? Load(def.look + "_Low") : null;
        foreach (Part p in parts)
        {
            Renderer r = p.renderer;
            if (r == null) continue;
            Material m = def.slot == GearSlot.Sword ? IsSword(r) ? main : null
                : def.slot == GearSlot.Hat ? IsHat(r) ? main : null
                : IsTop(r) ? main : IsLow(r) ? low : null;
            if (m != null) r.sharedMaterial = m;
            if (def.parts != null && CanToggle(r) && System.Array.IndexOf(def.parts, r.name) >= 0) r.gameObject.SetActive(true);
        }
    }

    static readonly Dictionary<(Material, int), Material> bright = new Dictionary<(Material, int), Material>();

    static Material Bright(Material source, int level)
    {
        if (source == null || !source.HasProperty("_EmissionColor")) return source;
        if (bright.TryGetValue((source, level), out Material m) && m != null) return m;
        m = new Material(source) { name = source.name + "_" + level };
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        m.SetColor("_EmissionColor", source.GetColor("_EmissionColor") * (level == 1 ? 1.8f : 3.2f));
        return bright[(source, level)] = m;
    }

    public static Material Load(string name)
    {
        var m = Resources.Load<Material>("Gear/" + name);
        if (m == null) Debug.LogWarning($"[Gear] Resources/Gear/{name} 재질이 없습니다.");
        return m;
    }
}
