using UnityEngine;

/// <summary>
/// Динамическая «живая» леска через Verlet-интеграцию.
/// Узлы-частицы между двумя концами (кончик удочки ↔ поплавок): каждый кадр
/// интегрируются под гравитацией и стягиваются констрейнтами к длине покоя.
/// Концы прибиты к заданным точкам. Рендер — в LineRenderer.
/// Управляется снаружи: SetEndpoints() каждый кадр, Snap() при телепорте конца.
/// </summary>
[DefaultExecutionOrder(20)] // LateUpdate ПОСЛЕ RodBend(5)/ProceduralRod(10): якорь — уже изогнутый кончик
[RequireComponent(typeof(LineRenderer))]
public class VerletLine : MonoBehaviour
{
    [Header("Rope")]
    [Range(3, 48)] public int nodeCount = 22;
    [Tooltip("Длина лески относительно прямого расстояния (1 = натянута, >1 = провисает).")]
    public float slack = 1.05f;

    [Header("Simulation")]
    public float gravity = -6f;
    [Range(0.8f, 1f)] public float damping = 0.96f;
    [Range(1, 40)] public int iterations = 18;
    [Tooltip("Кламп шага времени — защита от взрыва симуляции на лагах.")]
    public float maxStep = 0.04f;

    [Header("Ветер (надводные узлы)")]
    [Tooltip("Базовая сила ветра; умножается на энергию волнения (погоду). Направление — куда бежит первая волна профиля.")]
    public float windStrength = 0.8f;

    [Header("Вода (подводные узлы)")]
    [Tooltip("Доля гравитации под водой (мононить почти нейтральна — медленно тонет).")]
    [Range(0f, 1f)] public float underwaterGravity = 0.1f;
    [Tooltip("Дополнительное вязкое затухание под водой (за шаг).")]
    [Range(0.5f, 1f)] public float underwaterDamping = 0.9f;

    [Header("Натяжение (струна при вываживании)")]
    [Tooltip("0..1 — задаёт FishingController. Ближе к 1 леска визуально выпрямляется в струну.")]
    [Range(0f, 1f)] public float Tension01 = 0f;
    [Tooltip("Амплитуда «звона» натянутой лески, м.")]
    public float vibrationAmp = 0.006f;
    public float vibrationFreq = 60f;

    [Tooltip("Если задан — начало лески каждый кадр берётся отсюда (кончик удочки ПОСЛЕ изгиба).")]
    public Transform startAnchor;

    private LineRenderer lr;
    private Vector3[] pos;
    private Vector3[] prev;
    private Vector3[] renderPos;
    private Vector3 startPoint;
    private Vector3 endPoint;
    private bool ready;

    void Awake()
    {
        lr = GetComponent<LineRenderer>();
        lr.useWorldSpace = true;
    }

    /// <summary>Задать концы (вызывать каждый кадр). Первый вызов раскладывает узлы по прямой.</summary>
    public void SetEndpoints(Vector3 start, Vector3 end)
    {
        startPoint = start;
        endPoint = end;
        if (!ready) Snap(start, end);
    }

    /// <summary>Мгновенно разложить узлы по прямой между концами (без рывка симуляции).</summary>
    public void Snap(Vector3 start, Vector3 end)
    {
        startPoint = start;
        endPoint = end;
        if (pos == null || pos.Length != nodeCount)
        {
            pos = new Vector3[nodeCount];
            prev = new Vector3[nodeCount];
            renderPos = new Vector3[nodeCount];
        }
        for (int i = 0; i < nodeCount; i++)
        {
            float t = i / (float)(nodeCount - 1);
            pos[i] = Vector3.Lerp(start, end, t);
            prev[i] = pos[i];
        }
        ready = true;
    }

    // LateUpdate (а не Update): к этому моменту RodBend уже изогнул бланк,
    // и якорь startAnchor (кончик) стоит в окончательной позе кадра.
    void LateUpdate()
    {
        if (!ready) return;
        if (startAnchor) startPoint = startAnchor.position;
        Simulate(Mathf.Min(Time.deltaTime, maxStep));
        Render();
    }

