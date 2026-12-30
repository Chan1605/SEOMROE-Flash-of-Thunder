using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

// 화톳불 스킬트리: 상단 탭 강탈 | 번개 | 수련
//  - 강탈: 빼앗아 익힌 기술을 끼우고 비급으로 키움 (SkillTreeMenu.Arts.cs). 연습장에서는 숨김
//  - 번개: Q · 강림 · 궁극기 · 역뢰. 노드를 고르면 오른쪽에 미리보기 영상 · 설명 · 비용, 해금 버튼
//  - 수련(패시브: 체력 · 뇌기 칸)은 영상 대신 "지금 → 해금 후" 수치를 크게 보여 줌
//  - 화톳불(Shrine)에서 E로 열림 · 열려 있는 동안 일시정지 · ESC/Back으로 닫음
//  - 씬에 이 컴포넌트가 있으면 스킬트리가 켜짐(SkillTree.Active) → 해금 전 기능은 잠김
//  - 레벨업마다 스킬 포인트. 화톳불 근처에서는 화면 아래 "E 휴식" 안내
// UI는 실행할 때 코드로 생성 (SettingsMenu와 같은 레이아웃 규칙). 배치·연결은 Tools/Setup/Skill Tree + Shrines
// 타이틀 · 설정과 같은 모양: SHRINE(세리프) + ◆── + 캡션, 고른 탭 뒤 붓질, 갈래 제목 장식선, 금빛 구분선 (한글은 본문 글꼴 유지)
[DefaultExecutionOrder(9000)]
public partial class SkillTreeMenu : MonoBehaviour
{
    const int ArtTab = 0, ThunderTab = 1, TrainTab = 2;
    static readonly string[] TabNames = { "강탈", "번개", "수련" };

    // 갈래가 놓이는 자리. nodeTab · nodeBranch는 SkillTreeData.Node의 값
    class Group
    {
        public string name;
        public int tab, column, nodeTab, nodeBranch;
        public float y = 300f; // 첫 노드의 높이
    }
    static readonly Group[] Groups =
    {
        new Group { name = "일섬 (Q)", tab = ThunderTab, column = 0, nodeTab = 0, nodeBranch = 0 },
        new Group { name = "강림 (R) · 뇌기", tab = ThunderTab, column = 1, nodeTab = 0, nodeBranch = 1 },
        new Group { name = "궁극기 (V)", tab = ThunderTab, column = 2, nodeTab = 2, nodeBranch = 0 },
        new Group { name = "역뢰 · 회피", tab = ThunderTab, column = 2, nodeTab = 0, nodeBranch = 2, y = 676f },
        new Group { name = "체력", tab = TrainTab, column = 0, nodeTab = 1, nodeBranch = 0 },
        new Group { name = "뇌기", tab = TrainTab, column = 1, nodeTab = 1, nodeBranch = 1 },
    };
    static Group GroupOf(SkillTreeData.Node node) =>
        System.Array.Find(Groups, g => g.nodeTab == node.tab && g.nodeBranch == node.branch) ?? Groups[0];

    public static SkillTreeMenu Instance { get; private set; }

    [SerializeField] SkillTreeData data;
    [SerializeField] Font titleFont;
    [SerializeField] Font bodyFont;
    [SerializeField] PlayerStats stats;
    [SerializeField] float vitalityAmount = 25f;    // 체력 단련 한 단계
    [SerializeField] float thunderSlotAmount = 1f;  // 뇌기 확장 한 단계
    [SerializeField] bool unlockAllAtStart;      // 테스트용
    bool restored;
    [SerializeField] bool debugKeys = true;      // F9: 포인트 +5
    [SerializeField] Color accent = new Color(0.91f, 0.78f, 0.55f, 1f);
    [SerializeField] Color dimText = new Color(1f, 1f, 1f, 0.6f);

    public bool IsOpen => menuCanvas != null && menuCanvas.gameObject.activeSelf;

