using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 연습장 어둠 시제품 (TrainingMode가 붙임, F2): "불 꺼진 절"의 핵심 규칙만 마당 하나에 담아 봄
//  불 꺼진 석등 여섯. 가운데 하나는 비어 있고, 둘레의 다섯은 저마다 적이 지킴. 번개로 치면 켜지고 켤수록 마당이 밝아짐
//  다 켜고 나면 등지기의 그림자가 석등 셋을 끄며 나타남. 남은 불도 하나씩 빨아들이지만, 꺼진 석등을 되살리면 크게 무너짐
//  규칙은 Darkness · DarkLamp · EnemySwordsman.Dark, 여기는 자리와 진행 · 문구만
public class DarkYard : MonoBehaviour
{
    const float Ring = 11.5f, FirstAngle = -108f, StepAngle = 54f, GuardGap = 2.4f; // 시작 자리 뒤쪽은 비움
    // s 검병 · g 방패병 · c 돌격병 · a 궁수 · n 자객 · m 주술사. 석등 둘레를 지키는 무리
    static readonly string[] Guards = { "ss", "sn", "sa", "gn", "ssm" };
    const string KeeperName = "등지기의 그림자";
    const float KeeperHealth = 9f, KeeperDamage = 1.25f, KeeperExecution = 0.3f, KeeperStun = 2.6f;
    const float SmotherFirst = 7f, SmotherEvery = 9f, SmotherTime = 3.4f;

    static readonly Color Gold = new Color(1f, 0.82f, 0.45f), Pale = new Color(0.75f, 0.86f, 1f), Muted = new Color(0.85f, 0.87f, 0.92f), Bad = new Color(1f, 0.45f, 0.32f);

    TrainingMode mode;
    System.Func<char, GameObject> prefabOf;
    GameObject lampPrefab;
    Font font;
    PlayerHealth health;
    PlayerThunder thunder;
    PlayerUltimate ultimate;
    PlayerEnchant enchant;
    PlayerSkill skill;
    PlayerSteal steal;

    readonly List<GameObject> hidden = new List<GameObject>();
    readonly List<DarkLamp> lamps = new List<DarkLamp>();
    readonly List<List<EnemySwordsman>> guards = new List<List<EnemySwordsman>>();
    Darkness dark;
    EnemySwordsman keeper;
    Vector3 start, center;
    int savedAttackers;
    float smotherAt;
    bool running;

    public bool Running => running;
    public IReadOnlyList<DarkLamp> Lamps => lamps;
    public EnemySwordsman Keeper => keeper;
    public int LitCount { get { int n = 0; foreach (DarkLamp l in lamps) if (l != null && l.Lit) n++; return n; } }

    public void Init(TrainingMode owner, System.Func<char, GameObject> prefabs, GameObject lamp, Font bodyFont)
    {
        mode = owner;
        prefabOf = prefabs;
        lampPrefab = lamp;
        font = bodyFont;
    }

    void Start()
    {
        health = FindAnyObjectByType<PlayerHealth>();
        thunder = FindAnyObjectByType<PlayerThunder>();
        ultimate = FindAnyObjectByType<PlayerUltimate>();
        enchant = FindAnyObjectByType<PlayerEnchant>();
        skill = FindAnyObjectByType<PlayerSkill>();
        if (health != null)
        {
            start = health.transform.position; // 연습장 시작 자리
            center = start + Vector3.forward * 6f;
            health.Died += OnPlayerDied;
        }
        BuildUi();
    }

