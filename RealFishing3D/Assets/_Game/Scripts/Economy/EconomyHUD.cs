using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

/// <summary>
/// HUD экономики/инвентаря (uGUI из кода). Показывает деньги, часы+погоду, садок, тосты
/// и ЕДИНЫЙ магазин с вкладками: Снасти / Леска / Наживка. Подписан на события
/// PlayerWallet/Keepnet/TackleInventory/LineInventory/BaitInventory — логику не трогает.
///
/// Управление:
///   K        — продать весь садок,
///   [ / ]    — быстро сменить надетую снасть,
///   Tab      — открыть/закрыть магазин,
///   B / L    — открыть магазин сразу на вкладке Наживка / Леска,
///   ← / →    — переключить вкладку, ↑/↓ — выбор, Enter — надеть/купить, Esc — закрыть.
/// </summary>
public class EconomyHUD : MonoBehaviour
{
    public float toastDuration = 2.5f;

    enum Tab { Tackle = 0, Line = 1, Bait = 2 }
    static readonly string[] TabNames = { "Снасти", "Леска", "Наживка" };

    private PlayerWallet wallet;
    private Keepnet keepnet;
    private TackleInventory tackle;
    private LineInventory lineInv;
    private BaitInventory baitInv;
    private DayNightCycle dayNight;
    private WeatherSystem weather;

    private Text moneyText, keepnetText, clockText, toast, hint, shopTitle, statsText, scrollHint;
    private Text[] tabTexts = new Text[3];   // кликабельные вкладки
    private RectTransform shopPanel;
    private Text[] shopRows;
    private Image[] rowBg;     // подсветка-плашка под каждой строкой (выбранная/наведённая)
    private Image[] rowIcon;   // процедурная иконка предмета слева
    private Sprite rodIcon, lineIcon, baitIcon;
    private Font font;

    static readonly Color RowClear = new Color(1f, 1f, 1f, 0f);
    static readonly Color RowHighlight = new Color(1f, 0.85f, 0.35f, 0.16f);
    private float toastTimer;
    private Tab tab = Tab.Tackle;
    private readonly int[] sel = new int[3];    // выбор (индекс в каталоге) по каждой вкладке
    private readonly int[] scroll = new int[3]; // верхний индекс окна прокрутки по вкладке
    const int MaxVisibleRows = 9;               // больше предметов — окно листается

    /// <summary>Открыт ли магазин — игровой ввод (взгляд/заброс) на это время глушится.</summary>
    public static bool ShopOpen { get; private set; }
    private bool shopOpen => ShopOpen;

    void Start()
    {
        wallet = Object.FindFirstObjectByType<PlayerWallet>();
        keepnet = Object.FindFirstObjectByType<Keepnet>();
        tackle = Object.FindFirstObjectByType<TackleInventory>();
        lineInv = Object.FindFirstObjectByType<LineInventory>();
        baitInv = Object.FindFirstObjectByType<BaitInventory>();
        dayNight = Object.FindFirstObjectByType<DayNightCycle>();
        weather = Object.FindFirstObjectByType<WeatherSystem>();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        BuildUI();

        if (wallet != null) wallet.OnMoneyChanged += OnMoney;
        if (keepnet != null) { keepnet.OnChanged += RefreshKeepnet; keepnet.OnAdded += OnAdded; keepnet.OnFull += OnFull; }
        if (tackle != null) tackle.OnChanged += RefreshShop;
        if (lineInv != null) lineInv.OnChanged += RefreshShop;
        if (baitInv != null) baitInv.OnChanged += RefreshShop;

        RefreshMoney(); RefreshKeepnet(); RefreshShop();
    }

    void OnDestroy()
    {
        if (wallet != null) wallet.OnMoneyChanged -= OnMoney;
        if (keepnet != null) { keepnet.OnChanged -= RefreshKeepnet; keepnet.OnAdded -= OnAdded; keepnet.OnFull -= OnFull; }
        if (tackle != null) tackle.OnChanged -= RefreshShop;
        if (lineInv != null) lineInv.OnChanged -= RefreshShop;
        if (baitInv != null) baitInv.OnChanged -= RefreshShop;
    }

