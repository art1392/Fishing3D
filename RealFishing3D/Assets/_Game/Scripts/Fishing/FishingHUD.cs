using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Экранный HUD рыбалки (uGUI): всплывающие подсказки (поклёвка/улов/сход) и
/// полоса натяжения лески во время вываживания.
///
/// Архитектура: HUD НЕ опрашивает контроллер постоянно про события и не лезет в его
/// приватные поля — он ПОДПИСЫВАЕТСЯ на System.Action-события (OnBite/FishCaught/
/// FishEscaped) и читает только публичные свойства (State/LineTension/FishSurging).
/// Так UI и логика развязаны: контроллер ничего не знает про существование HUD.
///
/// Canvas строится из кода (как удочка/леска/поплавок в проекте, ADR-004) — без префабов.
/// uGUI выбран по рекомендации Unity 6 для анимированного игрового HUD; UI Toolkit — для меню.
/// </summary>
[RequireComponent(typeof(FishingController))]
public class FishingHUD : MonoBehaviour
{
    [Header("Сообщения")]
    [Tooltip("Сколько секунд держится всплывающая подсказка, прежде чем погаснуть.")]
    public float messageDuration = 2.5f;

    [Header("Полоса натяжения")]
    [Tooltip("Ширина полосы натяжения, px (при референсе 1920×1080).")]
    public float barWidth = 800f;
    public float barHeight = 24f;

    private FishingController fc;
    private Text message;          // верхняя всплывающая подсказка
    private RectTransform barRoot; // контейнер полосы (прячется вне вываживания)
    private RectTransform fillRect;// заполнение полосы (ширина = натяжение)
    private Image fillImage;       // цвет заполнения (зелёный→красный)
    private RectTransform staminaFill; // полоса бодрости рыбы (тает по мере усталости)
    private Image staminaImage;
    private Text barLabel;         // подпись над полосами (вид рыбы · прочность лески)
    private Text hint;             // подсказка под полосой («дай слабину»/«подматывай»)
    private RectTransform trophyPanel; // панель улова (видна в состоянии Caught)
    private Text trophyText;       // подписи трофея (имя/вес/длина/ценность)
    private float messageTimer;
    private Font font;

    void Start()
    {
        fc = GetComponent<FishingController>();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); // встроенный шрифт (есть кириллица)
        BuildUI();

