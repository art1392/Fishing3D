using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Менеджер косяка рыбы. Спавнит рыбу из видов (FishData), хранит общие параметры
/// стайности/плавания и объём обитания (привязан к уровню ВОДЫ, а не к абсолютному Y —
/// урок проекта: вода наклонена). Планирует поклёвку: пока наживка на воде, по таймеру
/// выбранного вида одна рыба плывёт к поплавку и через FishingController.TryStartBite
/// запускает поклёвку. На время борьбы эта рыба прячется (контроллер показывает свою модель),
/// после — возвращается в косяк.
/// </summary>
public class FishSchool : MonoBehaviour
{
    [Header("Объём (горизонталь вокруг центра; вертикаль — от поверхности воды вниз)")]
    [Tooltip("Брать центр и уровень воды от объекта 'Lake'. Иначе — от этого объекта.")]
    public bool autoFindLake = true;
    [Tooltip("Круглое озеро: горизонтальное ограничение по радиусу (рыба не заходит за кромку/в ямы).")]
    public bool circular = true;
    [Tooltip("Радиус круглого объёма (чуть меньше видимой ватерлинии).")]
    public float radius = 36f;
    public float halfX = 10f, halfZ = 10f;
    [Tooltip("Верх косяка относительно поверхности, м. ОТРИЦАТЕЛЬНОЕ = выше воды (рыба плещется).")]
    public float surfaceMargin = -0.08f;
    [Tooltip("Глубина косяка (от верхней границы вниз), м.")]
    public float depth = 0.7f;
    [Tooltip("Минимальный интервал между всплесками рыбы, сек (чтоб не частили).")]
    public float splashCooldown = 0.6f;

    [Header("Популяция")]
    [Tooltip("Виды для спавна. Если пусто — берём FishingController.fishInLake.")]
    public FishData[] species;
    public int totalFish = 18;
    [Tooltip("Ограничение видимой длины рыбы, м (на случай экстремальных диапазонов).")]
    public float minVisibleLen = 0.12f, maxVisibleLen = 0.9f;

    [Header("Плавание / стайность")]
    public float minSpeed = 0.35f, maxSpeed = 1.5f, turnSpeed = 3.5f;
    public float neighborRadius = 2.5f, separationRadius = 0.9f;
    public float wSeparation = 1.4f, wAlignment = 0.6f, wCohesion = 0.5f, wWander = 0.7f, wBounds = 2.5f;

    [Header("Поклёвка")]
    [Tooltip("Радиус вокруг наживки, в котором рыба может заинтересоваться, м. Клюёт только рыба ВНУТРИ него — место заброса решает.")]
    public float biteRadius = 10f;
    [Tooltip("Как часто перепроверяем, не подошла ли рыба к наживке, сек (когда рядом пусто).")]
    public float biteRetry = 1.2f;
    [Tooltip("Ускорение рыбы при подплытии к наживке.")]
    public float approachAccel = 4f;
    [Tooltip("На каком расстоянии до наживки засчитывается поклёвка, м.")]
    public float biteReachDistance = 0.45f;

    public List<FishAI> Fishes => fishes;
    public Vector3 BaitPos { get; private set; }
    /// <summary>Уровень воды в зоне косяка (для определения выхода рыбы на поверхность).</summary>
    public float WaterSurfaceY => waterY;

    private readonly List<FishAI> fishes = new List<FishAI>();
    private FishingController controller;
    private WaterEffects waterFx;
    private BaitInventory bait;
    private DayNightCycle dayNight;
    private WeatherSystem weather;
    private float breachTimer;
    private float waterY, cx, cz, topY, bottomY;

    private FishAI approaching;     // рыба, плывущая к наживке прямо сейчас
    private FishAI hidden;          // рыба, ушедшая «на крючок» (скрыта на время борьбы)
    private float biteTimer = -1f;  // отсчёт до подплытия выбранного кандидата
    private FishAI scheduledBiter;  // выбранный кандидат рядом с наживкой (поплывёт по таймеру)