    class NodeView
    {
        public SkillTreeData.Node Node;
        public Image Box, Outline, Icon; // 스킬 아이콘 (항상 표시)
        public Text Name, Cost;
    }

    readonly List<NodeView> views = new List<NodeView>();
    readonly List<GameObject> tabRoots = new List<GameObject>();
    readonly List<Text> tabTexts = new List<Text>();
    readonly List<Image> tabLines = new List<Image>(); // 고른 탭 뒤 붓질
    Font displayFont;
    int tab;
    PlayerHealth health;
    PlayerThunder thunder;
    Image videoFrame, previewIcon;
    Vector2 previewNamePos;
    Text statText;
    List<SkillTreeData.Node> nodes;
    Canvas menuCanvas, promptCanvas;
    Text pointsText, previewName, previewDesc, previewInfo, unlockText, noVideoText, promptText;
    Button unlockButton;
    Text resetText; // 스킬 초기화 (두 번 눌러 확정)
    float resetConfirmUntil;
    RawImage videoImage;
    VideoPlayer video;
    RenderTexture videoTexture;
    Sprite boxSprite, outlineSprite, gradientSprite;
    NodeView selected;
    bool closeRequested;
    Shrine promptShrine;

    void Awake()
    {
        Instance = this;
        nodes = data != null && data.nodes.Count > 0 ? SkillTreeData.WithMissingDefaults(data.nodes) : SkillTreeData.Defaults(); // 새 노드가 에셋에 없어도 보이게
        restored = RunState.TryRestoreSkills(); // 이전 씬(수련장)에서 찍은 스킬·포인트를 이어받음
        if (!restored) SkillTree.Activate(data != null ? data.startPoints : 1);
        if (unlockAllAtStart) SkillTree.UnlockAll();

        boxSprite = UIKit.RoundRect(64, 64, 4f, 0f); // 모서리를 덜 둥글게 (타이틀의 각진 장식과 맞춤)
        outlineSprite = UIKit.RoundRect(64, 64, 4f, 2f);
        gradientSprite = UIKit.SharedGradient;
        tab = unlockAllAtStart || Arts.Count == 0 ? ThunderTab : ArtTab; // 빼앗은 기술이 생기면 강탈 탭부터
        UIKit.EnsureEventSystem();
        displayFont = UIKit.DisplayFont(titleFont);
        BuildPrompt();
        BuildMenu();
        menuCanvas.gameObject.SetActive(false);
    }

    // 패시브를 걸 대상. 처음부터 전부 해금(테스트)이면 패시브도 바로 적용
    void Start()
    {
        health = FindAnyObjectByType<PlayerHealth>();
        thunder = FindAnyObjectByType<PlayerThunder>();
        if (unlockAllAtStart || restored) // 이어받은 수련 패시브도 새 씬의 플레이어에 다시 적용
            foreach (SkillTreeData.Node n in nodes)
                if (SkillTree.IsUnlocked(n.id)) ApplyPassive(n.id);
    }

    void OnEnable()
    {
        if (stats == null) stats = FindAnyObjectByType<PlayerStats>();
        if (stats != null) stats.LeveledUp += OnLeveledUp;
        SkillTree.Changed += Refresh;
        Arts.Changed += Refresh;
    }

    void OnDisable()
    {
        if (stats != null) stats.LeveledUp -= OnLeveledUp;
        SkillTree.Changed -= Refresh;
        Arts.Changed -= Refresh;
        if (IsOpen && GamePause.IsPaused) GamePause.Set(false);
        MenuOverlay.Hide(this);
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (videoTexture != null) videoTexture.Release();
    }

