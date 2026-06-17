using UnityEngine;

/// <summary>
/// Видимые волны на воде: в Play заменяет грубый меш плоскости (Plane = 10×10 квадов)
/// на сгенерированную сетку и каждый кадр поднимает/опускает её вершины той же функцией
/// волн, что качает поплавок (WaterSurface/WaveProfile). Один источник правды =
/// картинка и физика совпадают по построению, без чтения с GPU.
///
/// Почему CPU, а не вершинный шейдер: не нужно дублировать формулу в Shader Graph и
/// синхронизировать параметры; для одного озера (~10k вершин, только Y) это доли мс.
/// Когда станет дорого (несколько водоёмов/огромный меш) — перенесём ту же формулу в граф.
///
/// Нормали меша по умолчанию НЕ пересчитываем: наклон зыби ~1–2°, освещение воды и так
/// делают карты нормалей ряби в шейдере. Коллайдер не трогаем — рейкасты Water видят
/// средний уровень (волны ±сантиметры учитывает логика поверх WaterSurface).
/// </summary>
[RequireComponent(typeof(MeshFilter), typeof(WaterSurface))]
public class WaterMeshWaves : MonoBehaviour
{
    [Tooltip("Квадов по стороне сетки. 96 над озером ~88 м ≈ 0.9 м/квад — зыбь 7 м читается отлично.")]
    [Range(16, 200)] public int resolution = 96;

    [Tooltip("Пересчитывать нормали меша каждый кадр (дороже; наклон зыби мал — обычно не нужно).")]
    public bool updateNormals = false;

    private WaterSurface surface;
    private MeshFilter mf;
    private Mesh mesh;
    private Vector3[] verts;      // рабочий буфер (меняем только Y)
    private float[] worldX, worldZ; // мировые XZ вершин (объект статичен — кэш один раз)
    private float invScaleY;      // мировое смещение → локальный Y

    void Start()
    {
        surface = GetComponent<WaterSurface>();
        mf = GetComponent<MeshFilter>();
        BuildMesh();
    }

    /// <summary>Сетка по локальному следу исходного меша (Plane: 10×10 вокруг нуля), UV 0..1 как у Plane.</summary>
    void BuildMesh()
    {
        Bounds src = mf.sharedMesh.bounds; // локальные размеры исходной плоскости
        int n = resolution + 1;

        verts = new Vector3[n * n];
        worldX = new float[n * n];
        worldZ = new float[n * n];
        var uvs = new Vector2[n * n];
        var tris = new int[resolution * resolution * 6];

        for (int z = 0, i = 0; z < n; z++)
        {
            for (int x = 0; x < n; x++, i++)
            {
                float tx = (float)x / resolution, tz = (float)z / resolution;
                var local = new Vector3(Mathf.Lerp(src.min.x, src.max.x, tx), 0f,
                                        Mathf.Lerp(src.min.z, src.max.z, tz));
                verts[i] = local;
                uvs[i] = new Vector2(tx, tz);
                Vector3 w = transform.TransformPoint(local);
                worldX[i] = w.x; worldZ[i] = w.z;
            }
        }
        for (int z = 0, t = 0; z < resolution; z++)
        {
            for (int x = 0; x < resolution; x++)
            {
                int i = z * n + x;
                tris[t++] = i; tris[t++] = i + n; tris[t++] = i + 1;
                tris[t++] = i + 1; tris[t++] = i + n; tris[t++] = i + n + 1;
            }
        }

        mesh = new Mesh { name = "LakeWaves (runtime)" };
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; // >65k индексов при высоком разрешении
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        // Запас по высоте, чтобы меш не отсекался камерой на гребне волны.
        Bounds b = mesh.bounds; b.Expand(new Vector3(0f, 1f, 0f)); mesh.bounds = b;

        // ВАЖНО: пишем через sharedMesh, а не через .mesh. Геттер MeshFilter.mesh
        // молча КЛОНИРУЕТ меш («<имя> Instance») — если кто-то снаружи дернёт .mesh,
        // фильтр переключится на замороженную копию, а мы продолжим анимировать свою.
        // Поэтому: назначаем sharedMesh + страховка в LateUpdate. Ассет сцены не
        // страдает: подмена живёт только в Play (Start), выход из Play её откатит.
        mf.sharedMesh = mesh;
        invScaleY = 1f / Mathf.Max(0.0001f, transform.lossyScale.y);
    }

    void LateUpdate() // после Update погоды (energy уже выставлена этим кадром)
    {
        var profile = surface.profile;
        if (profile == null || mesh == null) return;
        float t = Time.time, energy = surface.energy;

        // Кэш параметров волн на кадр (k, ω и направление не зависят от вершины).
        int wn = profile.waves.Length;
        var kArr = new float[wn]; var wArr = new float[wn];
        var dxArr = new float[wn]; var dzArr = new float[wn]; var aArr = new float[wn];
        for (int j = 0; j < wn; j++)
        {
            var w = profile.waves[j];
            if (w.wavelength < 0.01f) { aArr[j] = 0f; continue; }
            kArr[j] = 2f * Mathf.PI / w.wavelength;
            wArr[j] = Mathf.Sqrt(9.81f * kArr[j]);
            float rad = w.directionDeg * Mathf.Deg2Rad;
            dxArr[j] = Mathf.Sin(rad); dzArr[j] = Mathf.Cos(rad);
            aArr[j] = w.amplitude * energy;
        }

        for (int i = 0; i < verts.Length; i++)
        {
            float h = 0f;
            for (int j = 0; j < wn; j++)
            {
                if (aArr[j] == 0f) continue;
                h += aArr[j] * Mathf.Sin(kArr[j] * (dxArr[j] * worldX[i] + dzArr[j] * worldZ[i])
                                         - wArr[j] * t + profile.waves[j].phase);
            }
            verts[i].y = h * invScaleY; // мировое смещение → локальные единицы меша
        }

        mesh.vertices = verts;
        if (updateNormals) mesh.RecalculateNormals();

        // Страховка от подмены меша (см. комментарий в BuildMesh).
        if (mf.sharedMesh != mesh) mf.sharedMesh = mesh;
    }
}
