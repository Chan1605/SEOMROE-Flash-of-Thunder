using UnityEngine;

// 장비를 지닌 강적 (StealArena): 쓰러뜨리면 떨어뜨릴 장비를 미리 입고 나옴
public partial class EnemySwordsman
{
    static readonly Color WornTint = new Color(1.6f, 1.6f, 1.65f); // 몸 색으로 어둡게 덮지 않고 장비 색이 보이게

    // 생성 직후(Start 전)에 호출
    public bool WearsGear { get; private set; } // 체력이 많은 강적. 빼앗은 기술이 이 체력에 맞춰 세지지 않게 (PlayerSteal.Power)

    public void Wear(Gear.Def[] gear)
    {
        WearsGear = true;
        bodyTint = WornTint;
        var look = new GearLook(animator);
        foreach (Gear.Def def in gear) look.Dress(def);
    }
}
