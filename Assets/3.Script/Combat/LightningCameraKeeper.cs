using DigitalRuby.ThunderAndLightning;
using UnityEngine;

// 번개 에셋이 항상 메인 카메라를 쓰게 함 (LightningFactory가 자동으로 붙임)
//  - 에셋은 Camera.current를 먼저 잡아서 씬 뷰 · 반사용 임시 카메라를 물 수 있음
//  - 그 카메라가 사라지면, 에셋은 나와 있는 번개가 있을 때만 카메라를 다시 찾음
//    → 카메라가 없어 번개가 안 나오고, 번개가 없어 카메라도 못 찾는 채로 발사마다 오류
[DefaultExecutionOrder(-1000)] // 그 프레임에 번개를 쏘는 스크립트보다 먼저
public class LightningCameraKeeper : MonoBehaviour
{
    LightningBoltPrefabScriptBase bolt;

    public void Init(LightningBoltPrefabScriptBase target)
    {
        bolt = target;
        Assign();
    }

    void Update() => Assign();

    void Assign()
    {
        if (bolt == null) return;
        Camera main = Camera.main;
        if (main != null && bolt.Camera != main) bolt.Camera = main;
    }
}
