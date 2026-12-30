using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 화톳불의 강탈 탭: 기술 여섯 줄 (왼쪽 = 기술, 오른쪽 셋 = 그 기술의 강화)
//  기술을 고르면 E(도둑까마귀를 들었으면 T도)에 끼우고, 강화를 고르면 비급으로 익힘. 못 익힌 기술은 누구를 처형해야 하는지 보여 줌
//  익힌 기술 · 비급은 Arts, 강화 단계는 ArtUpgrades
public partial class SkillTreeMenu
{
    const float ArtX = 140f, ArtW = 272f, UpX = 428f, UpW = 188f, UpStep = 198f, RowY = 262f, RowStep = 112f, RowH = 88f;
    static readonly Color Ember = new Color(1f, 0.45f, 0.32f);

    class ArtView
    {
        public StolenArt art;
        public ArtUpgrades.Def up; // null이면 기술 자체
        public RectTransform rect;
        public Image box, outline, icon;
        public Text name, state;
        public readonly Image[] pips = new Image[ArtUpgrades.MaxLevel];
    }

    readonly List<ArtView> artViews = new List<ArtView>();
    ArtView artSelected, artPunched;
    float artPunch;
    Image artPanel, artIcon;
    Text artStat;
    Text equipText, equipText2;
    Button equipButton, equipButton2;

    static string Victim(StolenArt art) => art == StolenArt.Wave ? "검기를 날리는 정예" : art == StolenArt.Charge ? "돌격병" : art == StolenArt.Guard ? "방패병"
        : art == StolenArt.Arrow ? "궁수" : art == StolenArt.Blink ? "자객" : "주술사";

    static string Describe(StolenArt art) => art == StolenArt.Wave ? "넓은 검은 불꽃 참격을 날려 무리를 꿰뚫는다."
        : art == StolenArt.Charge ? "앞의 무리를 꿰뚫으며 날려 버리고 끝에서 크게 내려찍는다."
        : art == StolenArt.Guard ? "잠깐 버티며 모든 공격을 피해 없이 받아 내고, 받아 낸 만큼 크게 터뜨린다.\n다시 누르면 일찍 터뜨린다."
        : art == StolenArt.Arrow ? "화살 다섯 대가 저마다 적을 쫓아가 꽂힌다."
        : art == StolenArt.Blink ? "그림자가 되어 가까운 적들 사이를 옮겨 다니며 네 번 벤다."
        : "둘레의 적마다 머리 위로 벼락을 떨어뜨린다.";

    void BuildArts(RectTransform root)
    {
        for (int i = 0; i < Arts.All.Length; i++)
        {
            StolenArt art = Arts.All[i];
            float y = RowY + i * RowStep;
            Image link = UIKit.Image(root, null, new Color(accent.r, accent.g, accent.b, 0.22f)); // 기술에서 강화로 이어지는 줄
            link.raycastTarget = false;
            UIKit.Place(link.rectTransform, ArtX + ArtW, y, UpX - ArtX - ArtW + UpStep * 2f, 2f);

            ArtView main = ArtBox(root, art, null, ArtX, y, ArtW, StealIcons.Get(art), 64f, 26);
            main.name.text = PlayerSteal.Name(art);
            int n = 0;
            foreach (ArtUpgrades.Def d in ArtUpgrades.All)
            {
                if (d.art != art) continue;
                ArtView up = ArtBox(root, art, d, UpX + UpStep * n++, y, UpW, StealIcons.Get(d.id), 46f, 21);
                up.name.text = d.name;
                for (int p = 0; p < up.pips.Length; p++)
                {
                    up.pips[p] = UIKit.Image(up.rect, null, Color.white);
                    up.pips[p].raycastTarget = false;
                    UIKit.Place(up.pips[p].rectTransform, 66f + p * 32f, RowH - 25f, 26f, 6f);
                }
            }
        }
        artSelected = artViews[0];
    }