    // ─────────── события ───────────
    void OnMoney(int m) => RefreshMoney();
    void OnAdded(CaughtFish c) => ShowToast($"+ {c.name}  {c.weightKg:0.00} кг  (+{c.value} ₽)", new Color(0.5f, 1f, 0.55f));
    void OnFull() => ShowToast("Садок полон! Продай улов (K)", new Color(1f, 0.6f, 0.3f));

    void Update()
    {
        if (toastTimer > 0f)
        {
            toastTimer -= Time.deltaTime;
            var c = toast.color; c.a = Mathf.Clamp01(toastTimer / 0.5f); toast.color = c;
            if (toastTimer <= 0f) toast.text = "";
        }

        if (clockText != null)
        {
            string time = "--:--";
            if (dayNight != null)
            {
                float h = dayNight.TimeOfDay * 24f;
                int hh = Mathf.FloorToInt(h) % 24;
                int mm = Mathf.FloorToInt((h - Mathf.Floor(h)) * 60f);
                time = $"{hh:00}:{mm:00}";
            }
            string wx = weather != null ? weather.CurrentName : "";
            clockText.text = wx.Length > 0 ? $"{time}   ·   {wx}" : time;
        }

        // Статистика прогресса (из сейва).
        if (statsText != null && SaveSystem.Instance != null)
        {
            var d = SaveSystem.Instance.Data;
            string rec = string.IsNullOrEmpty(d.statBestName) ? "—" : $"{d.statBestName} {d.statBestKg:0.00} кг";
            statsText.text = $"Поймано: {d.statCaught}   ·   Рекорд: {rec}   ·   Заработано: {d.statEarned} ₽";
        }

        var kb = Keyboard.current;
        if (kb == null) return;

        // Сброс прогресса (F9) — удаляет сейв и перезагружает сцену.
        if (kb.f9Key.wasPressedThisFrame && SaveSystem.Instance != null)
        {
            SaveSystem.Instance.ResetProgress();
            return;
        }

        // Продать улов.
        if (kb.kKey.wasPressedThisFrame && keepnet != null)
        {
            if (keepnet.Count > 0) { int v = keepnet.SellAll(wallet); ShowToast($"Продано: +{v} ₽", new Color(1f, 0.9f, 0.3f)); }
            else ShowToast("Садок пуст", Color.white);
        }

        // Быстрая смена снасти (вне магазина — удобно прямо на рыбалке).
        if (tackle != null && !shopOpen)
        {
            if (kb.leftBracketKey.wasPressedThisFrame) tackle.EquipNextOwned(-1);
            if (kb.rightBracketKey.wasPressedThisFrame) tackle.EquipNextOwned(1);
        }

        // Открытие магазина: Tab — текущая вкладка, B/L — сразу на наживку/леску.
        if (kb.tabKey.wasPressedThisFrame) ToggleShop(tab);
        if (kb.bKey.wasPressedThisFrame) ToggleShop(Tab.Bait);
        if (kb.lKey.wasPressedThisFrame) ToggleShop(Tab.Line);

        if (shopOpen) HandleShopNav(kb);
    }

    void ToggleShop(Tab openOn)
    {
        // Та же вкладка повторным нажатием — закрыть; иначе открыть/переключить.
        if (ShopOpen && tab == openOn) { CloseShop(); return; }
        ShopOpen = true;
        tab = openOn;
        shopPanel.gameObject.SetActive(true);
        // Освобождаем курсор для кликов по магазину (взгляд/заброс глушатся, см. PlayerLook/FishingController).
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        RefreshShop();
    }

