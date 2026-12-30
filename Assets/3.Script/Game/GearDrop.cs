using System.Collections.Generic;
using UnityEngine;

// 바닥에 떨어진 장비: 빛기둥 + 떠 있는 그림. 가까이 가면 줍고, 오래 두면 스스로 날아옴 (E는 빼앗은 기술이라 키를 쓰지 않음)
//  화면 안내와 바로 장착은 GearHud
public class GearDrop : MonoBehaviour
{
    const float PickRange = 1.8f, ArmTime = 0.7f, StayTime = 9f, FlySpeed = 16f, FloatHeight = 1.15f, BeamHeight = 5f;

    static readonly List<GearDrop> all = new List<GearDrop>();
    public static int Count => all.Count;
    public static event System.Action<GearId> Picked;

    GearId id;
    Transform player;
    Vector3 from, ground;
    float age;
    Material iconMat, beamMat;
    Transform icon, beam;
    Light glow;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        all.Clear();
        Picked = null;
    }

    public static void Spawn(GearId id, Vector3 source, Vector3 landing, Transform player)
    {
        Gear.Def def = Gear.Get(id);
        var drop = new GameObject("GearDrop_" + id).AddComponent<GearDrop>();
        drop.id = id;
        drop.player = player;
        drop.from = source + Vector3.up;
        drop.ground = landing;
        drop.transform.position = drop.from;
        drop.Build(def);
        all.Add(drop);
        Sfx.At("World/gear_drop", landing, 0.7f, 1f, 0.2f);
    }

    // 도전이 끝날 때: 이미 쓰러뜨려 떨어진 것은 잃지 않게 바로 챙김
    public static void CollectAll()
    {
        foreach (GearDrop d in all.ToArray()) d.Pick();
    }

    void OnDestroy()
    {
        all.Remove(this);
        Destroy(iconMat);
        Destroy(beamMat);
    }

    void Build(Gear.Def def)
    {
        Shader shader = Shader.Find("Sprites/Default");
        iconMat = new Material(shader) { mainTexture = GearIcons.Get(def.slot).texture, color = Color.Lerp(def.color, Color.white, 0.25f) };
        icon = Quad("Icon", iconMat);
        icon.localScale = Vector3.one * 0.85f;
        beamMat = new Material(shader) { mainTexture = GearIcons.Beam, color = new Color(def.color.r, def.color.g, def.color.b, 0.75f) };
        beam = Quad("Beam", beamMat);
        beam.gameObject.SetActive(false);

        glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(transform, false);
        glow.type = LightType.Point;
        glow.color = def.color;
        glow.range = 4.5f;
        glow.intensity = 2.2f;
        glow.shadows = LightShadows.None;
    }

    Transform Quad(string name, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(transform, false);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go.transform;
    }

    void Update()
    {
        if (player == null)
        {
            Destroy(gameObject);
            return;
        }
        age += Time.deltaTime;
        float land = Mathf.Clamp01(age / ArmTime);
        Vector3 chest = player.position + Vector3.up * 1.1f;
        if (age > StayTime) // 날아옴
        {
            beam.gameObject.SetActive(false);
            transform.position = Vector3.MoveTowards(transform.position, chest, FlySpeed * Time.deltaTime);
            if ((transform.position - chest).sqrMagnitude < 0.5f) Pick();
        }
        else // 튀어 올랐다가 떨어진 자리에 떠 있음
        {
            Vector3 rest = ground + Vector3.up * (FloatHeight + 0.08f * Mathf.Sin(age * 2.4f));
            transform.position = Vector3.Lerp(from, rest, land) + Vector3.up * (Mathf.Sin(land * Mathf.PI) * 1.4f);
            beam.gameObject.SetActive(land >= 1f);
            Vector3 gap = player.position - ground;
            if (land >= 1f && gap.x * gap.x + gap.z * gap.z < PickRange * PickRange && Mathf.Abs(gap.y) < 3f) Pick();
        }
        Face();
    }

    // 그림은 카메라를, 빛기둥은 세운 채 옆으로만 돌아봄
    void Face()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        icon.rotation = cam.transform.rotation;
        Vector3 flat = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
        if (flat.sqrMagnitude > 0.001f) beam.rotation = Quaternion.LookRotation(flat, Vector3.up);
        beam.position = ground + Vector3.up * (BeamHeight * 0.5f);
        beam.localScale = new Vector3(0.7f + 0.08f * Mathf.Sin(age * 3f), BeamHeight, 1f);
    }

    void Pick()
    {
        if (!all.Remove(this)) return;
        if (player != null)
        {
            StealFx.Bolt(transform.position, player.position + Vector3.up * 1.2f, 0.22f, 1, 0.25f, StealFx.Gold);
        }
        Sfx.Play("World/gear_pick", 0.6f);
        if (Gear.Acquire(id)) Picked?.Invoke(id);
        Destroy(gameObject);
    }
}
