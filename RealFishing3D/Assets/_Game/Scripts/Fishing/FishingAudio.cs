using UnityEngine;

/// <summary>
/// Звук рыбалки. Аудиоклипы СИНТЕЗИРУЮТСЯ в коде (без ассетов): всплеск приводнения,
/// треск катушки при подмотке, сигнал поклёвки, звон при поимке. Подписан на события
/// FishingController; катушку проигрывает, пока IsReeling. 2D-звук (spatialBlend=0).
/// </summary>
public class FishingAudio : MonoBehaviour
{
    [Range(0f, 1f)] public float volume = 0.7f;
    public float reelTickInterval = 0.11f;

    private FishingController fc;
    private WeatherSystem weather;
    private AudioSource sfx;     // разовые
    private AudioSource ratchet; // трещотка фрикциона (свой pitch)
    private AudioSource rain;    // луп дождя
    private AudioClip splash, bite, caught, reelTick, dragTick;
    private float reelTimer;
    private float dragTimer;

    void Start()
    {
        fc = Object.FindFirstObjectByType<FishingController>();
        weather = Object.FindFirstObjectByType<WeatherSystem>();

        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        sfx.spatialBlend = 0f; // 2D — слышно всегда

        // Трещотка — отдельный источник: повышенный pitch не трогает остальные звуки.
        ratchet = gameObject.AddComponent<AudioSource>();
        ratchet.playOnAwake = false;
        ratchet.spatialBlend = 0f;

        // Дождь — зацикленный шум, громкость ведётся погодой.
        rain = gameObject.AddComponent<AudioSource>();
        rain.spatialBlend = 0f;
        rain.loop = true;
        rain.volume = 0f;

        splash   = MakeNoise("sfx_splash", 0.45f, 9f, 1f);
        bite     = MakeChord("sfx_bite", new float[] { 880f, 1175f }, 0.16f, 12f, 0.5f);
        caught   = MakeArpeggio("sfx_caught", new float[] { 660f, 880f, 1320f }, 0.14f, 8f, 0.5f);
        reelTick = MakeNoise("sfx_reel", 0.05f, 40f, 0.5f);
        dragTick = MakeNoise("sfx_drag", 0.035f, 70f, 0.85f);
        rain.clip = MakeRainLoop("sfx_rain", 2f, 0.5f);
        rain.Play();

        if (fc != null)
        {
            fc.WaterImpact += OnSplash;
            fc.OnBite += OnBite;
            fc.FishCaught += OnCaught;
        }
    }

    void OnDestroy()
    {
        if (fc != null)
        {
            fc.WaterImpact -= OnSplash;
            fc.OnBite -= OnBite;
            fc.FishCaught -= OnCaught;
        }
    }

    void OnSplash(Vector3 _) => sfx.PlayOneShot(splash, volume);
    void OnBite() => sfx.PlayOneShot(bite, volume);
    void OnCaught(FishData f, float kg) => sfx.PlayOneShot(caught, volume);

    void Update()
    {
        // Треск катушки при подмотке (Floating-подмотка или вываживание).
        if (fc != null && fc.IsReeling)
        {
            reelTimer -= Time.deltaTime;
            if (reelTimer <= 0f) { sfx.PlayOneShot(reelTick, volume * 0.6f); reelTimer = reelTickInterval; }
        }
        else reelTimer = 0f;

        // ТРЕЩОТКА ФРИКЦИОНА: рыба рвётся и стравливает леску — главный звук вываживания.
        // Чем выше натяжение, тем чаще тики (фрикцион «верещит» на грани).
        if (fc != null && fc.State == FishingState.Fighting && fc.FishSurging)
        {
            dragTimer -= Time.deltaTime;
            if (dragTimer <= 0f)
            {
                ratchet.pitch = Random.Range(1.45f, 1.65f);
                ratchet.PlayOneShot(dragTick, volume * 0.85f);
                dragTimer = Mathf.Lerp(0.11f, 0.045f, fc.LineTension);
            }
        }
        else dragTimer = 0f;

        // Дождь: громкость плавно следует за погодой.
        if (rain != null)
        {
            float target = (weather != null && weather.Current == WeatherSystem.Weather.Rain)
                ? 0.4f * volume : 0f;
            rain.volume = Mathf.MoveTowards(rain.volume, target, 0.25f * Time.deltaTime);
            // Страховка: луп мог не стартануть в Start (клип/DSP не готовы) — поднимаем при нужде.
            if (rain.volume > 0.001f && !rain.isPlaying) rain.Play();
        }
    }

    // ─── синтез ───
    const int SR = 44100;

    AudioClip MakeNoise(string name, float dur, float decay, float amp)
    {
        int n = Mathf.Max(1, (int)(SR * dur));
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            float env = Mathf.Exp(-t * decay);
            data[i] = (Random.value * 2f - 1f) * env * amp;
        }
        var c = AudioClip.Create(name, n, 1, SR, false);
        c.SetData(data, 0);
        return c;
    }

    /// <summary>
    /// Бесшовный луп дождя: белый шум через one-pole lowpass (мягкий «шелест»),
    /// конец кроссфейдится с началом — стык не слышен.
    /// </summary>
    AudioClip MakeRainLoop(string name, float dur, float amp)
    {
        int n = Mathf.Max(1, (int)(SR * dur));
        int fade = SR / 10; // 0.1 с кроссфейда
        var raw = new float[n + fade];
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            float white = Random.value * 2f - 1f;
            lp += (white - lp) * 0.10f;   // низкий «гул» ливня
            lp2 += (white - lp2) * 0.45f; // верхний «шелест» капель
            raw[i] = (lp * 0.6f + lp2 * 0.4f) * amp;
        }
        var data = new float[n];
        for (int i = 0; i < n; i++) data[i] = raw[i];
        for (int i = 0; i < fade; i++) // голова = смесь головы и хвоста
        {
            float u = i / (float)fade;
            data[i] = raw[n + i] * (1f - u) + raw[i] * u;
        }
        var c = AudioClip.Create(name, n, 1, SR, false);
        c.SetData(data, 0);
        return c;
    }

    AudioClip MakeChord(string name, float[] freqs, float dur, float decay, float amp)
    {
        int n = Mathf.Max(1, (int)(SR * dur));
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            float env = Mathf.Exp(-t * decay);
            float s = 0f;
            for (int f = 0; f < freqs.Length; f++) s += Mathf.Sin(2f * Mathf.PI * freqs[f] * t);
            data[i] = (s / freqs.Length) * env * amp;
        }
        var c = AudioClip.Create(name, n, 1, SR, false);
        c.SetData(data, 0);
        return c;
    }

    AudioClip MakeArpeggio(string name, float[] freqs, float noteDur, float decay, float amp)
    {
        int per = Mathf.Max(1, (int)(SR * noteDur));
        int n = per * freqs.Length;
        var data = new float[n];
        for (int k = 0; k < freqs.Length; k++)
            for (int i = 0; i < per; i++)
            {
                float t = i / (float)SR;
                float env = Mathf.Exp(-t * decay);
                data[k * per + i] = Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * env * amp;
            }
        var c = AudioClip.Create(name, n, 1, SR, false);
        c.SetData(data, 0);
        return c;
    }
}