    void CloseShop()
    {
        ShopOpen = false;
        shopPanel.gameObject.SetActive(false);
        // Возвращаем курсор в игровой режим.
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void OnDisable() { if (ShopOpen) { ShopOpen = false; } } // на всякий — не оставить мир заблокированным

    void HandleShopNav(Keyboard kb)
    {
        if (kb.escapeKey.wasPressedThisFrame) { CloseShop(); return; }

        // Переключение вкладок.
        if (kb.rightArrowKey.wasPressedThisFrame) { tab = (Tab)(((int)tab + 1) % 3); RefreshShop(); }
        if (kb.leftArrowKey.wasPressedThisFrame) { tab = (Tab)(((int)tab + 2) % 3); RefreshShop(); }

        int n = CatalogCount(tab);
        if (n == 0) return;
        int ti = (int)tab;

        if (kb.downArrowKey.wasPressedThisFrame) { sel[ti] = (sel[ti] + 1) % n; RefreshShop(); }
        if (kb.upArrowKey.wasPressedThisFrame) { sel[ti] = (sel[ti] - 1 + n) % n; RefreshShop(); }

        // Колесо мыши — листать выбор (как ↑/↓); окно прокрутки следует за выбором.
        var mouse = Mouse.current;
        if (mouse != null)
        {
            float sc = mouse.scroll.ReadValue().y;
            if (sc > 0.5f) { sel[ti] = (sel[ti] - 1 + n) % n; RefreshShop(); }
            else if (sc < -0.5f) { sel[ti] = (sel[ti] + 1) % n; RefreshShop(); }
        }

        if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            ActivateSelected();
    }

    // Клик мышью по вкладке — переключить.
    void OnTabClick(int t)
    {
        if (!ShopOpen) return;
        tab = (Tab)t;
        RefreshShop();
    }

    // Клик по строке: первый клик — выделить, повторный по выделенной — надеть/купить.
    // i — слот на экране; реальный предмет = верх окна + слот.
    void OnRowClick(int i)
    {
        if (!ShopOpen) return;
        int ti = (int)tab;
        int item = scroll[ti] + i;
        if (item >= CatalogCount(tab)) return;
        if (sel[ti] != item) { sel[ti] = item; RefreshShop(); }
        else ActivateSelected();
    }

    // Наведение мыши — переносим выбор на строку (наведение = выбор).
    void OnRowHover(int i)
    {
        if (!ShopOpen) return;
        int ti = (int)tab;
        int item = scroll[ti] + i;
        if (item >= CatalogCount(tab) || sel[ti] == item) return;
        sel[ti] = item;
        RefreshShop();
    }

    int CatalogCount(Tab t)
    {
        switch (t)
        {
            case Tab.Tackle: return tackle != null && tackle.catalog != null ? tackle.catalog.Length : 0;
            case Tab.Line: return lineInv != null && lineInv.catalog != null ? lineInv.catalog.Length : 0;
            case Tab.Bait: return baitInv != null && baitInv.catalog != null ? baitInv.catalog.Length : 0;
        }
        return 0;
    }

    void ActivateSelected()
    {
        int i = sel[(int)tab];
        if (tab == Tab.Tackle)
        {
            var r = tackle.catalog[i]; if (r == null) return;
            if (tackle.IsOwned(r)) { tackle.Equip(r); ShowToast($"Надета: {r.rodName}", Color.white); }
            else if (tackle.TryBuy(r, wallet)) { tackle.Equip(r); ShowToast($"Куплено: {r.rodName}", new Color(0.5f, 1f, 0.55f)); }
            else ShowToast("Не хватает денег", new Color(1f, 0.5f, 0.3f));
        }
        else if (tab == Tab.Line)
        {
            var l = lineInv.catalog[i]; if (l == null) return;
            if (lineInv.IsOwned(l)) { lineInv.Equip(l); ShowToast($"Леска: {l.lineName}", Color.white); }
            else if (lineInv.TryBuy(l, wallet)) { lineInv.Equip(l); ShowToast($"Куплено: {l.lineName}", new Color(0.5f, 1f, 0.55f)); }
            else ShowToast("Не хватает денег", new Color(1f, 0.5f, 0.3f));
        }
        else
        {
            var b = baitInv.catalog[i]; if (b == null) return;
            if (baitInv.IsOwned(b)) { baitInv.Equip(b); ShowToast($"Наживка: {b.baitName}", Color.white); }
            else if (baitInv.TryBuy(b, wallet)) { baitInv.Equip(b); ShowToast($"Куплено: {b.baitName}", new Color(0.5f, 1f, 0.55f)); }
            else ShowToast("Не хватает денег", new Color(1f, 0.5f, 0.3f));
        }
    }

    // ─────────── обновление текста ───────────
    void RefreshMoney() { if (moneyText) moneyText.text = (wallet != null ? wallet.Money : 0) + " ₽"; }

    void RefreshKeepnet()
    {
        if (!keepnetText) return;
        if (keepnet == null) { keepnetText.text = ""; return; }
        keepnetText.text = $"Садок: {keepnet.Count}/{keepnet.capacity}   {keepnet.TotalWeight:0.00} кг   {keepnet.TotalValue} ₽";
    }

    void RefreshShop()
    {
        if (shopRows == null) return;

        // Заголовок вкладок: текущая подсвечена (кликабельные Text-кнопки).
        for (int i = 0; i < tabTexts.Length; i++)
        {
            if (tabTexts[i] == null) continue;
            bool curTab = i == (int)tab;
            tabTexts[i].text = curTab ? $"[ {TabNames[i]} ]" : TabNames[i];
            tabTexts[i].color = curTab ? new Color(1f, 0.89f, 0.3f) : new Color(0.6f, 0.6f, 0.62f);
        }

        int n = CatalogCount(tab);
        int ti = (int)tab;
        int slots = shopRows.Length;
        sel[ti] = Mathf.Clamp(sel[ti], 0, Mathf.Max(0, n - 1));

        // Окно прокрутки: держим выбранную строку в видимой области.
        int maxScroll = Mathf.Max(0, n - slots);
        if (sel[ti] < scroll[ti]) scroll[ti] = sel[ti];
        else if (sel[ti] > scroll[ti] + slots - 1) scroll[ti] = sel[ti] - slots + 1;
        scroll[ti] = Mathf.Clamp(scroll[ti], 0, maxScroll);

        for (int i = 0; i < slots; i++)
        {
            int item = scroll[ti] + i;   // слот i показывает этот предмет каталога
            if (item >= n)
            {
                shopRows[i].text = "";
                if (rowBg != null && rowBg[i] != null) rowBg[i].color = RowClear;
                if (rowIcon != null && rowIcon[i] != null) rowIcon[i].enabled = false;
                continue;
            }
            bool cur = (item == sel[ti]);
            string text; Color col;
            BuildRow(tab, item, cur, out text, out col);
            shopRows[i].text = text;
            shopRows[i].color = col;
            if (rowBg != null && rowBg[i] != null)
                rowBg[i].color = cur ? RowHighlight : RowClear;
            if (rowIcon != null && rowIcon[i] != null)
            {
                rowIcon[i].enabled = true;
                rowIcon[i].sprite = IconFor(tab);
                rowIcon[i].color = IconTint(tab, item);
            }
        }

        // Индикатор прокрутки — только когда предметов больше, чем строк.
        if (scrollHint != null)
            scrollHint.text = n > slots
                ? $"↕  {scroll[ti] + 1}–{Mathf.Min(scroll[ti] + slots, n)} из {n}   (колесо / стрелки)"
                : "";
    }

    void BuildRow(Tab t, int i, bool cur, out string text, out Color col)
    {
        bool affordablePrice, owned, eq;
        string body, status;
        int price;

        if (t == Tab.Tackle)
        {
            var r = tackle.catalog[i];
            owned = tackle.IsOwned(r); eq = tackle.IsEquipped(r); price = r.price;
            status = eq ? "[надета]" : owned ? "[есть]" : $"[{price} ₽]";
            body = $"{r.rodName}   заброс {r.castPower:0} · макс.леска {r.maxLineWeight:0} кг   {status}";
        }
        else if (t == Tab.Line)
        {
            var l = lineInv.catalog[i];
            owned = lineInv.IsOwned(l); eq = lineInv.IsEquipped(l); price = l.price;
            status = eq ? "[надета]" : owned ? "[есть]" : $"[{price} ₽]";
            float rodCap = (tackle != null && tackle.Equipped != null) ? tackle.Equipped.maxLineWeight : 999f;
            string cap = l.strengthKg > rodCap + 0.01f ? $"  <color=#ff8844>(удилище держит {rodCap:0})</color>" : "";
            body = $"{l.lineName}   {l.diameterMm:0.00} мм · {l.strengthKg:0} кг   {status}{cap}";
        }
        else
        {
            var b = baitInv.catalog[i];
            owned = baitInv.IsOwned(b); eq = baitInv.IsEquipped(b); price = b.price;
            status = eq ? "[выбрана]" : owned ? "[есть]" : $"[{price} ₽]";
            string eff = b.biteSpeedMultiplier < 1f ? $"клёв ×{b.biteSpeedMultiplier:0.0}" : "обычная";
            body = $"{b.baitName}   {eff}   {status}";
        }

        affordablePrice = wallet != null && wallet.CanAfford(price);
        text = body;
        col = eq ? new Color(0.5f, 1f, 0.55f)
            : cur ? new Color(1f, 0.95f, 0.4f)
            : (owned || affordablePrice) ? Color.white : new Color(0.6f, 0.6f, 0.6f);
    }

    void ShowToast(string text, Color color)
    {
        if (!toast) return;
        toast.text = text; toast.color = color; toastTimer = toastDuration;
    }

    // ─────────── сборка uGUI ───────────
    void BuildUI()
    {
        var canvasGO = new GameObject("EconomyHUD_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        EnsureEventSystem(); // для кликов мышью по магазину (New Input System)

        moneyText = MakeText("Money", canvasGO.transform, 40, TextAnchor.UpperRight);
        Anchor(moneyText.rectTransform, new Vector2(1, 1), new Vector2(-30, -24), new Vector2(420, 56));
        moneyText.color = new Color(1f, 0.92f, 0.4f);

        clockText = MakeText("Clock", canvasGO.transform, 30, TextAnchor.UpperCenter);
        Anchor(clockText.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(460, 44));
        clockText.color = new Color(0.92f, 0.95f, 1f);

        keepnetText = MakeText("Keepnet", canvasGO.transform, 30, TextAnchor.UpperLeft);
        Anchor(keepnetText.rectTransform, new Vector2(0, 1), new Vector2(30, -24), new Vector2(900, 44));

        statsText = MakeText("Stats", canvasGO.transform, 22, TextAnchor.UpperLeft);
        Anchor(statsText.rectTransform, new Vector2(0, 1), new Vector2(30, -64), new Vector2(900, 30));
        statsText.color = new Color(0.8f, 0.85f, 0.9f);

        toast = MakeText("EcoToast", canvasGO.transform, 34, TextAnchor.MiddleCenter);
        Anchor(toast.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0, 170), new Vector2(1100, 60));
        toast.text = "";

        hint = MakeText("EcoHint", canvasGO.transform, 22, TextAnchor.LowerLeft);
        Anchor(hint.rectTransform, new Vector2(0, 0), new Vector2(30, 24), new Vector2(1300, 30));
        hint.color = new Color(0.85f, 0.9f, 0.95f);
        hint.text = "K — продать   ·   [ ] — снасть   ·   Tab — магазин   ·   B — наживка   ·   L — леска   ·   F9 — сброс прогресса";

        // Единый магазин (центр), скрыт по умолчанию.
        shopPanel = MakePanel("ShopPanel", canvasGO.transform, new Color(0f, 0f, 0f, 0.8f));
        Anchor(shopPanel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1000, 560));

        shopTitle = MakeText("ShopTitle", shopPanel, 24, TextAnchor.UpperCenter);
        Anchor(shopTitle.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(960, 30));
        shopTitle.text = "Магазин   ( клик/стрелки · Enter или повторный клик — надеть/купить · Esc — закрыть )";
        shopTitle.color = new Color(0.75f, 0.85f, 1f);

        // Кликабельные вкладки в ряд.
        float[] tx = { -230f, 0f, 230f };
        for (int i = 0; i < 3; i++)
        {
            var tt = MakeText("Tab" + i, shopPanel, 30, TextAnchor.MiddleCenter);
            Anchor(tt.rectTransform, new Vector2(0.5f, 1), new Vector2(tx[i], -64), new Vector2(200, 40));
            int idx = i; // копия для замыкания
            var btn = tt.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.targetGraphic = tt;
            btn.onClick.AddListener(() => OnTabClick(idx));
            tabTexts[i] = tt;
        }

        // Строк хватит на самый длинный каталог, но не больше видимого окна (дальше — прокрутка).
        int maxCatalog = Mathf.Max(CatalogCount(Tab.Tackle), Mathf.Max(CatalogCount(Tab.Line), CatalogCount(Tab.Bait)));
        if (maxCatalog < 1) maxCatalog = 8;
        int maxRows = Mathf.Min(MaxVisibleRows, maxCatalog);
        shopRows = new Text[maxRows];
        rowBg = new Image[maxRows];
        rowIcon = new Image[maxRows];
        rodIcon = MakeRodSprite(); lineIcon = MakeLineSprite(); baitIcon = MakeBaitSprite();
        for (int i = 0; i < maxRows; i++)
        {
            float y = -118 - i * 46;
            // Подложка строки создаётся ПЕРВОЙ → рендерится под текстом, но ловит клик/наведение.
            var hit = MakePanel("RowHit" + i, shopPanel, RowClear);
            Anchor(hit, new Vector2(0.5f, 1), new Vector2(0, y), new Vector2(940, 42));
            rowBg[i] = hit.GetComponent<Image>();

            // Иконка предмета слева (тинт ведём в RefreshShop).
            var ico = MakePanel("RowIcon" + i, shopPanel, Color.white);
            Anchor(ico, new Vector2(0.5f, 1), new Vector2(-440, y - 4), new Vector2(34, 34));
            var icoImg = ico.GetComponent<Image>();
            icoImg.raycastTarget = false;   // не перехватывать наведение у подложки
            icoImg.preserveAspect = true;
            rowIcon[i] = icoImg;

            shopRows[i] = MakeText("ShopRow" + i, shopPanel, 26, TextAnchor.MiddleLeft);
            Anchor(shopRows[i].rectTransform, new Vector2(0.5f, 1), new Vector2(40, y), new Vector2(850, 42));
            shopRows[i].raycastTarget = false; // клик/наведение ловит подложка, не текст

            int idx = i;
            var btn = hit.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None; // визуал ведём вручную (hover = выбор)
            btn.targetGraphic = rowBg[i];
            btn.onClick.AddListener(() => OnRowClick(idx));

            // Наведение мыши = выбор строки (живой отклик; стрелки тоже работают).
            var trig = hit.gameObject.AddComponent<EventTrigger>();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => OnRowHover(idx));
            trig.triggers.Add(enter);
        }