    ArtView ArtBox(RectTransform root, StolenArt art, ArtUpgrades.Def up, float x, float y, float w, Sprite sprite, float iconSize, int fontSize)
    {
        var v = new ArtView { art = art, up = up };
        v.box = UIKit.Image(root, boxSprite, new Color(0.05f, 0.05f, 0.07f, 1f));
        v.rect = v.box.rectTransform;
        UIKit.Place(v.rect, x, y, w, RowH);
        v.rect.pivot = new Vector2(0.5f, 0.5f); // 익힐 때 가운데에서 커지게
        v.rect.anchoredPosition = new Vector2(x + w * 0.5f, -y);
        v.outline = UIKit.Image(v.rect, outlineSprite, Color.white);
        v.outline.raycastTarget = false;
        UIKit.Stretch(v.outline.rectTransform);
        v.icon = UIKit.Image(v.rect, sprite, Color.white);
        v.icon.raycastTarget = false;
        UIKit.Place(v.icon.rectTransform, 12f, RowH * 0.5f, iconSize, iconSize);
        float textX = iconSize + (up == null ? 26f : 20f);
        v.name = UIKit.Text(v.rect, "", bodyFont, fontSize, Color.white, TextAnchor.MiddleLeft);
        UIKit.Place(v.name.rectTransform, textX, RowH * 0.5f - 14f, w - textX, 34f);
        if (up == null)
        {
            v.state = UIKit.Text(v.rect, "", bodyFont, 18, dimText, TextAnchor.MiddleLeft);
            UIKit.Place(v.state.rectTransform, textX, RowH * 0.5f + 19f, w - textX, 26f);
        }
        Button button = v.box.gameObject.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        Navigation nav = button.navigation;
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;
        button.onClick.AddListener(() => SelectArt(v));
        artViews.Add(v);
        return v;
    }

    // 미리보기 영상 자리: 큰 아이콘과 한 줄 수치
    void BuildArtPanel(RectTransform root, float x, float centerY, float w, float h)
    {
        artPanel = UIKit.Image(root, null, new Color(0.045f, 0.018f, 0.025f, 0.9f));
        artPanel.raycastTarget = false;
        UIKit.Place(artPanel.rectTransform, x, centerY, w, h);
        artIcon = UIKit.Image(artPanel.transform, null, Color.white);
        artIcon.raycastTarget = false;
        UIKit.Place(artIcon.rectTransform, (w - 240f) * 0.5f, h * 0.5f - 24f, 240f, 240f);
        artStat = UIKit.Text(artPanel.transform, "", bodyFont, 24, dimText, TextAnchor.MiddleCenter);
        artStat.supportRichText = true;
        UIKit.Place(artStat.rectTransform, 0f, h - 52f, w, 36f);
        artPanel.gameObject.SetActive(false);
    }

    void BuildArtButtons(RectTransform root)
    {
        equipText2 = UIKit.Text(root, "", titleFont, 32, Color.white, TextAnchor.MiddleRight);
        UIKit.Place(equipText2.rectTransform, 1180f, 1002f, 320f, 56f);
        equipButton2 = UIKit.TextButton(equipText2, Color.white, accent, () => EquipSelected(1));
        equipText = UIKit.Text(root, "", titleFont, 32, Color.white, TextAnchor.MiddleRight);
        UIKit.Place(equipText.rectTransform, 1520f, 1002f, 300f, 56f);
        equipButton = UIKit.TextButton(equipText, Color.white, accent, () => EquipSelected(0));
    }

    void SelectArt(ArtView view)
    {
        artSelected = view;
        Refresh();
    }

    void EquipSelected(int slot)
    {
        if (artSelected == null || !Arts.Learned(artSelected.art)) return;
        artPunched = artSelected;
        artPunch = 1f;
        Arts.Equip(slot, artSelected.art); // Changed → Refresh
        Sfx.Ui("equip", 0.6f);
    }

    void UpgradeSelected()
    {
        if (artSelected?.up == null || !Arts.TryUpgrade(artSelected.up)) return;
        Sfx.Ui("upgrade", 0.7f);
        artPunched = artSelected;
        artPunch = 1f;
        Refresh();
    }

    void UpdateArtPunch()
    {
        if (artPunched == null) return;
        artPunch = Mathf.MoveTowards(artPunch, 0f, Time.unscaledDeltaTime * 3.5f);
        artPunched.rect.localScale = Vector3.one * (1f + 0.12f * artPunch * artPunch);
        if (artPunch <= 0f) artPunched = null;
    }