    void Start()
    {
        controller = Object.FindFirstObjectByType<FishingController>();
        waterFx = Object.FindFirstObjectByType<WaterEffects>();
        bait = Object.FindFirstObjectByType<BaitInventory>();
        dayNight = Object.FindFirstObjectByType<DayNightCycle>();
        weather = Object.FindFirstObjectByType<WeatherSystem>();
        ResolveVolume();
        if ((species == null || species.Length == 0) && controller != null)
            species = controller.fishInLake;
        if (controller != null) controller.useExternalBite = true; // поклёвку теперь ведём мы
        SpawnAll();
    }

    void ResolveVolume()
    {
        Vector3 c = transform.position;
        if (autoFindLake)
        {
            var lake = GameObject.Find("Lake");
            if (lake) c = lake.transform.position;
        }
        cx = c.x; cz = c.z;

        // Реальный уровень воды в центре зоны рейкастом по слою Water (озеро НАКЛОНЕНО —
        // нельзя брать Y объекта; урок проекта). Над водой по краям возможно расхождение
        // из-за наклона, поэтому band держим с запасом (surfaceMargin).
        waterY = c.y;
        int waterMask = LayerMask.GetMask("Water");
        if (Physics.Raycast(new Vector3(cx, c.y + 50f, cz), Vector3.down, out var hit, 100f, waterMask))
            waterY = hit.point.y;

        topY = waterY - surfaceMargin;
        bottomY = topY - depth;
    }

