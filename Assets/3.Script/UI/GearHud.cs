using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 장비 화면 안내 (연습장, StealArena가 붙임): 주운 장비 카드 · G 바로 장착 · I 장비창 · 지금 든 검 이름
public class GearHud : MonoBehaviour
{
    const float CardW = 500f, CardH = 108f, CardGap = 12f, CardX = 1380f, CardY = 330f, ShowTime = 9f, Floor = 770f; // Floor: 여기서부터 아래는 스킬 칸
    static float CardTop => Mathf.Max(CardY, ProgressHud.Bottom + CardGap + CardH * 0.5f); // 맡은 의뢰가 많으면 목록 아래로 내려감
    static readonly Color Panel = new Color(0.05f, 0.06f, 0.09f, 0.9f);
    static readonly Color Muted = new Color(0.72f, 0.76f, 0.83f);

    class Card
    {
        public GearId id;
        public RectTransform rect;
        public CanvasGroup group;
        public float until, slide = 1f;
    }

    readonly List<Card> cards = new List<Card>();
    Canvas canvas;
    Font font;
    Text sword, prompt;
    PlayerSkill skill;
    PlayerEnchant enchant;
    PlayerSteal steal;
    PlayerHealth health;
    float openPressed = -9f;

    public void Init(Font body, PlayerHealth player)
    {
        font = body;
        health = player;
        skill = player.GetComponent<PlayerSkill>();
        enchant = player.GetComponent<PlayerEnchant>();
        steal = player.GetComponent<PlayerSteal>();
        canvas = UIKit.CreateCanvas(transform, "GearCanvas", 27);
        sword = Label(canvas.transform, "", 24, Color.white, 56f, 822f, 1200f, 34f, TextAnchor.MiddleLeft); // 레벨 표시 위
        prompt = Label(canvas.transform, "", 24, UIKit.Gold, CardX, 0f, CardW, 34f, TextAnchor.MiddleRight);
        GearDrop.Picked += OnPicked;
        Gear.Changed += Refresh;
        Refresh();
    }

    void OnDestroy()
    {
        GearDrop.Picked -= OnPicked;
        Gear.Changed -= Refresh;
    }

    void Refresh()
    {
        Gear.Def d = Gear.Worn(GearSlot.Sword);
        sword.text = d != null ? $"{Gear.Title(d)}  <size=19><color=#c8d0dc>{(Gear.Level(d.id) >= 2 ? d.awakened : Gear.Level(d.id) == 1 ? d.honed : d.text)}</color></size>" : "";
        if (d != null) sword.color = d.color;
    }

    void OnPicked(GearId id)
    {
        Gear.Def d = Gear.Get(id);
        var card = new Card { id = id, until = Time.time + ShowTime };
        Image back = UIKit.Image(canvas.transform, UIKit.RoundRect(64, 64, 12f, 0f), Panel);
        back.raycastTarget = false;
        card.rect = back.rectTransform;
        card.group = back.gameObject.AddComponent<CanvasGroup>();
        card.group.alpha = 0f;
        Image border = UIKit.Image(back.transform, UIKit.RoundRect(64, 64, 12f, 2.5f), d.color);
        border.raycastTarget = false;
        UIKit.Stretch(border.rectTransform);
        Image icon = UIKit.Image(back.transform, GearIcons.Get(d.slot), d.color);
        icon.raycastTarget = false;
        UIKit.Place(icon.rectTransform, 16f, CardH * 0.5f, 76f, 76f);
        Label(back.transform, d.name, 28, d.color, 108f, 27f, 260f, 34f, TextAnchor.MiddleLeft);
        Label(back.transform, Gear.Stats(d), 18, Muted, CardW - 296f, 27f, 280f, 28f, TextAnchor.MiddleRight);
        Text text = Label(back.transform, d.text, 19, Color.white, 108f, 71f, CardW - 124f, 56f, TextAnchor.MiddleLeft);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        cards.Add(card);
        while (cards.Count > (int)((Floor - CardTop) / (CardH + CardGap)) + 1) Remove(0); // 자리가 모자라면 먼저 주운 것부터 (장비창에는 남음)
    }

