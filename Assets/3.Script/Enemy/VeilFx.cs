using UnityEngine;

// 번개 옷: 몸을 감싸는 옅은 푸른 막 + 주술사의 지팡이까지 이어진 번개 줄. 옷이 벗겨지면 스스로 사라짐
public class VeilFx : MonoBehaviour
{
    const float Wide = 0.62f, Tall = 1.98f, Reshape = 0.09f;

    readonly Vector4[] ripples = new Vector4[4];
    EnemySwordsman from, wearer;
    StealFx fx;
    StealFx.Sheet shell;
    readonly StealFx.Sheet[] line = new StealFx.Sheet[1];
    float shapeAt, sparkAt, shown;

    public static void Create(EnemySwordsman from, EnemySwordsman wearer)
    {
        StealFx fx = StealFx.Create("Veil", wearer.transform.position, Quaternion.identity, 0f, null, StealFx.Blue);
        var v = fx.gameObject.AddComponent<VeilFx>();
        v.fx = fx;
        v.from = from;
        v.wearer = wearer;
        for (int i = 0; i < 4; i++) v.ripples[i] = new Vector4(0f, 1f, 0f, -1f);
        v.shell = fx.Add(StealFx.domeMesh, StealFx.domeMat, new Vector3(Wide, Tall, Wide));
        v.shell.ripples = v.ripples;
        v.shell.head = 2f;
        StealFx.Sheet s = StealFx.BoltLine(fx.transform, true);
        ((LineRenderer)s.renderer).widthMultiplier = 0.1f;
        s.palette = StealFx.Blue;
        v.line[0] = s;
    }

    void LateUpdate()
    {
        if (wearer == null || from == null || !wearer.IsVeiled)
        {
            line[0].renderer.enabled = false;
            fx.Finish();
            Destroy(this);
            return;
        }
        float s = wearer.transform.lossyScale.y;
        shown = Mathf.MoveTowards(shown, 1f, Time.deltaTime * 4f);
        transform.position = wearer.transform.position;
        float flash = wearer.VeilFlash;
        shell.transform.localScale = new Vector3(Wide, Tall, Wide) * s * (1f + 0.08f * flash);
        shell.charge = 0.15f + 0.6f * flash;
        shell.alpha = shown * (0.17f + 0.6f * flash); // 몸짓이 비쳐 보여야 공격을 읽을 수 있음
        shell.dissolve = 0.3f - 0.2f * flash;

        line[0].alpha = shown * (0.55f + 0.3f * Mathf.Sin(Time.time * 13f));
        line[0].clock = fx.Age;
        line[0].Apply();
        if (Time.time >= shapeAt)
        {
            shapeAt = Time.time + Reshape;
            StealFx.BoltShape(line, 1, from.StaffTip, wearer.transform.position + Vector3.up * 1.25f * s);
        }
        if (Time.time < sparkAt) return;
        sparkAt = Time.time + 0.07f;
        Vector3 d = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
        fx.Ember(transform.position + d * 0.5f * s + Vector3.up * Random.Range(0.3f, 1.8f) * s, Vector3.up * Random.Range(0.5f, 2f) + d, 0.05f, 0.4f);
    }
}
