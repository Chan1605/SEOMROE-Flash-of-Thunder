using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// 소리 대장간: 외부 음원 없이 계산으로 효과음 · 환경음 · 음악을 만들어 Resources/Audio에 wav로 저장
//  이 파일 = 재료(잡음 · 거르개 · 울림 · 현 · 북 · 종) / .Effects = 효과음 / .Music = 음악과 환경음
//  메뉴 Tools/Setup/Sound Forge. 같은 이름의 파일을 덮어씀 → 마음에 드는 음원으로 직접 바꿨다면 그 묶음은 다시 만들지 않기
//  이름 끝에 _01, _02 …가 붙은 것은 Sfx가 번갈아 재생
public static partial class SoundForge
{
    const string Root = "Assets/Resources/Audio/";
    static int Rate = 44100; // 음악 · 환경음은 용량을 줄이려고 32000

    [MenuItem("Tools/Setup/Sound Forge/All")]
    public static void BakeAll()
    {
        BakeEffects();
        BakeAmbience();
        BakeMusic();
    }

    // ===== 기본 =====
    static float[] Buf(float sec) => new float[Mathf.Max(1, (int)(sec * Rate))];
    static float Lerp(float a, float b, float t) => a + (b - a) * Mathf.Clamp01(t);
    static float Exp(float x) => Mathf.Exp(x);
    static float Glide(float a, float b, float t) => a * Mathf.Pow(b / a, Mathf.Clamp01(t)); // 음높이는 비율로 옮겨 감

