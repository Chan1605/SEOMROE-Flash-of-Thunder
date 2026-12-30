using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// 메뉴 소리: 버튼에 마우스를 올리고 누를 때, 메뉴(일시정지)가 열리고 닫힐 때
//  화면마다 코드를 넣지 않고 마우스 아래의 Selectable을 보고 울림 → 새 메뉴도 저절로 적용. 씬을 넘어 유지
//  장착 · 해금 · 의뢰처럼 뜻이 있는 소리는 그 화면이 Sfx.Ui로 따로 냄
public class UiSfx : MonoBehaviour
{
    Selectable over;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        var go = new GameObject("UiSfx");
        DontDestroyOnLoad(go);
        go.AddComponent<UiSfx>();
    }

    void OnEnable() => GamePause.Changed += OnPaused;
    void OnDisable() => GamePause.Changed -= OnPaused;

    static void OnPaused(bool paused) => Sfx.Ui(paused ? "open" : "close", paused ? 0.45f : 0.35f);

    void Update()
    {
        Mouse mouse = Mouse.current;
        EventSystem es = EventSystem.current;
        if (mouse == null || es == null || !Cursor.visible || !(es.currentInputModule is InputSystemUIInputModule module)) { over = null; return; }
        GameObject hit = module.GetLastRaycastResult(mouse.deviceId).gameObject;
        Selectable now = hit != null ? hit.GetComponentInParent<Selectable>() : null;
        if (now != null && !now.IsInteractable()) now = null;
        if (now != over && now != null) Sfx.Ui("hover", 0.35f);
        over = now;
        if (now != null && mouse.leftButton.wasPressedThisFrame) Sfx.Ui("click", 0.5f);
    }
}
