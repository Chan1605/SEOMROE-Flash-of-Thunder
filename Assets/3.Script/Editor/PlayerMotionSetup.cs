using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Tools/Setup/Player Motion — 몸놀림 다듬기용 상태를 Player.controller에 더함. 다시 실행하면 여기서 만든 것만 새로 만듦
//  Move_Stop   : 달리다 · 질주하다 멈출 때 발로 버티며 섬 (StopFast 0 달리기, 1 질주)
//  Quick_Turn  : 질주 중 뒤로 꺾기 (TurnSide -1 왼쪽, 1 오른쪽). 몸이 도는 만큼은 PlayerLocomotion이 돌리므로 클립에서 회전을 뺀 사본을 씀
//  Roll_F/B/L/R: 이어서 두 번째로 피할 때의 구르기 (PlayerDodge)
//  SwordArm    : 상체만 움직이는 층. 걷거나 겨누는 동안 칼을 뽑고 넣음 (PlayerStance)
//  기본 층의 IK Pass: 발 디딤 · 시선 · 기울기 (PlayerBodyMotion)
public static class PlayerMotionSetup
{
    const string ControllerPath = "Assets/5.Animation/Player/Player.controller";
    const string TurnFolder = "Assets/5.Animation/Player/Turn", MaskPath = "Assets/5.Animation/Player/SwordArm.mask";
    const string Root = "Assets/ThirdParty/SwordAnimationPack/Animation/Humanoid/";
    const string Run = Root + "04_Run/01_Run_RM/", RunCombat = Root + "04_Run/02_Run_Combat_RM/", Fast = Run + "11_Run_Fast_RM/", FastCombat = RunCombat + "11_Run_Fast_Combat_RM/";
    const string Roll = Root + "07_Roll/01_Roll/Roll_", RollCombat = Root + "07_Roll/02_Roll_Combat/Roll_Combat_";
    const string ArmLayer = "SwordArm";
    static readonly string[] Rolls = { "F_0", "B_180", "L_90", "R_90" };
    static readonly string[] OwnStates = { "Move_Stop", "Quick_Turn", "Roll_F", "Roll_B", "Roll_L", "Roll_R" };

