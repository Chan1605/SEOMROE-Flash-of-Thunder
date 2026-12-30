using System;
using UnityEditor;
using UnityEngine;

// 이어지는 소리: 음악 셋(battle · dungeon · temple)과 환경음 넷. 끝을 넘어간 울림은 앞으로 돌려 겹치므로 이음매가 없음
//  battle  전투: 큰북 · 작은북 · 낮은 현 · 샤미센, 가운데는 피리가 끌고 감 (24마디, 138BPM)
//  dungeon 협곡 · 제단을 걸을 때: 낮게 깔린 소리 위에 드문 고토와 먼 북
//  temple  불 꺼진 절: 어긋난 낮은 울림과 범종
public static partial class SoundForge
{
    class Loop
    {
        public readonly float[] l, r, wet; // wet = 울림으로 보낼 몫
        public Loop(float sec) { l = Buf(sec); r = Buf(sec); wet = Buf(sec); }

        // pan -1 ~ 1, send = 울림으로 보내는 양
        public void Put(float[] x, float at, float gain, float pan = 0f, float send = 0.3f)
        {
            Norm(x);
            float a = (pan + 1f) * Mathf.PI * 0.25f, gl = Mathf.Cos(a) * gain, gr = Mathf.Sin(a) * gain;
            int from = (int)(at * Rate) % l.Length;
            if (from < 0) from += l.Length;
            for (int i = 0; i < x.Length; i++)
            {
                int p = (from + i) % l.Length;
                l[p] += x[i] * gl;
                r[p] += x[i] * gr;
                wet[p] += x[i] * gain * send;
            }
        }

        public void Finish(string name, float room, float damp, float peak, float drive = 1f)
        {
            float[] a = Reverb(wet, room, damp, 0, true), b = Reverb(wet, room, damp, 23, true);
            float m = 0f;
            for (int i = 0; i < l.Length; i++)
            {
                l[i] += a[i] * 3f;
                r[i] += b[i] * 3f;
            }
            Filter(l, Pass.High, t => 32f, 0.7f, true);
            Filter(r, Pass.High, t => 32f, 0.7f, true);
            for (int i = 0; i < l.Length; i++) m = Mathf.Max(m, Mathf.Max(Mathf.Abs(l[i]), Mathf.Abs(r[i])));
            for (int i = 0; i < l.Length; i++)
            {
                l[i] = (float)Math.Tanh(l[i] / m * drive) / (float)Math.Tanh(drive) * peak;
                r[i] = (float)Math.Tanh(r[i] / m * drive) / (float)Math.Tanh(drive) * peak;
            }
            Write(name, l, r, true);
        }
    }

    // 낮게 깔리는 현: 살짝 어긋난 톱니 셋
    static float[] Bow(float hz, float sec, float open, float attack, float release)
    {
        float[] x = Buf(sec);
        foreach (float d in new[] { 0.9965f, 1f, 1.0041f })
        {
            double p = d * 0.37;
            for (int i = 0; i < x.Length; i++)
            {
                p += hz * d / Rate;
                x[i] += (float)(p - Math.Floor(p)) * 2f - 1f;
            }
        }
        Filter(x, Pass.Low, t => open * (0.55f + 0.45f * Mathf.Clamp01(t / Mathf.Max(0.02f, attack))), 0.8f);
        return Fade(x, attack, release);
    }