    void RefreshArts()
    {
        string hex = ColorUtility.ToHtmlStringRGB(accent);
        pointsText.text = $"SCROLLS   <color=#{hex}>{Arts.Scrolls}</color>";
        StolenArt first = Arts.First, second = PlayerSteal.TwoSlots ? Arts.Second : StolenArt.None;
        foreach (ArtView v in artViews)
        {
            bool known = Arts.Learned(v.art), isSelected = v == artSelected;
            if (v.up == null)
            {
                bool worn = known && (v.art == first || v.art == second);
                v.box.color = worn ? new Color(0.3f, 0.11f, 0.09f, 1f) : new Color(0.075f, 0.07f, 0.085f, 1f);
                v.outline.color = isSelected ? Color.white : worn ? Ember : new Color(1f, 1f, 1f, known ? 0.4f : 0.14f);
                v.icon.color = known ? Color.white : new Color(0.35f, 0.35f, 0.4f, 0.55f);
                v.name.color = new Color(1f, 1f, 1f, known ? 1f : 0.45f);
                v.state.text = !known ? $"{Victim(v.art).Split(' ')[^1]} 처형" : worn ? (v.art == first ? "E에 끼움" : "T에 끼움") : "익힘";
                v.state.color = worn ? accent : new Color(1f, 1f, 1f, known ? 0.6f : 0.4f);
                continue;
            }
            int level = ArtUpgrades.Level(v.up.id);
            bool can = Arts.CanUpgrade(v.up);
            v.box.color = level > 0 ? new Color(0.24f, 0.19f, 0.12f, 1f) : new Color(0.065f, 0.062f, 0.075f, 1f);
            v.outline.color = isSelected ? Color.white : level >= ArtUpgrades.MaxLevel ? accent : new Color(1f, 1f, 1f, can ? 0.5f : 0.14f);
            v.icon.color = level > 0 ? Color.white : known ? new Color(1f, 1f, 1f, 0.7f) : new Color(0.35f, 0.35f, 0.4f, 0.5f);
            v.name.color = new Color(1f, 1f, 1f, level > 0 || isSelected ? 1f : known ? 0.75f : 0.35f);
            for (int p = 0; p < v.pips.Length; p++) v.pips[p].color = p < level ? p == 0 ? Ember : accent : new Color(1f, 1f, 1f, 0.16f);
        }
        RefreshArtPreview(hex);
    }

    void RefreshArtPreview(string hex)
    {
        StolenArt art = artSelected.art;
        ArtUpgrades.Def up = artSelected.up;
        bool known = Arts.Learned(art);
        artIcon.sprite = up == null ? StealIcons.Large(art) : StealIcons.Large(up.id);
        artIcon.color = known ? Color.white : new Color(0.4f, 0.4f, 0.45f, 0.6f);
        previewIcon.gameObject.SetActive(false);
        previewName.rectTransform.anchoredPosition = previewNamePos;
        equipText2.gameObject.SetActive(up == null && known && PlayerSteal.TwoSlots);
        equipText.gameObject.SetActive(up == null);
        unlockText.gameObject.SetActive(up != null);
        string lesson = Quests.With(Victim(art), "을", "를") + " 처형하면 익힌다";

        if (up == null)
        {
            previewName.text = PlayerSteal.Name(art);
            previewDesc.text = Describe(art);
            previewInfo.text = known ? "익힌 기술" : lesson;
            artStat.text = $"다시 쓰기까지 <color=#{hex}>{PlayerSteal.StoryCooldown(art):0.#}초</color>  ·  적을 처형하면 바로 되살아난다";
            bool e = known && Arts.First == art, t = known && PlayerSteal.TwoSlots && Arts.Second == art;
            equipText.text = !known ? "아직 익히지 못했다" : e ? "E에 끼워 둠" : "E에 끼우기";
            equipButton.interactable = known && !e;
            equipText2.text = t ? "T에 끼워 둠" : "T에 끼우기";
            equipButton2.interactable = known && !t && Arts.Count > 1;
            return;
        }
        int level = ArtUpgrades.Level(up.id);
        previewName.text = level > 0 ? $"{up.name} {Charms.Roman(level)}" : up.name;
        var lines = new System.Text.StringBuilder();
        for (int i = 0; i < up.desc.Length; i++) // 익힌 단계는 금빛, 다음은 하얗게, 그 뒤는 흐리게
            lines.Append($"<color=#{(i < level ? hex + "FF" : i == level ? "FFFFFFE6" : "FFFFFF70")}>{Charms.Roman(i + 1)}   {up.desc[i].Replace("\n", " ")}</color>\n");
        previewDesc.text = lines.ToString();
        previewInfo.text = $"{PlayerSteal.Name(art)} 강화";
        artStat.text = $"{PlayerSteal.Name(art)}   <color=#{hex}>{ArtUpgrades.Total(art)} / 6</color>";
        bool can = Arts.CanUpgrade(up);
        unlockButton.interactable = can;
        unlockText.text = level >= ArtUpgrades.MaxLevel ? "끝까지 익혔다" : !known ? "기술을 먼저 빼앗아야 한다" : can ? $"{Charms.Roman(level + 1)} 익히기  (비급 1)" : "비급이 모자라다";
    }
}