    void SpawnAll()
    {
        if (species == null || species.Length == 0) { Debug.LogWarning("[FishSchool] Нет видов для спавна"); return; }
        for (int i = 0; i < totalFish; i++)
        {
            var data = PickSpecies();
            if (data == null || data.modelPrefab == null) continue;

            var go = Instantiate(data.modelPrefab);
            go.name = "Fish_" + data.fishName;
            foreach (var rb in go.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
            foreach (var col in go.GetComponentsInChildren<Collider>()) col.enabled = false;

            float lenM = Mathf.Clamp((data.minLengthCm + data.maxLengthCm) * 0.5f / 100f, minVisibleLen, maxVisibleLen);
            FitToMeters(go, lenM);

            go.transform.position = RandomPointInVolume();
            Vector3 vel = Random.onUnitSphere; vel.y *= 0.3f;
            vel = (vel.sqrMagnitude > 0.0001f ? vel.normalized : Vector3.forward) * maxSpeed * 0.5f;
            go.transform.rotation = Quaternion.LookRotation(vel.normalized, Vector3.up);

            var ai = go.AddComponent<FishAI>();
            ai.Init(this, data, vel);
            fishes.Add(ai);
        }
    }

    FishData PickSpecies()
    {
        float total = 0f;
        foreach (var f in species) if (f) total += Mathf.Max(0f, f.spawnWeight);
        if (total <= 0f) return species.Length > 0 ? species[0] : null;
        float roll = Random.Range(0f, total);
        foreach (var f in species) { if (!f) continue; roll -= Mathf.Max(0f, f.spawnWeight); if (roll <= 0f) return f; }
        return species[species.Length - 1];
    }

    void Update()
    {
        if (breachTimer > 0f) breachTimer -= Time.deltaTime;
        if (controller == null) return;
        BaitPos = controller.BobberPosition;

        bool fightingNow = controller.State == FishingState.Bite
                        || controller.State == FishingState.Fighting
                        || controller.State == FishingState.Caught;

        // Скрытую рыбу возвращаем в косяк, когда борьба/показ улова завершились.
        if (hidden != null && !fightingNow)
        {
            hidden.transform.position = RandomPointInVolume();
            hidden.StopApproach();
            hidden.gameObject.SetActive(true);
            hidden = null;
            approaching = null;
            scheduledBiter = null;
            biteTimer = -1f;
        }

        // Планируем подплытие, только пока наживка на воде и борьба не идёт.
        if (controller.WaitingForBite && !fightingNow)
        {
            if (approaching == null)
            {
                if (biteTimer < 0f) ScheduleBite();
                biteTimer -= Time.deltaTime;
                if (biteTimer <= 0f) StartApproach();
            }
        }
        else if (!fightingNow)
        {
            biteTimer = -1f; scheduledBiter = null; // наживки нет — расписание сбрасываем
        }
    }

    /// <summary>
    /// Выбирает кандидата на поклёвку ИЗ РЫБ РЯДОМ С НАЖИВКОЙ (в biteRadius), взвешенно по
    /// spawnWeight. Место заброса решает: рядом пусто — поклёвки нет, ждём (короткий retry).
    /// </summary>
    void ScheduleBite()
    {
        scheduledBiter = PickNearbyBiter(BaitPos, biteRadius);
        if (scheduledBiter == null)
        {
            biteTimer = biteRetry; // рядом никого — перепроверим позже (вдруг подойдут)
            return;
        }
        // Задержку берём у вида выбранной особи (осторожная/редкая рыба клюёт дольше),
        // затем умножаем на эффект наживки (<1 — клюёт быстрее).
        var d = scheduledBiter.Data;
        float delay = d != null ? Random.Range(d.minBiteDelay, d.maxBiteDelay) : biteRetry;
        float baitSpeed = (bait != null && bait.Equipped != null) ? Mathf.Max(0.05f, bait.Equipped.biteSpeedMultiplier) : 1f;
        float env = 1f;
        if (dayNight != null) env *= dayNight.BiteDelayMultiplier;   // рассвет/закат лучше, ночь хуже
        if (weather != null) env *= weather.BiteDelayMultiplier;     // дождь/облачно лучше
        biteTimer = delay * baitSpeed * env;
        // Ночной множитель вида: ×5 клёв = задержка /5 (карповые ночью активнее).
        if (dayNight != null && dayNight.IsNight && d != null && d.nightBiteFactor > 0.01f)
            biteTimer /= d.nightBiteFactor;
    }

    /// <summary>Кандидат поплыл к наживке (если ещё рядом; иначе перевыбор).</summary>
    void StartApproach()
    {
        // Уплыл за время задержки или исчез — пробуем выбрать заново из тех, кто сейчас рядом.
        if (scheduledBiter == null || !scheduledBiter.isActiveAndEnabled
            || Vector3.Distance(scheduledBiter.transform.position, BaitPos) > biteRadius * 1.5f)
        {
            biteTimer = -1f; scheduledBiter = null;
            return;
        }
        approaching = scheduledBiter;
        scheduledBiter.BeginApproach();
        scheduledBiter = null;
    }

    /// <summary>Взвешенный по spawnWeight случайный выбор среди активных рыб в радиусе r от точки.</summary>
    FishAI PickNearbyBiter(Vector3 center, float r)
    {
        float total = 0f;
        for (int i = 0; i < fishes.Count; i++)
        {
            var f = fishes[i];
            if (f == null || !f.isActiveAndEnabled) continue;
            if (Vector3.Distance(f.transform.position, center) > r) continue;
            total += BiteWeight(f);
        }
        if (total <= 0f) return null;

        float roll = Random.Range(0f, total);
        for (int i = 0; i < fishes.Count; i++)
        {
            var f = fishes[i];
            if (f == null || !f.isActiveAndEnabled) continue;
            if (Vector3.Distance(f.transform.position, center) > r) continue;
            roll -= BiteWeight(f);
            if (roll <= 0f) return f;
        }
        return null;
    }

    /// <summary>Вес особи при выборе клюнувшего: spawnWeight вида × наживка × ночной множитель.</summary>
    float BiteWeight(FishAI f)
    {
        if (f.Data == null) return 0f;
        float w = Mathf.Max(0f, f.Data.spawnWeight);
        if (bait != null && bait.Equipped != null) w *= bait.Equipped.WeightMultiplierFor(f.Data);
        // Ночью бель (nightBiteFactor=0) исключается, карповые (×5) клюют активнее.
        if (dayNight != null && dayNight.IsNight) w *= Mathf.Max(0f, f.Data.nightBiteFactor);
        return w;
    }

    /// <summary>Рыба доплыла до наживки — запускаем поклёвку её вида.</summary>
    public void OnFishReachedBait(FishAI fish)
    {
        if (fish != approaching) return;
        fish.StopApproach();

        if (controller.TryStartBite(fish.Data))
        {
            // Ушла «на крючок» — прячем; контроллер показывает свою модель в борьбе/трофее.
            fish.gameObject.SetActive(false);
            hidden = fish;
        }
        else
        {
            approaching = null;
            biteTimer = -1f; // не вышло — попробуем снова
        }
    }

    /// <summary>Рыба пересекла поверхность вверх — лёгкий всплеск/рябь (с общим кулдауном).</summary>
    public void NotifyBreach(Vector3 pos)
    {
        if (breachTimer > 0f || waterFx == null) return;
        breachTimer = splashCooldown;
        pos.y = waterY;                       // всплеск ровно на поверхности
        waterFx.Splash(pos, 0.4f);
    }

    // ───────────────────────── Объём обитания ─────────────────────────

    public Vector3 RandomPointInVolume()
    {
        float y = Random.Range(bottomY, topY);
        if (circular)
        {
            Vector2 d = Random.insideUnitCircle * radius;
            return new Vector3(cx + d.x, y, cz + d.y);
        }
        return new Vector3(Random.Range(cx - halfX, cx + halfX), y, Random.Range(cz - halfZ, cz + halfZ));
    }

    public void ClampToVolume(Transform t)
    {
        Vector3 p = t.position;
        if (circular)
        {
            Vector2 off = new Vector2(p.x - cx, p.z - cz);
            if (off.magnitude > radius) { off = off.normalized * radius; p.x = cx + off.x; p.z = cz + off.y; }
        }
        else
        {
            p.x = Mathf.Clamp(p.x, cx - halfX, cx + halfX);
            p.z = Mathf.Clamp(p.z, cz - halfZ, cz + halfZ);
        }
        p.y = Mathf.Clamp(p.y, bottomY, topY);
        t.position = p;
    }

    /// <summary>Единичные «толчки» к центру у границы объёма (круг или прямоугольник) + у поверхности.</summary>
    public Vector3 BoundsPush(Vector3 p)
    {
        const float edge = 2f;
        Vector3 push = Vector3.zero;
        if (circular)
        {
            Vector2 off = new Vector2(p.x - cx, p.z - cz);
            if (off.magnitude > radius - edge)
            {
                Vector2 toC = (-off).normalized;
                push.x = toC.x; push.z = toC.y;
            }
        }
        else
        {
            if (p.x > cx + halfX - edge) push.x = -1; else if (p.x < cx - halfX + edge) push.x = 1;
            if (p.z > cz + halfZ - edge) push.z = -1; else if (p.z < cz - halfZ + edge) push.z = 1;
        }
        if (p.y > topY) push.y = -1; else if (p.y < bottomY + 0.3f) push.y = 1; // выше воды — вниз
        return push;
    }

    // Меряем по bounds МЕШ-АССЕТОВ через матрицу рендерер→корень (учёт масштабов дочерних
    // мешей): Renderer.bounds у свежезаспавненного SkinnedMeshRenderer не обсчитаны (скиннинг —
    // при первом рендере) и дают мусор → рыба выходила микроскопической. Логика общая с
    // FishingController.MeasureLocalMaxDim.
    void FitToMeters(GameObject go, float targetM)
    {
        go.transform.localScale = Vector3.one;
        foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            smr.updateWhenOffscreen = true; // не отсекать по устаревшим bounds под водой
        float maxDim = FishingController.MeasureLocalMaxDim(go);
        if (maxDim > 0.0001f) go.transform.localScale = Vector3.one * (targetM / maxDim);
    }

    void OnDrawGizmosSelected()
    {
        // Приблизительная визуализация объёма (без рейкаста — берём Y объекта/Lake грубо).
        Vector3 c = transform.position;
        if (autoFindLake)
        {
            var lake = GameObject.Find("Lake");
            if (lake) c = lake.transform.position;
        }
        float ty = c.y - surfaceMargin, by = ty - depth;
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 1f);
        Gizmos.DrawWireCube(new Vector3(c.x, (ty + by) * 0.5f, c.z), new Vector3(halfX * 2f, depth, halfZ * 2f));
    }
}