    // 피리(샤쿠하치): 부드러운 배음 + 숨소리, 길게 불면 떨림이 붙음. from에서 미끄러져 들어감
    static float[] Flute(float hz, float sec, float from, int seed)
    {
        float Hz(float t) => hz * Glide(from, 1f, t / 0.13f) * (1f + 0.007f * Mathf.Clamp01((t - 0.35f) * 2f) * Mathf.Sin(2f * Mathf.PI * 5.1f * t));
        float[] x = Tone(sec, Hz, t => 1f);
        Add(x, Tone(sec, t => Hz(t) * 2f, t => 0.3f));
        Add(x, Tone(sec, t => Hz(t) * 3f, t => 0.1f));
        float[] air = Filter(Noise(sec, seed), Pass.Band, t => Hz(t) * 1.02f, 5f);
        Norm(air);
        Add(x, air, 0.32f);
        float[] hiss = Filter(Noise(sec, seed + 1), Pass.Band, t => 3200f, 0.7f);
        Norm(hiss);
        Add(x, Env(hiss, t => 0.35f + Exp(-18f * t)), 0.07f);
        return Fade(Env(x, t => Mathf.Clamp01(t / 0.09f) * (0.82f + 0.18f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / sec)))), 0.03f, Mathf.Min(0.4f, sec * 0.35f));
    }

    [MenuItem("Tools/Setup/Sound Forge/Music")]
    public static void BakeMusic()
    {
        BakeBattle();
        BakeDungeon();
        BakeTemple();
        Rate = 44100;
        AssetDatabase.Refresh();
        Debug.Log("[SoundForge] 음악을 만들었습니다");
    }

    const float D2 = 73.42f, Eb2 = 77.78f, G2 = 98f, A2 = 110f, Bb2 = 116.54f, C2 = 65.41f, D3 = 146.83f, A3 = 220f, Bb3 = 233.08f, G3 = 196f, Eb3 = 155.56f;

    public static void BakeBattle()
    {
        Rate = 32000;
        const int Bars = 24;
        const float Step = 60f / 138f / 4f, Bar = Step * 16f;
        var m = new Loop(Bars * Bar);
        var rng = new System.Random(5);

        // 자주 쓰는 소리는 한 번만 만들어 두고 되풀이
        float[][] big = { Drum(58f, 1.1f, 5f, 0.7f, 400), Drum(57f, 1.1f, 5f, 0.6f, 401) }, mid = { Drum(98f, 0.6f, 9f, 0.8f, 402), Drum(110f, 0.5f, 10f, 0.8f, 403) };
        float[][] small = { Drum(330f, 0.14f, 34f, 1.3f, 404), Drum(342f, 0.13f, 36f, 1.2f, 405) };
        float[] rim = Modal(0.12f, 820f, Wood, 55f, 0.5f, 406), metal = Modal(0.5f, 2450f, Steel, 11f, 0.4f, 407);
        var bass = new System.Collections.Generic.Dictionary<float, float[]>();
        float[] Bass(float hz) => bass.TryGetValue(hz, out float[] b) ? b : bass[hz] = Env(Bow(hz, Step * 1.9f, 620f, 0.008f, 0.05f), t => 0.55f + 0.45f * Exp(-9f * t));

        const string BigA = "X..x..x...x.X...", BigB = "X..x..x.X..x.xxx", MidA = "....x..x....x..x", MidB = "..x.x..x..x.x.xx", Roll = "x.x.x.x.xxxxxxxx";
        float[][] roots = { new[] { D2, D2, D2, Eb2, D2, D2, C2, D2 }, new[] { G2, G2, D2, D2, Bb2, A2, Eb2, D2 }, new[] { D2, D2, D2, D2, Eb2, Eb2, D2, D2 } };
        float[] riffA = { D4, 0, A4, Bb4, A4, 0, G4, Eb4, D4, 0, D4, Eb4, G4, 0, Eb4, D4 }, riffB = { D4, 0, D4, D5, 0, Bb4, A4, 0, G4, A4, Bb4, A4, G4, 0, Eb4, 0 };

        for (int bar = 0; bar < Bars; bar++)
        {
            float at = bar * Bar;
            int part = bar / 8, inPart = bar % 8;
            bool rest = part == 2 && inPart < 4, build = part == 2 && inPart >= 6, turn = inPart == 7 || inPart == 3;
            string b = turn ? BigB : BigA, d = turn ? MidB : MidA;
            for (int s = 0; s < 16; s++)
            {
                float t = at + s * Step, human = 0.9f + 0.1f * (float)rng.NextDouble();
                if (rest ? s % 8 == 0 : b[s] != '.') m.Put(big[s % 2], t, (b[s] == 'X' || rest ? 0.95f : 0.6f) * human, 0f, 0.35f);
                if (!rest && d[s] != '.') m.Put(mid[s / 2 % 2], t, 0.42f * human, s % 4 < 2 ? -0.35f : 0.35f, 0.3f);
                if (rest) continue;
                float accent = s % 4 == 0 ? 0.26f : s % 2 == 0 ? 0.17f : 0.09f;
                if (part > 0 || bar >= 2) m.Put(small[s % 2], t, accent * human, 0.25f, 0.15f);
                if (s == 4 || s == 12) m.Put(rim, t, 0.3f, -0.2f, 0.3f);
                if (build && Roll[s] == 'x') m.Put(mid[s % 2], t, (inPart == 6 ? 0.28f : 0.5f) * (0.6f + 0.4f * s / 15f), 0f, 0.3f);
            }
            if (inPart == 0) m.Put(metal, at, 0.3f, 0.4f, 0.7f);

            float root = roots[part][inPart];
            if (!rest) for (int s = 0; s < 16; s += 2) m.Put(Bass(root), at + s * Step, s % 8 == 0 ? 0.42f : s % 4 == 0 ? 0.32f : 0.26f, -0.08f, 0.08f);
            m.Put(Bow(root * 2f, Bar * 1.05f, rest ? 520f : 760f, 0.25f, 0.4f), at, rest ? 0.24f : 0.13f, 0.2f, 0.4f);
            m.Put(Bow(root * 3f, Bar * 1.05f, rest ? 480f : 700f, 0.3f, 0.4f), at, rest ? 0.18f : 0.09f, -0.3f, 0.4f);

            bool play = part == 0 ? inPart >= 2 : part == 1 ? inPart % 2 == 1 : !rest;
            if (!play) continue;
            float[] riff = inPart % 4 < 2 ? riffA : riffB;
            for (int s = 0; s < 16; s++)
                if (riff[s] > 0f) m.Put(Pluck(riff[s] * 0.5f, 0.5f, 0.9f, 0.55f, 410 + s), at + s * Step, (s % 4 == 0 ? 0.34f : 0.25f) * (part == 1 ? 0.7f : 1f), 0.3f, 0.25f);
        }

        // 피리: 가운데 여덟 마디를 끌고 가고, 쉬는 대목에서 한 번 더
        (float bar, float len, float hz, float from)[] song =
        {
            (8f, 1.5f, D5, 0.94f), (9.5f, 0.5f, Eb5, 0.95f), (10f, 1f, D5, 1.06f), (11f, 1f, A4, 0.94f), (12f, 1.25f, Bb4, 0.94f), (13.25f, 0.75f, A4, 1.06f),
            (14f, 0.75f, G4, 0.95f), (14.75f, 0.25f, Eb4, 1f), (15f, 1f, D4, 1.06f), (16f, 1.75f, A4, 0.94f), (18f, 0.75f, Bb4, 0.95f), (18.75f, 1.2f, A4, 1.06f)
        };
        foreach (var n in song) m.Put(Flute(n.hz, n.len * Bar * 1.02f, n.from, 440 + (int)(n.bar * 4f)), n.bar * Bar, 0.36f, -0.12f, 0.6f);
        m.Finish("BGM/battle", 0.76f, 0.4f, 0.3f, 1.6f);
    }

    static void Bed(Loop m, float sec, float hz, float gain, float open, int swells, int seed) // 숨 쉬듯 커졌다 작아지는 바닥
    {
        float whole = Mathf.Round(hz * sec) / sec; // 한 바퀴에 딱 떨어지는 높이 → 이음매 없음
        float[] x = Buf(sec);
        var rng = new System.Random(seed);
        for (int h = 1; h <= 7; h++)
        {
            float f = Mathf.Round(whole * h * (1f + (float)(rng.NextDouble() - 0.5) * 0.004f) * sec) / sec, g = 1f / Mathf.Pow(h, 1.25f), shift = (float)rng.NextDouble();
            if (f > open * 1.6f) break;
            int w = swells + h % 3;
            for (int i = 0; i < x.Length; i++)
            {
                double t = i / (double)Rate;
                x[i] += (float)(Math.Sin(2.0 * Math.PI * f * t) * g * (0.62 + 0.38 * Math.Sin(2.0 * Math.PI * (w * t / sec + shift))));
            }
        }
        m.Put(x, 0f, gain, 0f, 0.5f);
    }

    public static void BakeDungeon()
    {
        Rate = 32000;
        const float Sec = 48f;
        var m = new Loop(Sec);
        Bed(m, Sec, D2, 0.4f, 420f, 3, 500);
        Bed(m, Sec, A2, 0.2f, 520f, 4, 501);
        Bed(m, Sec, D3, 0.12f, 900f, 5, 502);
        (float at, float hz, float gain)[] koto =
        {
            (2f, D4, 0.5f), (2.5f, A4, 0.42f), (3f, Bb4, 0.4f), (4.5f, A4, 0.46f), (8f, G4, 0.42f), (8.5f, Eb4, 0.4f), (9.5f, D4, 0.5f),
            (17f, A3, 0.45f), (17.5f, D4, 0.42f), (18f, Eb4, 0.44f), (19.5f, G4, 0.46f), (20f, Eb4, 0.36f), (21f, D4, 0.48f),
            (29f, D5, 0.4f), (29.25f, Bb4, 0.36f), (29.5f, A4, 0.4f), (31f, G4, 0.42f), (32.5f, A4, 0.44f), (33f, Eb4, 0.4f), (34f, D4, 0.5f),
            (42f, D4, 0.42f), (42.5f, Eb4, 0.4f), (43f, A4, 0.44f), (44.5f, Bb3, 0.42f), (45.5f, A3, 0.46f)
        };
        for (int i = 0; i < koto.Length; i++) m.Put(Pluck(koto[i].hz, 3.2f, 0.42f, 3.4f, 510 + i), koto[i].at, koto[i].gain * 0.8f, i % 2 == 0 ? -0.3f : 0.3f, 0.75f);
        foreach (float at in new[] { 0f, 15f, 15.6f, 27f, 39.5f, 40.1f }) m.Put(Drum(50f, 2f, 3f, 0.25f, 540), at, 0.5f, 0f, 0.8f); // 먼 북
        m.Put(Flute(A4, 3.4f, 0.94f, 545), 11.5f, 0.2f, 0.25f, 1f);
        m.Put(Flute(G4, 1.4f, 1.06f, 547), 14.9f, 0.17f, 0.25f, 1f);
        m.Put(Flute(D5, 2.6f, 0.94f, 549), 36f, 0.18f, -0.25f, 1f);
        m.Put(Flute(Bb4, 1.6f, 1.06f, 551), 38.6f, 0.16f, -0.25f, 1f);
        m.Finish("BGM/dungeon", 0.87f, 0.45f, 0.2f);
    }

    public static void BakeTemple()
    {
        Rate = 32000;
        const float Sec = 48f;
        var m = new Loop(Sec);
        Bed(m, Sec, 55f, 0.42f, 300f, 2, 560);
        Bed(m, Sec, 58.3f, 0.2f, 300f, 3, 561); // 반음 어긋나 울렁임
        Bed(m, Sec, 164.8f, 0.07f, 700f, 5, 562);
        foreach (float at in new[] { 0f, 25f }) m.Put(Modal(9f, 92.5f, BellSet, 0.42f, 0.8f, 565), at, 0.55f, 0f, 0.8f); // 범종
        (float at, float hz, float gain)[] biwa =
        {
            (6f, A2, 0.5f), (6.7f, Bb2, 0.45f), (9f, A2, 0.42f), (15.5f, Eb3, 0.45f), (16.1f, D3, 0.5f), (21f, A2, 0.42f), (21.35f, A3, 0.34f),
            (31f, G2, 0.45f), (31.7f, A2, 0.5f), (36f, Bb3, 0.36f), (36.5f, A3, 0.42f), (38f, Eb3, 0.4f), (44f, D3, 0.45f), (44.6f, A2, 0.5f)
        };
        for (int i = 0; i < biwa.Length; i++) m.Put(Pluck(biwa[i].hz, 3f, 0.6f, 2.4f, 570 + i), biwa[i].at, biwa[i].gain * 0.75f, i % 2 == 0 ? 0.35f : -0.2f, 0.7f);
        foreach (var (at, hz, seed) in new[] { (11f, 1244.5f, 590), (27.5f, 1108.7f, 592), (40f, 1318.5f, 594) }) // 유리를 문지르는 듯한 먼 소리
            m.Put(Env(Tone(5f, t => hz * (1f + 0.002f * Mathf.Sin(t * 21f)), t => Mathf.Sin(Mathf.PI * t / 5f)), t => 1f), at, 0.06f, seed % 4 == 0 ? 0.6f : -0.6f, 1f);
        m.Put(Flute(Eb4, 3.2f, 1.06f, 597), 18f, 0.13f, 0.4f, 1f);
        m.Put(Flute(D4, 2.6f, 1.06f, 598), 40.5f, 0.12f, -0.4f, 1f);
        m.Finish("BGM/temple", 0.9f, 0.5f, 0.17f);
    }

    // ===== 환경음 =====
    [MenuItem("Tools/Setup/Sound Forge/Ambience")]
    public static void BakeAmbience()
    {
        Rate = 32000;
        BakeForest();
        BakeNight();
        BakeGorge();
        BakeHollow();
        Rate = 44100;
        AssetDatabase.Refresh();
        Debug.Log("[SoundForge] 환경음을 만들었습니다");
    }

    // 바람 한 겹: 세기가 천천히 일렁임 (한 바퀴에 딱 떨어지는 물결 셋)
    static float[] Wind(float sec, Pass pass, float hz, float q, float sway, int seed, Func<float, float> pitch = null)
    {
        float[] x = Filter(Noise(sec, seed), pass, t => hz * (pitch != null ? pitch(t) : 1f), q, true);
        float w = 2f * Mathf.PI / sec;
        return Env(x, t => 1f - sway + sway * (0.5f + 0.22f * Mathf.Sin(w * 2f * t + seed) + 0.16f * Mathf.Sin(w * 3f * t + seed * 2f) + 0.12f * Mathf.Sin(w * 7f * t)));
    }

    static float[] Chirp(int seed) // 새 한 마리의 짧은 지저귐
    {
        var rng = new System.Random(seed);
        int notes = 2 + rng.Next(4);
        float hz = 2600f + 1900f * (float)rng.NextDouble(), gap = 0.09f + 0.07f * (float)rng.NextDouble();
        float[] x = Buf(notes * gap + 0.2f);
        for (int i = 0; i < notes; i++)
        {
            float f = hz * (0.9f + 0.25f * (float)rng.NextDouble()), bend = 0.78f + 0.5f * (float)rng.NextDouble(), len = gap * 0.8f;
            Mix(x, Tone(len, t => Glide(f, f * bend, t / len), t => Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / len))), i * gap, 0.6f + 0.4f * (float)rng.NextDouble());
        }
        return x;
    }

    static void BakeForest()
    {
        const float Sec = 28f;
        var m = new Loop(Sec);
        m.Put(Wind(Sec, Pass.Low, 420f, 0.6f, 0.6f, 601), 0f, 0.5f, -0.3f, 0f);
        m.Put(Wind(Sec, Pass.Low, 380f, 0.6f, 0.6f, 602), 0f, 0.5f, 0.3f, 0f);
        m.Put(Wind(Sec, Pass.Band, 4200f, 0.5f, 0.85f, 603), 0f, 0.13f, -0.6f, 0f); // 나뭇잎
        m.Put(Wind(Sec, Pass.Band, 3500f, 0.5f, 0.85f, 604), 0f, 0.13f, 0.6f, 0f);
        var rng = new System.Random(77);
        for (int i = 0; i < 13; i++) m.Put(Chirp(610 + i % 5), Sec * i / 13f + (float)rng.NextDouble() * 1.6f, 0.05f + 0.1f * (float)rng.NextDouble(), (float)rng.NextDouble() * 1.8f - 0.9f, 1.2f);
        m.Finish("Ambience/forest", 0.8f, 0.5f, 0.42f);
    }

    static void BakeNight()
    {
        const float Sec = 24f;
        var m = new Loop(Sec);
        m.Put(Wind(Sec, Pass.Low, 300f, 0.6f, 0.6f, 621), 0f, 0.45f, -0.3f, 0f);
        m.Put(Wind(Sec, Pass.Low, 330f, 0.6f, 0.6f, 622), 0f, 0.45f, 0.3f, 0f);
        foreach (var (hz, rate, pan, gain, every) in new[] { (4150f, 31f, -0.7f, 0.075f, 1.5f), (4620f, 27f, 0.65f, 0.06f, 2f), (3780f, 36f, 0.1f, 0.035f, 1.2f) }) // 풀벌레
            for (float at = 0.2f * Mathf.Abs(pan); at < Sec - 0.01f; at += every)
                m.Put(Tone(every * 0.55f, t => hz, t => Mathf.Pow(Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * rate * 0.5f * t)), 2f) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / (every * 0.55f)))), at, gain, pan, 0.4f);
        m.Finish("Ambience/night", 0.75f, 0.5f, 0.36f);
    }

    static void BakeGorge()
    {
        const float Sec = 28f;
        var m = new Loop(Sec);
        float w = 2f * Mathf.PI / Sec;
        m.Put(Wind(Sec, Pass.Low, 240f, 0.7f, 0.65f, 631), 0f, 0.7f, -0.2f, 0.1f);
        m.Put(Wind(Sec, Pass.Low, 260f, 0.7f, 0.65f, 632), 0f, 0.7f, 0.2f, 0.1f);
        m.Put(Wind(Sec, Pass.Band, 520f, 7f, 0.95f, 633, t => 1f + 0.3f * Mathf.Sin(w * 3f * t) + 0.12f * Mathf.Sin(w * 5f * t)), 0f, 0.3f, -0.6f, 0.3f); // 바위틈에서 우는 바람
        m.Put(Wind(Sec, Pass.Band, 390f, 8f, 0.95f, 634, t => 1f + 0.26f * Mathf.Sin(w * 2f * t + 2f) + 0.1f * Mathf.Sin(w * 7f * t)), 0f, 0.3f, 0.6f, 0.3f);
        m.Finish("Ambience/gorge", 0.82f, 0.5f, 0.45f);
    }

    static void BakeHollow()
    {
        const float Sec = 30f;
        var m = new Loop(Sec);
        float w = 2f * Mathf.PI / Sec;
        m.Put(Wind(Sec, Pass.Low, 170f, 0.8f, 0.5f, 641), 0f, 0.7f, -0.2f, 0.2f);
        m.Put(Wind(Sec, Pass.Low, 190f, 0.8f, 0.5f, 642), 0f, 0.7f, 0.2f, 0.2f);
        m.Put(Wind(Sec, Pass.Band, 300f, 9f, 0.95f, 643, t => 1f + 0.2f * Mathf.Sin(w * 2f * t)), 0f, 0.22f, 0.5f, 0.5f);
        m.Put(Creak(0.8f, 9f, 26f, 240f, 645), 7f, 0.07f, -0.7f, 1.5f); // 낡은 기둥
        m.Put(Creak(0.6f, 8f, 22f, 280f, 646), 21.5f, 0.06f, 0.6f, 1.5f);
        foreach (float at in new[] { 12.5f, 13.1f, 26f }) m.Put(Modal(2.2f, 1568f, Glass, 2.4f, 0.6f, 648), at, 0.05f, 0.75f, 1.6f); // 처마 끝 풍경
        m.Finish("Ambience/temple", 0.87f, 0.5f, 0.42f);
    }
}