        // Индикатор прокрутки внизу панели (пуст, пока всё влезает).
        scrollHint = MakeText("ShopScrollHint", shopPanel, 20, TextAnchor.LowerCenter);
        Anchor(scrollHint.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(900, 26));
        scrollHint.color = new Color(0.7f, 0.78f, 0.9f);
        scrollHint.text = "";

        shopPanel.gameObject.SetActive(false);
    }

    // EventSystem нужен для кликов по UI. С New Input System — модуль InputSystemUIInputModule.
    void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var es = Object.FindFirstObjectByType<EventSystem>();
        if (es != null) return;
        var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    Text MakeText(string name, Transform parent, int size, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = font; t.fontSize = size; t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.color = Color.white;
        t.supportRichText = true;
        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.7f);
        sh.effectDistance = new Vector2(1.5f, -1.5f);
        return t;
    }

    RectTransform MakePanel(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = color;
        return go.GetComponent<RectTransform>();
    }

    void Anchor(RectTransform rt, Vector2 a, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = a;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    // ─────────── иконки: выбор спрайта и тинта по предмету ───────────
    Sprite IconFor(Tab t) => t == Tab.Tackle ? rodIcon : t == Tab.Line ? lineIcon : baitIcon;

    // Цвет иконки: база категории × цвет предмета; недоступное — притемнено (как текст).
    Color IconTint(Tab t, int i)
    {
        Color c; bool owned; int price;
        if (t == Tab.Tackle)
        {
            var r = tackle.catalog[i];
            c = new Color(0.92f, 0.62f, 0.34f) * r.tintColor; // тёплый «деревянный» бланк × тинт тира
            owned = tackle.IsOwned(r); price = r.price;
        }
        else if (t == Tab.Line)
        {
            var l = lineInv.catalog[i];
            var tint = l.tint; tint.a = 1f;
            c = new Color(0.62f, 0.8f, 0.96f) * tint;          // стальная шпуля × цвет лески
            owned = lineInv.IsOwned(l); price = l.price;
        }
        else
        {
            var b = baitInv.catalog[i];
            c = Color.HSVToRGB(Mathf.Repeat(0.07f + 0.12f * i, 1f), 0.55f, 0.92f); // разный оттенок на вид
            owned = baitInv.IsOwned(b); price = b.price;
        }
        bool afford = wallet != null && wallet.CanAfford(price);
        if (!owned && !afford) c *= 0.45f; // не по карману — приглушить
        c.a = 1f;
        return c;
    }

    // ─────────── процедурная растеризация иконок (белый глиф на прозрачном фоне) ───────────
    const int IcoN = 64;

    Sprite MakeRodSprite()
    {
        var px = new Color32[IcoN * IcoN];
        DrawSeg(px, new Vector2(15, 13), new Vector2(52, 53), 2.6f, Color.white); // бланк по диагонали
        DrawRing(px, new Vector2(17, 15), 5.5f, 1.7f, Color.white);               // катушка у рукояти
        DiscFill(px, new Vector2(17, 15), 2.0f, Color.white);
        DiscFill(px, new Vector2(35, 35), 1.5f, Color.white);                     // пропускные кольца
        DiscFill(px, new Vector2(45, 45), 1.4f, Color.white);
        return ToSprite(px);
    }

    Sprite MakeLineSprite()
    {
        var px = new Color32[IcoN * IcoN];
        DrawRing(px, new Vector2(32, 32), 22f, 2.4f, Color.white); // шпуля лески — концентрические кольца
        DrawRing(px, new Vector2(32, 32), 13f, 2.0f, Color.white);
        DiscFill(px, new Vector2(32, 32), 4f, Color.white);
        return ToSprite(px);
    }

    Sprite MakeBaitSprite()
    {
        var px = new Color32[IcoN * IcoN];
        var prev = new Vector2(14, 22);
        for (int s = 1; s <= 16; s++) // червь — волнистый штрих
        {
            float u = s / 16f;
            var p = new Vector2(14f + u * 36f, 32f + Mathf.Sin(u * Mathf.PI * 2f) * 11f);
            DrawSeg(px, prev, p, 3.3f, Color.white);
            prev = p;
        }
        DiscFill(px, new Vector2(14, 22), 3.6f, Color.white); // голова
        return ToSprite(px);
    }

    Sprite ToSprite(Color32[] px)
    {
        var tex = new Texture2D(IcoN, IcoN, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, IcoN, IcoN), new Vector2(0.5f, 0.5f), 100f);
    }

    // Покрытие пикселя (max-blend: штрихи не темнят друг друга на пересечениях).
    static void Cover(Color32[] px, int x, int y, float cov, Color col)
    {
        if (x < 0 || y < 0 || x >= IcoN || y >= IcoN) return;
        float a = Mathf.Clamp01(cov);
        if (a <= 0f) return;
        int idx = y * IcoN + x;
        byte av = (byte)(a * 255f);
        if (av > px[idx].a)
            px[idx] = new Color32((byte)(col.r * 255), (byte)(col.g * 255), (byte)(col.b * 255), av);
    }

    static void DrawSeg(Color32[] px, Vector2 a, Vector2 b, float halfW, Color col)
    {
        Vector2 ab = b - a; float ll = Mathf.Max(1e-4f, Vector2.Dot(ab, ab));
        int x0 = Mathf.FloorToInt(Mathf.Min(a.x, b.x) - halfW - 1), x1 = Mathf.CeilToInt(Mathf.Max(a.x, b.x) + halfW + 1);
        int y0 = Mathf.FloorToInt(Mathf.Min(a.y, b.y) - halfW - 1), y1 = Mathf.CeilToInt(Mathf.Max(a.y, b.y) + halfW + 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ll);
                float d = Vector2.Distance(p, a + ab * t);
                Cover(px, x, y, halfW - d + 0.5f, col);
            }
    }

    static void DrawRing(Color32[] px, Vector2 c, float radius, float halfW, Color col)
    {
        int x0 = Mathf.FloorToInt(c.x - radius - halfW - 1), x1 = Mathf.CeilToInt(c.x + radius + halfW + 1);
        int y0 = Mathf.FloorToInt(c.y - radius - halfW - 1), y1 = Mathf.CeilToInt(c.y + radius + halfW + 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = Mathf.Abs(Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c) - radius);
                Cover(px, x, y, halfW - d + 0.5f, col);
            }
    }

    static void DiscFill(Color32[] px, Vector2 c, float radius, Color col)
    {
        int x0 = Mathf.FloorToInt(c.x - radius - 1), x1 = Mathf.CeilToInt(c.x + radius + 1);
        int y0 = Mathf.FloorToInt(c.y - radius - 1), y1 = Mathf.CeilToInt(c.y + radius + 1);
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), c);
                Cover(px, x, y, radius - d + 0.5f, col);
            }
    }
}