    void Remove(int index)
    {
        Destroy(cards[index].rect.gameObject);
        cards.RemoveAt(index);
    }

    bool CanOpen => !health.IsDead && !health.IsStunned && !PlayerUltimate.AnyActive && !SceneTransition.Busy
        && !skill.IsActive && !enchant.FinisherCharging && !(steal != null && steal.IsActive) && !ForgeScreen.IsOpen && !QuestBoardScreen.IsOpen;

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || GamePause.IsPaused) return;
        if (kb.iKey.wasPressedThisFrame) openPressed = Time.unscaledTime;
        if (Time.unscaledTime - openPressed < 0.8f && CanOpen) // 맞거나 기술을 쓰는 중에 눌렀으면 끝나는 대로 엶
        {
            openPressed = -9f;
            GearScreen.Open(font, health.transform);
            return;
        }
        if (kb.gKey.wasPressedThisFrame && !(steal != null && steal.IsActive)) WearShown(); // 마을에는 빼앗은 기술이 없음
    }

    // 떠 있는 카드를 한 번에 장착
    void WearShown()
    {
        bool any = false;
        foreach (Card c in cards)
        {
            if (Gear.IsWorn(c.id)) continue;
            Gear.Wear(c.id);
            any = true;
        }
        foreach (Card c in cards) c.until = Mathf.Min(c.until, Time.time + 0.4f);
        if (any) Celebrate(health.transform.position);
    }

    static void Celebrate(Vector3 at)
    {
        Sfx.Play("Ui/equip", 0.65f);
        StealFx.Shock(at + Vector3.up * 0.5f, 2.6f, 0.8f, Gear.Thunder);
        ThunderBolt3D.Strike(at + Vector3.up * 14f, at, 0.8f, 2);
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        for (int i = cards.Count - 1; i >= 0; i--)
        {
            Card c = cards[i];
            bool leaving = Time.time > c.until;
            c.slide = Mathf.MoveTowards(c.slide, leaving ? 1f : 0f, dt * 5f);
            c.group.alpha = 1f - c.slide;
            if (leaving && c.slide >= 1f) Remove(i);
        }
        bool wearable = false;
        for (int i = 0; i < cards.Count; i++)
        {
            UIKit.Place(cards[i].rect, CardX + 60f * cards[i].slide * cards[i].slide, CardTop + i * (CardH + CardGap), CardW, CardH);
            wearable |= !Gear.IsWorn(cards[i].id);
        }
        prompt.text = cards.Count == 0 ? "" : wearable ? "G  바로 장착     I  장비창" : "I  장비창";
        UIKit.Place(prompt.rectTransform, CardX, CardTop + cards.Count * (CardH + CardGap) - CardH * 0.5f + 16f, CardW, 34f);
    }

    Text Label(Transform parent, string text, int size, Color color, float x, float y, float w, float h, TextAnchor anchor)
    {
        Text t = UIKit.Text(parent, text, font, size, color, anchor);
        UIKit.Place(t.rectTransform, x, y, w, h);
        t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(1.5f, -1.5f);
        return t;
    }
}

// 장비 칸 그림 (실행 중에 그림, 흰색 → 쓰는 쪽에서 장비 색을 곱함): 비스듬한 칼 · 갓 · 도포 · 부적
public static class GearIcons
{
    const int Size = 128;
    static readonly Sprite[] sprites = new Sprite[Gear.SlotCount];
    static Texture2D beam;

    public static Sprite Get(GearSlot slot)
    {
        Sprite s = sprites[(int)slot];
        return s != null ? s : sprites[(int)slot] = Draw(slot == GearSlot.Sword ? Sword : slot == GearSlot.Hat ? Hat : slot == GearSlot.Robe ? Robe : (System.Func<float, float, float>)Charm);
    }