    void OnLeveledUp(int level) => SkillTree.AddPoints(data != null ? data.pointsPerLevel : 1);

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (IsOpen && kb.escapeKey.wasPressedThisFrame) Close();
        if (resetConfirmUntil > 0f && Time.unscaledTime > resetConfirmUntil) // 확인 시간이 지나면 원래 문구로
        {
            resetConfirmUntil = 0f;
            Refresh();
        }
        if (debugKeys && kb.f9Key.wasPressedThisFrame)
        {
            SkillTree.AddPoints(5);
            Debug.Log($"[SkillTree] 테스트 포인트 +5 → {SkillTree.Points}");
        }
    }

    void LateUpdate()
    {
        // 닫기는 프레임 끝에서 → 같은 프레임 ESC가 설정 패널을 열거나, 클릭이 공격으로 들어가지 않게
        if (closeRequested)
        {
            closeRequested = false;
            menuCanvas.gameObject.SetActive(false);
            MenuOverlay.Hide(this);
            if (video != null) video.Stop();
            GamePause.Set(false);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        if (IsOpen) Time.timeScale = 0f;
        UpdateArtPunch();
        promptCanvas.gameObject.SetActive(promptShrine != null && !IsOpen && !GamePause.IsPaused);
    }

    // ===== 화톳불에서 호출 =====
    public void SetPrompt(Shrine shrine, bool show)
    {
        if (show) promptShrine = shrine;
        else if (promptShrine == shrine) promptShrine = null;
    }

    public void Open()
    {
        if (IsOpen) return;
        menuCanvas.gameObject.SetActive(true);
        MenuOverlay.Show(this, menuCanvas); // 열린 동안 HUD 등 다른 UI를 숨김
        GamePause.Set(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        artSelected = artViews.Find(v => v.up == null && v.art == Arts.First) ?? artViews[0];
        ShowTab(!unlockAllAtStart && Arts.Count > 0 && Arts.Scrolls > 0 ? ArtTab : tab); // 쓸 비급이 있으면 강탈 탭부터
    }

    public void Close() => closeRequested = true;

    // ===== 상태 =====
    void Refresh()
    {
        if (pointsText == null) return;
        if (resetText != null && resetConfirmUntil <= 0f)
        {
            int refund = tab == ArtTab ? Arts.Refund : Refund();
            resetText.text = tab == ArtTab ? refund > 0 ? $"강화 되돌리기 (비급 +{refund})" : "강화 되돌리기" : refund > 0 ? $"스킬 초기화 (+{refund}P)" : "스킬 초기화";
            resetText.color = refund > 0 ? Color.white : new Color(1f, 1f, 1f, 0.3f);
        }
        if (tab == ArtTab)
        {
            RefreshArts();
            return;
        }
        pointsText.text = $"SKILL POINTS   <color=#{ColorUtility.ToHtmlStringRGB(accent)}>{SkillTree.Points}</color>";
        foreach (NodeView v in views)
        {
            bool owned = SkillTree.IsUnlocked(v.Node.id);
            bool ready = RequirementsMet(v.Node);
            bool affordable = ready && SkillTree.Points >= v.Node.cost;
            bool isSelected = v == selected;

            v.Box.color = owned ? new Color(accent.r, accent.g, accent.b, 0.28f) : new Color(1f, 1f, 1f, ready ? 0.07f : 0.03f);
            v.Outline.color = isSelected ? Color.white : owned ? accent : new Color(1f, 1f, 1f, affordable ? 0.55f : 0.18f);
            v.Name.color = owned || isSelected ? Color.white : ready ? new Color(1f, 1f, 1f, 0.8f) : new Color(1f, 1f, 1f, 0.35f);
            v.Cost.text = owned ? (v.Node.cost == 0 ? "기본" : "해금") : $"{v.Node.cost}P"; // 기본 기술 표시
            v.Cost.color = owned ? accent : affordable ? Color.white : new Color(1f, 1f, 1f, 0.35f);

            // 아이콘이 보일 땐 이름을 그만큼 오른쪽으로. 잠긴 노드는 흐리게
            bool icons = v.Icon.sprite != null; // 전/후 토글 삭제
            v.Icon.gameObject.SetActive(icons);
            v.Icon.color = new Color(1f, 1f, 1f, owned ? 1f : ready ? 0.85f : 0.4f);
            v.Name.rectTransform.offsetMin = new Vector2(icons ? 62f : 18f, 0f);
        }
        UpdatePreviewText();
    }

    // 초기화하면 돌려받을 포인트 = 해금한 노드 비용 합 (기본 기술은 0)
    int Refund()
    {
        int sum = 0;
        foreach (SkillTreeData.Node n in nodes)
            if (n.cost > 0 && SkillTree.IsUnlocked(n.id)) sum += n.cost;
        return sum;
    }

    // 한 번 누르면 확인 문구, 3초 안에 다시 누르면 수련 효과를 되돌리고 포인트 반환
    void OnReset()
    {
        int refund = tab == ArtTab ? Arts.Refund : Refund();
        if (refund <= 0) return;
        if (resetConfirmUntil <= 0f)
        {
            resetConfirmUntil = Time.unscaledTime + 3f;
            resetText.text = tab == ArtTab ? "한 번 더 누르면 되돌리기" : "한 번 더 누르면 초기화";
            resetText.color = accent;
            return;
        }
        resetConfirmUntil = 0f;
        if (tab == ArtTab)
        {
            Arts.Respec();
            return;
        }
        foreach (SkillTreeData.Node n in nodes)
            if (n.cost > 0 && SkillTree.IsUnlocked(n.id)) ApplyPassive(n.id, -1f);
        SkillTree.Respec(refund);
        Debug.Log($"[SkillTree] 초기화 · {refund}P 반환 (보유 {SkillTree.Points}P)");
    }

    bool RequirementsMet(SkillTreeData.Node node)
    {
        foreach (SkillId r in node.requires)
            if (!SkillTree.IsUnlocked(r)) return false;
        return true;
    }

    void ShowPreviewIcon()
    {
        if (previewIcon == null) return;
        Sprite icon = selected != null ? UiIcons.Get(selected.Node.id) : null;
        previewIcon.sprite = icon;
        previewIcon.gameObject.SetActive(icon != null);
        previewName.rectTransform.anchoredPosition = previewNamePos + new Vector2(icon != null ? 64f : 0f, 0f);
    }

    void Select(NodeView view)
    {
        selected = view;
        ShowPreviewIcon();
        previewName.text = view.Node.displayName;
        previewDesc.text = view.Node.description;

        // 수련 노드는 영상 칸 대신 수치 비교
        bool passive = view.Node.tab == 1;
        videoFrame.gameObject.SetActive(!passive);
        videoImage.gameObject.SetActive(!passive);
        statText.gameObject.SetActive(passive);

        VideoClip clip = passive ? null : view.Node.preview;
        noVideoText.gameObject.SetActive(!passive && clip == null);
        videoImage.color = clip != null ? Color.white : new Color(1f, 1f, 1f, 0.05f);
        if (clip != null)
        {
            video.clip = clip;
            video.Play();
        }
        else video.Stop();
        Refresh();
    }

    void UpdatePreviewText()
    {
        if (selected == null) return;
        SkillTreeData.Node node = selected.Node;
        bool owned = SkillTree.IsUnlocked(node.id);
        bool ready = RequirementsMet(node);

        string info = owned ? (node.cost == 0 ? "기본 기술" : "해금됨") : $"필요 포인트 {node.cost}";
        if (!owned && !ready)
        {
            var names = new List<string>();
            foreach (SkillId r in node.requires)
                if (!SkillTree.IsUnlocked(r)) names.Add(NameOf(r));
            info += $"  ·  선행: {string.Join(", ", names)}";
        }
        previewInfo.text = info;

        if (node.tab == 1) statText.text = PassiveText(node.id, owned);

        bool can = !owned && ready && SkillTree.Points >= node.cost;
        unlockButton.interactable = can;
        unlockText.text = owned ? "해금됨" : $"해금하기 ({node.cost}P)";
    }

    string NameOf(SkillId id)
    {
        foreach (SkillTreeData.Node n in nodes) if (n.id == id) return n.displayName;
        return id.ToString();
    }

    void OnUnlock()
    {
        if (tab == ArtTab) { UpgradeSelected(); return; }
        if (selected == null) return;
        if (!RequirementsMet(selected.Node)) return;
        if (!SkillTree.TryUnlock(selected.Node.id, selected.Node.cost)) return;
        ApplyPassive(selected.Node.id);
        Sfx.Ui("learn", 0.65f);
        UpdatePreviewText();
        Debug.Log($"[SkillTree] 해금 · {selected.Node.displayName} (남은 포인트 {SkillTree.Points})");
    }

    // 수련 효과 적용 (해금하는 순간 한 번)
    void ApplyPassive(SkillId id, float sign = 1f) // sign -1 = 초기화로 되돌림
    {
        switch (id)
        {
            case SkillId.Vitality1:
            case SkillId.Vitality2:
            case SkillId.Vitality3: // [변경]
                if (health != null) health.AddMaxHealth(vitalityAmount * sign);
                break;
            case SkillId.ThunderSlot1:
            case SkillId.ThunderSlot2:
            case SkillId.ThunderSlot3: // [변경]
                if (thunder != null) thunder.AddMaxGauge(thunderSlotAmount * sign);
                break;
        }
    }

    // "최대 체력 100 → 125" 형식. 해금한 노드는 현재 값만
    string PassiveText(SkillId id, bool owned)
    {
        string accentHex = ColorUtility.ToHtmlStringRGB(accent);
        bool vitality = id == SkillId.Vitality1 || id == SkillId.Vitality2 || id == SkillId.Vitality3; // [변경]
        string label = vitality ? "최대 체력" : "뇌기 칸";
        float now = vitality ? (health != null ? health.MaxHealth : 0f) : (thunder != null ? thunder.MaxGauge : 0f);
        float add = vitality ? vitalityAmount : thunderSlotAmount;
        System.Func<float, string> Format = v => vitality ? Mathf.RoundToInt(v).ToString() : $"{Mathf.RoundToInt(v)}칸";
        if (owned) return $"<size=30>{label}</size>\n<color=#{accentHex}>{Format(now)}</color>";
        return $"<size=30>{label}</size>\n{Format(now)}  →  <color=#{accentHex}>{Format(now + add)}</color>";
    }

    // 탭 전환: 그 탭의 노드만 보이고 첫 노드를 고름
    void ShowTab(int index)
    {
        tab = Mathf.Clamp(index, unlockAllAtStart ? ThunderTab : ArtTab, tabRoots.Count - 1);
        resetConfirmUntil = 0f;
        for (int i = 0; i < tabRoots.Count; i++)
        {
            tabRoots[i].SetActive(i == tab);
            tabTexts[i].color = i == tab ? Color.white : dimText;
            tabLines[i].enabled = i == tab;
        }
        bool arts = tab == ArtTab;
        artPanel.gameObject.SetActive(arts);
        equipText.gameObject.SetActive(arts);
        equipText2.gameObject.SetActive(false);
        unlockText.gameObject.SetActive(!arts);
        if (arts)
        {
            video.Stop();
            videoFrame.gameObject.SetActive(true);
            videoImage.gameObject.SetActive(false);
            statText.gameObject.SetActive(false);
            noVideoText.gameObject.SetActive(false);
            Refresh();
            return;
        }
        if (selected == null || GroupOf(selected.Node).tab != tab) selected = views.Find(v => GroupOf(v.Node).tab == tab);
        if (selected != null) Select(selected);
        Refresh();
    }

    // ===== 만들기 =====
    void BuildPrompt()
    {
        promptCanvas = UIKit.CreateCanvas(transform, "ShrinePrompt", 150);
        var rect = (RectTransform)promptCanvas.transform;
        Image key = UIKit.Image(rect, outlineSprite, accent);
        UIKit.Place(key.rectTransform, 880f, 880f, 44f, 44f);
        Text e = UIKit.Text(key.transform, "E", titleFont, 26, Color.white, TextAnchor.MiddleCenter);
        UIKit.Stretch(e.rectTransform);
        promptText = UIKit.Text(rect, "휴식 · 스킬", bodyFont, 28, Color.white, TextAnchor.MiddleLeft);
        UIKit.Place(promptText.rectTransform, 938f, 880f, 300f, 44f);
        promptCanvas.gameObject.SetActive(false);
    }

    void BuildMenu()
    {
        menuCanvas = UIKit.CreateCanvas(transform, "SkillTreeCanvas", 190);
        var root = (RectTransform)menuCanvas.transform;

        Image dim = UIKit.Image(root, null, new Color(0f, 0f, 0f, 0.8f));
        UIKit.Stretch(dim.rectTransform);
        Image side = UIKit.Image(root, gradientSprite, new Color(0.01f, 0.012f, 0.02f, 0.75f)); // 왼쪽을 남색 기운으로 더 어둡게
        side.rectTransform.anchorMin = Vector2.zero;
        side.rectTransform.anchorMax = new Vector2(0f, 1f);
        side.rectTransform.pivot = new Vector2(0f, 0.5f);
        side.rectTransform.sizeDelta = new Vector2(1100f, 0f);

        // 머리글: SHRINE (세리프) + ◆── + "화톳불 · 스킬"
        Text shrine = UIKit.Text(root, "SHRINE", displayFont, 50, Color.white, TextAnchor.MiddleLeft);
        UIKit.Place(shrine.rectTransform, 100f, 100f, 300f, 70f);
        shrine.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0f, -3f);
        UIKit.Ornament(root, 100f, 148f, 260f, accent);
        Text caption = UIKit.Text(root, "화톳불 · 스킬", bodyFont, 18, new Color(accent.r, accent.g, accent.b, 0.85f), TextAnchor.MiddleLeft);
        UIKit.Place(caption.rectTransform, 102f, 178f, 300f, 28f);

        // 탭 (고른 탭은 하얗게 + 뒤에 붓질)
        for (int i = 0; i < TabNames.Length; i++)
        {
            int index = i;
            float tx = 430f + (unlockAllAtStart ? i - 1 : i) * 130f;
            Image brush = UIKit.BrushBehind(root, tx - 22f, 100f, 150f, 52f, new Color(accent.r, accent.g, accent.b, 0.26f));
            tabLines.Add(brush);
            Text t = UIKit.Text(root, TabNames[i], titleFont, 30, Color.white, TextAnchor.MiddleLeft);
            UIKit.Place(t.rectTransform, tx, 100f, 110f, 50f);
            t.raycastTarget = true;
            Button b = t.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => ShowTab(index));
            tabTexts.Add(t);
            if (i == ArtTab && unlockAllAtStart) t.gameObject.SetActive(false); // 연습장: 끼운 것 · 비급은 본편의 것이라 건드리지 않음
        }
        Image headerLine = UIKit.Image(root, gradientSprite, new Color(accent.r, accent.g, accent.b, 0.45f));
        UIKit.Place(headerLine.rectTransform, 830f, 102f, 700f, 1f);
        pointsText = UIKit.Text(root, "", displayFont, 26, Color.white, TextAnchor.MiddleRight);
        pointsText.supportRichText = true;
        UIKit.Place(pointsText.rectTransform, 1440f, 100f, 400f, 50f);

        BuildTree(root);
        BuildPreview(root);

        // 아래
        Image bottom = UIKit.Image(root, gradientSprite, new Color(accent.r, accent.g, accent.b, 0.4f)); // 금빛 구분선 + ESC BACK (설정과 같게)
        UIKit.Place(bottom.rectTransform, 70f, 962f, 1780f, 1f);
        Text escKey = UIKit.Text(root, "ESC", bodyFont, 16, new Color(1f, 1f, 1f, 0.45f), TextAnchor.MiddleLeft);
        UIKit.Place(escKey.rectTransform, 100f, 1004f, 60f, 30f);
        Text back = UIKit.Text(root, "BACK", displayFont, 26, Color.white, TextAnchor.MiddleLeft);
        UIKit.Place(back.rectTransform, 150f, 1002f, 200f, 56f);
        UIKit.TextButton(back, dimText, accent, Close);
        unlockText = UIKit.Text(root, "해금하기", titleFont, 32, Color.white, TextAnchor.MiddleRight);
        UIKit.Place(unlockText.rectTransform, 1420f, 1002f, 400f, 56f);
        unlockButton = UIKit.TextButton(unlockText, Color.white, accent, OnUnlock);
        BuildArtButtons(root);
        resetText = UIKit.Text(root, "스킬 초기화", titleFont, 28, Color.white, TextAnchor.MiddleCenter); // 아래 가운데
        UIKit.Place(resetText.rectTransform, 760f, 1002f, 400f, 56f);
        UIKit.TextButton(resetText, Color.white, accent, OnReset);
        resetText.gameObject.SetActive(!unlockAllAtStart); // 연습장(전부 해금)에선 숨김
    }

    // 갈래별 세로 열: 제목 + 노드 상자, 선행이 같은 갈래 바로 위 노드면 세로 연결선
    void BuildTree(RectTransform root)
    {
        const float colX0 = 140f, colStep = 300f, boxW = 250f, boxH = 62f, rowStep = 92f;

        // 탭마다 노드 묶음을 따로 두고 켜고 끔
        var rowInGroup = new Dictionary<Group, int>();
        var lastInGroup = new Dictionary<Group, SkillId>();
        foreach (string name in TabNames)
        {
            var tabRoot = new GameObject(name, typeof(RectTransform));
            tabRoot.transform.SetParent(root, false);
            UIKit.Stretch((RectTransform)tabRoot.transform);
            tabRoots.Add(tabRoot);
        }
        BuildArts((RectTransform)tabRoots[ArtTab].transform);

        foreach (Group g in Groups)
        {
            Transform parent = tabRoots[g.tab].transform;
            float x = colX0 + g.column * colStep;
            Text title = UIKit.Text(parent, g.name, titleFont, 30, accent, TextAnchor.MiddleLeft);
            UIKit.Place(title.rectTransform, x, g.y - 80f, boxW, 50f);
            UIKit.Ornament(parent, x, g.y - 50f, 200f, new Color(accent.r, accent.g, accent.b, 0.8f)); // ◆── 장식선
        }

        foreach (SkillTreeData.Node node in nodes)
        {
            Group g = GroupOf(node);
            var parent = (RectTransform)tabRoots[g.tab].transform;
            rowInGroup.TryGetValue(g, out int r);
            rowInGroup[g] = r + 1;
            float x = colX0 + g.column * colStep;
            float y = g.y + r * rowStep;

            // 선행이 같은 갈래의 바로 위 노드면 연결선
            if (r > 0 && lastInGroup.TryGetValue(g, out SkillId above) && System.Array.IndexOf(node.requires, above) >= 0)
            {
                Image link = UIKit.Image(parent, null, new Color(accent.r, accent.g, accent.b, 0.35f));
                UIKit.Place(link.rectTransform, x + 30f, y - rowStep * 0.5f, 2f, rowStep - boxH);
            }
            lastInGroup[g] = node.id;

            var view = new NodeView { Node = node };
            view.Box = UIKit.Image(parent, boxSprite, Color.white);
            UIKit.Place(view.Box.rectTransform, x, y, boxW, boxH);
            view.Outline = UIKit.Image(view.Box.transform, outlineSprite, Color.white);
            view.Outline.raycastTarget = false;
            UIKit.Stretch(view.Outline.rectTransform);
            view.Icon = UIKit.Image(view.Box.transform, UiIcons.Get(node.id), Color.white);
            view.Icon.raycastTarget = false;
            UIKit.Place(view.Icon.rectTransform, 9f, boxH * 0.5f, 44f, 44f);
            view.Name = UIKit.Text(view.Box.transform, node.displayName, bodyFont, 24, Color.white, TextAnchor.MiddleLeft);
            UIKit.Stretch(view.Name.rectTransform);
            view.Name.rectTransform.offsetMin = new Vector2(18f, 0f);
            view.Cost = UIKit.Text(view.Box.transform, "", titleFont, 22, Color.white, TextAnchor.MiddleRight);
            UIKit.Stretch(view.Cost.rectTransform);
            view.Cost.rectTransform.offsetMax = new Vector2(-16f, 0f);

            Button button = view.Box.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            Navigation nav = button.navigation;
            nav.mode = Navigation.Mode.None;
            button.navigation = nav;
            NodeView captured = view;
            button.onClick.AddListener(() => Select(captured));
            views.Add(view);
        }
    }

    // 오른쪽: 16:9 미리보기 영상 · 이름 · 설명 · 비용/선행
    void BuildPreview(RectTransform root)
    {
        const float x = 1060f, w = 780f, h = w * 9f / 16f;

        videoFrame = UIKit.Image(root, outlineSprite, new Color(accent.r, accent.g, accent.b, 0.45f)); // 금빛 테두리 + 이름 아래 장식선
        UIKit.Place(videoFrame.rectTransform, x - 4f, 210f + h * 0.5f, w + 8f, h + 8f);

        // 수련 노드용 수치 비교 (영상 자리)
        statText = UIKit.Text(root, "", titleFont, 64, Color.white, TextAnchor.MiddleCenter);
        statText.supportRichText = true;
        statText.lineSpacing = 1.2f;
        UIKit.Place(statText.rectTransform, x, 210f + h * 0.5f, w, h);
        statText.gameObject.SetActive(false);

        videoTexture = new RenderTexture(854, 480, 0) { name = "SkillPreview" };
        videoImage = new GameObject("Video", typeof(RectTransform)).AddComponent<RawImage>();
        videoImage.transform.SetParent(root, false);
        videoImage.texture = videoTexture;
        videoImage.raycastTarget = false;
        UIKit.Place(videoImage.rectTransform, x, 210f + h * 0.5f, w, h);

        video = videoImage.gameObject.AddComponent<VideoPlayer>();
        video.playOnAwake = false;
        video.isLooping = true;
        video.renderMode = VideoRenderMode.RenderTexture;
        video.targetTexture = videoTexture;
        video.audioOutputMode = VideoAudioOutputMode.None;
        video.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime; // 일시정지(timeScale 0) 중에도 재생

        noVideoText = UIKit.Text(root, "미리보기 영상 준비 중", bodyFont, 24, new Color(1f, 1f, 1f, 0.35f), TextAnchor.MiddleCenter);
        UIKit.Place(noVideoText.rectTransform, x, 210f + h * 0.5f, w, 40f);
        BuildArtPanel(root, x, 210f + h * 0.5f, w, h);

        float textY = 210f + h + 50f;
        previewName = UIKit.Text(root, "", titleFont, 38, Color.white, TextAnchor.MiddleLeft);
        UIKit.Place(previewName.rectTransform, x, textY, w, 50f);
        previewNamePos = previewName.rectTransform.anchoredPosition; // 이름 왼쪽에 아이콘 자리
        previewIcon = UIKit.Image(root, null, Color.white);
        previewIcon.raycastTarget = false;
        UIKit.Place(previewIcon.rectTransform, x, textY, 52f, 52f);
        previewIcon.gameObject.SetActive(false);
        previewDesc = UIKit.Text(root, "", bodyFont, 24, new Color(1f, 1f, 1f, 0.8f), TextAnchor.UpperLeft);
        previewDesc.supportRichText = true;
        previewDesc.horizontalOverflow = HorizontalWrapMode.Wrap;
        previewDesc.lineSpacing = 1.15f;
        UIKit.Place(previewDesc.rectTransform, x, textY + 137f, w, 190f);
        UIKit.Ornament(root, x, textY + 32f, 320f, accent);
        previewInfo = UIKit.Text(root, "", bodyFont, 22, accent, TextAnchor.MiddleRight);
        UIKit.Place(previewInfo.rectTransform, x, textY, w, 50f);
    }
}
