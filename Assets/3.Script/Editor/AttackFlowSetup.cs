using UnityEditor;
using UnityEngine;

// Tools/Setup/Attack Flow — 플레이어 공격의 흐름(AttackData의 Flow · 내딛기)을 채움
//  팩의 콤보 클립은 다음 타의 첫 자세와 꼭 맞는 지점이 따로 있음 (아래 표: 플레이 중 자세를 재서 가장 가까운 곳)
//  예전엔 모두 0.5에서 이어져 그 사이 굳어 서 있거나, 착지했다가 다시 공중으로 튀었음
//  내딛는 거리와 박자는 클립의 루트 이동(RootT.z)에서 가져옴
public static class AttackFlowSetup
{
    const string Folder = "Assets/11.Data/Attack/";
    // 빠르기 묶음. budget: 한 타에서 다음 타까지 (클립의 0.5 기준), strike: 베기, settle: 거두기
    struct Feel { public float budget, strike, minStrike, minSettle, maxSettle, endSettle, hold, recover, bite; }
    static readonly Feel Light = new Feel { budget = 0.85f, strike = 0.92f, minStrike = 0.75f, minSettle = 0.45f, maxSettle = 1.1f, endSettle = 1.15f, hold = 1.3f, recover = 1.1f };
    static readonly Feel Heavy = new Feel { budget = 1.12f, strike = 0.72f, minStrike = 0.6f, minSettle = 0.35f, maxSettle = 1f, endSettle = 0.8f, hold = 1.1f, recover = 1f, bite = 0.085f };

    // □로 나가는 공격 중 마무리 타가 아닌 것은 가볍게, △와 마무리 타는 묵직하게
    static readonly string[] LightOnes = { "Combo_01_1", "Combo_01_2", "Combo_01_3", "Run_Attack" };
    // 흐름은 그대로 두고 타격의 무게만 넣는 공격
    static readonly string[] BiteOnly = { "Charge_Release", "Kanpa_Smash" };

    struct Flow
    {
        public string name;
        public float light, heavy, lightBlend, heavyBlend, moveCancel, recovery;
    }

    static readonly Flow[] Flows =
    {
        new Flow { name = "Combo_01_1", light = 0.30f, heavy = 0.34f, heavyBlend = 0.09f, moveCancel = 0.42f, recovery = 0.82f },
        new Flow { name = "Combo_01_2", light = 0.44f, heavy = 0.32f, heavyBlend = 0.07f, moveCancel = 0.46f, recovery = 0.82f },
        new Flow { name = "Combo_01_3", light = 0.24f, heavy = 0.50f, heavyBlend = 0.07f, moveCancel = 0.5f, recovery = 0.84f }, // 뛰어오른 채로 다음 회전 베기
        new Flow { name = "Combo_01_4", moveCancel = 0.44f, recovery = 0.82f },
        new Flow { name = "Combo_02_3", heavy = 0.37f, moveCancel = 0.42f, recovery = 0.84f },
        new Flow { name = "Combo_02_4", moveCancel = 0.42f, recovery = 0.82f },
        new Flow { name = "Combo_03_2", heavy = 0.28f, moveCancel = 0.42f, recovery = 0.78f },
        new Flow { name = "Combo_03_3", moveCancel = 0.5f, recovery = 0.84f },
        new Flow { name = "Combo_04_1", heavy = 0.26f, moveCancel = 0.42f, recovery = 0.78f },
        new Flow { name = "Combo_04_2", heavy = 0.30f, moveCancel = 0.42f, recovery = 0.88f },
        new Flow { name = "Combo_04_3", moveCancel = 0.42f, recovery = 0.82f },
        new Flow { name = "Wave_05_4", moveCancel = 0.42f, recovery = 0.8f },
        new Flow { name = "Run_Attack", light = 0.36f, heavy = 0.36f, lightBlend = 0.08f, heavyBlend = 0.08f, moveCancel = 0.42f, recovery = 0.82f },
    };

