using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Трава на берегу через GPU-инстансинг (Graphics.DrawMeshInstanced), а НЕ через систему
/// Detail террейна: в этом URP-сетапе terrain-детали (и billboard, и mesh) не рендерятся,
/// хотя тот же меш как обычный объект рисуется. Поэтому раскладываем кустики сами:
/// при старте сканируем «травяную» полосу рельефа (выше пляжа, ниже скал, не круто) и
/// копим матрицы трансформов; каждый кадр рисуем их батчами по 1023 — без GameObject'ов,
/// один-два draw call'а, десятки тысяч травинок «бесплатно».
///
/// Размещение детерминировано (сид + Perlin), поэтому одинаково между запусками.
/// </summary>
public class GrassField : MonoBehaviour
{
    [Header("Меш и материал кустика (GPU instancing вкл.)")]
    public Mesh mesh;
    public Material material;

    [Header("Раскладка")]
    [Tooltip("Шаг сетки размещения, м.")]
    public float spacing = 1.7f;
    [Tooltip("Случайный сдвиг в пределах ячейки, м.")]
    public float jitter = 0.8f;
    [Tooltip("Порог пятнистости Perlin (выше — реже трава).")]
    [Range(0f, 1f)] public float patchiness = 0.42f;
    public float patchScale = 16f;

    [Header("Где растёт (мировая высота / крутизна)")]
    public float minHeight = 11.3f;
    public float maxHeight = 16.5f;
    public float maxSteepness = 28f;

    [Header("Размер кустика, м")]
    public float minScale = 0.4f;
    public float maxScale = 0.95f;

    [Tooltip("Предохранитель: не больше столько инстансов.")]
    public int maxInstances = 40000;

    [Header("Ветер (колыхание; шейдер Game/GrassWind)")]
    [Tooltip("Базовая сила колыхания при энергии волн 1. Множится на WaterSurface.energy (погода).")]
    public float windStrength = 0.10f;
    public float windFrequency = 2.0f;

    private readonly List<Matrix4x4[]> batches = new List<Matrix4x4[]>();
    private int total;
    private MaterialPropertyBlock mpb;
    private int idStrength, idFreq, idDirX, idDirZ;

    void Start()
    {
        if (mesh == null || material == null) { Debug.LogWarning("[GrassField] mesh/material не заданы"); return; }
        material.enableInstancing = true;
        mpb = new MaterialPropertyBlock();
        idStrength = Shader.PropertyToID("_WindStrength");
        idFreq = Shader.PropertyToID("_WindFreq");
        idDirX = Shader.PropertyToID("_WindDirX");
        idDirZ = Shader.PropertyToID("_WindDirZ");
        Build();
    }

    void Build()
    {
        var terrain = Terrain.activeTerrain;
        if (terrain == null) { Debug.LogWarning("[GrassField] Terrain не найден"); return; }
        var td = terrain.terrainData;
        Vector3 pos = terrain.GetPosition();
        Vector3 size = td.size;

        var all = new List<Matrix4x4>();
        // Детерминированный псевдослучай по индексу ячейки (без Random.* — стабильно между сессиями).
        int nx = Mathf.FloorToInt(size.x / spacing);
        int nz = Mathf.FloorToInt(size.z / spacing);
        for (int iz = 0; iz < nz && all.Count < maxInstances; iz++)
        {
            for (int ix = 0; ix < nx; ix++)
            {
                float u = (ix + 0.5f) / nx;
                float v = (iz + 0.5f) / nz;

                // Пятнистость.
                if (Mathf.PerlinNoise(u * patchScale, v * patchScale) < patchiness) continue;

                // Хэш ячейки → стабильный джиттер/поворот/масштаб.
                float h1 = Hash(ix * 73856093 ^ iz * 19349663);
                float h2 = Hash(ix * 83492791 ^ iz * 50331653);
                float h3 = Hash(ix * 12582917 ^ iz * 39916801);

                float wx = pos.x + (ix + 0.5f + (h1 - 0.5f) * jitter / spacing) * spacing;
                float wz = pos.z + (iz + 0.5f + (h2 - 0.5f) * jitter / spacing) * spacing;
                Vector3 w = new Vector3(wx, 0f, wz);
                float hy = terrain.SampleHeight(w) + pos.y;
                if (hy < minHeight || hy > maxHeight) continue;

                float nu = (wx - pos.x) / size.x, nv = (wz - pos.z) / size.z;
                if (td.GetSteepness(nu, nv) > maxSteepness) continue;

                w.y = hy - 0.05f; // чуть утопить основание в землю
                float yaw = h3 * 360f;
                float sc = Mathf.Lerp(minScale, maxScale, h1);
                var m = Matrix4x4.TRS(w, Quaternion.Euler(0f, yaw, 0f), new Vector3(sc, sc * Mathf.Lerp(0.9f, 1.3f, h2), sc));
                all.Add(m);
                if (all.Count >= maxInstances) break;
            }
        }

        // Разбить на батчи по 1023 (лимит DrawMeshInstanced).
        total = all.Count;
        for (int i = 0; i < all.Count; i += 1023)
        {
            int cnt = Mathf.Min(1023, all.Count - i);
            var arr = new Matrix4x4[cnt];
            all.CopyTo(i, arr, 0, cnt);
            batches.Add(arr);
        }
        Debug.Log($"[GrassField] кустиков={total}, батчей={batches.Count}");
    }

    void Update()
    {
        if (mesh == null || material == null) return;

        // Ветер: сила = базовая × энергия волнения (её крутит погода — штиль/дождь),
        // направление = куда бежит первая волна профиля (ветер и зыбь согласованы).
        float energy = 1f; float dx = 1f, dz = 0f;
        var ws = WaterSurface.Instance;
        if (ws != null)
        {
            energy = ws.energy;
            if (ws.profile != null && ws.profile.waves.Length > 0)
            {
                float rad = ws.profile.waves[0].directionDeg * Mathf.Deg2Rad;
                dx = Mathf.Sin(rad); dz = Mathf.Cos(rad);
            }
        }
        mpb.SetFloat(idStrength, windStrength * energy);
        mpb.SetFloat(idFreq, windFrequency);
        mpb.SetFloat(idDirX, dx);
        mpb.SetFloat(idDirZ, dz);

        // Общий ветер для листвы деревьев/кустов (шейдер Game/FoliageWind читает _GameWind).
        // Сила крон меньше травяной — деревья инертнее.
        Shader.SetGlobalVector("_GameWind", new Vector4(dx, dz, windStrength * energy * 0.7f, windFrequency * 0.6f));

        for (int i = 0; i < batches.Count; i++)
            Graphics.DrawMeshInstanced(mesh, 0, material, batches[i], batches[i].Length,
                mpb, UnityEngine.Rendering.ShadowCastingMode.Off, false);
    }

    /// <summary>Детерминированный хэш int → [0,1).</summary>
    static float Hash(int n)
    {
        n = (n << 13) ^ n;
        int m = (n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff;
        return m / 2147483648f;
    }
}
