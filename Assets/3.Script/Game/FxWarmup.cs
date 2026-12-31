using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// 씬에 들어설 때 화면이 아직 검은 동안(SceneTransition) 전투 효과와 소리를 한 번씩 미리 준비함
//  처음 쓰는 순간에 준비하면 그 프레임이 45 ~ 90ms 멈췄음 (빌드로 잼). 원인은 둘:
//   - 소리: 미리 읽지 않는 클립은 처음 틀 때 메인 스레드가 파일을 읽고 풂
//   - 그림: 셰이더와 메시 버퍼를 처음 그릴 때 만듦 → 카메라 앞에서 실제로 몇 프레임 그려야 없어짐
//  보이는 것만 만들고 피해 · 화면 흔들림 · 석등을 켜는 빛(Darkness.Flash)은 부르지 않음
public static class FxWarmup
{
    const int Frames = 4;          // 만들기 → 입자가 나옴 → 그림
    const float MaxClip = 12f;     // 이보다 긴 것은 음악 · 환경음 (따로 불러옴)
    static readonly string[] Folders = { "Steal", "Foe", "Body", "World", "Boss", "Enemy" }; // Resources/Audio 아래

    static readonly List<AudioClip> kept = new List<AudioClip>(); // 씬을 넘을 때 내려가지 않게 쥐고 있음

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => kept.Clear();

    public static IEnumerator Run()
    {
        Camera cam = Camera.main;
        var player = Object.FindAnyObjectByType<PlayerCombat>();
        if (cam == null || player == null) yield break; // 타이틀

        Try(LoadSounds);
        yield return null;

        var before = new HashSet<Object>(Object.FindObjectsByType<StealFx>(FindObjectsSortMode.None));
        before.UnionWith(Object.FindObjectsByType<GroundScar>(FindObjectsSortMode.None));
        Try(() => Draw(cam.transform, player));
        for (int i = 0; i < Frames; i++) yield return null;

        foreach (StealFx fx in Object.FindObjectsByType<StealFx>(FindObjectsSortMode.None))
            if (!before.Contains(fx) && fx.gameObject.scene == player.gameObject.scene) Object.Destroy(fx.gameObject); // 계속 쓰는 불꽃(Spray)은 씬 밖에 있음
        foreach (GroundScar scar in Object.FindObjectsByType<GroundScar>(FindObjectsSortMode.None))
            if (!before.Contains(scar)) Object.Destroy(scar.gameObject);
        foreach (ParticleSystem p in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            if (p.name.StartsWith("Blood") || p.GetComponentInParent<StealFx>() != null && p.gameObject.scene != player.gameObject.scene) p.Clear(); // 화면이 밝아질 때 비치지 않게
    }

    // 준비가 실패해도 씬 전환은 이어져야 함 (여기서 멈추면 검은 화면에 갇힘)
    static void Try(System.Action step)
    {
        try { step(); }
        catch (System.Exception e) { Debug.LogException(e); }
    }

    static void LoadSounds()
    {
        if (kept.Count == 0)
            foreach (string folder in Folders) kept.AddRange(Resources.LoadAll<AudioClip>("Audio/" + folder));
        // 플레이어 · 적 프리팹이 쥐고 있는 소리까지 (칼 · 패링 · 각성 · 궁극기)
        foreach (AudioClip clip in Resources.FindObjectsOfTypeAll<AudioClip>())
            if (clip.loadState == AudioDataLoadState.Unloaded && clip.loadType != AudioClipLoadType.Streaming && clip.length <= MaxClip) clip.LoadAudioData();
    }

    static void Draw(Transform cam, PlayerCombat player)
    {
        StealFx.Palette look = StealFx.Red;
        Vector3 at = cam.position + cam.forward * 7f, right = cam.right * 2f;
        StealFx.Swing(at, cam.forward, 15f, 2f, 0.3f, look);
        StealFx.Cut(at, right, 2.6f, look);
        StealFx.Clash(at, 1f, 0.3f, look);
        StealFx.Bolt(at + Vector3.up * 3f, at, 0.4f, 2, 0.3f, look);
        StealFx.Path(at - right, at + right, 0.3f, 0.4f, look);
        StealFx.Shock(at + Vector3.down, Vector3.up, 2f, 1f, look);
        StealFx.Spray(at, Vector3.up, 8, 4f, look);
        StealFx.Blade("StealWave", at, Quaternion.LookRotation(cam.forward), new Vector3(2f, 1.3f, 1.3f), 2, 0.75f, look);
        StealDome.Create(player.transform, 4, look);
        ShadeFx.Puff(at, 0.5f);
        ThunderBolt3D.StrikeDark(at + Vector3.up * 8f, at, 1f, 3);
        BloodFx.Spawn(at, right, AttackWeight.Light, false);
        BossTelegraph circle = BossTelegraph.Create(null, 2f, at); // 바닥 경고 원
        circle.SetProgress(0.5f);
        Object.Destroy(circle.gameObject, 0.1f);
        if (player.TryGetComponent(out PlayerAfterimage ghost)) ghost.Spawn();
    }
}
