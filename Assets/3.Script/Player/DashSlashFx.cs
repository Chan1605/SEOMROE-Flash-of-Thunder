using System.Collections.Generic;
using UnityEngine;

// 섬뢰일도 돌진 연출 (SkillPackFx가 실행 중 자동으로 붙임). [변경] 선(LineRenderer) → 공용 이펙트 StealFx로 다시 그림
//  A. 칼자국: 적 옆을 지나는 순간(TargetPassed) 몸을 가로지르는 대각선이 그어져 공중에 남음
//     → 한꺼번에 베이는 순간(TargetCut) 하나씩 차례로 터짐 (못 베면 SlashTimeout 뒤 조용히 사라짐)
//  B. 경로: 몸 높이에 길게 남는 푸른 결이 출발한 쪽부터 타 없어짐 + 잔 번개
// 시간은 전부 실제 시간 (지나가는 순간 정지 · 화면 베기 중에도 그대로 보임)
public class DashSlashFx : MonoBehaviour
{
    const float SlashLength = 3.4f, SlashHeight = 1.1f, SlashTimeout = 2.5f, BurstStagger = 0.05f;
    const float SlashTilt = 35f; // 수평에서 기운 각도 (번갈아 ±)
    const float PathHeight = 1f, PathDraw = 0.05f, PathFade = 0.5f;

    PlayerSkill skill;
    readonly List<StealFx.Slash> live = new List<StealFx.Slash>();
    Vector3 dashDir = Vector3.forward;
    float tiltSign = 1f;
    int burstFrame = -1;

    void Awake()
    {
        skill = GetComponent<PlayerSkill>();
        if (skill != null && skill.DashTrail != null) skill.DashTrail.enabled = false; // 납작한 예전 궤적은 끔
    }

    void OnEnable()
    {
        if (skill == null) return;
        skill.Dashed += OnDashed;
        skill.TargetPassed += OnPassed;
        skill.TargetCut += OnCut;
    }

    void OnDisable()
    {
        if (skill == null) return;
        skill.Dashed -= OnDashed;
        skill.TargetPassed -= OnPassed;
        skill.TargetCut -= OnCut;
    }

    void OnDashed(Vector3 start, Vector3 end)
    {
        Vector3 dir = end - start;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f) dashDir = dir.normalized;
        Vector3 up = Vector3.up * PathHeight;
        StealFx.Path(start + up, end + up, PathDraw, PathFade, StealFx.Blue, true);
        ThunderBolt3D.Strike(start + up, end + up, 0.45f, 2);
    }

    void OnPassed(Vector3 target, bool last)
    {
        tiltSign = -tiltSign;
        // 핵심: 돌진 방향을 축으로 기울인 직선 → 적 몸을 비스듬히 가로지름 (번갈아 기울여 X자처럼 겹침)
        Vector3 axis = Quaternion.AngleAxis(SlashTilt * tiltSign, dashDir) * Vector3.Cross(Vector3.up, dashDir);
        axis = Vector3.Lerp(axis, dashDir, 0.35f).normalized;
        live.RemoveAll(s => s.fx == null);
        live.Add(StealFx.Mark(target + Vector3.up * SlashHeight, axis, SlashLength, SlashTimeout, StealFx.Blue));
    }

    // 한꺼번에 베이는 순간: 먼저 그은 칼자국부터 하나씩 터짐 (같은 프레임 여러 TargetCut은 한 번만)
    void OnCut(Vector3 position)
    {
        if (Time.frameCount == burstFrame) return;
        burstFrame = Time.frameCount;
        for (int i = 0; i < live.Count; i++) live[i].Pop(i * BurstStagger);
        live.Clear();
    }
}
