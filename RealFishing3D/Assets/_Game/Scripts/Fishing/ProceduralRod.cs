using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Процедурный спиннинг: одна связанная иерархия вместо «висящих по координатам» частей.
///
///   Root (z=0 — комель, +Z — к кончику)
///   ├─ ButtCap, CorkRear, ReelSeat, CorkFore   — рукоять
///   ├─ Reel: Stem → Body → Spool(вращается) + HandleArm/Knob
///   ├─ Blank: Seg0 → Seg1 → … (ЦЕПОЧКА пивотов — скелет для будущего изгиба)
///   │    └─ на сегментах кольца-торы (Guide) с ножками, размер убывает к кончику
///   ├─ GripPoint (хват — для RodHandIK), TipPoint (кончик — для лески к поплавку)
///   └─ LineRenderer: ЛЕСКА ОТ ШПУЛИ ЧЕРЕЗ ВСЕ КОЛЬЦА ДО КОНЧИКА (LateUpdate)
///
/// Почему цепочка сегментов, а не один меш: изгиб удилища = поворот пивотов с весом
/// к кончику; кольца и леска поедут за сегментами сами — связность бесплатно.
/// Леска через кольца — это и есть «части одного целого»: VerletLine продолжает её
/// от TipPoint к поплавку, а внутри удочки путь жёсткий (леска прижата кольцами).
/// </summary>
[DefaultExecutionOrder(10)] // LateUpdate ПОСЛЕ RodBend(5): леска ложится на уже изогнутый бланк
public class ProceduralRod : MonoBehaviour
{
    [Header("Геометрия (метры)")]
    [Tooltip("Полная длина удилища от комля до кончика.")]
    public float length = 2.2f;
    [Tooltip("Сегментов бланка (цепочка для изгиба).")]
    [Range(3, 10)] public int blankSegments = 5;
    public float blankButtRadius = 0.0065f;
    public float blankTipRadius = 0.0018f;
    public float corkRadius = 0.015f;

    [Header("Кольца")]
    [Range(3, 8)] public int guideCount = 6;
    public float firstGuideRadius = 0.013f;
    public float tipGuideRadius = 0.003f;

    [Header("Цвета")]
    public Color blankColor = new Color(0.10f, 0.11f, 0.14f);
    public Color corkColor = new Color(0.79f, 0.63f, 0.42f);
    public Color metalColor = new Color(0.20f, 0.22f, 0.26f);
    public Color spoolColor = new Color(0.55f, 0.57f, 0.60f); // «намотанная леска»
    public Color lineColor = new Color(0.75f, 0.75f, 0.82f, 0.85f);

    /// <summary>Шпуля (RodAnimator крутит её при подмотке вокруг своего local Y).</summary>
    public Transform ReelSpool { get; private set; }
    /// <summary>Пивоты сегментов бланка — для процедурного изгиба.</summary>
    public Transform[] BlankPivots { get; private set; }
    /// <summary>Рендереры бланка — только их тонирует ApplyStyle (пробку/металл не красим).</summary>
    public Renderer[] BlankRenderers { get; private set; }

    private readonly List<Transform> linePath = new List<Transform>(); // шпуля → кольца → кончик
    private LineRenderer guideLine;
    private Material matBlank, matCork, matMetal, matSpool;

    const float HandleLen = 0.56f;  // рукоять: 0..0.56, бланк дальше

    void Awake() { Build(); }

    public void Build()
    {
        if (transform.childCount > 0) return; // уже собрано (повторный Awake после рекомпиляции)

        matBlank = MakeMat(blankColor, 0.35f, 0.75f);
        matCork  = MakeMat(corkColor, 0f, 0.25f);
        matMetal = MakeMat(metalColor, 0.85f, 0.8f);
        matSpool = MakeMat(spoolColor, 0.4f, 0.45f);

        BuildHandle();
        BuildReel();
        BuildBlankAndGuides();
        BuildGuideLine();
        WireFishingRod();
    }

    // ── Рукоять ──────────────────────────────────────────────────────────────
    void BuildHandle()
    {
        Cyl("ButtCap",  transform, 0.000f, 0.020f, corkRadius * 1.15f, matMetal);
        Cyl("CorkRear", transform, 0.020f, 0.300f, corkRadius, matCork);
        Cyl("ReelSeat", transform, 0.320f, 0.140f, corkRadius * 0.8f, matMetal);
        Cyl("CorkFore", transform, 0.460f, 0.100f, corkRadius * 0.9f, matCork);

        var grip = new GameObject("GripPoint").transform;
        grip.SetParent(transform, false);
        grip.localPosition = new Vector3(0f, 0f, 0.30f); // кисть на пробке перед катушкой
    }

