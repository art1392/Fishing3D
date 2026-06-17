using UnityEngine;

/// <summary>
/// Молнии и гром во время дождя. Вспышка — кратковременное усиление ambient (с мерцанием
/// в 2–3 удара), применяется в LateUpdate ПОСЛЕ DayNightCycle/WeatherSystem (иначе те
/// перетрут ambient своим значением). Гром — синтезированный раскат, отложенный на 0.4–3 с
/// после вспышки (звук медленнее света); громче и резче при близкой молнии.
/// Висит на GameSystems рядом с WeatherSystem. Звук — собственный AudioSource.
/// </summary>
[DefaultExecutionOrder(100)] // позже DayNightCycle/WeatherSystem (ambient выставляется в их Update/LateUpdate)
public class LightningSystem : MonoBehaviour
{
    [Header("Частота (во время дождя)")]
    public float minInterval = 9f;
    public float maxInterval = 26f;

    [Header("Вспышка")]
    public Color flashColor = new Color(0.85f, 0.9f, 1f);
    [Tooltip("Сила подмешивания вспышки к ambient (0..1).")]
    [Range(0f, 1f)] public float flashStrength = 0.9f;
    public float flashDuration = 0.38f;

    [Header("Гром")]
    public float thunderMinDelay = 0.4f;
    public float thunderMaxDelay = 3f;
    [Range(0f, 1f)] public float volume = 0.8f;

    private WeatherSystem weather;
    private AudioSource thunderSrc;
    private AudioClip thunderClip;

    private float strikeTimer;
    private float flashTimer;       // >0 пока идёт вспышка
    private float thunderTimer = -1f; // отсчёт до раската
    private float pendingThunderVol;
    private float pendingThunderPitch;

    void Start()
    {
        weather = Object.FindFirstObjectByType<WeatherSystem>();
        thunderSrc = gameObject.AddComponent<AudioSource>();
        thunderSrc.playOnAwake = false;
        thunderSrc.spatialBlend = 0f; // 2D
        thunderClip = MakeThunder("sfx_thunder", 2.6f);
        strikeTimer = Random.Range(minInterval, maxInterval);
    }

    bool IsStorm => weather != null && weather.Current == WeatherSystem.Weather.Rain;

    void Update()
    {
        // Планировщик ударов — только в дождь.
        if (IsStorm)
        {
            strikeTimer -= Time.deltaTime;
            if (strikeTimer <= 0f)
            {
                Strike();
                strikeTimer = Random.Range(minInterval, maxInterval);
            }
        }

        if (flashTimer > 0f) flashTimer -= Time.deltaTime;

        if (thunderTimer > 0f)
        {
            thunderTimer -= Time.deltaTime;
            if (thunderTimer <= 0f)
            {
                thunderSrc.pitch = pendingThunderPitch;
                thunderSrc.PlayOneShot(thunderClip, pendingThunderVol);
            }
        }
    }

    void Strike()
    {
        flashTimer = flashDuration;
        // «Расстояние» до молнии → задержка грома и его громкость/тон.
        float delay = Random.Range(thunderMinDelay, thunderMaxDelay);
        float near = 1f - Mathf.InverseLerp(thunderMinDelay, thunderMaxDelay, delay); // 1 близко, 0 далеко
        thunderTimer = delay;
        pendingThunderVol = volume * Mathf.Lerp(0.35f, 1f, near);
        pendingThunderPitch = Mathf.Lerp(0.7f, 1.05f, near); // дальний гром ниже/глуше
    }

    void LateUpdate()
    {
        if (flashTimer <= 0f) return;
        // Огибающая вспышки: резкий главный удар (экспоненциальный спад — кадронезависимо,
        // в отличие от узких пиков, которые проскакивали между кадрами) + вторичный отблеск.
        float u = 1f - flashTimer / Mathf.Max(0.01f, flashDuration); // 0→1
        float b = Mathf.Exp(-u * 7f) + 0.55f * Mathf.Exp(-Mathf.Abs(u - 0.28f) * 16f);
        float amt = Mathf.Clamp01(b) * flashStrength;
        // Подмешиваем вспышку к уже выставленному (DayNightCycle/WeatherSystem) ambient.
        RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, flashColor, amt);
    }

    // ─── синтез раската грома ───
    const int SR = 44100;
    AudioClip MakeThunder(string name, float dur)
    {
        int n = Mathf.Max(1, (int)(SR * dur));
        var data = new float[n];
        float lp = 0f, lp2 = 0f;
        // 1–2 резких «трещины» в начале + длинный низкий рокот.
        float crack1 = Random.Range(0.0f, 0.05f);
        float crack2 = Random.Range(0.15f, 0.35f);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            float white = Random.value * 2f - 1f;
            lp += (white - lp) * 0.05f;        // глубокий рокот
            lp2 += (white - lp2) * 0.22f;      // средний гул
            float rumble = (lp * 0.7f + lp2 * 0.3f);
            // огибающая: общий спад + всплески у трещин
            float env = Mathf.Exp(-t * 1.1f);
            env += 0.8f * Mathf.Exp(-Mathf.Abs(t - crack1) * 60f);
            env += 0.5f * Mathf.Exp(-Mathf.Abs(t - crack2) * 30f);
            data[i] = Mathf.Clamp(rumble * env, -1f, 1f);
        }
        var c = AudioClip.Create(name, n, 1, SR, false);
        c.SetData(data, 0);
        return c;
    }
}
