using UnityEngine;

// 흑뢰에게서 빼앗은 힘. 제단(BlackAltar)에서 싸우는 동안만 지님
//  1: 번개가 검붉게 물들고 Q로 벤 자리에 검은 낙뢰가 한 번 더 떨어짐 (명검 흑뢰와 같은 효과) · 2: 흑뢰의 기술 뇌광 연참을 X로 씀 (PlayerSteal)
//  내 기술 칸은 그대로 두고 따로 얹음
public static class BlackPower
{
    public static int Level { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => Level = 0;

    public static void Set(int level)
    {
        Level = level;
        Gear.Lend(level > 0);
    }
}
