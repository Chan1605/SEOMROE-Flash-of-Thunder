using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 어둠: 켜져 있는 동안 해 · 하늘 · 안개를 밤으로 덮고, 플레이어의 번개가 튈 때마다 둘레를 잠깐 드러냄 (불 꺼진 절 시제품)
//  번개를 내는 쪽(낙뢰 · 검기 · 일섬 · 패링 · 빼앗은 기술)은 Flash만 부르면 됨. 어둠이 없는 씬에서는 아무 일도 하지 않음
//   → 화면이 한 번 번쩍 · 가까운 석등(DarkLamp)에 불이 붙음 · 어둠 속의 적은 눈이 부셔 휘청임
//  석등을 켤수록 어둠이 얕아짐 (Depth). 끝나면 원래 밝기로 서서히 돌아온 뒤 스스로 사라짐
[DefaultExecutionOrder(200)] // 궁극기 · 보스 연출이 안개를 바꾼 뒤에 덮어씀
public class Darkness : MonoBehaviour
{
    const float FlashEvery = 0.35f; // 연달아 번쩍여도 이보다 자주 밝아지지 않음 (눈부심 방지)
    const float FlashFade = 1.1f, NightFog = 0.05f, FarFog = 0.015f, DazzleReach = 6f;
    static readonly Color Moon = new Color(0.5f, 0.64f, 1f), NightFogColor = new Color(0.014f, 0.021f, 0.044f), FarFogColor = new Color(0.075f, 0.11f, 0.19f), FlashFog = new Color(0.07f, 0.11f, 0.2f),
        NightSky = new Color(0.3f, 0.42f, 0.75f), NightGround = new Color(0.03f, 0.045f, 0.09f);
    static readonly int ExposureId = Shader.PropertyToID("_Exposure"), SkyTintId = Shader.PropertyToID("_SkyTint"), GroundId = Shader.PropertyToID("_GroundColor"), AirId = Shader.PropertyToID("_AtmosphereThickness");

    static Darkness current;
    public static bool Active => current != null && !current.ending;
    public static readonly List<DarkLamp> Lamps = new List<DarkLamp>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay()
    {
        current = null;
        Lamps.Clear();
    }

    // 원래 값
    Light sun;
    Color sunColor, fogColor, skyTint, skyGround;
    float sunIntensity, fogDensity, ambient, reflection, exposure, air;
    Color skyLight, sideLight, groundLight; // 간접광을 굽지 않은 지역: 하늘 · 옆 · 땅 색을 직접 정함
    bool threeColors;
    static readonly Color NightAbove = new Color(0.85f, 1.06f, 1.55f), NightSide = new Color(0.56f, 0.71f, 1.06f), NightBelow = new Color(0.24f, 0.29f, 0.42f);
    Material skySource, sky;
    Volume volume;
    Light lantern; // 플레이어 둘레의 옅은 빛: 발밑은 늘 보이게

    float depth, target = 1f, flash, hold, lastFlash = -9f, endedAt;
    bool ending;

    public static float Flashing => current != null ? current.flash : 0f;

    // atOnce: 어둠 속에서 시작하는 씬
    public static Darkness Begin(Transform player, bool atOnce = false)
    {
        if (current != null) DestroyImmediate(current.gameObject); // 사라지는 중이던 것은 바로 되돌리고 새로
        current = new GameObject("Darkness").AddComponent<Darkness>();
        current.Build(player);
        if (atOnce) current.depth = 1f;
        return current;
    }

    // 서서히 걷지 않고 바로 되돌림
    public static void Cancel()
    {
        if (current != null) DestroyImmediate(current.gameObject);
        current = null;
    }

    // 남은 어둠 (1 캄캄함 ~ 0 원래 밝기)
    public void SetDepth(float value) => target = Mathf.Clamp01(value);

    public void End()
    {
        if (ending) return;
        ending = true;
        target = 0f;
        endedAt = Time.unscaledTime;
    }

    // 켜진 석등 곁이거나 번쩍이는 순간. 어둠이 없으면 늘 밝음
    public static bool IsLit(Vector3 at)
    {
        if (!Active || current.flash > 0.55f) return true;
        return InLamp(at);
    }

    public static bool InLamp(Vector3 at)
    {
        foreach (DarkLamp lamp in Lamps)
            if (lamp.Lit && Gap(lamp.transform.position, at) <= DarkLamp.Reach) return true;
        return false;
    }