    void Simulate(float dt)
    {
        Vector3 g = new Vector3(0f, gravity, 0f) * dt * dt;

        // Ветер: дует туда, куда бежит зыбь (первая волна профиля), сила — от энергии
        // погоды (штиль в туман, раздувает в дождь). Порывы — синус по узлу + время.
        var ws = WaterSurface.Instance;
        Vector3 windDir = Vector3.right;
        float windAmp = 0f;
        if (windStrength > 0.001f)
        {
            float energy = 1f;
            if (ws != null)
            {
                energy = ws.energy;
                if (ws.profile != null && ws.profile.waves.Length > 0)
                {
                    float rad = ws.profile.waves[0].directionDeg * Mathf.Deg2Rad;
                    windDir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                }
            }
            windAmp = windStrength * energy * dt * dt;
        }
        float t = Time.time;

        // Интеграция внутренних узлов (концы прибиты).
        for (int i = 1; i < nodeCount - 1; i++)
        {
            // Под водой леска почти нейтральна и вязнет; над водой — парусит на ветру.
            bool under = ws != null && pos[i].y < ws.HeightAt(pos[i]);
            float damp = under ? damping * underwaterDamping : damping;
            Vector3 accel = under
                ? g * underwaterGravity
                : g + windDir * (windAmp * (1f + 0.5f * Mathf.Sin(t * 1.7f + i * 0.9f)));

            Vector3 temp = pos[i];
            pos[i] += (pos[i] - prev[i]) * damp + accel;
            prev[i] = temp;
        }

        // Длина сегмента покоя — от текущего прямого расстояния (леска тянется за забросом).
        float rest = Vector3.Distance(startPoint, endPoint) * slack / (nodeCount - 1);

        // Итеративное стягивание к длине покоя.
        for (int k = 0; k < iterations; k++)
        {
            pos[0] = startPoint;
            pos[nodeCount - 1] = endPoint;
            for (int i = 0; i < nodeCount - 1; i++)
            {
                Vector3 delta = pos[i + 1] - pos[i];
                float dist = delta.magnitude;
                if (dist <= 1e-5f) continue;
                Vector3 corr = delta * (0.5f * (dist - rest) / dist);
                if (i != 0) pos[i] += corr;
                if (i + 1 != nodeCount - 1) pos[i + 1] -= corr;
            }
        }
        pos[0] = startPoint;
        pos[nodeCount - 1] = endPoint;
    }

    void Render()
    {
        // Струна: при росте натяжения рендер-точки лерпятся к ХОРДЕ (симуляцию не трогаем —
        // при ослаблении провис мгновенно «оживает»). На сильном натяжении — высокочастотная
        // поперечная вибрация («звенит»), максимум в середине, нули на концах.
        float straightT = Mathf.InverseLerp(0.45f, 0.95f, Tension01);
        if (straightT <= 0.001f)
        {
            lr.positionCount = nodeCount;
            lr.SetPositions(pos);
            return;
        }

        Vector3 chord = endPoint - startPoint;
        Vector3 perp = Vector3.Cross(chord.normalized, Vector3.up);
        if (perp.sqrMagnitude < 0.001f) perp = Vector3.right;
        perp.Normalize();
        float vib = vibrationAmp * straightT;
        float time = Time.time * vibrationFreq;

        for (int i = 0; i < nodeCount; i++)
        {
            float u = i / (float)(nodeCount - 1);
            Vector3 onChord = startPoint + chord * u;
            Vector3 p = Vector3.Lerp(pos[i], onChord, straightT);
            p += perp * (Mathf.Sin(time + i * 1.9f) * vib * Mathf.Sin(u * Mathf.PI));
            renderPos[i] = p;
        }
        lr.positionCount = nodeCount;
        lr.SetPositions(renderPos);
    }
}