        // Подписки на события контроллера. Лямбда — компактно для разовой реакции.
        // Поимку показываем не всплывашкой, а постоянной панелью трофея (по состоянию Caught).
        fc.OnBite      += OnBite;
        fc.FishEscaped += OnEscaped;
    }

    void OnDestroy()
    {
        // Всегда отписываемся, иначе после уничтожения HUD события будут звать мёртвый объект.
        if (fc == null) return;
        fc.OnBite      -= OnBite;
        fc.FishEscaped -= OnEscaped;
    }

    void OnBite()      => Show("Поклёвка! Подсекай!", new Color(1f, 0.9f, 0.2f));
    void OnEscaped()   => Show("Сорвалась…", new Color(1f, 0.5f, 0.3f));

    void Show(string text, Color color)
    {
        message.text = text;
        message.color = color;
        messageTimer = messageDuration;
    }

    void Update()
    {
        // Гаснущая подсказка.
        if (messageTimer > 0f)
        {
            messageTimer -= Time.deltaTime;
            // последние 0.5с — плавно в прозрачность
            var c = message.color;
            c.a = Mathf.Clamp01(messageTimer / 0.5f);
            message.color = c;
            if (messageTimer <= 0f) message.text = "";
        }

        // Полоса натяжения — только во время вываживания.
        bool fighting = fc.State == FishingState.Fighting;
        if (barRoot.gameObject.activeSelf != fighting)
            barRoot.gameObject.SetActive(fighting);

        if (fighting)
        {
            // Натяжение лески: ширина+цвет (зелёный→красный к обрыву).
            float t = Mathf.Clamp01(fc.LineTension);
            fillRect.sizeDelta = new Vector2(barWidth * t, barHeight);
            fillImage.color = Color.Lerp(new Color(0.3f, 1f, 0.3f), new Color(1f, 0.2f, 0.2f), t);

            // Бодрость рыбы: полоса тает по мере усталости (синяя → бледная).
            float st = Mathf.Clamp01(fc.FishStamina01);
            staminaFill.sizeDelta = new Vector2(barWidth * st, barHeight * 0.5f);
            staminaImage.color = Color.Lerp(new Color(0.5f, 0.7f, 0.85f), new Color(0.3f, 0.45f, 0.6f), st);

            // Подпись: вид рыбы и прочность лески.
            string fish = fc.CurrentFish != null ? fc.CurrentFish.fishName : "Рыба";
            barLabel.text = $"{fish}   ·   леска {fc.lineStrengthKg:0.#} кг";

            // Точная подсказка по новой модели: опасно тянуть, когда тяга ≈ прочности.
            if (!fc.SafeToReel)
            {
                hint.text = "Рыба сильна — НЕ тяни, измотай (отпусти ЛКМ)";
                hint.color = new Color(1f, 0.5f, 0.3f);
            }
            else
            {
                hint.text = "Можно тащить (зажми ЛКМ)";
                hint.color = new Color(0.6f, 1f, 0.6f);
            }
        }

        // Панель трофея — пока показываем улов (3D-модель рисует контроллер перед камерой).
        bool caught = fc.State == FishingState.Caught;
        if (trophyPanel.gameObject.activeSelf != caught)
            trophyPanel.gameObject.SetActive(caught);
        if (caught && fc.CurrentFish != null)
        {
            trophyText.text = $"{fc.CurrentFish.fishName}\n" +
                              $"{fc.HookedFishWeight:0.00} кг   ·   {fc.HookedFishLength:0} см\n" +
                              $"Ценность: {fc.CurrentFish.GetValue(fc.HookedFishWeight)} ₽\n" +
                              $"<color=#cccccc>ЛКМ — продолжить</color>";
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  Сборка uGUI из кода
    // ─────────────────────────────────────────────────────────────────────────

    void BuildUI()
    {
        // Корневой Canvas: Screen Space - Overlay, масштабируется под разрешение.
        var canvasGO = new GameObject("FishingHUD_Canvas",
            typeof(Canvas), typeof(CanvasScaler));
        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        // GraphicRaycaster не добавляем: HUD некликабельный, не должен ловить ввод.

        // Всплывающая подсказка сверху по центру.
        message = MakeText("Message", canvasGO.transform, 40, TextAnchor.MiddleCenter);
        var mr = message.rectTransform;
        mr.anchorMin = mr.anchorMax = new Vector2(0.5f, 1f);
        mr.pivot = new Vector2(0.5f, 1f);
        mr.anchoredPosition = new Vector2(0f, -120f);
        mr.sizeDelta = new Vector2(1200f, 80f);
        message.text = "";

        // Полоса натяжения снизу по центру.
        barRoot = MakePanel("TensionBar", canvasGO.transform, new Color(0f, 0f, 0f, 0.45f));
        barRoot.anchorMin = barRoot.anchorMax = new Vector2(0.5f, 0f);
        barRoot.pivot = new Vector2(0.5f, 0f);
        barRoot.anchoredPosition = new Vector2(0f, 90f);
        barRoot.sizeDelta = new Vector2(barWidth, barHeight);

        // Заполнение полосы: прижато к левому краю, ширина = натяжение.
        var fillGO = new GameObject("Fill", typeof(Image));
        fillRect = fillGO.GetComponent<RectTransform>();
        fillRect.SetParent(barRoot, false);
        fillRect.anchorMin = fillRect.anchorMax = new Vector2(0f, 0.5f);
        fillRect.pivot = new Vector2(0f, 0.5f);
        fillRect.anchoredPosition = Vector2.zero;
        fillRect.sizeDelta = new Vector2(0f, barHeight);
        fillImage = fillGO.GetComponent<Image>();
        fillImage.color = new Color(0.3f, 1f, 0.3f);

        // Полоса бодрости рыбы — тонкая, прямо НАД полосой натяжения (фон + заполнение).
        var stBg = MakePanel("StaminaBg", barRoot, new Color(0f, 0f, 0f, 0.4f));
        stBg.anchorMin = stBg.anchorMax = new Vector2(0.5f, 1f);
        stBg.pivot = new Vector2(0.5f, 0f);
        stBg.anchoredPosition = new Vector2(0f, 6f);
        stBg.sizeDelta = new Vector2(barWidth, barHeight * 0.5f);
        var stFillGO = new GameObject("StaminaFill", typeof(Image));
        staminaFill = stFillGO.GetComponent<RectTransform>();
        staminaFill.SetParent(stBg, false);
        staminaFill.anchorMin = staminaFill.anchorMax = new Vector2(0f, 0.5f);
        staminaFill.pivot = new Vector2(0f, 0.5f);
        staminaFill.anchoredPosition = Vector2.zero;
        staminaFill.sizeDelta = new Vector2(0f, barHeight * 0.5f);
        staminaImage = stFillGO.GetComponent<Image>();
        staminaImage.color = new Color(0.5f, 0.7f, 0.85f);

        // Подпись над полосами: вид рыбы · прочность лески.
        barLabel = MakeText("BarLabel", barRoot, 22, TextAnchor.LowerCenter);
        var bl = barLabel.rectTransform;
        bl.anchorMin = bl.anchorMax = new Vector2(0.5f, 1f);
        bl.pivot = new Vector2(0.5f, 0f);
        bl.anchoredPosition = new Vector2(0f, 22f);
        bl.sizeDelta = new Vector2(barWidth, 28f);
        barLabel.color = new Color(0.9f, 0.95f, 1f);

        // Подсказка под полосой.
        hint = MakeText("Hint", canvasGO.transform, 24, TextAnchor.MiddleCenter);
        var hr = hint.rectTransform;
        hr.anchorMin = hr.anchorMax = new Vector2(0.5f, 0f);
        hr.pivot = new Vector2(0.5f, 0f);
        hr.anchoredPosition = new Vector2(0f, 60f);
        hr.sizeDelta = new Vector2(600f, 30f);
        // hint живёт внутри barRoot-видимости — прячем вместе с полосой:
        hint.transform.SetParent(barRoot, true);
        hr.anchoredPosition = new Vector2(0f, -28f); // чуть ниже полосы

        barRoot.gameObject.SetActive(false); // показывается только в Fighting

        // Панель трофея: подписи под 3D-моделью улова (модель рисует контроллер перед камерой).
        trophyPanel = MakePanel("TrophyPanel", canvasGO.transform, new Color(0f, 0f, 0f, 0.55f));
        trophyPanel.anchorMin = trophyPanel.anchorMax = new Vector2(0.5f, 0f);
        trophyPanel.pivot = new Vector2(0.5f, 0f);
        trophyPanel.anchoredPosition = new Vector2(0f, 60f);
        trophyPanel.sizeDelta = new Vector2(760f, 200f);

        trophyText = MakeText("TrophyText", trophyPanel, 34, TextAnchor.MiddleCenter);
        var tt = trophyText.rectTransform;
        tt.anchorMin = Vector2.zero; tt.anchorMax = Vector2.one;          // растянуть по панели
        tt.offsetMin = new Vector2(20f, 16f); tt.offsetMax = new Vector2(-20f, -16f);
        trophyText.color = new Color(0.5f, 1f, 0.55f);

        trophyPanel.gameObject.SetActive(false); // показывается только в Caught
    }

    Text MakeText(string name, Transform parent, int size, TextAnchor anchor)
    {
        var go = new GameObject(name, typeof(Text));
        go.transform.SetParent(parent, false);
        var t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = anchor;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.color = Color.white;
        // Лёгкая тень для читаемости поверх воды/неба.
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
}