    // ── Катушка (безынерционная: шпуля смотрит вперёд, ручка сбоку) ─────────
    void BuildReel()
    {
        var reel = new GameObject("Reel").transform;
        reel.SetParent(transform, false);
        reel.localPosition = new Vector3(0f, -corkRadius * 0.8f, 0.39f);

        // Ножка вниз от катушкодержателя.
        var stem = Cyl("Stem", reel, 0f, 0f, 0f, matMetal);
        stem.localRotation = Quaternion.identity;            // ось Y (вниз)
        stem.localScale = new Vector3(0.008f, 0.022f, 0.008f);
        stem.localPosition = new Vector3(0f, -0.020f, 0f);

        // Корпус (ротор) — цилиндр вдоль оси удочки.
        var body = Cyl("Body", reel, 0f, 0f, 0f, matMetal);
        body.localRotation = Quaternion.Euler(90f, 0f, 0f);
        body.localScale = new Vector3(0.030f, 0.022f, 0.030f);
        body.localPosition = new Vector3(0f, -0.052f, -0.004f);

        // Шпуля — чуть впереди корпуса; с неё стартует леска.
        var spool = Cyl("Spool", reel, 0f, 0f, 0f, matSpool);
        spool.localRotation = Quaternion.Euler(90f, 0f, 0f); // local Y → вдоль Z удочки
        spool.localScale = new Vector3(0.024f, 0.012f, 0.024f);
        spool.localPosition = new Vector3(0f, -0.052f, 0.026f);
        ReelSpool = spool;

        // Точка схода лески — передний торец шпули.
        var lineStart = new GameObject("LineStart").transform;
        lineStart.SetParent(reel, false); // НЕ к шпуле — чтобы точка не крутилась вместе с ней
        lineStart.localPosition = spool.localPosition + new Vector3(0f, 0.011f, 0.013f);
        linePath.Add(lineStart);

        // Ручка с шишечкой сбоку.
        var arm = Cyl("HandleArm", reel, 0f, 0f, 0f, matMetal);
        arm.localRotation = Quaternion.Euler(0f, 0f, 90f);   // ось X (вбок)
        arm.localScale = new Vector3(0.005f, 0.020f, 0.005f);
        arm.localPosition = new Vector3(0.024f, -0.052f, -0.012f);
        var knob = Cyl("Knob", reel, 0f, 0f, 0f, matCork);
        knob.localRotation = Quaternion.Euler(90f, 0f, 0f);
        knob.localScale = new Vector3(0.012f, 0.008f, 0.012f);
        knob.localPosition = new Vector3(0.046f, -0.052f, -0.012f);
    }

    // ── Бланк: цепочка пивотов + конус из цилиндров + кольца ────────────────
    void BuildBlankAndGuides()
    {
        float blankLen = length - HandleLen;
        float segLen = blankLen / blankSegments;
        BlankPivots = new Transform[blankSegments];
        var blankRends = new List<Renderer>();

        Transform parent = transform;
        float zCursor = HandleLen; // только для первого пивота (дальше — локально в цепочке)
        for (int i = 0; i < blankSegments; i++)
        {
            var pivot = new GameObject("BlankSeg" + i).transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = (i == 0) ? new Vector3(0f, 0f, zCursor) : new Vector3(0f, 0f, segLen);
            BlankPivots[i] = pivot;

            // Конус: радиус убывает к кончику (по началу сегмента — слегка ступенчато, ок).
            float t0 = (float)i / blankSegments;
            float r = Mathf.Lerp(blankButtRadius, blankTipRadius, t0);
            var visual = Cyl("Visual", pivot, 0f, segLen, r, matBlank);
            blankRends.Add(visual.GetComponentInChildren<Renderer>());

            parent = pivot; // цепочка: следующий сегмент — ребёнок текущего
        }
        BlankRenderers = blankRends.ToArray();

        // Кончик — на конце последнего сегмента.
        var tip = new GameObject("TipPoint").transform;
        tip.SetParent(BlankPivots[blankSegments - 1], false);
        tip.localPosition = new Vector3(0f, 0f, segLen);

        // Кольца: позиции по длине бланка (гуще к кончику), размер убывает.
        for (int g = 0; g < guideCount; g++)
        {
            float f = (g == guideCount - 1) ? 1f : Mathf.Pow((g + 0.7f) / guideCount, 0.85f);
            float zAlongBlank = f * blankLen;
            int seg = Mathf.Min(blankSegments - 1, (int)(zAlongBlank / segLen));
            float zLocal = zAlongBlank - seg * segLen;

            float ringR = Mathf.Lerp(firstGuideRadius, tipGuideRadius, (float)g / (guideCount - 1));
            float blankR = Mathf.Lerp(blankButtRadius, blankTipRadius, f);
            BuildGuide(BlankPivots[seg], zLocal, blankR, ringR, g);
        }
        linePath.Add(tip); // леска заканчивается на кончике (дальше — VerletLine к поплавку)
    }