    void OnDestroy()
    {
        if (health != null) health.Died -= OnPlayerDied;
        if (running) EnemySwordsman.MaxAttackers = savedAttackers;
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || GamePause.IsPaused || !kb.f2Key.wasPressedThisFrame) return;
        if (running) Cancel("그만둠");
        else Begin();
    }

    // ===== 시작 · 끝 =====
    public void Begin()
    {
        if (running || health == null || health.IsDead || IsInvoking(nameof(Restore))) return;
        if (PlayerUltimate.AnyActive || skill != null && skill.IsActive || enchant != null && enchant.FinisherCharging) return; // 연출이 끝난 뒤에
        if (enchant != null) enchant.EndNow();
        GetComponent<BossDuel>()?.Cancel();
        GetComponent<StealArena>()?.Cancel();

        foreach (EnemySwordsman e in FindObjectsByType<EnemySwordsman>(FindObjectsSortMode.None))
            if (e.IsCorpse) Destroy(e.gameObject);
            else Hide(e.gameObject);
        foreach (TrainingDummy d in FindObjectsByType<TrainingDummy>(FindObjectsSortMode.None)) Hide(d.gameObject);

        var body = health.GetComponent<CharacterController>();
        body.enabled = false;
        health.transform.position = start;
        body.enabled = true;
        running = true;
        mode.DuelRules = true;
        savedAttackers = EnemySwordsman.MaxAttackers;
        EnemySwordsman.MaxAttackers = 2;
        health.HealFull();
        if (thunder != null) thunder.Add(thunder.MaxGauge - thunder.Gauge);
        if (ultimate != null) ultimate.SetGauge(0f);
        steal = health.GetComponent<PlayerSteal>(); // 강적 사냥(F7)이 붙여 둔 것
        if (steal != null)
        {
            steal.enabled = true;
            steal.ResetRun();
        }

        dark = Darkness.Begin(health.transform);
        Place();
        StartCoroutine(Run());
    }

    void Place()
    {
        lamps.Clear();
        guards.Clear();
        AddLamp(center);
        for (int i = 0; i < Guards.Length; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, FirstAngle + StepAngle * i, 0f) * Vector3.forward;
            Vector3 at = center + dir * Ring;
            AddLamp(at);
            var group = new List<EnemySwordsman>();
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            string kinds = Guards[i];
            for (int k = 0; k < kinds.Length; k++)
                group.Add(Spawn(kinds[k], at - dir * (k == 2 ? -0.4f : 1.7f) + side * (k == 0 ? -GuardGap * 0.5f : k == 1 ? GuardGap * 0.5f : GuardGap), center));
            guards.Add(group);
        }
    }

    void AddLamp(Vector3 at)
    {
        var lamp = Instantiate(lampPrefab, StealFx.Ground(at + Vector3.up, out _), Quaternion.identity).GetComponent<DarkLamp>();
        lamp.Lighted += OnLighted;
        lamp.Doused += OnDoused;
        lamps.Add(lamp);
    }

    EnemySwordsman Spawn(char kind, Vector3 at, Vector3 lookAt)
    {
        Vector3 to = lookAt - at;
        to.y = 0f;
        var e = Instantiate(prefabOf(kind), StealFx.Ground(at + Vector3.up, out _), Quaternion.LookRotation(to)).GetComponent<EnemySwordsman>();
        e.DisableRespawn();
        e.MarkTemporary();
        e.ApplyScaling(1.2f, 1.2f, 0f); // 경험치는 주지 않음 (본편 성장과 섞이지 않게)
        return e;
    }

    // ===== 진행 =====
    IEnumerator Run()
    {
        Show("불 꺼진 마당", "꺼진 석등을 번개로 쳐서 밝혀라  ·  Q · 검기 · 패링 불꽃, 또는 칼로 세 번", Pale, 5f);
        while (LitCount < lamps.Count || Alive() > 0)
        {
            Rouse();
            yield return null;
        }
        yield return new WaitForSeconds(1.8f);
        while (PlayerUltimate.AnyActive) yield return null;
        yield return Keep();

        foreach (DarkLamp lamp in lamps) lamp.Ignite(true);
        dark.SetDepth(0f);
        Show("마당을 되찾았다", "F2 한 번 더", Gold, 6f);
        while (PlayerUltimate.AnyActive || health.GetComponent<PlayerExecution>().IsActive) yield return null; // 마지막 처형이 끝난 뒤 정리
        yield return new WaitForSeconds(5f);
        Restore();
    }

    // 한 명이 알아채거나, 지키던 석등이 켜지면 그 무리가 함께 달려듦
    void Rouse()
    {
        for (int i = 0; i < guards.Count; i++)
        {
            bool woken = lamps[i + 1].Lit;
            foreach (EnemySwordsman e in guards[i]) woken |= e != null && e.IsAlive && e.Roused;
            if (!woken) continue;
            foreach (EnemySwordsman e in guards[i])
                if (e != null && e.IsAlive && !e.Roused) e.Alert();
        }
    }

    int Alive()
    {
        int n = 0;
        foreach (List<EnemySwordsman> group in guards)
            foreach (EnemySwordsman e in group)
                if (e != null && e.IsAlive) n++;
        return n;
    }

    IEnumerator Keep()
    {
        Vector3 away = health.transform.position - center;
        away.y = 0f;
        Vector3 at = center - (away.sqrMagnitude > 1f ? away.normalized : Vector3.back) * 4f; // 플레이어 맞은편
        keeper = Spawn('n', at, health.transform.position);
        keeper.name = KeeperName;
        keeper.transform.localScale *= 1.14f;
        keeper.ApplyScaling(KeeperHealth, KeeperDamage, 0f);
        keeper.ShowAsBoss(KeeperName, KeeperExecution);
        keeper.Alert();
        keeper.HoldFor(1.4f);
        ShadeFx.Puff(keeper.transform.position, 1.6f);
        Show(KeeperName, "불을 끄러 왔다  ·  꺼진 석등을 되살리면 크게 무너진다", Bad, 5f);
        yield return new WaitForSeconds(0.7f);
        for (int i = 1; i < lamps.Count; i += 2) // 하나 걸러 하나씩
        {
            lamps[i].Douse();
            yield return new WaitForSeconds(0.28f);
        }
        smotherAt = Time.time + SmotherFirst;
        while (keeper != null && keeper.IsAlive)
        {
            if (Time.time >= smotherAt && !keeper.IsExecutable && !PlayerUltimate.AnyActive) Steal();
            yield return null;
        }
    }

    // 플레이어에게서 가장 먼, 켜진 석등의 불을 빨아들임
    void Steal()
    {
        DarkLamp pick = null;
        float far = -1f;
        foreach (DarkLamp lamp in lamps)
        {
            float d = Darkness.Gap(lamp.transform.position, health.transform.position);
            if (!lamp.Lit || lamp.Smothering || d <= far) continue;
            pick = lamp;
            far = d;
        }
        smotherAt = Time.time + SmotherEvery;
        if (pick == null) return;
        pick.Smother(keeper.transform, SmotherTime);
        Show("", "석등의 불이 빨려 나간다", Bad, 2f);
    }

    void OnLighted(DarkLamp lamp)
    {
        Dim();
        if (thunder != null) thunder.Add(1f);
        DamageEvents.RaiseLabel(health.transform.position + Vector3.up * 2.4f, "뇌기 +1", new Color(0.62f, 0.86f, 1f));
        if (keeper == null || !keeper.IsAlive) return;
        Vector3 flame = lamp.transform.position + Vector3.up * 1.6f, heart = keeper.transform.position + Vector3.up * 1.2f;
        StealFx.Bolt(flame, heart, 0.3f, 3, 0.4f, StealFx.Gold);
        StealFx.Clash(heart, 1.6f, 0.35f, StealFx.Gold);
        keeper.Overwhelm(lamp.transform.position, KeeperStun);
        smotherAt = Mathf.Max(smotherAt, Time.time + KeeperStun + 3f);
    }

    void OnDoused(DarkLamp lamp) => Dim();

    // 켠 만큼 어둠이 얕아짐
    void Dim()
    {
        if (dark != null && lamps.Count > 0) dark.SetDepth(Mathf.Lerp(1f, 0.42f, LitCount / (float)lamps.Count));
    }

    void OnPlayerDied()
    {
        if (!running) return;
        StopAllCoroutines();
        Show("쓰러졌다", $"석등 {LitCount} / {lamps.Count}  ·  F2 다시", Bad, 6f);
        Invoke(nameof(Restore), 1.5f); // 연습장이 일으켜 세우기 전에 치움
    }

    public void Cancel(string message = null)
    {
        if (!running) return;
        StopAllCoroutines();
        CancelInvoke();
        Restore();
        Show(message ?? "", message != null ? "F2 다시 시작" : "", Muted, message != null ? 2.5f : 0f);
    }

    void Restore()
    {
        running = false;
        if (steal != null) steal.enabled = false; // 빼앗은 기술도 잃음
        foreach (List<EnemySwordsman> group in guards)
            foreach (EnemySwordsman e in group) Remove(e);
        guards.Clear();
        Remove(keeper);
        keeper = null;
        foreach (DarkLamp lamp in lamps)
            if (lamp != null) Destroy(lamp.gameObject);
        lamps.Clear();
        if (dark != null) dark.End();
        dark = null;
        foreach (GameObject go in hidden)
            if (go != null) go.SetActive(true);
        hidden.Clear();
        EnemySwordsman.MaxAttackers = savedAttackers;
        mode.DuelRules = false;
    }

    static void Remove(EnemySwordsman e)
    {
        if (e != null && e.IsAlive) Destroy(e.gameObject);
    }

    void Hide(GameObject go)
    {
        if (!go.activeSelf) return;
        go.SetActive(false);
        hidden.Add(go);
    }

    // ===== 문구 =====
    Text title, subtitle, count;
    Color titleColor;
    float messageUntil;

    void BuildUi()
    {
        Canvas canvas = UIKit.CreateCanvas(transform, "DarkYardCanvas", 26);
        title = Line(canvas, 58, 250f, 80f);
        subtitle = Line(canvas, 26, 305f + 20f, 40f);
        count = Line(canvas, 26, 118f, 40f);
    }

    Text Line(Canvas canvas, int size, float y, float height)
    {
        Text t = UIKit.Text(canvas.transform, "", font, size, Muted, TextAnchor.MiddleCenter);
        UIKit.Place(t.rectTransform, 0f, y, 1920f, height);
        t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(2f, -2f);
        return t;
    }

    void Show(string head, string body, Color color, float seconds)
    {
        title.text = head;
        titleColor = color;
        subtitle.text = body;
        messageUntil = Time.unscaledTime + seconds;
    }

    void LateUpdate()
    {
        float a = Mathf.Clamp01((messageUntil - Time.unscaledTime) * 2f);
        title.color = new Color(titleColor.r, titleColor.g, titleColor.b, a);
        subtitle.color = new Color(Muted.r, Muted.g, Muted.b, a);
        bool counting = running && keeper == null && lamps.Count > 0;
        count.text = counting ? $"석등  {LitCount} / {lamps.Count}" : "";
        count.color = LitCount == lamps.Count ? Gold : Pale;
    }
}