    static float[] Noise(float sec, int seed)
    {
        var rng = new System.Random(seed);
        float[] x = Buf(sec);
        for (int i = 0; i < x.Length; i++) x[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
        return x;
    }

    static float[] Env(float[] x, Func<float, float> amp)
    {
        for (int i = 0; i < x.Length; i++) x[i] *= amp(i / (float)Rate);
        return x;
    }

    // 끝이 툭 끊기지 않게
    static float[] Fade(float[] x, float start = 0.002f, float end = 0.03f)
    {
        int a = Mathf.Min(x.Length / 2, (int)(start * Rate)), b = Mathf.Min(x.Length / 2, (int)(end * Rate));
        for (int i = 0; i < a; i++) x[i] *= i / (float)a;
        for (int i = 0; i < b; i++) x[x.Length - 1 - i] *= i / (float)b;
        return x;
    }

    static float[] Norm(float[] x, float peak = 1f)
    {
        float m = 0f;
        foreach (float v in x) m = Mathf.Max(m, Mathf.Abs(v));
        if (m > 0f) for (int i = 0; i < x.Length; i++) x[i] *= peak / m;
        return x;
    }

    static float[] Drive(float[] x, float amount)
    {
        for (int i = 0; i < x.Length; i++) x[i] = (float)Math.Tanh(x[i] * amount);
        return x;
    }

    static float[] Reverse(float[] x)
    {
        Array.Reverse(x);
        return x;
    }

    // 겹치기: 재료를 최대 1로 맞춘 뒤 gain만큼 → 겹마다 크기를 짐작할 수 있게
    static float[] Mix(float[] to, float[] add, float at, float gain)
    {
        Norm(add);
        int from = (int)(at * Rate);
        for (int i = 0; i < add.Length && from + i < to.Length; i++) to[from + i] += add[i] * gain;
        return to;
    }

    // ===== 거르개 (상태 변수 필터, 차단 주파수를 시간에 따라 움직일 수 있음) =====
    enum Pass { Low, Band, High }

    static float[] Filter(float[] x, Pass pass, Func<float, float> cutoff, float q = 0.7f, bool loop = false)
    {
        float s1 = 0f, s2 = 0f, g = 0f, k = 1f / q, a1 = 0f, a2 = 0f, a3 = 0f;
        for (int turn = loop ? 0 : 1; turn < 2; turn++) // 이어지는 소리는 한 바퀴 돌려 두고 기록 → 이음매가 없음
            for (int i = 0; i < x.Length; i++)
            {
                if ((i & 15) == 0)
                {
                    g = Mathf.Tan(Mathf.PI * Mathf.Clamp(cutoff(i / (float)Rate), 15f, Rate * 0.45f) / Rate);
                    a1 = 1f / (1f + g * (g + k));
                    a2 = g * a1;
                    a3 = g * a2;
                }
                float v3 = x[i] - s2, v1 = a1 * s1 + a2 * v3, v2 = s2 + a2 * s1 + a3 * v3;
                s1 = 2f * v1 - s1;
                s2 = 2f * v2 - s2;
                if (turn == 1) x[i] = pass == Pass.Low ? v2 : pass == Pass.Band ? v1 * k : x[i] - k * v1 - v2;
            }
        return x;
    }

    static float[] Low(float[] x, float hz) => Filter(x, Pass.Low, t => hz);
    static float[] High(float[] x, float hz) => Filter(x, Pass.High, t => hz);

    // ===== 재료 =====
    static float[] Tone(float sec, Func<float, float> hz, Func<float, float> amp)
    {
        float[] x = Buf(sec);
        double phase = 0.0;
        for (int i = 0; i < x.Length; i++)
        {
            float t = i / (float)Rate;
            phase += hz(t) / Rate;
            x[i] = (float)Math.Sin(phase * 2.0 * Math.PI) * amp(t);
        }
        return x;
    }

    // 바람을 가르는 소리: peak초에 가장 크고 lo → hi → end로 음색이 움직임
    static float[] Swish(float sec, float peak, float lo, float hi, float end, float q, int seed, float fall = 11f)
    {
        float[] x = Filter(Noise(sec, seed), Pass.Band, t => t < peak ? Glide(lo, hi, t / peak) : Glide(hi, end, (t - peak) / (sec - peak)), q);
        return Fade(Env(x, t => t < peak ? Mathf.Pow(t / peak, 2.2f) : Exp(-(t - peak) * fall)));
    }

    // 쇠 · 나무 · 돌: 배음이 어긋난 울림들의 합
    static float[] Modal(float sec, float baseHz, float[] ratio, float decay, float spread, int seed)
    {
        var rng = new System.Random(seed);
        float[] x = Buf(sec);
        for (int k = 0; k < ratio.Length; k++)
        {
            float hz = baseHz * ratio[k] * (1f + ((float)rng.NextDouble() - 0.5f) * 0.012f), gain = 1f / (1f + k * 0.55f), d = decay * (1f + k * spread);
            if (hz > Rate * 0.45f) continue;
            double w = 2.0 * Math.PI * hz / Rate;
            for (int i = 0; i < x.Length; i++) x[i] += (float)Math.Sin(w * i) * gain * Exp(-d * i / Rate);
        }
        return Fade(x, 0.0005f);
    }

    static readonly float[] Steel = { 1f, 1.59f, 2.29f, 3.02f, 3.81f, 4.9f }, Wood = { 1f, 2.42f, 3.9f, 5.1f }, BellSet = { 0.5f, 1f, 1.19f, 1.56f, 2f, 2.66f, 3.01f, 4.1f }, Glass = { 1f, 2.76f, 5.4f, 8.9f };

    static float[] Click(float sec, float hz, float decay, int seed) => Env(Low(Noise(sec, seed), hz), t => Exp(-decay * t));

    // 북: 내려가는 몸통 울림 + 가죽 두 울림 + 채가 닿는 소리
    static float[] Drum(float hz, float sec, float decay, float slap, int seed)
    {
        float[] x = Tone(sec, t => hz * (1f + 0.9f * Exp(-t * 34f)), t => Exp(-decay * t));
        Add(x, Tone(sec, t => hz * 1.59f * (1f + 0.5f * Exp(-t * 40f)), t => 0.36f * Exp(-decay * 1.9f * t)));
        Add(x, Tone(sec, t => hz * 2.3f, t => 0.2f * Exp(-decay * 3f * t)));
        Add(x, Env(Filter(Noise(sec, seed), Pass.Low, t => 2600f), t => slap * Exp(-70f * t)));
        return Fade(Drive(x, 1.4f), 0.0008f, 0.05f);
    }

    static void Add(float[] to, float[] add, float gain = 1f)
    {
        for (int i = 0; i < to.Length && i < add.Length; i++) to[i] += add[i] * gain;
    }

    // 뜯는 현(고토 · 샤미센): Karplus-Strong. bright 0~1, ring = 소리가 사라지는 시간
    static float[] Pluck(float hz, float sec, float bright, float ring, int seed)
    {
        float soft = Lerp(0.5f, 0.12f, bright), period = Rate / hz - soft;
        int n = Mathf.Max(2, (int)(period - 0.1f));
        float frac = period - n, c = (1f - frac) / (1f + frac), keep = Mathf.Pow(10f, -3f / (hz * ring));
        float[] line = new float[n], x = Buf(sec);
        var rng = new System.Random(seed);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            lp += ((float)(rng.NextDouble() * 2.0 - 1.0) - lp) * Lerp(0.25f, 0.85f, bright);
            line[i] = lp;
        }
        int pick = Mathf.Max(1, n / 7); // 줄받침 가까이를 뜯음
        float[] shaped = new float[n];
        float mean = 0f;
        for (int i = 0; i < n; i++) mean += shaped[i] = line[i] - line[(i + n - pick) % n];
        for (int i = 0; i < n; i++) line[i] = shaped[i] - mean / n;
        float before = 0f, apIn = 0f, apOut = 0f;
        for (int i = 0, p = 0; i < x.Length; i++, p = (p + 1) % n)
        {
            float v = line[p];
            x[i] = v;
            float damp = keep * ((1f - soft) * v + soft * before);
            before = v;
            apOut = c * damp + apIn - c * apOut;
            apIn = damp;
            line[p] = apOut;
        }
        return Fade(x, 0.0005f, 0.06f);
    }

