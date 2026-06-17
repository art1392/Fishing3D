using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Цикл времени суток. Висит на Directional Light: вращает солнце и анимирует цвет/яркость
/// света, ambient и цвет тумана по времени суток (0..1: 0/1 — полночь, 0.25 — рассвет,
/// 0.5 — полдень, 0.75 — закат). Старт в полдень — текущий вид сцены сохраняется при t=0.5.
/// Ночь не делаем чёрной (пол яркости/ambient). Градиенты/кривые заданы в коде.
///
/// Дополнительно ведёт пост-обработку (Volume): тёплый White Balance на рассвете/закате,
/// холодный и слегка притемнённый — ночью. Работает с volume.profile (RUNTIME-копией!) —
/// ассет GlobalVolumeProfile не модифицируется (правки SO-ассета пережили бы выход из Play).
///
/// Влияет на клёв через BiteDelayMultiplier (рассвет/закат — лучше, ночь — хуже); читает FishSchool.
/// </summary>
[RequireComponent(typeof(Light))]
public class DayNightCycle : MonoBehaviour
{
    [Header("Время")]
    [Range(0f, 1f)] public float timeOfDay = 0.5f;   // старт — полдень
    [Tooltip("Длительность полных суток, секунд.")]
    public float dayLengthSeconds = 300f;
    public bool running = true;

    [Header("Солнце")]
    [Tooltip("Азимут солнца (поворот по Y), градусы.")]
    public float sunYaw = 170f;
    [Tooltip("Яркость направленного света по времени суток.")]
    public AnimationCurve intensityOverDay;
    [Tooltip("Цвет света по времени суток.")]
    public Gradient lightColor;
    [Tooltip("Ambient (общая подсветка) по времени суток.")]
    public Gradient ambientColor;
    [Tooltip("Цвет тумана по времени суток.")]
    public Gradient fogColor;

    public float TimeOfDay => timeOfDay;
    /// <summary>true — сейчас «ночь» (солнце под горизонтом).</summary>
    public bool IsNight => timeOfDay < 0.22f || timeOfDay > 0.78f;

    [Header("Пост-обработка (рассвет/закат/ночь)")]
    [Tooltip("Тёплый сдвиг White Balance на рассвете/закате.")]
    public float warmTemperature = 26f;
    [Tooltip("Холодный сдвиг ночью.")]
    public float nightTemperature = -14f;
    [Tooltip("Притемнение экспозиции ночью (поверх базовой).")]
    public float nightExposureDip = 0.35f;

    private Light sun;
    private WhiteBalance whiteBal;
    private ColorAdjustments colorAdj;
    private float baseExposure;

    void Awake()
    {
        sun = GetComponent<Light>();
        EnsureDefaults();
        // Восстановить время суток из сейва (SaveSystem грузится раньше — DefaultExecutionOrder -100).
        if (SaveSystem.Instance != null && !SaveSystem.Instance.FreshSave)
            timeOfDay = Mathf.Repeat(SaveSystem.Instance.Data.timeOfDay, 1f);
        Apply();
    }

    void Start()
    {
        // Volume к Start уже существует. profile (не sharedProfile!) — runtime-клон.
        var vol = Object.FindFirstObjectByType<Volume>();
        if (vol != null && vol.profile != null)
        {
            var prof = vol.profile;
            if (!prof.TryGet(out whiteBal)) whiteBal = prof.Add<WhiteBalance>(true);
            if (prof.TryGet(out colorAdj)) baseExposure = colorAdj.postExposure.value;
        }
    }

    void Update()
    {
        if (running && dayLengthSeconds > 0.1f)
        {
            timeOfDay += Time.deltaTime / dayLengthSeconds;
            timeOfDay -= Mathf.Floor(timeOfDay); // зациклить в [0,1)
        }
        // Держим актуальное время в сейве (в памяти; на диск — при ближайшем Save()/выходе).
        if (SaveSystem.Instance != null) SaveSystem.Instance.Data.timeOfDay = timeOfDay;
        Apply();
    }