    public static float Gap(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    // 플레이어의 번개가 튐. power 1 = 낙뢰 하나
    public static void Flash(Vector3 at, float power = 1f)
    {
        if (Active) current.OnFlash(at, power);
    }

    void OnFlash(Vector3 at, float power)
    {
        for (int i = 0; i < Lamps.Count; i++)
            if (Gap(Lamps[i].transform.position, at) <= 2.2f + 1.3f * power) Lamps[i].Struck();
        foreach (EnemySwordsman e in EnemySwordsman.Alive) // 휘청일 뿐 쓰러지지 않아 목록은 그대로
            if (e != null && (e.HidesAmongEchoes || Gap(e.transform.position, at) <= DazzleReach * Mathf.Min(1f, 0.4f + 0.6f * power))) e.Dazzle(at, false);

        float level = Mathf.Clamp01(0.45f + 0.55f * power);
        if (Time.unscaledTime - lastFlash < FlashEvery)
        {
            hold = Mathf.Max(hold, 0.05f); // 이어지는 번개는 밝기를 붙잡아 두기만
            return;
        }
        lastFlash = Time.unscaledTime;
        flash = Mathf.Max(flash, level);
        hold = 0.12f;
    }

    void Build(Transform player)
    {
        sun = RenderSettings.sun;
        if (sun != null)
        {
            sunColor = sun.color;
            sunIntensity = sun.intensity;
        }
        fogColor = RenderSettings.fogColor;
        fogDensity = RenderSettings.fogDensity;
        ambient = RenderSettings.ambientIntensity;
        threeColors = RenderSettings.ambientMode == AmbientMode.Trilight;
        skyLight = RenderSettings.ambientSkyColor;
        sideLight = RenderSettings.ambientEquatorColor;
        groundLight = RenderSettings.ambientGroundColor;
        reflection = RenderSettings.reflectionIntensity;
        skySource = RenderSettings.skybox;
        if (skySource != null)
        {
            sky = new Material(skySource) { name = "DarkSky" }; // 원본 에셋을 바꾸지 않게
            exposure = sky.HasProperty(ExposureId) ? sky.GetFloat(ExposureId) : 1f;
            skyTint = sky.HasProperty(SkyTintId) ? sky.GetColor(SkyTintId) : Color.gray;
            skyGround = sky.HasProperty(GroundId) ? sky.GetColor(GroundId) : Color.gray;
            air = sky.HasProperty(AirId) ? sky.GetFloat(AirId) : 1f;
            RenderSettings.skybox = sky;
        }

        volume = gameObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 20f;
        volume.weight = 0f;
        var grade = volume.profile.Add<ColorAdjustments>();
        grade.saturation.Override(-18f);
        grade.colorFilter.Override(new Color(0.86f, 0.93f, 1.08f));

        lantern = new GameObject("DarkLantern").AddComponent<Light>();
        lantern.transform.SetParent(player, false);
        lantern.transform.localPosition = new Vector3(0f, 2.3f, 0.3f);
        lantern.type = LightType.Point;
        lantern.shadows = LightShadows.None;
        lantern.color = new Color(0.62f, 0.76f, 1f);
        lantern.range = threeColors ? 16f : 11f;
        lantern.intensity = 0f;
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        depth = Mathf.MoveTowards(depth, target, dt * (ending ? 0.8f : 0.6f));
        if (hold > 0f) hold -= dt;
        else flash = Mathf.MoveTowards(flash, 0f, dt * FlashFade);
        Apply(Mathf.SmoothStep(0f, 1f, depth), flash * flash);
        // 궁극기가 되돌려 놓는 안개까지 덮은 뒤에 사라짐
        if (PlayerUltimate.AnyActive) endedAt = Mathf.Max(endedAt, Time.unscaledTime);
        if (ending && depth <= 0f && Time.unscaledTime - endedAt > 1.6f) Destroy(gameObject);
    }

    // d: 어두운 정도, v: 번쩍임
    void Apply(float d, float v)
    {
        if (sun != null)
        {
            sun.color = Color.Lerp(sunColor, Moon, d);
            sun.intensity = Mathf.Lerp(sunIntensity, threeColors ? 3.4f : 0.45f, d) + 3.6f * v * d; // 지역은 길을 찾아야 하므로 달빛과 먼 안개가 더 밝음
        }
        if (threeColors)
        {
            float bright = 1f + 1.5f * v * d;
            RenderSettings.ambientSkyColor = Color.Lerp(skyLight, NightAbove, d) * bright;
            RenderSettings.ambientEquatorColor = Color.Lerp(sideLight, NightSide, d) * bright;
            RenderSettings.ambientGroundColor = Color.Lerp(groundLight, NightBelow, d) * bright;
        }
        else RenderSettings.ambientIntensity = Mathf.Lerp(ambient, 0.52f, d) + 1.3f * v * d;
        RenderSettings.reflectionIntensity = Mathf.Lerp(reflection, 0.12f, d);
        RenderSettings.fogColor = Color.Lerp(fogColor, threeColors ? FarFogColor : NightFogColor, Mathf.Sqrt(d)) + FlashFog * (v * d);
        RenderSettings.fogDensity = Mathf.Lerp(fogDensity, threeColors ? FarFog : NightFog, d) * (1f - 0.6f * v);
        if (sky != null)
        {
            float k = Mathf.Sqrt(d);
            sky.SetFloat(ExposureId, Mathf.Lerp(exposure, threeColors ? 0.13f : 0.05f, k) + 0.25f * v * d);
            sky.SetFloat(AirId, Mathf.Lerp(air, 0.55f, k)); // 노을을 걷음
            sky.SetColor(SkyTintId, Color.Lerp(skyTint, NightSky, k));
            sky.SetColor(GroundId, Color.Lerp(skyGround, NightGround, k));
        }
        volume.weight = d;
        if (lantern != null) lantern.intensity = (threeColors ? 10f : 7f) * d;
    }

    void OnDestroy()
    {
        flash = 0f;
        Apply(0f, 0f);
        if (skySource != null && RenderSettings.skybox == sky) RenderSettings.skybox = skySource;
        if (sky != null) Destroy(sky);
        if (volume != null && volume.HasInstantiatedProfile()) Destroy(volume.profile);
        if (lantern != null) Destroy(lantern.gameObject);
        if (current == this) current = null;
    }
}