    // 떨어진 장비의 빛기둥: 가운데와 바닥이 진하고 위로 사라짐
    public static Texture2D Beam
    {
        get
        {
            if (beam != null) return beam;
            beam = new Texture2D(32, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
                for (int x = 0; x < 32; x++)
                {
                    float side = 1f - Mathf.Abs((x + 0.5f) / 16f - 1f), up = 1f - (y + 0.5f) / 64f;
                    beam.SetPixel(x, y, new Color(1f, 1f, 1f, (0.35f * side * side + 0.65f * Mathf.Pow(side, 8f)) * up * up));
                }
            beam.Apply();
            return beam;
        }
    }

    // 좌표는 -1 ~ 1, 값은 안쪽이 양수
    static float Box(float x, float y, float w, float h) => Mathf.Min(w - Mathf.Abs(x), h - Mathf.Abs(y));

    static float Sword(float x, float y)
    {
        float u = (x + y) * 0.7071f, v = (y - x) * 0.7071f; // u: 손잡이 → 칼끝
        v += 0.1f * (u - 0.2f) * (u - 0.2f) - 0.03f; // 살짝 휜 날
        float blade = Mathf.Min(Box(u - 0.35f, v, 0.75f, 0.075f), (1.1f - u) * 0.6f - v * 0.8f);
        float guard = Box(u + 0.43f, v, 0.045f, 0.21f);
        float grip = Mathf.Min(Box(u + 0.78f, v, 0.29f, 0.07f), 0.028f + Mathf.Abs(Mathf.Repeat(u * 7f, 1f) - 0.5f) * 0.1f);
        return Mathf.Max(blade, Mathf.Max(guard, grip));
    }

    static float Hat(float x, float y)
    {
        float cone = Mathf.Min((0.62f - y) * 0.62f - Mathf.Abs(x) * 0.62f, y + 0.22f);
        float brim = 0.17f * (1f - Mathf.Sqrt(x * x / 0.88f + (y + 0.24f) * (y + 0.24f) / 0.045f));
        float band = Mathf.Abs(y + 0.02f) - 0.035f; // 갓과 챙 사이 띠를 비움
        return Mathf.Max(Mathf.Min(cone, band), brim);
    }

    static float Robe(float x, float y)
    {
        float ax = Mathf.Abs(x);
        float body = Mathf.Min(0.3f + 0.16f * Mathf.Clamp01(-y) - ax, 0.8f - Mathf.Abs(y + 0.02f));
        float sleeve = Mathf.Min(0.88f - ax, Mathf.Min(0.72f - 0.28f * ax - y, y + 0.12f + 0.3f * ax));
        float collar = Mathf.Abs(ax - Mathf.Clamp01(y - 0.05f) * 0.33f) - 0.03f; // 여민 깃
        float sash = Mathf.Abs(y + 0.08f) - 0.045f;
        return Mathf.Min(Mathf.Max(body, sleeve), Mathf.Min(y > 0.05f ? collar : 1f, ax < 0.34f ? sash : 1f));
    }

    static float Charm(float x, float y)
    {
        float paper = Box(x, y, 0.42f, 0.85f);
        float rim = Mathf.Abs(paper - 0.09f) - 0.022f;
        float a = Mathf.Abs(x - 0.32f * y + 0.02f) - 0.085f; // 가운데 번개 (두 획)
        float bolt = y > 0f ? Mathf.Max(Mathf.Abs(x - 0.25f * y + 0.06f) - 0.08f, y - 0.52f) : Mathf.Max(Mathf.Abs(x - 0.25f * y - 0.08f) - 0.08f, -0.52f - y);
        return Mathf.Min(paper, Mathf.Min(rim, Mathf.Abs(y) < 0.05f ? Mathf.Max(a, Mathf.Abs(x) - 0.17f) : bolt));
    }

    static Sprite Draw(System.Func<float, float, float> shape)
    {
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                float d = shape((x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f);
                float core = 0.72f + 0.28f * Mathf.Clamp01(d * 10f);
                tex.SetPixel(x, y, new Color(core, core, core, Mathf.Clamp01(d * Size * 0.5f + 0.5f)));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
    }
}
