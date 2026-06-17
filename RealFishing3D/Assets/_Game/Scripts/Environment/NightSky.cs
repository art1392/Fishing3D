using UnityEngine;

/// <summary>
/// Звёздное небо + луна ночью. Создаёт большой «купол»-сферу (видимую изнутри, шейдер
/// Game/StarDome, аддитив) — она следует за позицией камеры (звёзды «на бесконечности»),
/// но НЕ за поворотом, так что небосвод неподвижен относительно мира и медленно вращается
/// сам по времени суток. Яркость звёзд ведёт DayNightCycle: днём 0, ночью — максимум.
/// Луна — эмиссивный диск напротив солнца, тоже виден только ночью.
/// </summary>
public class NightSky : MonoBehaviour
{
    [Tooltip("Радиус купола (должен охватывать сцену, меньше far-plane камеры).")]
    public float domeRadius = 600f;
    [Tooltip("Максимальная яркость звёзд в глухую ночь.")]
    public float maxBrightness = 1.1f;
    [Tooltip("Скорость вращения небосвода, град/сек (медленно).")]
    public float skyRotateSpeed = 0.3f;

    private Transform cam;
    private DayNightCycle dayNight;
    private Material starMat;
    private Transform dome, moon;
    private Renderer moonRend;
    private Light sun;
    private int idBrightness;
    private float spin;

    void Start()
    {
        var c = Camera.main; if (c) cam = c.transform;
        dayNight = Object.FindFirstObjectByType<DayNightCycle>();
        sun = dayNight ? dayNight.GetComponent<Light>() : RenderSettings.sun;
        idBrightness = Shader.PropertyToID("_Brightness");

        BuildDome();
        BuildMoon();
    }

    void BuildDome()
    {
        var sh = Shader.Find("Game/StarDome");
        starMat = new Material(sh);
        starMat.SetTexture("_BaseMap", LoadStarMap());
        starMat.SetFloat(idBrightness, 0f);

        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "StarDome";
        Destroy(go.GetComponent<Collider>());
        go.GetComponent<MeshRenderer>().sharedMaterial = starMat;
        go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        go.transform.localScale = Vector3.one * domeRadius * 2f;
        dome = go.transform;
    }

    void BuildMoon()
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Moon";
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(dome, false);
        go.transform.localScale = Vector3.one * 0.06f; // относительно купола
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", new Color(0.9f, 0.92f, 0.85f));
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", new Color(0.95f, 0.97f, 0.9f) * 2.2f);
        moonRend = go.GetComponent<MeshRenderer>();
        moonRend.sharedMaterial = m;
        moonRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        moon = go.transform;
    }

    Texture2D LoadStarMap()
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Terrain/Details/StarMap.png");
#else
        return null;
#endif
    }

    void LateUpdate()
    {
        if (cam == null) { var c = Camera.main; if (c) cam = c.transform; else return; }
        if (dome == null) return;

        // Купол следует за позицией камеры, вращается сам по себе (медленный ход неба).
        dome.position = cam.position;
        spin += skyRotateSpeed * Time.deltaTime;
        dome.rotation = Quaternion.Euler(0f, spin, 15f);

        // Ночной фактор: насколько время зашло за границы дня (0.22..0.78).
        float bright = 0f;
        if (dayNight != null)
        {
            float t = dayNight.timeOfDay;
            float nd = t < 0.22f ? 0.22f - t : (t > 0.78f ? t - 0.78f : 0f);
            bright = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.07f, nd)) * maxBrightness;
        }
        if (starMat != null) starMat.SetFloat(idBrightness, bright);

        // Луна — напротив солнца (когда солнце под горизонтом, луна над ним), видна ночью.
        if (moon != null)
        {
            bool show = bright > 0.02f;
            if (moonRend.enabled != show) moonRend.enabled = show;
            if (show && sun != null)
            {
                // Положение светила на небе = -light.forward (лучи идут ОТ него). Луна примерно
                // напротив солнца, т.е. со стороны, куда «светит» солнце снизу: +light.forward.
                Vector3 moonDir = sun.transform.forward;
                moon.position = cam.position + moonDir.normalized * (domeRadius * 0.92f);
            }
        }
    }
}