    [MenuItem("Tools/Setup/Player Motion (Stop + Turn + Roll + Draw)")]
    public static void Setup()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null || !controller.parameters.Any(p => p.name == "Stance")) { Debug.LogError("[PlayerMotion] Player.controller에 Stance가 없습니다."); return; }
        foreach (string p in new[] { "StopFast", "TurnSide" })
            if (!controller.parameters.Any(x => x.name == p)) controller.AddParameter(p, AnimatorControllerParameterType.Float);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        foreach (AnimatorState s in sm.states.Select(x => x.state).Where(x => OwnStates.Contains(x.name)).ToArray())
        {
            DestroyTrees(s.motion);
            sm.RemoveState(s);
        }
        AnimatorState loco = sm.states.Select(x => x.state).First(x => x.name == "Locomotion");

        BlendTree stop = Tree(controller, "Move_Stop", "Stance",
            (Tree(controller, "Stop_Relaxed", "StopFast", (Clip(Run + "01_Run_F_0_RM/Run_Stop_F_0_RM.anim"), 0f), (Clip(Fast + "Run_Fast_Stop_RM.anim"), 1f)), 0f),
            (Tree(controller, "Stop_Combat", "StopFast", (Clip(RunCombat + "01_Run_Combat_F_0_RM/Run_Combat_Stop_F_0_RM.anim"), 0f), (Clip(FastCombat + "Run_Fast_Combat_Stop_RM.anim"), 1f)), 1f));
        Exit(State(sm, "Move_Stop", stop, 1.1f, 0), loco, 0.8f, 0.2f);

        BlendTree turn = Tree(controller, "Quick_Turn", "Stance",
            (Tree(controller, "Turn_Relaxed", "TurnSide", (Unbaked(Fast + "Run_Fast_Turn_L_RM.anim"), -1f), (Unbaked(Fast + "Run_Fast_Turn_R_RM.anim"), 1f)), 0f),
            (Tree(controller, "Turn_Combat", "TurnSide", (Unbaked(FastCombat + "Run_Fast_Combat_Turn_L_RM.anim"), -1f), (Unbaked(FastCombat + "Run_Fast_Combat_Turn_R_RM.anim"), 1f)), 1f));
        Exit(State(sm, "Quick_Turn", turn, 1.15f, 1), loco, 0.8f, 0.1f);

        for (int i = 0; i < 4; i++)
        {
            string name = "Roll_" + "FBLR"[i];
            Exit(State(sm, name, Tree(controller, name, "Stance", (Clip(Roll + Rolls[i] + ".anim"), 0f), (Clip(RollCombat + Rolls[i] + ".anim"), 1f)), 1.6f, 2 + i), loco, 0.92f, 0.12f);
        }

        // 상체 층
        for (int i = controller.layers.Length - 1; i > 0; i--)
            if (controller.layers[i].name == ArmLayer) controller.RemoveLayer(i);
        controller.AddLayer(ArmLayer);
        AnimatorControllerLayer[] layers = controller.layers;
        layers[0].iKPass = true;
        AnimatorControllerLayer arm = layers.First(l => l.name == ArmLayer);
        arm.defaultWeight = 0f;
        arm.avatarMask = Mask();
        arm.blendingMode = AnimatorLayerBlendingMode.Override;
        controller.layers = layers;
        AnimatorStateMachine armSm = arm.stateMachine;
        armSm.defaultState = armSm.AddState("Empty");
        AnimatorState draw = armSm.AddState("Draw_Arm"), sheathe = armSm.AddState("Sheathe_Arm");
        draw.motion = Clip(Root + "01_Idle/Idle_To_Idle_Combat.anim");
        sheathe.motion = Clip(Root + "01_Idle/Idle_Combat_To_Idle.anim");
        draw.speed = PlayerStance.DrawArmSpeed;
        sheathe.speed = PlayerStance.SheatheArmSpeed;

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        PlayerClipFixer.Fix(ControllerPath);
        Debug.Log("[PlayerMotion] 멈춤 · 뒤로 꺾기 · 구르기 · 상체 발도/납도 상태를 만들었습니다.");
    }

    static void DestroyTrees(Motion m)
    {
        if (!(m is BlendTree t)) return;
        foreach (ChildMotion c in t.children) DestroyTrees(c.motion);
        Object.DestroyImmediate(t, true);
    }

    static AnimationClip Clip(string path)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) Debug.LogError($"[PlayerMotion] {path}를 찾지 못했습니다.");
        return clip;
    }

    // 몸이 도는 각도를 루트로 빼낸 사본 → 루트 모션을 쓰지 않으므로 자세만 남음
    static AnimationClip Unbaked(string path)
    {
        if (!AssetDatabase.IsValidFolder(TurnFolder)) AssetDatabase.CreateFolder("Assets/5.Animation/Player", "Turn");
        string to = TurnFolder + "/" + System.IO.Path.GetFileName(path);
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(to);
        if (clip == null)
        {
            AssetDatabase.CopyAsset(path, to);
            clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(to);
        }
        AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(clip);
        s.loopBlendOrientation = false;
        s.keepOriginalOrientation = false;
        s.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, s);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    static BlendTree Tree(AnimatorController c, string name, string parameter, params (Motion motion, float at)[] children)
    {
        var tree = new BlendTree { name = name, blendType = BlendTreeType.Simple1D, blendParameter = parameter, useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(tree, c);
        foreach ((Motion motion, float at) in children) tree.AddChild(motion, at);
        return tree;
    }

    static AnimatorState State(AnimatorStateMachine sm, string name, Motion motion, float speed, int row)
    {
        AnimatorState s = sm.AddState(name, new Vector3(900f, row * 60f, 0f));
        s.motion = motion;
        s.speed = speed;
        return s;
    }

    // 코드가 먼저 넘기지 않으면 끝에서 로코모션으로
    static void Exit(AnimatorState from, AnimatorState to, float exitTime, float duration)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = true;
        t.exitTime = exitTime;
        t.hasFixedDuration = true;
        t.duration = duration;
    }

    static AvatarMask Mask()
    {
        AssetDatabase.DeleteAsset(MaskPath);
        var mask = new AvatarMask();
        for (AvatarMaskBodyPart p = 0; p < AvatarMaskBodyPart.LastBodyPart; p++)
            mask.SetHumanoidBodyPartActive(p, p == AvatarMaskBodyPart.LeftArm || p == AvatarMaskBodyPart.RightArm || p == AvatarMaskBodyPart.LeftFingers || p == AvatarMaskBodyPart.RightFingers);
        string[] bones = { "root", "pelvis", "spine_01", "spine_02", "spine_03", "clavicle_r", "upperarm_r", "lowerarm_r", "hand_r", "weapon_r" }; // 손에 든 칼도 함께 움직이게
        mask.transformCount = bones.Length + 1;
        mask.SetTransformPath(0, "");
        mask.SetTransformActive(0, false);
        string path = "";
        for (int i = 0; i < bones.Length; i++)
        {
            path = path.Length == 0 ? bones[i] : path + "/" + bones[i];
            mask.SetTransformPath(i + 1, path);
            mask.SetTransformActive(i + 1, i == bones.Length - 1);
        }
        AssetDatabase.CreateAsset(mask, MaskPath);
        return mask;
    }
}
