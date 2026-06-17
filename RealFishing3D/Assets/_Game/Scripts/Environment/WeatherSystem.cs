using UnityEngine;

/// <summary>
/// Погода: периодически меняет состояние (ясно/облачно/дождь/туман), управляет туманом
/// (RenderSettings), дождём (ParticleSystem из кода над игроком) и затемнением солнца.
/// Затемнение применяется в LateUpdate — ПОСЛЕ DayNightCycle.Update (тот ставит базовую
/// яркость), поэтому множитель не конфликтует с циклом суток.
///
/// Влияет на клёв через BiteDelayMultiplier (дождь/облачно — клюёт лучше).
/// </summary>
public class WeatherSystem : MonoBehaviour
{
    public enum Weather { Clear, Cloudy, Rain, Fog }

    [Header("Смена погоды")]
    public bool autoChange = true;
    public float minWeatherSeconds = 40f;
    public float maxWeatherSeconds = 90f;
    [Tooltip("Веса случайного выбора: ясно/облачно/дождь/туман.")]
    public float wClear = 4f, wCloudy = 2.5f, wRain = 1.5f, wFog = 1f;

    [Header("Туман (плотность ExponentialSquared)")]
    public float densityClear = 0.002f, densityCloudy = 0.006f, densityRain = 0.012f, densityFog = 0.03f;
    [Header("Затемнение солнца (множитель яркости)")]
    public float sunClear = 1f, sunCloudy = 0.6f, sunRain = 0.45f, sunFog = 0.7f;

    [Header("Энергия волн (множитель WaveProfile на WaterSurface)")]
    public float waveClear = 0.6f, waveCloudy = 1f, waveRain = 1.4f, waveFog = 0.3f;

    public Weather Current { get; private set; } = Weather.Clear;
    public string CurrentName => Localize(Current);

    /// <summary>Множитель задержки клёва от погоды (<1 — клюёт быстрее).</summary>
    public float BiteDelayMultiplier
    {
        get
        {
            switch (Current)
            {
                case Weather.Cloudy: return 0.85f;
                case Weather.Rain: return 0.7f;
                case Weather.Fog: return 0.9f;
                default: return 1f;
            }
        }
    }

    private Light sun;
    private Transform player;
    private ParticleSystem rain;
    private float changeTimer;
    private float curDensity, targetDensity, curSun, targetSun;
    private float curWave = 0.6f, targetWave = 0.6f;

    void Start()
    {
        var dn = Object.FindFirstObjectByType<DayNightCycle>();
        sun = dn != null ? dn.GetComponent<Light>() : null;
        if (sun == null) sun = RenderSettings.sun;
        var pl = GameObject.Find("Player");
        if (pl) player = pl.transform;

        BuildRain();

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;

        // Восстановить погоду из сейва (иначе — ясно по умолчанию).
        Weather initial = Weather.Clear;
        if (SaveSystem.Instance != null && !SaveSystem.Instance.FreshSave)
            initial = (Weather)Mathf.Clamp(SaveSystem.Instance.Data.weather, 0, 3);
        SetWeather(initial, instant: true);
        changeTimer = Random.Range(minWeatherSeconds, maxWeatherSeconds);
    }

    void Update()
    {
        if (autoChange)
        {
            changeTimer -= Time.deltaTime;
            if (changeTimer <= 0f)
            {
                SetWeather(PickWeather(), instant: false);
                changeTimer = Random.Range(minWeatherSeconds, maxWeatherSeconds);
            }
        }

        // Плавные переходы тумана.
        curDensity = Mathf.MoveTowards(curDensity, targetDensity, 0.02f * Time.deltaTime);
        RenderSettings.fogDensity = curDensity;
        curSun = Mathf.MoveTowards(curSun, targetSun, 1.5f * Time.deltaTime);

        // Волнение воды раскачивается/стихает медленно, как настоящий ветер.
        curWave = Mathf.MoveTowards(curWave, targetWave, 0.15f * Time.deltaTime);
        if (WaterSurface.Instance) WaterSurface.Instance.energy = curWave;

        // Дождь следует за игроком (эмиттер над головой).
        if (rain != null && player != null)
            rain.transform.position = player.position + Vector3.up * 12f;
    }

    void LateUpdate()
    {
        // Затемняем солнце ПОСЛЕ DayNightCycle (он выставил базовую яркость в Update).
        if (sun != null) sun.intensity *= curSun;
    }

    public void SetWeather(Weather w, bool instant)
    {
        Current = w;
        if (SaveSystem.Instance != null) SaveSystem.Instance.Data.weather = (int)w;
        switch (w)
        {
            case Weather.Clear: targetDensity = densityClear; targetSun = sunClear; targetWave = waveClear; break;
            case Weather.Cloudy: targetDensity = densityCloudy; targetSun = sunCloudy; targetWave = waveCloudy; break;
            case Weather.Rain: targetDensity = densityRain; targetSun = sunRain; targetWave = waveRain; break;
            case Weather.Fog: targetDensity = densityFog; targetSun = sunFog; targetWave = waveFog; break;
        }
        if (instant) { curDensity = targetDensity; curSun = targetSun; curWave = targetWave; RenderSettings.fogDensity = curDensity; }

        bool wantRain = (w == Weather.Rain);
        if (rain != null)
        {
            var em = rain.emission; em.enabled = wantRain;
            if (wantRain && !rain.isPlaying) rain.Play();
            if (!wantRain && rain.isPlaying) rain.Stop();
        }
    }

    Weather PickWeather()
    {
        float total = wClear + wCloudy + wRain + wFog;
        float r = Random.Range(0f, total);
        if ((r -= wClear) <= 0f) return Weather.Clear;
        if ((r -= wCloudy) <= 0f) return Weather.Cloudy;
        if ((r -= wRain) <= 0f) return Weather.Rain;
        return Weather.Fog;
    }

    static string Localize(Weather w)
    {
        switch (w)
        {
            case Weather.Cloudy: return "Облачно";
            case Weather.Rain: return "Дождь";
            case Weather.Fog: return "Туман";
            default: return "Ясно";
        }
    }

    void BuildRain()
    {
        var go = new GameObject("Rain");
        go.transform.SetParent(transform);
        rain = go.AddComponent<ParticleSystem>();

        var main = rain.main;
        main.startLifetime = 1.2f;
        main.startSpeed = 22f;
        main.startSize = 0.022f;
        main.startColor = new Color(0.78f, 0.85f, 0.97f, 0.32f); // прозрачнее, менее «синие»
        main.maxParticles = 4000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1.4f;
        main.playOnAwake = false;

        var em = rain.emission;
        em.rateOverTime = 1500f; // гуще
        em.enabled = false;

        var shape = rain.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(36f, 0.1f, 36f); // площадь дождя вокруг игрока
        shape.rotation = new Vector3(0f, 0f, 0f);

        // Капли летят вниз.
        var vel = rain.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.y = new ParticleSystem.MinMaxCurve(-18f);

        var r = rain.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.025f;   // короче струи
        r.lengthScale = 1.5f;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        mat.color = new Color(0.78f, 0.85f, 0.97f, 0.32f);
        r.material = mat;
    }
}