    /// <summary>Кольцо: ножка вниз от бланка + тор; центр тора — точка пути лески.</summary>
    void BuildGuide(Transform seg, float zLocal, float blankR, float ringR, int index)
    {
        float legLen = ringR * 0.7f;
        var root = new GameObject("Guide" + index).transform;
        root.SetParent(seg, false);
        root.localPosition = new Vector3(0f, 0f, zLocal);

        var leg = Cyl("Leg", root, 0f, 0f, 0f, matMetal);
        leg.localRotation = Quaternion.identity; // ось Y
        leg.localScale = new Vector3(0.0022f, (legLen + blankR) * 0.5f, 0.0022f);
        leg.localPosition = new Vector3(0f, -(blankR + legLen) * 0.5f, 0f);

        var ringGO = new GameObject("Ring");
        ringGO.transform.SetParent(root, false);
        ringGO.transform.localPosition = new Vector3(0f, -(blankR + legLen + ringR), 0f);
        var mfRing = ringGO.AddComponent<MeshFilter>();
        mfRing.sharedMesh = TorusMesh(ringR, Mathf.Max(0.0011f, ringR * 0.12f));
        ringGO.AddComponent<MeshRenderer>().sharedMaterial = matMetal;

        linePath.Add(ringGO.transform); // леска проходит через центр кольца
    }

    // ── Леска от шпули через кольца к кончику ────────────────────────────────
    void BuildGuideLine()
    {
        // Порядок пути: LineStart добавлен первым, кольца — по мере постройки, Tip — последним.
        var go = new GameObject("GuideLine");
        go.transform.SetParent(transform, false);
        guideLine = go.AddComponent<LineRenderer>();
        guideLine.useWorldSpace = true;
        guideLine.positionCount = linePath.Count;
        guideLine.startWidth = 0.0022f;
        guideLine.endWidth = 0.0012f;
        guideLine.numCapVertices = 2;
        var m = MakeMat(lineColor, 0f, 0.5f);
        m.SetFloat("_Surface", 1f); // transparent — как у VerletLine
        guideLine.material = m;
    }

    void LateUpdate()
    {
        // После замаха (RodAnimator) и будущего изгиба — леска повторяет путь по кольцам.
        if (guideLine == null) return;
        for (int i = 0; i < linePath.Count; i++)
            guideLine.SetPosition(i, linePath[i].position);
    }

    // ── FishingRod: точки хвата/кончика для остальных систем ────────────────
    void WireFishingRod()
    {
        var fr = GetComponent<FishingRod>();
        if (!fr) fr = gameObject.AddComponent<FishingRod>();
        fr.gripPoint = transform.Find("GripPoint");
        fr.tipPoint = linePath[linePath.Count - 1];
    }

    // ── Хелперы ──────────────────────────────────────────────────────────────
    /// <summary>Цилиндр вдоль +Z: от z0 длиной len радиусом r (если len>0), иначе «сырой» для ручной настройки.</summary>
    Transform Cyl(string name, Transform parent, float z0, float len, float r, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        Destroy(go.GetComponent<Collider>());
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        go.transform.SetParent(parent, false);
        if (len > 0f)
        {
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // ось Y цилиндра → вдоль Z
            go.transform.localScale = new Vector3(r * 2f, len * 0.5f, r * 2f);
            go.transform.localPosition = new Vector3(0f, 0f, z0 + len * 0.5f);
        }
        return go.transform;
    }

    static Material MakeMat(Color c, float metallic, float smoothness)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.color = c;
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        return m;
    }

    /// <summary>Тор в плоскости XY (отверстие вдоль Z — леска проходит сквозь кольцо по оси удочки).</summary>
    static Mesh TorusMesh(float major, float minor, int segs = 20, int sides = 8)
    {
        var verts = new Vector3[segs * sides];
        var norms = new Vector3[segs * sides];
        var tris = new int[segs * sides * 6];
        for (int i = 0; i < segs; i++)
        {
            float u = i * 2f * Mathf.PI / segs;
            var center = new Vector3(Mathf.Cos(u) * major, Mathf.Sin(u) * major, 0f);
            var outDir = new Vector3(Mathf.Cos(u), Mathf.Sin(u), 0f);
            for (int j = 0; j < sides; j++)
            {
                float v = j * 2f * Mathf.PI / sides;
                Vector3 n = outDir * Mathf.Cos(v) + Vector3.forward * Mathf.Sin(v);
                verts[i * sides + j] = center + n * minor;
                norms[i * sides + j] = n;
            }
        }
        int t = 0;
        for (int i = 0; i < segs; i++)
        {
            int i2 = (i + 1) % segs;
            for (int j = 0; j < sides; j++)
            {
                int j2 = (j + 1) % sides;
                int a = i * sides + j, b = i2 * sides + j, c = i * sides + j2, d = i2 * sides + j2;
                tris[t++] = a; tris[t++] = b; tris[t++] = c;
                tris[t++] = c; tris[t++] = b; tris[t++] = d;
            }
        }
        var mesh = new Mesh { name = "GuideRing" };
        mesh.vertices = verts; mesh.normals = norms; mesh.triangles = tris;
        mesh.RecalculateBounds();
        return mesh;
    }
}