    void Apply()
    {
        if (sun == null) sun = GetComponent<Light>();
        // Вращение: t=0.25 → солнце на горизонте (восход), 0.5 → зенит, 0.75 → закат.
        transform.rotation = Quaternion.Euler(timeOfDay * 360f - 90f, sunYaw, 0f);
        sun.intensity = Mathf.Max(0f, intensityOverDay.Evaluate(timeOfDay));
        sun.color = lightColor.Evaluate(timeOfDay);

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = ambientColor.Evaluate(timeOfDay);
        RenderSettings.fogColor = fogColor.Evaluate(timeOfDay);

        // Пост-обработка: золотой час у горизонта, холод и притемнение ночью.
        if (whiteBal != null)
        {
            float dHorizon = Mathf.Min(Mathf.Abs(timeOfDay - 0.25f), Mathf.Abs(timeOfDay - 0.75f));
            float warmth = Mathf.Lerp(warmTemperature, 0f, Mathf.InverseLerp(0f, 0.09f, dHorizon));
            // Глубина ночи: насколько время зашло за границы дня (0.22..0.78).
            float nd = timeOfDay < 0.22f ? 0.22f - timeOfDay
                     : timeOfDay > 0.78f ? timeOfDay - 0.78f : 0f;
            float night01 = Mathf.InverseLerp(0f, 0.06f, nd);
            whiteBal.temperature.Override(warmth + nightTemperature * night01);
            if (colorAdj != null)
                colorAdj.postExposure.Override(baseExposure - nightExposureDip * night01);
        }
    }

    /// <summary>Множитель задержки клёва от времени суток: рассвет/закат — лучше (×0.7), ночь — хуже.</summary>
    public float BiteDelayMultiplier
    {
        get
        {
            float d = Mathf.Min(Mathf.Abs(timeOfDay - 0.25f), Mathf.Abs(timeOfDay - 0.75f)); // 0 у рассвета/заката
            float mult = Mathf.Lerp(0.7f, 1.15f, Mathf.InverseLerp(0f, 0.25f, d));
            if (IsNight) mult *= 1.3f;
            return mult;
        }
    }

    /// <summary>Установить время мгновенно (для отладки/будильника).</summary>
    public void SetTime(float t) { timeOfDay = Mathf.Repeat(t, 1f); Apply(); }

    // Кривая/градиенты задаются в коде БЕЗУСЛОВНО: при добавлении компонента через MCP
    // Unity сериализует Gradient как дефолтный БЕЛЫЙ (2 ключа), и проверка «пусто» не помогает.
    void EnsureDefaults()
    {
        {
            intensityOverDay = new AnimationCurve(
                new Keyframe(0.00f, 0.05f), new Keyframe(0.22f, 0.05f),
                new Keyframe(0.30f, 0.7f), new Keyframe(0.50f, 1.2f), new Keyframe(0.70f, 0.7f),
                new Keyframe(0.78f, 0.05f), new Keyframe(1.00f, 0.05f));
        }

        {
            lightColor = new Gradient();
            lightColor.SetKeys(
                new[] {
                    new GradientColorKey(new Color(0.25f, 0.32f, 0.55f), 0.00f), // ночь — холодный
                    new GradientColorKey(new Color(1.0f, 0.55f, 0.32f), 0.25f),  // рассвет — тёплый
                    new GradientColorKey(new Color(1.0f, 0.96f, 0.86f), 0.50f),  // полдень — белый
                    new GradientColorKey(new Color(1.0f, 0.5f, 0.28f), 0.75f),   // закат
                    new GradientColorKey(new Color(0.25f, 0.32f, 0.55f), 1.00f), // ночь
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        }

        {
            ambientColor = new Gradient();
            ambientColor.SetKeys(
                new[] {
                    new GradientColorKey(new Color(0.07f, 0.09f, 0.16f), 0.00f), // ночь — тёмно-синий (не чёрный)
                    new GradientColorKey(new Color(0.35f, 0.34f, 0.34f), 0.25f),
                    new GradientColorKey(new Color(0.55f, 0.56f, 0.58f), 0.50f), // день
                    new GradientColorKey(new Color(0.34f, 0.31f, 0.30f), 0.75f),
                    new GradientColorKey(new Color(0.07f, 0.09f, 0.16f), 1.00f),
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        }

        {
            fogColor = new Gradient();
            fogColor.SetKeys(
                new[] {
                    new GradientColorKey(new Color(0.10f, 0.13f, 0.22f), 0.00f),
                    new GradientColorKey(new Color(0.75f, 0.70f, 0.68f), 0.25f),
                    new GradientColorKey(new Color(0.78f, 0.84f, 0.92f), 0.50f),
                    new GradientColorKey(new Color(0.72f, 0.62f, 0.58f), 0.75f),
                    new GradientColorKey(new Color(0.10f, 0.13f, 0.22f), 1.00f),
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        }
    }
}
