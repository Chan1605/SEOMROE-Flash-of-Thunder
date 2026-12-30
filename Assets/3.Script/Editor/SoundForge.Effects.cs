using UnityEditor;
using UnityEngine;

// 효과음. 이름 = Resources/Audio 아래 경로 (Sfx.Play · Sfx.At에 그대로 적음)
//  화면(Ui) · 세상(World) · 플레이어(Player) · 강탈 기술(Steal) · 적(Enemy)
public static partial class SoundForge
{
    [MenuItem("Tools/Setup/Sound Forge/Effects")]
    public static void BakeEffects()
    {
        Rate = 44100;
        try
        {
            AssetDatabase.StartAssetEditing();
            Interface();
            World();
            Body();
            Arts();
            Foes();
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.Refresh();
        // 들여오기 설정은 파일이 모두 들어온 뒤에
        foreach (string dir in new[] { "Ui", "World", "Steal", "Foe", "Body" })
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Root + dir })) Tune(AssetDatabase.GUIDToAssetPath(guid));
        Debug.Log("[SoundForge] 효과음을 만들었습니다");
    }

    static void Tune(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null) return;
        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        if (s.preloadAudioData && Mathf.Approximately(s.quality, 0.75f)) return;
        s.loadType = AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = 0.75f;
        s.preloadAudioData = true;
        importer.defaultSampleSettings = s;
        importer.SaveAndReimport();
    }

    // 미야코부시 음계 (레 · 미♭ · 솔 · 라 · 시♭)
    const float D4 = 293.66f, Eb4 = 311.13f, G4 = 392f, A4 = 440f, Bb4 = 466.16f, D5 = 587.33f, Eb5 = 622.25f, G5 = 783.99f, A5 = 880f, Bb5 = 932.33f, D6 = 1174.66f;

    static float[] Notes(float gap, float ring, float bright, int seed, params float[] hz)
    {
        float[] x = Buf(gap * hz.Length + ring);
        for (int i = 0; i < hz.Length; i++) Mix(x, Pluck(hz[i], ring, bright, ring * 1.3f, seed + i), i * gap, 0.7f + 0.3f * i / hz.Length);
        return x;
    }

    static float[] Shimmer(float sec, float hz, int seed)
    {
        float[] x = Buf(sec);
        var rng = new System.Random(seed);
        for (int i = 0; i < 9; i++)
        {
            float at = 0.6f * sec * i / 9f, f = hz * new[] { 1f, 1.335f, 1.5f, 2f }[rng.Next(4)];
            Mix(x, Tone(sec - at, t => f, t => Exp(-7f * t) * Mathf.Min(1f, t * 60f)), at, 0.35f);
        }
        return x;
    }

    static float[] Paper(float sec, int seed)
    {
        float[] x = High(Noise(sec, seed), 1700f);
        float[] grain = Low(Noise(sec, seed + 1), 38f);
        Norm(grain);
        for (int i = 0; i < x.Length; i++) x[i] *= 0.15f + Mathf.Abs(grain[i]);
        return Fade(Env(x, t => Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / sec))), 0.01f, 0.05f);
    }

    static float[] Creak(float sec, float slow, float fast, float hz, int seed) // 나무가 비틀리는 소리: 빨라졌다 느려지는 마찰
    {
        var rng = new System.Random(seed);
        float[] x = Buf(sec);
        for (float t = 0f; t < sec;)
        {
            float k = Mathf.Sin(Mathf.PI * t / sec);
            float[] tick = Modal(0.05f, hz * (0.9f + 0.25f * k + 0.08f * (float)rng.NextDouble()), Wood, 75f, 0.5f, seed);
            Mix(x, tick, t, 0.3f + 0.7f * k);
            t += 1f / Mathf.Lerp(slow, fast, k) * (0.8f + 0.4f * (float)rng.NextDouble());
        }
        return x;
    }

    static void Interface()
    {
        float[] x = Buf(0.06f);
        Mix(x, Modal(0.05f, 1450f, Wood, 95f, 0.6f, 1), 0f, 0.8f);
        Save("Ui/hover", x, 0.5f);

        x = Buf(0.16f);
        Mix(x, Modal(0.14f, 760f, Wood, 42f, 0.7f, 2), 0f, 1f);
        Mix(x, Click(0.03f, 5200f, 180f, 3), 0f, 0.35f);
        Save("Ui/click", x, 0.7f);

        x = Buf(0.42f);
        Mix(x, Paper(0.32f, 4), 0f, 0.5f);
        Mix(x, Drum(150f, 0.3f, 17f, 0.25f, 5), 0.02f, 0.8f);
        Mix(x, Modal(0.3f, 520f, Wood, 20f, 0.7f, 6), 0.02f, 0.3f);
        Save("Ui/open", Room(x, 0.35f), 0.7f);

        x = Buf(0.3f);
        Mix(x, Reverse(Paper(0.24f, 7)), 0f, 0.5f);
        Mix(x, Drum(118f, 0.22f, 24f, 0.2f, 8), 0.1f, 0.8f);
        Save("Ui/close", Room(x, 0.25f), 0.65f);

        x = Buf(0.34f);
        Mix(x, Drum(170f, 0.16f, 30f, 0.4f, 9), 0f, 0.9f);
        Mix(x, Drum(142f, 0.2f, 26f, 0.4f, 10), 0.11f, 1f);
        Save("Ui/deny", x, 0.7f);

        x = Buf(0.9f); // 천이 스치고 쇠가 맞물림
        Mix(x, Swish(0.34f, 0.12f, 500f, 1500f, 700f, 0.9f, 11, 13f), 0f, 0.45f);
        Mix(x, Modal(0.75f, 1880f, Steel, 7f, 0.5f, 12), 0.13f, 0.5f);
        Mix(x, Click(0.05f, 3800f, 90f, 13), 0.13f, 0.8f);
        Mix(x, Drum(190f, 0.2f, 26f, 0.3f, 14), 0.13f, 0.5f);
        Save("Ui/equip", Room(x, 0.35f));

        x = Notes(0.085f, 1.1f, 0.65f, 20, D4, G4, A4, D5);
        Mix(x, Shimmer(1.1f, D6, 21), 0.26f, 0.28f);
        Save("Ui/learn", Room(x, 0.7f, 0.8f, 0.9f));

        x = Notes(0.07f, 1.2f, 0.75f, 30, A4, Bb4, D5, A5); // 기술 강화: 더 날카롭고 끝에 벼락이 스침
        Mix(x, Env(High(Crackle(0.5f, 90f, 31), 1200f), t => Exp(-6f * t)), 0.2f, 0.4f);
        Mix(x, Drum(75f, 0.7f, 7f, 0.4f, 32), 0.2f, 0.7f);
        Save("Ui/upgrade", Room(x, 0.7f, 0.8f, 0.9f));

        x = Buf(0.4f); // 의뢰에 도장
        Mix(x, Paper(0.16f, 40), 0f, 0.35f);
        Mix(x, Drum(125f, 0.3f, 20f, 0.8f, 41), 0.12f, 1f);
        Mix(x, Modal(0.15f, 430f, Wood, 45f, 0.6f, 42), 0.12f, 0.5f);
        Save("Ui/stamp", Room(x, 0.2f));

        x = Notes(0.1f, 1.3f, 0.6f, 50, D4, A4, D5);
        for (int i = 0; i < 6; i++) Mix(x, Modal(0.35f, 2500f + 420f * (i * 37 % 5), Steel, 16f, 0.4f, 51 + i), 0.05f + 0.055f * i, 0.24f);
        Save("Ui/reward", Room(x, 0.6f, 0.78f, 0.8f));
    }

    static void World()
    {
        float[] x = Buf(1.7f); // 상자: 걸쇠 → 삐걱 → 빛
        Mix(x, Modal(0.12f, 640f, Steel, 45f, 0.5f, 60), 0f, 0.6f);
        Mix(x, Drum(140f, 0.2f, 26f, 0.6f, 61), 0.01f, 0.8f);
        Mix(x, Creak(0.5f, 24f, 60f, 340f, 62), 0.1f, 0.45f);
        Mix(x, Shimmer(1.1f, D5, 63), 0.45f, 0.45f);
        Mix(x, Pluck(D4, 1.1f, 0.5f, 1.4f, 64), 0.5f, 0.4f);
        Save("World/chest", Room(x, 0.6f, 0.8f, 0.8f));

        x = Buf(2f); // 문: 빗장 → 긴 삐걱 → 쿵
        Mix(x, Modal(0.25f, 260f, Wood, 24f, 0.5f, 65), 0f, 0.7f);
        Mix(x, Drum(95f, 0.35f, 15f, 0.6f, 66), 0.02f, 0.8f);
        Mix(x, Creak(1.05f, 13f, 44f, 215f, 67), 0.22f, 0.6f);
        Mix(x, Drum(62f, 0.7f, 8f, 0.5f, 68), 1.2f, 1f);
        Save("World/door", Room(x, 0.6f, 0.8f, 0.9f));

        x = Buf(1.6f); // 명검이 떨어져 빛기둥이 섬
        Mix(x, Modal(1.5f, 1320f, Steel, 3.2f, 0.45f, 70), 0f, 0.6f);
        Mix(x, Click(0.05f, 4000f, 90f, 71), 0f, 0.6f);
        Mix(x, Swish(0.9f, 0.45f, 300f, 2400f, 1200f, 1.4f, 72, 5f), 0.05f, 0.35f);
        Mix(x, Shimmer(1.2f, A5, 73), 0.3f, 0.35f);
        Save("World/gear_drop", Room(x, 0.7f, 0.82f, 1f));

        x = Notes(0.08f, 1.1f, 0.7f, 74, G4, D5, G5);
        Mix(x, Modal(1f, 2100f, Steel, 6f, 0.4f, 77), 0f, 0.45f);
        Save("World/gear_pick", Room(x, 0.6f, 0.8f, 0.8f));

        for (int i = 0; i < 4; i++)
        {
            x = Buf(0.3f);
            Mix(x, Modal(0.28f, new[] { 1760f, 1975f, 2349f, 2637f }[i], Glass, 17f, 0.5f, 80 + i), 0f, 1f);
            Mix(x, Click(0.02f, 6000f, 220f, 84 + i), 0f, 0.3f);
            Save($"World/iron_{i + 1:00}", x, 0.6f);
        }

        x = Buf(1f);
        Mix(x, Modal(0.95f, 587f, BellSet, 5f, 0.4f, 90), 0f, 0.8f);
        Mix(x, Drum(120f, 0.3f, 16f, 0.4f, 91), 0f, 0.6f);
        Save("World/mark", Room(x, 0.5f, 0.8f, 0.7f));

        x = Buf(1.5f); // 비급: 두루마리를 펼침
        Mix(x, Paper(0.45f, 92), 0f, 0.6f);
        Mix(x, Notes(0.09f, 1f, 0.55f, 93, A4, D5, Eb5, A5), 0.18f, 0.7f);
        Save("World/scroll", Room(x, 0.7f, 0.8f, 0.9f));

        x = Buf(0.8f);
        Mix(x, Paper(0.22f, 95), 0f, 0.7f);
        Mix(x, Pluck(A5, 0.6f, 0.45f, 0.7f, 96), 0.12f, 0.45f);
        Save("World/herb", Room(x, 0.4f), 0.7f);

        x = Buf(2.6f); // 휴식: 불길이 일고 낮은 종
        Mix(x, Swish(1.2f, 0.3f, 180f, 900f, 260f, 0.7f, 100, 3.6f), 0f, 0.55f);
        Mix(x, Env(Crackle(1f, 34f, 101, 1500f), t => Exp(-2f * t)), 0.1f, 0.3f);
        Mix(x, Modal(2.4f, 196f, BellSet, 1.6f, 0.5f, 102), 0.18f, 0.6f);
        Mix(x, Pluck(D4, 1.8f, 0.4f, 2f, 103), 0.45f, 0.35f);
        Save("World/rest", Room(x, 0.7f, 0.84f, 1.1f));

        x = Buf(2.8f); // 새 장소: 멀리서 한 번 울리는 종
        Mix(x, Modal(2.7f, 147f, BellSet, 1.3f, 0.6f, 105), 0f, 0.8f);
        Mix(x, Drum(65f, 0.8f, 6f, 0.15f, 106), 0f, 0.35f);
        Save("World/place", Room(x, 0.9f, 0.86f, 1.3f), 0.75f);

        x = Buf(2.6f); // 숨은 곳: 높은 종 + 고토
        Mix(x, Modal(2.4f, 294f, BellSet, 1.7f, 0.5f, 107), 0f, 0.6f);
        Mix(x, Notes(0.13f, 1.5f, 0.5f, 108, D5, Eb5, A5, D6), 0.25f, 0.5f);
        Save("World/hidden", Room(x, 0.9f, 0.86f, 1.2f), 0.8f);

        x = Buf(1.4f); // 석등이 켜짐
        Mix(x, Swish(0.5f, 0.1f, 260f, 1500f, 420f, 0.8f, 110, 8f), 0f, 0.8f);
        Mix(x, Modal(1.2f, 880f, Glass, 5f, 0.6f, 111), 0.05f, 0.4f);
        Mix(x, Env(Crackle(0.4f, 60f, 112), t => Exp(-8f * t)), 0f, 0.35f);
        Save("World/lamp_on", Room(x, 0.6f, 0.8f, 0.7f));

        x = Buf(0.9f);
        Mix(x, Swish(0.8f, 0.06f, 1400f, 900f, 130f, 0.7f, 113, 6f), 0f, 0.9f);
        Mix(x, Drum(70f, 0.5f, 9f, 0.1f, 114), 0.03f, 0.5f);
        Save("World/lamp_off", Room(x, 0.6f, 0.8f, 0.7f), 0.75f);

        x = Buf(1.8f); // 결전장 결계
        Mix(x, Drum(48f, 1.5f, 3.4f, 0.4f, 116), 0f, 1f);
        Mix(x, Swish(1.1f, 0.3f, 90f, 700f, 200f, 1.2f, 117, 3.5f), 0f, 0.5f);
        Mix(x, Modal(1.5f, 98f, BellSet, 2.4f, 0.4f, 118), 0.02f, 0.4f);
        Save("World/barrier", Room(x, 0.8f, 0.84f, 1f));

        x = Buf(4f); // 지역 보스 토벌: 북 셋 → 큰 종 → 현
        for (int i = 0; i < 3; i++) Mix(x, Drum(60f - i * 4f, 1.4f, 4f, 0.6f, 120 + i), i * 0.26f, 0.7f + 0.15f * i);
        Mix(x, Modal(3.2f, 110f, BellSet, 1.1f, 0.5f, 124), 0.54f, 0.7f);
        Mix(x, Notes(0.14f, 2f, 0.55f, 125, D4, A4, D5, G5, A5), 0.8f, 0.55f);
        Save("World/cleared", Room(x, 0.9f, 0.86f, 1.4f));

        x = Buf(1.8f); // 대장간에서 벼리기를 마침
        Mix(x, Modal(1.7f, 1180f, Steel, 2.6f, 0.4f, 130), 0f, 0.7f);
        Mix(x, Shimmer(1.3f, D5, 131), 0.15f, 0.5f);
        Mix(x, Drum(80f, 0.8f, 7f, 0.4f, 132), 0f, 0.6f);
        Save("World/forged", Room(x, 0.7f, 0.83f, 1f));

        // 화톳불 (이어지는 소리)
        x = Filter(Noise(6f, 140), Pass.Low, t => 330f, 0.6f, true);
        Norm(x, 0.28f);
        Add(x, Filter(Crackle(6f, 11f, 141, 1300f), Pass.High, t => 500f, 0.7f, true), 0.6f);
        Norm(x, 0.7f);
        Write("World/fire_loop", x, null, false);
    }

    static void Body()
    {
        for (int i = 0; i < 3; i++) // 맞음: 몸에 닿는 둔탁함 + 옷과 갑옷
        {
            float[] h = Buf(0.42f);
            Mix(h, Drum(112f - i * 9f, 0.34f, 15f, 0.5f, 150 + i), 0f, 1f);
            Mix(h, Env(Filter(Noise(0.16f, 154 + i), Pass.Band, t => 950f - i * 120f, 0.8f), t => Exp(-32f * t)), 0f, 0.65f);
            Mix(h, Env(High(Noise(0.2f, 158 + i), 2600f), t => Exp(-30f * t)), 0.015f, 0.22f);
            Mix(h, Modal(0.2f, 1500f + 170f * i, Steel, 28f, 0.5f, 162 + i), 0.03f, 0.13f);
            Save($"Body/hurt_{i + 1:00}", Drive(h, 1.3f));
        }

        float[] x = Buf(0.95f);
        Mix(x, Drum(72f, 0.9f, 6.5f, 0.7f, 166), 0f, 1f);
        Mix(x, Env(Filter(Noise(0.4f, 167), Pass.Band, t => Glide(1100f, 300f, t / 0.3f), 0.7f), t => Exp(-14f * t)), 0f, 0.75f);
        Mix(x, Modal(0.4f, 1240f, Steel, 15f, 0.5f, 168), 0.04f, 0.18f);
        Mix(x, Swish(0.4f, 0.12f, 300f, 900f, 300f, 0.8f, 169), 0.12f, 0.25f);
        Save("Body/hurt_heavy", Room(Drive(x, 1.5f), 0.3f));

        for (int i = 0; i < 3; i++)
        {
            x = Buf(0.4f);
            Mix(x, Swish(0.38f, 0.09f + 0.015f * i, 320f, 1050f + 160f * i, 380f, 0.75f, 170 + i, 11f), 0f, 1f);
            float[] cloth = Env(High(Noise(0.3f, 174 + i), 1500f), t => Exp(-13f * t) * (0.6f + 0.4f * Mathf.Sin(t * 210f)));
            Mix(x, cloth, 0.02f, 0.22f);
            Mix(x, Drum(120f, 0.12f, 38f, 0.4f, 178 + i), 0f, 0.3f); // 땅을 차는 발
            Save($"Body/dodge_{i + 1:00}", x, 0.75f);
        }

        x = Buf(0.32f);
        Mix(x, Drum(135f, 0.12f, 38f, 0.7f, 182), 0f, 0.6f);
        Mix(x, Swish(0.3f, 0.1f, 380f, 900f, 600f, 0.8f, 183, 14f), 0f, 0.7f);
        Save("Body/jump", x, 0.65f);

        x = Buf(0.42f);
        Mix(x, Drum(88f, 0.35f, 17f, 0.7f, 184), 0f, 1f);
        Mix(x, Env(Filter(Noise(0.3f, 185), Pass.Band, t => 1500f, 0.6f), t => Exp(-22f * t)), 0f, 0.45f);
        Mix(x, Modal(0.18f, 1900f, Steel, 30f, 0.5f, 186), 0.03f, 0.1f);
        Save("Body/land", x);

        x = Buf(0.55f); // 심장
        Mix(x, Drum(52f, 0.26f, 17f, 0.05f, 187), 0f, 1f);
        Mix(x, Drum(44f, 0.3f, 15f, 0.05f, 188), 0.19f, 0.7f);
        Save("Body/heart", Low(x, 240f), 0.85f);

        x = Buf(1.7f); // 뇌신 강림: 끌어올림 → 벼락 → 남은 전기
        Mix(x, Reverse(Swish(0.3f, 0.02f, 3200f, 2600f, 300f, 0.9f, 190, 9f)), 0f, 0.5f);
        Mix(x, Drum(50f, 1.2f, 4.2f, 1f, 191), 0.28f, 1f);
        Mix(x, Env(Filter(Noise(0.9f, 192), Pass.Low, t => Glide(7000f, 260f, t / 0.6f), 0.6f), t => Exp(-6f * t)), 0.28f, 0.8f);
        Mix(x, Env(High(Crackle(1.2f, 70f, 193), 1300f), t => Exp(-2.4f * t)), 0.3f, 0.45f);
        Mix(x, Modal(1.2f, 1174f, Steel, 4f, 0.5f, 194), 0.28f, 0.22f);
        Save("Body/descend", Room(Drive(x, 1.3f), 0.6f, 0.8f, 0.9f));

        x = Buf(0.9f);
        Mix(x, Env(High(Crackle(0.8f, 48f, 196), 1100f), t => Exp(-4f * t)), 0f, 0.5f);
        Mix(x, Swish(0.8f, 0.05f, 2200f, 1500f, 170f, 0.9f, 197, 5f), 0f, 0.7f);
        Save("Body/descend_end", Room(x, 0.4f), 0.7f);

        x = Buf(0.5f); // 납도: 칼집을 타고 들어가 '착'
        Mix(x, Env(Filter(Noise(0.17f, 200), Pass.Band, t => Glide(2600f, 6200f, t / 0.16f), 2.2f), t => Mathf.Pow(Mathf.Clamp01(t / 0.15f), 1.5f)), 0f, 0.35f);
        Mix(x, Modal(0.3f, 2300f, Steel, 24f, 0.5f, 201), 0.165f, 0.6f);
        Mix(x, Modal(0.12f, 520f, Wood, 50f, 0.6f, 202), 0.165f, 0.8f);
        Mix(x, Click(0.03f, 5000f, 160f, 203), 0.165f, 0.8f);
        Save("Body/sheath", Room(x, 0.3f));

        x = Buf(2.6f); // 레벨업
        Mix(x, Drum(66f, 1.2f, 5f, 0.6f, 205), 0f, 0.9f);
        Mix(x, Notes(0.075f, 1.7f, 0.65f, 206, D4, G4, A4, D5, G5, A5), 0.06f, 0.75f);
        Mix(x, Modal(2.2f, 294f, BellSet, 1.9f, 0.5f, 213), 0.5f, 0.4f);
        Mix(x, Shimmer(1.5f, D6, 214), 0.5f, 0.3f);
        Save("Body/level_up", Room(x, 0.8f, 0.84f, 1.1f));
    }

    // 강탈 기술: 내 번개보다 낮고 거칠게 (먹 + 붉음)
    static float[] Dark(float sec, float hz, int seed) // 갈라진 낮은 울림
    {
        float[] a = Tone(sec, t => hz * (1f + 0.02f * Mathf.Sin(t * 60f)), t => 1f), b = Tone(sec, t => hz * 1.414f, t => 1f);
        float[] n = Low(Noise(sec, seed), 300f);
        Norm(n);
        for (int i = 0; i < a.Length; i++) a[i] = a[i] * 0.6f + a[i] * b[i] * 0.6f + n[i] * 0.4f;
        return Drive(a, 2.2f);
    }

    static void Arts()
    {
        float[] x = Buf(1.1f); // 힘을 빼앗음: 빨려들었다가 꽂힘
        Mix(x, Reverse(Env(Filter(Noise(0.36f, 220), Pass.Band, t => Glide(2400f, 240f, t / 0.36f), 1.1f), t => Exp(-9f * t))), 0f, 0.7f);
        Mix(x, Reverse(Env(Dark(0.36f, 82f, 221), t => Exp(-7f * t))), 0f, 0.4f);
        Mix(x, Drum(58f, 0.7f, 7f, 0.8f, 222), 0.34f, 1f);
        Mix(x, Env(High(Crackle(0.5f, 90f, 223, 1700f), 700f), t => Exp(-7f * t)), 0.34f, 0.5f);
        Save("Steal/draw", Room(x, 0.5f, 0.8f, 0.7f));

        x = Buf(3f); // 새 기술을 익힘
        Mix(x, Drum(46f, 1.8f, 3f, 0.9f, 225), 0f, 1f);
        Mix(x, Env(Dark(1.6f, 73f, 226), t => Exp(-2.6f * t)), 0f, 0.4f);
        Mix(x, Modal(2.6f, 139f, BellSet, 1.5f, 0.5f, 227), 0.05f, 0.6f);
        Mix(x, Notes(0.11f, 1.7f, 0.7f, 228, D4, Eb4, A4, Bb4, D5), 0.3f, 0.6f);
        Mix(x, Env(High(Crackle(1.2f, 50f, 233), 900f), t => Exp(-3f * t)), 0f, 0.35f);
        Save("Steal/learn", Room(x, 0.8f, 0.85f, 1.2f));

        x = Buf(0.9f); // 검기: 묵직하게 찢고 나감
        Mix(x, Swish(0.8f, 0.07f, 380f, 1900f, 260f, 0.8f, 240, 6f), 0f, 0.9f);
        Mix(x, Env(Dark(0.7f, 96f, 241), t => Exp(-6f * t)), 0.02f, 0.6f);
        Mix(x, Drum(64f, 0.5f, 9f, 0.5f, 242), 0.04f, 0.8f);
        Mix(x, Env(High(Crackle(0.6f, 60f, 243), 1500f), t => Exp(-5f * t)), 0.05f, 0.3f);
        Mix(x, Modal(0.6f, 1650f, Steel, 9f, 0.5f, 244), 0.04f, 0.22f);
        Save("Steal/wave", Room(Drive(x, 1.3f), 0.45f, 0.78f, 0.7f));

        x = Buf(0.6f); // 돌진
        Mix(x, Swish(0.55f, 0.1f, 260f, 2300f, 300f, 0.9f, 246, 9f), 0f, 1f);
        Mix(x, Env(Dark(0.4f, 110f, 247), t => Exp(-9f * t)), 0f, 0.45f);
        Mix(x, Drum(78f, 0.3f, 16f, 0.6f, 248), 0f, 0.6f);
        Save("Steal/rush", Room(x, 0.35f));

        x = Buf(1.1f); // 내려찍기 · 터짐
        Mix(x, Drum(48f, 1f, 5f, 1f, 250), 0f, 1f);
        Mix(x, Env(Filter(Noise(0.8f, 251), Pass.Low, t => Glide(5200f, 180f, t / 0.5f), 0.6f), t => Exp(-7f * t)), 0f, 0.75f);
        Mix(x, Env(Crackle(0.7f, 40f, 252, 700f), t => Exp(-6f * t)), 0.05f, 0.35f); // 튀는 돌
        Save("Steal/smash", Room(Drive(x, 1.5f), 0.5f, 0.8f, 0.8f));

        x = Buf(0.7f); // 철벽을 세움
        Mix(x, Reverse(Swish(0.2f, 0.02f, 1500f, 1200f, 260f, 0.9f, 254, 10f)), 0f, 0.5f);
        Mix(x, Modal(0.55f, 410f, Steel, 9f, 0.4f, 255), 0.14f, 0.7f);
        Mix(x, Env(Dark(0.5f, 65f, 256), t => Exp(-5f * t)), 0.12f, 0.5f);
        Save("Steal/guard_up", Room(x, 0.4f));

        for (int i = 0; i < 3; i++)
        {
            x = Buf(0.55f);
            Mix(x, Modal(0.5f, 560f + 75f * i, Steel, 12f, 0.35f, 258 + i), 0f, 0.9f);
            Mix(x, Drum(105f, 0.3f, 16f, 0.9f, 262 + i), 0f, 0.8f);
            Mix(x, Click(0.05f, 5200f, 90f, 266 + i), 0f, 0.6f);
            Save($"Steal/guard_hit_{i + 1:00}", Room(x, 0.3f));
        }

        x = Buf(1.4f); // 받아 낸 만큼 터뜨림
        Mix(x, Drum(44f, 1.3f, 4f, 1f, 270), 0f, 1f);
        Mix(x, Env(Filter(Noise(1f, 271), Pass.Low, t => Glide(8000f, 220f, t / 0.7f), 0.6f), t => Exp(-5.5f * t)), 0f, 0.8f);
        Mix(x, Modal(1.1f, 480f, Steel, 5f, 0.4f, 272), 0f, 0.4f);
        Mix(x, Env(High(Crackle(0.9f, 70f, 273), 900f), t => Exp(-4f * t)), 0.03f, 0.35f);
        Save("Steal/guard_burst", Room(Drive(x, 1.5f), 0.55f, 0.82f, 0.9f));

        for (int i = 0; i < 3; i++) // 화살 하나
        {
            x = Buf(0.4f);
            Mix(x, Swish(0.36f, 0.035f, 900f, 3000f + 350f * i, 900f, 1.6f, 275 + i, 12f), 0f, 0.9f);
            Mix(x, Env(Pluck(196f + 22f * i, 0.25f, 0.8f, 0.25f, 279 + i), t => Exp(-10f * t)), 0f, 0.5f);
            Save($"Steal/dart_{i + 1:00}", x, 0.75f);
        }

        for (int i = 0; i < 2; i++)
        {
            x = Buf(0.35f);
            Mix(x, Drum(160f - 20f * i, 0.2f, 24f, 1f, 283 + i), 0f, 0.9f);
            Mix(x, Env(High(Crackle(0.25f, 120f, 286 + i), 900f), t => Exp(-14f * t)), 0f, 0.5f);
            Save($"Steal/dart_hit_{i + 1:00}", x, 0.75f);
        }

        for (int i = 0; i < 3; i++) // 그림자로 옮겨 가며 벰
        {
            x = Buf(0.42f);
            Mix(x, Reverse(Env(Filter(Noise(0.09f, 290 + i), Pass.Band, t => 1100f, 0.8f), t => Exp(-28f * t))), 0f, 0.5f);
            Mix(x, Swish(0.32f, 0.03f, 1500f, 4300f + 300f * i, 1300f, 1.3f, 294 + i, 13f), 0.06f, 0.9f);
            Mix(x, Modal(0.3f, 2700f + 260f * i, Steel, 20f, 0.4f, 298 + i), 0.09f, 0.3f);
            Mix(x, Drum(120f, 0.15f, 28f, 0.3f, 302 + i), 0.09f, 0.45f);
            Save($"Steal/blink_{i + 1:00}", x);
        }

        x = Buf(1f); // 벼락을 부름
        Mix(x, Env(Dark(0.9f, 58f, 306), t => Mathf.Min(t * 5f, 1f) * Exp(-2.4f * t)), 0f, 0.7f);
        Mix(x, Env(High(Crackle(0.8f, 100f, 307), 1000f), t => Mathf.Min(t * 4f, 1f) * Exp(-2f * t)), 0f, 0.6f);
        Mix(x, Swish(0.5f, 0.28f, 200f, 1600f, 500f, 0.9f, 308, 7f), 0f, 0.5f);
        Save("Steal/storm", Room(x, 0.5f, 0.8f, 0.7f));
    }

    static void Foes()
    {
        float[] x;
        for (int i = 0; i < 4; i++) // 적의 칼: 내 칼보다 낮고 둔하게 → 누구의 칼인지 구별되게
        {
            x = Buf(0.5f);
            Mix(x, Swish(0.46f, 0.09f + 0.01f * i, 260f, 980f + 130f * i, 300f, 0.85f, 320 + i, 9f), 0f, 1f);
            Mix(x, Swish(0.3f, 0.09f + 0.01f * i, 1500f, 3300f, 1800f, 1.6f, 325 + i, 16f), 0f, 0.25f);
            Save($"Foe/swing_{i + 1:00}", x, 0.8f);
        }

        for (int i = 0; i < 3; i++) // 쓰러짐
        {
            x = Buf(0.6f);
            Mix(x, Drum(80f - 7f * i, 0.45f, 13f, 0.6f, 330 + i), 0f, 1f);
            Mix(x, Drum(104f, 0.25f, 20f, 0.5f, 334 + i), 0.13f + 0.02f * i, 0.55f);
            Mix(x, Env(Filter(Noise(0.4f, 338 + i), Pass.Band, t => 1300f, 0.6f), t => Exp(-12f * t)), 0.01f, 0.35f);
            Mix(x, Modal(0.3f, 1700f + 210f * i, Steel, 20f, 0.5f, 342 + i), 0.12f, 0.14f);
            Save($"Foe/fall_{i + 1:00}", x);
        }

        x = Buf(1.1f); // 무리가 알아챔: 북 두 번 + 쇳소리
        Mix(x, Drum(72f, 0.7f, 8f, 0.8f, 350), 0f, 0.8f);
        Mix(x, Drum(62f, 0.9f, 6f, 0.9f, 351), 0.16f, 1f);
        Mix(x, Modal(0.8f, 910f, Steel, 7f, 0.4f, 352), 0.16f, 0.25f);
        Mix(x, Swish(0.6f, 0.18f, 300f, 1300f, 400f, 1f, 353, 7f), 0f, 0.3f);
        Save("Foe/alert", Room(x, 0.6f, 0.82f, 0.8f));

        for (int i = 0; i < 3; i++) // 방패에 막힘
        {
            x = Buf(0.45f);
            Mix(x, Modal(0.25f, 330f + 35f * i, Wood, 26f, 0.5f, 355 + i), 0f, 0.8f);
            Mix(x, Modal(0.4f, 1120f + 130f * i, Steel, 17f, 0.4f, 359 + i), 0f, 0.55f);
            Mix(x, Drum(130f, 0.2f, 24f, 0.9f, 363 + i), 0f, 0.8f);
            Save($"Foe/block_{i + 1:00}", x);
        }

        x = Buf(0.75f); // 시위를 당김
        Mix(x, Creak(0.7f, 26f, 58f, 620f, 370), 0f, 0.8f);
        Mix(x, Tone(0.7f, t => Glide(150f, 236f, t / 0.7f), t => 0.4f * Mathf.Clamp01(t * 2f)), 0f, 0.16f);
        Save("Foe/bow_draw", x, 0.7f);

        for (int i = 0; i < 2; i++) // 놓음
        {
            x = Buf(0.5f);
            Mix(x, Env(Pluck(128f + 14f * i, 0.4f, 0.85f, 0.35f, 372 + i), t => Exp(-8f * t)), 0f, 0.9f);
            Mix(x, Swish(0.4f, 0.03f, 1200f, 3400f, 800f, 1.5f, 375 + i, 11f), 0.01f, 0.7f);
            Mix(x, Click(0.03f, 4200f, 150f, 378 + i), 0f, 0.6f);
            Save($"Foe/bow_shot_{i + 1:00}", x);
        }

        x = Buf(0.35f);
        Mix(x, Modal(0.2f, 370f, Wood, 30f, 0.5f, 380), 0f, 0.8f);
        Mix(x, Drum(150f, 0.15f, 28f, 1f, 381), 0f, 0.8f);
        Mix(x, Tone(0.3f, t => 96f + 6f * Mathf.Sin(t * 190f), t => Exp(-13f * t)), 0.01f, 0.35f); // 화살대가 떨림
        Save("Foe/arrow_hit", x);

        x = Buf(0.8f); // 연기로 사라짐
        Mix(x, Swish(0.75f, 0.05f, 1700f, 1200f, 150f, 0.6f, 383, 6f), 0f, 1f);
        Mix(x, Drum(90f, 0.3f, 15f, 0.2f, 384), 0f, 0.4f);
        Save("Foe/vanish", Room(x, 0.4f), 0.75f);

        x = Buf(0.62f); // 나타날 자리에 기운이 모임: 차오르다가 뚝
        Mix(x, Reverse(Env(Filter(Noise(0.55f, 386), Pass.Band, t => Glide(2600f, 420f, t / 0.55f), 2f), t => Exp(-6f * t))), 0f, 0.8f);
        Mix(x, Tone(0.55f, t => Glide(196f, 415f, t / 0.55f), t => Mathf.Pow(t / 0.55f, 2f)), 0f, 0.4f);
        Mix(x, Tone(0.55f, t => Glide(207f, 440f, t / 0.55f), t => Mathf.Pow(t / 0.55f, 2f)), 0f, 0.4f); // 반음 어긋나 불길하게
        Save("Foe/omen", x);

        x = Buf(1.1f); // 주술: 목 울림 같은 낮은 소리 + 전기
        float[] chant = Tone(1f, t => 98f + 2f * Mathf.Sin(t * 34f), t => 1f);
        chant = Drive(chant, 6f);
        chant = Filter(chant, Pass.Band, t => Glide(380f, 820f, t / 0.8f), 3f);
        Mix(x, Env(chant, t => Mathf.Min(t * 6f, 1f) * Exp(-1.8f * t)), 0f, 0.8f);
        Mix(x, Env(High(Crackle(0.9f, 40f, 388), 1200f), t => Mathf.Min(t * 3f, 1f) * Exp(-2f * t)), 0f, 0.45f);
        Save("Foe/chant", Room(x, 0.6f, 0.82f, 0.8f), 0.8f);

        x = Buf(0.9f); // 번개 옷 · 철벽이 깨짐
        for (int i = 0; i < 7; i++) Mix(x, Modal(0.5f, 1500f + 530f * (i * 3 % 7), Glass, 11f, 0.4f, 390 + i), 0.012f * i * i * 0.6f, 0.35f);
        Mix(x, Env(High(Noise(0.3f, 398), 2400f), t => Exp(-17f * t)), 0f, 0.6f);
        Mix(x, Drum(85f, 0.4f, 12f, 0.8f, 399), 0f, 0.9f);
        Save("Foe/shatter", Room(x, 0.5f, 0.8f, 0.7f));
    }
}