    [MenuItem("Tools/Setup/Attack Flow")]
    public static void Run()
    {
        foreach (Flow f in Flows)
        {
            var data = AssetDatabase.LoadAssetAtPath<AttackData>(Folder + f.name + ".asset");
            if (data == null || data.Clip == null) { Debug.LogWarning($"[AttackFlow] {f.name}가 없습니다."); continue; }
            float length = data.Duration, chain = f.light > 0f ? f.light : f.heavy;
            Feel feel = System.Array.IndexOf(LightOnes, f.name) >= 0 ? Light : Heavy;
            float strike = feel.strike, settle = feel.endSettle; // 마무리 타: 천천히 거두며 여운을 남김
            if (chain > data.HitEnd)
            {
                // 다음 타까지의 시간을 정해 두고, 베기는 또렷하게 · 거두기는 천천히 잦아들게 나눔
                float budget = data.ComboTransition * length * feel.budget, cut = data.HitEnd * length, rest = (chain - data.HitEnd) * length;
                settle = rest / Mathf.Max(0.001f, budget - cut / strike);
                if (settle < feel.minSettle)
                {
                    settle = feel.minSettle;
                    strike = Mathf.Clamp(cut / Mathf.Max(0.001f, budget - rest / settle), feel.minStrike, feel.strike);
                }
                settle = Mathf.Min(settle, feel.maxSettle);
            }

            var so = new SerializedObject(data);
            so.FindProperty("lightChain").floatValue = f.light;
            so.FindProperty("heavyChain").floatValue = f.heavy;
            so.FindProperty("lightBlend").floatValue = f.lightBlend;
            so.FindProperty("heavyBlend").floatValue = f.heavyBlend;
            so.FindProperty("strikePace").floatValue = strike;
            so.FindProperty("settlePace").floatValue = settle;
            so.FindProperty("holdPace").floatValue = f.name == "Combo_01_3" ? 1f : feel.hold; // 뛰어오르는 중엔 그대로
            so.FindProperty("recoverPace").floatValue = feel.recover;
            so.FindProperty("bite").floatValue = feel.bite;
            so.FindProperty("moveCancelStart").floatValue = f.moveCancel;
            so.FindProperty("recoveryEnd").floatValue = f.recovery;
            Step(data, so);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
        }
        foreach (string name in BiteOnly)
        {
            var data = AssetDatabase.LoadAssetAtPath<AttackData>(Folder + name + ".asset");
            if (data == null) continue;
            var so = new SerializedObject(data);
            so.FindProperty("bite").floatValue = Heavy.bite;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[AttackFlow] 공격 흐름을 채웠습니다.");
    }

    // 앞으로 나아가는 클립만: 거리는 클립의 65% (0.6~1.3 m), 박자는 클립 그대로
    static void Step(AttackData data, SerializedObject so)
    {
        AnimationCurve root = null;
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(data.Clip))
            if (b.path == "" && b.propertyName == "RootT.z") root = AnimationUtility.GetEditorCurve(data.Clip, b);
        if (root == null) return;
        const int samples = 24;
        float length = data.Duration, from = root.Evaluate(0f), far = 0f;
        for (int i = 0; i <= samples; i++) if (i / (float)samples <= 0.6f) far = Mathf.Max(far, root.Evaluate(length * i / samples) - from);
        if (far < 0.4f || root.Evaluate(length * 0.5f) < from) return; // 제자리 · 물러나는 베기는 그대로
        var curve = new AnimationCurve();
        float reached = 0f;
        for (int i = 0; i <= samples; i++)
        {
            float t = i / (float)samples;
            reached = Mathf.Max(reached, Mathf.Clamp01((root.Evaluate(length * t) - from) / far)); // 되돌아오는 부분은 버림
            curve.AddKey(new Keyframe(t, reached));
            if (reached >= 1f) break;
        }
        for (int i = 0; i < curve.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
        }
        so.FindProperty("stepCurve").animationCurveValue = curve;
        if (data.name != "Run_Attack") so.FindProperty("stepDistance").floatValue = Mathf.Clamp(far * 0.65f, 0.6f, 1.3f);
    }
}
