using System.Collections;
using UnityEngine;

/// <summary>
/// Эффекты воды: всплеск (ParticleSystem) при приводнении поплавка и расходящиеся
/// кольца ряби (процедурный LineRenderer). Слушает FishingController.WaterImpact,
/// плюс лёгкая периодическая рябь, пока поплавок плавает.
/// Всё процедурно, без ассетов.
/// </summary>
public class WaterEffects : MonoBehaviour
{
    [Header("Splash (всплеск)")]
    public int splashCount = 40;
    public float splashSpeed = 2.2f;
    public float splashSize = 0.05f;
    public float splashLifetime = 0.6f;

    [Header("Ripple (рябь)")]
    public float rippleMaxRadius = 0.7f;
    public float rippleDuration = 1.3f;
    [Range(8, 64)] public int rippleSegments = 32;
    public float rippleWidth = 0.02f;
    public Color rippleColor = new Color(0.9f, 0.95f, 1f, 0.55f);

    [Header("Floating (фоновая рябь)")]
    public float floatingRippleInterval = 2.5f;

    [Header("Rain (рябь от капель дождя)")]
    [Tooltip("Сколько колец ряби в секунду рисует дождь на воде вокруг игрока.")]
    public float rainRipplesPerSecond = 14f;
    [Tooltip("Радиус зоны дождевой ряби вокруг игрока, м.")]
    public float rainRippleRadius = 22f;

    private FishingController fishing;
    private WeatherSystem weather;
    private ParticleSystem splash;
    private Material rippleMat;
    private float floatTimer;
    private float rainAccum;
    private int waterMask;

    void Start()
    {
        fishing = Object.FindFirstObjectByType<FishingController>();
        if (fishing != null) fishing.WaterImpact += OnWaterImpact;
        weather = Object.FindFirstObjectByType<WeatherSystem>();
        waterMask = LayerMask.GetMask("Water");

        BuildSplash();

        rippleMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        rippleMat.SetFloat("_Surface", 1); // transparent
        rippleMat.color = rippleColor;
    }

    void OnDestroy()
    {
        if (fishing != null) fishing.WaterImpact -= OnWaterImpact;
    }

    void BuildSplash()
    {
        var go = new GameObject("Splash");
        go.transform.SetParent(transform);
        splash = go.AddComponent<ParticleSystem>();

        var main = splash.main;
        main.startLifetime = splashLifetime;
        main.startSpeed = splashSpeed;
        main.startSize = splashSize;
        main.gravityModifier = 2.5f;
        main.maxParticles = 300;
        main.playOnAwake = false;
        main.startColor = new Color(0.85f, 0.92f, 1f, 0.9f);

        var emission = splash.emission;
        emission.enabled = false; // эмитим вручную по событию

        var shape = splash.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 28f;
        shape.radius = 0.05f;

        var r = splash.GetComponent<ParticleSystemRenderer>();
        var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        mat.color = Color.white;
        r.material = mat;
    }

    /// <summary>Лёгкий всплеск + кольцо ряби в точке (для выхода рыбы на поверхность). scale 0..1.</summary>
    public void Splash(Vector3 pos, float scale = 0.5f)
    {
        if (splash)
        {
            splash.transform.position = pos;
            splash.transform.rotation = Quaternion.identity;
            splash.Emit(Mathf.RoundToInt(splashCount * Mathf.Clamp01(scale)));
        }
        StartCoroutine(RippleRing(pos, 0f, scale));
    }

    void OnWaterImpact(Vector3 pos)
    {
        if (splash)
        {
            splash.transform.position = pos;
            splash.transform.rotation = Quaternion.identity; // конус вверх
            splash.Emit(splashCount);
        }
        StartCoroutine(RippleRing(pos, 0f));
        StartCoroutine(RippleRing(pos, 0.18f)); // второе кольцо с задержкой
    }

    void Update()
    {
        // Лёгкая периодическая рябь, пока поплавок на воде.
        if (fishing != null && fishing.IsBobberOnWater)
        {
            floatTimer += Time.deltaTime;
            if (floatTimer >= floatingRippleInterval)
            {
                floatTimer = 0f;
                StartCoroutine(RippleRing(fishing.BobberPosition, 0f, 0.45f));
            }
        }
        else floatTimer = floatingRippleInterval; // чтобы первая рябь пошла сразу при следующем приводнении

        // Дождь рисует кольца по воде: случайные точки вокруг игрока, попавшие в слой Water.
        if (weather != null && weather.Current == WeatherSystem.Weather.Rain)
        {
            rainAccum += rainRipplesPerSecond * Time.deltaTime;
            while (rainAccum >= 1f)
            {
                rainAccum -= 1f;
                Vector2 rc = Random.insideUnitCircle * rainRippleRadius;
                Vector3 probe = transform.position + new Vector3(rc.x, 0f, rc.y);
                if (Physics.Raycast(probe + Vector3.up * 60f, Vector3.down, out var hit, 120f, waterMask))
                {
                    Vector3 p = hit.point;
                    if (WaterSurface.Instance) p.y = WaterSurface.Instance.HeightAt(p); // на волну
                    StartCoroutine(RippleRing(p, 0f, Random.Range(0.18f, 0.38f)));
                }
            }
        }
        else rainAccum = 0f;
    }

    // Расходящееся кольцо: радиус 0→max, альфа max→0.
    IEnumerator RippleRing(Vector3 center, float delay, float scale = 1f)
    {
        if (delay > 0f) yield return new WaitForSeconds(delay);

        var go = new GameObject("Ripple");
        go.transform.position = center;
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = true;
        lr.positionCount = rippleSegments;
        lr.material = rippleMat;
        lr.widthMultiplier = rippleWidth;

        float t = 0f;
        while (t < rippleDuration)
        {
            t += Time.deltaTime;
            float u = t / rippleDuration;
            float radius = Mathf.Lerp(0.05f, rippleMaxRadius * scale, Mathf.Sqrt(u)); // быстро в начале
            float alpha = (1f - u) * rippleColor.a;

            for (int i = 0; i < rippleSegments; i++)
            {
                float a = (i / (float)rippleSegments) * Mathf.PI * 2f;
                lr.SetPosition(i, center + new Vector3(Mathf.Cos(a) * radius, 0.01f, Mathf.Sin(a) * radius));
            }
            lr.startColor = lr.endColor = new Color(rippleColor.r, rippleColor.g, rippleColor.b, alpha);
            yield return null;
        }
        Destroy(go);
    }
}
