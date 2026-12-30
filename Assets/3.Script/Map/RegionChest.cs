using System.Collections;
using UnityEngine;

// 지역의 보물 상자. 여는 입력과 보상은 RegionDirector, 여기는 뚜껑과 빛만
public class RegionChest : MonoBehaviour
{
    [SerializeField] int index;      // ForestMap.Chests 번호
    [SerializeField] Transform lid;  // 경첩(뒤쪽 위 모서리)을 축으로 도는 뚜껑
    [SerializeField] Light glow;

    public int Index => index;
    public bool Opened { get; private set; }
    public Vector3 Mouth => transform.position + Vector3.up * 0.9f;

    float baseGlow;

    void Awake()
    {
        if (glow != null) baseGlow = glow.intensity;
    }

    void Update()
    {
        if (glow != null && !Opened) glow.intensity = baseGlow * (0.8f + 0.2f * Mathf.Sin(Time.time * 2.2f));
    }

    public void Open()
    {
        if (Opened) return;
        Opened = true;
        Sfx.At("World/chest", transform.position, 0.8f);
        StartCoroutine(Swing());
    }

    // 예전에 연 상자: 처음부터 열린 채
    public void OpenAtOnce()
    {
        Opened = true;
        if (lid != null) lid.localRotation = Quaternion.Euler(-105f, 0f, 0f);
        if (glow != null) glow.enabled = false;
    }

    IEnumerator Swing()
    {
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.55f)
        {
            float k = 1f - Mathf.Pow(1f - t, 3f);
            if (lid != null) lid.localRotation = Quaternion.Euler(-105f * k, 0f, 0f);
            if (glow != null) glow.intensity = baseGlow * (1f + 3f * Mathf.Sin(t * Mathf.PI)) * (1f - t * 0.8f);
            yield return null;
        }
        if (lid != null) lid.localRotation = Quaternion.Euler(-105f, 0f, 0f);
        if (glow != null) glow.enabled = false;
    }
}