    // 전기가 튀는 소리: 드문드문 짧은 파열 + 갈라진 울림
    static float[] Crackle(float sec, float perSecond, int seed, float hz = 2600f)
    {
        var rng = new System.Random(seed);
        float[] x = Buf(sec);
        int count = (int)(perSecond * sec);
        for (int k = 0; k < count; k++)
        {
            int at = (int)(rng.NextDouble() * x.Length), len = (int)(Rate * (0.002 + 0.012 * rng.NextDouble()));
            float g = 0.25f + 0.75f * (float)rng.NextDouble(), f = hz * (0.5f + 1.6f * (float)rng.NextDouble());
            for (int i = 0; i < len && at + i < x.Length; i++)
            {
                float e = 1f - i / (float)len;
                x[at + i] += g * e * e * ((float)(rng.NextDouble() * 2.0 - 1.0) * 0.7f + Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * i / Rate)) * 0.3f);
            }
        }
        return x;
    }

    // ===== 울림 (빗살 8 · 전역 통과 4) =====
    static readonly int[] Combs = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 }, Passes = { 556, 441, 341, 225 };

    static float[] Reverb(float[] x, float room, float damp, int spread, bool loop)
    {
        var y = new float[x.Length];
        float scale = Rate / 44100f;
        var comb = new float[Combs.Length][];
        var pass = new float[Passes.Length][];
        for (int i = 0; i < comb.Length; i++) comb[i] = new float[(int)((Combs[i] + spread) * scale)];
        for (int i = 0; i < pass.Length; i++) pass[i] = new float[(int)((Passes[i] + spread) * scale)];
        var ci = new int[comb.Length];
        var pi = new int[pass.Length];
        var store = new float[comb.Length];
        for (int turn = loop ? 0 : 1; turn < 2; turn++)
            for (int i = 0; i < x.Length; i++)
            {
                float wet = 0f, dry = x[i] * 0.03f;
                for (int k = 0; k < comb.Length; k++)
                {
                    float v = comb[k][ci[k]];
                    store[k] = v * (1f - damp) + store[k] * damp;
                    comb[k][ci[k]] = dry + store[k] * room;
                    ci[k] = (ci[k] + 1) % comb[k].Length;
                    wet += v;
                }
                for (int k = 0; k < pass.Length; k++)
                {
                    float v = pass[k][pi[k]];
                    pass[k][pi[k]] = wet + v * 0.5f;
                    pi[k] = (pi[k] + 1) % pass[k].Length;
                    wet = v - wet;
                }
                if (turn == 1) y[i] = wet;
            }
        return y;
    }

    // 효과음용: 꼬리를 붙이고 울림을 섞음
    static float[] Room(float[] x, float amount, float room = 0.72f, float tail = 0.6f, float damp = 0.35f)
    {
        var y = new float[x.Length + (int)(tail * Rate)];
        Array.Copy(x, y, x.Length);
        float[] wet = Reverb(y, room, damp, 0, false);
        for (int i = 0; i < y.Length; i++) y[i] += wet[i] * amount * 3f;
        return Fade(y, 0f, tail * 0.5f);
    }

    // ===== 저장 =====
    static void Save(string name, float[] x, float peak = 0.86f)
    {
        High(x, 28f); // 들리지 않는 아주 낮은 소리와 치우침을 걷어냄
        Norm(Fade(x, 0.0008f, 0.02f), peak);
        Write(name, x, null, false);
    }

    static void Write(string name, float[] l, float[] r, bool stream)
    {
        string path = Root + name + ".wav";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        int ch = r == null ? 1 : 2, bytes = l.Length * ch * 2;
        using (var w = new BinaryWriter(File.Create(path)))
        {
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + bytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16);
            w.Write((short)1);
            w.Write((short)ch);
            w.Write(Rate);
            w.Write(Rate * ch * 2);
            w.Write((short)(ch * 2));
            w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data"));
            w.Write(bytes);
            for (int i = 0; i < l.Length; i++)
            {
                w.Write((short)(Mathf.Clamp(l[i], -1f, 1f) * 32767f));
                if (r != null) w.Write((short)(Mathf.Clamp(r[i], -1f, 1f) * 32767f));
            }
        }
        AssetDatabase.ImportAsset(path);
        var importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null) return;
        AudioImporterSampleSettings s = importer.defaultSampleSettings;
        AudioClipLoadType load = stream ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        if (s.loadType == load && s.preloadAudioData && Mathf.Approximately(s.quality, 0.75f)) return;
        s.loadType = load;
        s.compressionFormat = AudioCompressionFormat.Vorbis;
        s.quality = 0.75f;
        s.preloadAudioData = true;
        importer.defaultSampleSettings = s;
        importer.loadInBackground = stream;
        importer.SaveAndReimport();
    }
}
