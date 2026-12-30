using UnityEngine;

// 어둠 속에서 빛나는 두 눈. 공격이 다가올수록 커지고 하얗게 달아오르며, 몸 둘레도 붉게 비춤. 뒤통수에서는 안 보임
public class DarkEyes : MonoBehaviour
{
    static readonly Color Calm = new Color(3f, 0.3f, 0.14f), Hot = new Color(6f, 2.2f, 0.7f);

    EnemySwordsman enemy;
    Transform head;
    Quaternion toFace;
    readonly GlowDot[] dots = new GlowDot[2];
    Light aura;
    float shown;

    public static DarkEyes Create(EnemySwordsman enemy, Animator animator)
    {
        Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
        if (head == null) return null;
        var eyes = new GameObject("DarkEyes").AddComponent<DarkEyes>();
        eyes.transform.SetParent(enemy.transform, false);
        eyes.enemy = enemy;
        eyes.head = head;
        eyes.toFace = Quaternion.Inverse(head.rotation) * enemy.transform.rotation;
        for (int i = 0; i < 2; i++) eyes.dots[i] = GlowDot.Create(eyes.transform, Vector3.zero, 0.1f, Color.clear);
        eyes.aura = new GameObject("Aura").AddComponent<Light>();
        eyes.aura.transform.SetParent(eyes.transform, false);
        eyes.aura.transform.localPosition = new Vector3(0f, 1.2f, 0.9f);
        eyes.aura.type = LightType.Point;
        eyes.aura.shadows = LightShadows.None;
        eyes.aura.color = new Color(1f, 0.26f, 0.12f);
        eyes.aura.range = 3.6f;
        eyes.aura.enabled = false;
        return eyes;
    }

    void LateUpdate()
    {
        bool visible = Darkness.Active && enemy.ShowsEyes;
        shown = Mathf.MoveTowards(shown, visible ? 1f : 0f, Time.deltaTime * (visible ? 3f : 8f));
        float threat = visible ? enemy.Threat01 : 0f;
        Quaternion face = head.rotation * toFace;
        Vector3 forward = face * Vector3.forward, right = face * Vector3.right, up = face * Vector3.up;
        Camera cam = Camera.main;
        float facing = cam != null ? Mathf.Clamp01(Vector3.Dot(forward, (cam.transform.position - head.position).normalized) * 3f + 0.4f) : 0f;
        float s = enemy.transform.lossyScale.x;
        float away = cam != null ? Vector3.Distance(cam.transform.position, head.position) : 0f;
        float grow = Mathf.Max(1f, away / 5.5f); // 멀어도 점으로 보이게
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1f : 1f;
            dots[i].transform.position = head.position + (forward * (0.12f + 0.03f * grow) + up * 0.075f + right * side * 0.034f * Mathf.Min(grow, 1.8f)) * s;
            Color c = Color.Lerp(Calm, Hot, threat * threat);
            c.a = shown * facing;
            dots[i].color = c;
            dots[i].size = new Vector2(0.105f + 0.11f * threat, 0.065f + 0.07f * threat) * (s * grow);
        }
        aura.enabled = threat > 0.02f;
        aura.intensity = 6f * threat * threat * shown;
    }
}
