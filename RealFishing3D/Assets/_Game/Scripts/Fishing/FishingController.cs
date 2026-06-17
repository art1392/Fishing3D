using UnityEngine;
using UnityEngine.InputSystem;

public enum FishingState { Idle, Charging, Casting, Floating, Bite, Fighting, Caught }

public class FishingController : MonoBehaviour
{
    [Header("References")]
    public GameObject bobberPrefab;

    [Header("Casting")]
    public float minPower = 5f;
    public float maxPower = 20f;
    public float chargeSpeed = 8f;
    public float arcHeight = 5f;
    public float castSpeed = 1.5f;
    [Tooltip("На сколько приподнять поплавок над землёй, если заброс попал не в воду.")]
    public float bobberGroundOffset = 0.12f;

    [Header("Reeling (подмотка)")]
    [Tooltip("Скорость подмотки лески, м/с (пока зажата ЛКМ в Floating).")]
    public float reelSpeed = 6f;
    [Tooltip("При какой длине стравленной лески снасть считается смотанной.")]
    public float minLineOut = 0.5f;

    [Header("Fish / Bite (поклёвка)")]
    [Tooltip("Виды рыбы в этом водоёме. Кто клюнет — взвешенный случайный выбор по spawnWeight.")]
    public FishData[] fishInLake;
    [Tooltip("Если true — поклёвку запускает внешняя система (FishSchool); внутренний таймер выключен.")]
    public bool useExternalBite = false;

    [Tooltip("Сила дёрганья поплавка при поклёвке (импульс нырка, м/с).")]
    public float biteJerk = 1.2f;
    [Tooltip("Период дёрганий поплавка во время поклёвки, сек.")]
    public float biteJerkInterval = 0.25f;
    [Tooltip("Скорость ведения поплавка вбок (поклёвка «ведёт»), м/с.")]
    public float biteDragSpeed = 0.35f;
    [Tooltip("Подъём поплавка при лещовой поклёвке («подъём-лёг»), м.")]
    public float biteLiftHeight = 0.05f;

    /// <summary>
    /// Виды поклёвки (реальная поплавочная ловля):
    /// Nibble — мелкие частые тычки (мелочь теребит наживку, подсекать рано);
    /// Plunge — резкое уверенное погружение (классика окуня);
    /// Drag — поплавок «ведёт» вбок с притапливанием (рыба взяла и пошла — лучший момент);
    /// Lift — лещовая: рыба поднимает наживку со дна, поплавок ВСПЛЫВАЕТ и ложится плашмя.
    /// </summary>
    public enum BitePattern { Nibble, Plunge, Drag, Lift }

    [Header("Fighting (вываживание) — физичная модель")]
    [Tooltip("ЭФФЕКТИВНАЯ прочность лески, кг = min(леска, лимит удилища). Натяжение = тяга / прочность; >1 при подмотке → обрыв. Задают LineInventory (леска) и TackleInventory (лимит удилища).")]
    public float lineStrengthKg = 2f;
    [Tooltip("Бодрость рыбы стартует с 1.0 и падает на это значение в секунду до порога.")]
    public float vigorDecayPerSec = 0.02f;
    [Tooltip("Нижний порог бодрости (рыба не устаёт ниже него).")]
    public float vigorFloor = 0.1f;
    [Tooltip("Прибавка к бодрости во время рывка (всплеск тяги).")]
    public float surgeVigorBonus = 0.5f;
    [Tooltip("Базовая скорость подвода рыбы при подмотке, м/с.")]
    public float landReelSpeed = 1.5f;
    [Tooltip("Скорость роста натяжения при подмотке против тяги (к tensionRise множится сила вида).")]
    public float tensionRise = 0.25f;
    [Tooltip("Скорость спада натяжения, когда даём слабину (не тянем).")]
    public float tensionFall = 0.7f;
    [Tooltip("Сколько секунд провисшей лески рыба терпит, прежде чем начнёт пытаться выплюнуть крючок.")]
    public float slackEscapeSeconds = 4f;

    [Header("Fish model (на крючке)")]
    [Tooltip("Масштаб модели рыбы у поплавка (модели Quaternius крупные — ужимаем).")]
    public float fishModelScale = 0.25f;
    [Tooltip("Доворот модели, если её 'нос' смотрит не по +Z (зависит от импорта FBX).")]
    public Vector3 fishModelForwardEuler = Vector3.zero;
    [Tooltip("Частота трепыхания рыбы на крючке.")]
    public float thrashSpeed = 9f;
    [Tooltip("Амплитуда трепыхания, градусы.")]
    public float thrashAngle = 22f;

    [Header("Trophy (показ улова)")]
    [Tooltip("Дистанция модели-трофея перед камерой, м.")]
    public float trophyDistance = 0.7f;
    [Tooltip("Видимый размер трофея (наибольшая сторона), м.")]
    public float trophySizeMeters = 0.35f;
    [Tooltip("Скорость вращения трофея, град/сек.")]
    public float trophyRotateSpeed = 35f;

    [Header("Buoyancy (плавучесть на воде)")]
    [Tooltip("Жёсткость пружины всплытия (больше = быстрее выныривает).")]
    public float buoyancyStiffness = 45f;
    [Tooltip("Затухание качания (больше = быстрее успокаивается).")]
    public float buoyancyDamping = 6f;
    [Tooltip("Насколько поплавок ныряет при приводнении, м.")]
    public float plungeDepth = 0.15f;
    [Tooltip("Амплитуда лёгкой фоновой качки на воде, м.")]
    public float idleWobble = 0.01f;

    [Header("Rig / Dangle (покой)")]
    [Tooltip("Насколько поплавок висит перед кончиком (вдоль взгляда), м.")]
    public float dangleForward = 0.12f;
    [Tooltip("Насколько поплавок свисает ниже кончика, м.")]
    public float dangleDrop = 0.15f;
    [Tooltip("Скорость возврата поплавка в висячее положение.")]
    public float dangleFollow = 12f;
    [Tooltip("Косметический масштаб снасти у самой камеры (вблизи объект кажется огромным).")]
    [Range(0.05f, 1f)] public float dangleScale = 0.3f;

    public FishingState State { get; private set; }
    public float CurrentPower { get; private set; }
    /// <summary>Длина стравленной лески (м). Задаётся при забросе, уменьшается подмоткой.</summary>
    public float LineOut { get; private set; }
    /// <summary>Идёт ли активная подмотка прямо сейчас (для анимации катушки).</summary>
    public bool IsReeling { get; private set; }

    /// <summary>Вызывается в момент приводнения поплавка (для всплеска/ряби). Аргумент — точка на воде.</summary>
    public System.Action<Vector3> WaterImpact;
    /// <summary>Поплавок сейчас плавает на воде (для фоновой ряби).</summary>
    public bool IsBobberOnWater => (State == FishingState.Floating || State == FishingState.Bite || State == FishingState.Fighting)
                                   && landedOnWater && bobber != null;
    public Vector3 BobberPosition => bobber != null ? bobber.transform.position : Vector3.zero;
    /// <summary>Наживка на воде и ждёт поклёвки — внешняя система (FishSchool) может вести рыбу к ней.</summary>
    public bool WaitingForBite => State == FishingState.Floating && landedOnWater;

    // --- Поклёвка / вываживание: данные для UI и звука (только чтение) ---
    /// <summary>Имя вида рыбы, который сейчас на крючке (или клюёт). Пусто, если рыбы нет.</summary>
    public string HookedFishName => hookedFish ? hookedFish.fishName : "";
    /// <summary>Разыгранный вес особи на крючке, кг (0, если рыбы нет).</summary>
    public float HookedFishWeight => currentFishWeight;
    /// <summary>Разыгранная длина особи на крючке, см (0, если рыбы нет).</summary>
    public float HookedFishLength => currentFishLength;
    /// <summary>Вид рыбы на крючке/трофее (для подписей: имя, ценность). null, если рыбы нет.</summary>
    public FishData CurrentFish => hookedFish;
    /// <summary>Натяжение лески 0..1 (1 = обрыв). Для индикатора.</summary>
    public float LineTension => lineTension;
    /// <summary>Бодрость рыбы 0..1 (для индикатора): 1 — полна сил, 0 — выдохлась до порога.</summary>
    public float FishStamina01 => State == FishingState.Fighting
        ? Mathf.Clamp01((vigor - vigorFloor) / Mathf.Max(0.01f, 1f - vigorFloor)) : 0f;
    /// <summary>Рыба сейчас активно рвётся (для подсказки «дай слабину»).</summary>
    public bool FishSurging => State == FishingState.Fighting
        && (fightPhase == FightPhase.Surge || fightPhase == FightPhase.Run);
    /// <summary>Нагрузка от тяги рыбы относительно прочности лески (0..N). ≥1 — подмотка порвёт леску.</summary>
    public float PullLoad => State == FishingState.Fighting ? lastPullTension : 0f;
    /// <summary>Безопасно ли сейчас тянуть (подмотка не порвёт): тяга заметно ниже прочности.</summary>
    public bool SafeToReel => State == FishingState.Fighting && lastPullTension < 0.85f;

    // Эффективная прочность лески = min(прочность самой лески, лимит удилища).
    // Раздельно задаётся LineInventory (леска как предмет) и TackleInventory (удилище).
    private float lineRawKg = 2f;   // прочность экипированной лески
    private float rodLineCapKg = 99f; // макс. леска, которую держит удилище
    public void SetLineStrength(float kg) { lineRawKg = Mathf.Max(0.1f, kg); RecomputeLine(); }
    public void SetRodLineCap(float kg) { rodLineCapKg = Mathf.Max(0.1f, kg); RecomputeLine(); }
    void RecomputeLine() { lineStrengthKg = Mathf.Min(lineRawKg, rodLineCapKg); }

    /// <summary>Момент поклёвки (для звука/вибрации/подсказки).</summary>
    public System.Action OnBite;
    /// <summary>Рыба поймана. Аргументы: вид и разыгранный вес (кг).</summary>
    public System.Action<FishData, float> FishCaught;
    /// <summary>Рыба сорвалась/ушла (промах подсечки или обрыв).</summary>
    public System.Action FishEscaped;

    private Transform rodTip;
    private VerletLine line;
    private GameObject bobber;
    private Vector3 bobberTarget;
    private Vector3 bobberStart;
    private float castProgress;
    private bool castHitWater;
    private Camera mainCamera;
    private float waterLevelY = -0.5f;
    private Vector3 bobberFullScale = Vector3.one;
    private Terrain surfaceTerrain;
    private bool landedOnWater;
    private float bobberVelY;     // вертикальная скорость поплавка (плавучесть)
    private float bobberOffsetY;  // смещение от поверхности воды (плавучесть)

    // --- Runtime-состояние поклёвки/борьбы (НЕ в FishData — это про конкретную особь и текущий момент) ---
    private FishData pendingFish;     // кандидат, который клюнет по таймеру (ещё не на крючке)
    private FishData hookedFish;      // вид, реально подсечённый и на крючке
    private float currentFishWeight;  // разыгранный вес особи (кг)
    private float currentFishLength;  // разыгранная длина особи (см)
    private float biteTimer;          // отсчёт до поклёвки (сек)
    private float biteWindowTimer;    // отсчёт окна подсечки (сек)
    private float jerkTimer;          // отсчёт до следующего дёрганья поплавка
    private BitePattern bitePattern;  // вид текущей поклёвки
    private Vector3 biteDragDir;      // куда «ведёт» (горизонталь)
    private float biteLieT;           // 0..1 — поплавок ложится плашмя (Lift)
    private float lineTension;        // натяжение лески (0..1, >=1 = обрыв)
    private float lastPullTension;    // нагрузка тяги рыбы / прочность лески (для HUD)
    private float vigor;              // бодрость рыбы 1.0 → vigorFloor

    /// <summary>Фазы рыбы в вываживании: держит / идёт / рывок.</summary>
    enum FightPhase { Hold, Run, Surge }
    private FightPhase fightPhase;
    private float surgeTimer;         // до следующей смены фазы
    private float slackTimer;         // сколько секунд леска провисает (риск схода)
    private GameObject fishInstance;  // спавненная модель рыбы на крючке

    void Start()
    {
        var look = GetComponent<PlayerLook>();
        if (look && look.cameraTransform) mainCamera = look.cameraTransform.GetComponent<Camera>();
        if (mainCamera == null) mainCamera = Camera.main;

        var fishingRod = GetComponentInChildren<FishingRod>();
        if (fishingRod && fishingRod.tipPoint)
            rodTip = fishingRod.tipPoint;

        surfaceTerrain = Terrain.activeTerrain;
        CacheWaterLevel();
        SetupLine();
        EnsureBobber();

        // Временная диагностика в консоль (позже заменим на UI/звук).
        // Заодно — пример подписки на события через System.Action (оператор +=).
        OnBite += () => Debug.Log("[Fishing] Поклёвка! Подсекай (ЛКМ)");
        FishCaught += (fish, kg) => Debug.Log($"[Fishing] Поймал: {fish.fishName} — {kg:0.00} кг (ценность {fish.baseValue})");
        FishEscaped += () => Debug.Log("[Fishing] Рыба сорвалась");

        // Стартуем в покое: снасть висит на кончике удочки (косметически уменьшена).
        State = FishingState.Idle;
        if (bobber)
        {
            bobber.transform.position = DanglePosition();
            bobber.transform.localScale = bobberFullScale * dangleScale;
            if (line) line.Snap(RodTipPosition(), bobber.transform.position);
        }
    }

    void SetupLine()
    {
        var lineGO = new GameObject("FishingLine");
        lineGO.transform.SetParent(transform);

        var lr = lineGO.AddComponent<LineRenderer>();
        var lineMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        lineMat.color = new Color(0.7f, 0.7f, 0.8f, 0.8f);
        lineMat.SetFloat("_Surface", 1); // transparent
        lr.material = lineMat;
        lr.startWidth = 0.005f;
        lr.endWidth = 0.005f;
        lr.numCapVertices = 2; // мягкие концы

        // Живая леска через Verlet-симуляцию (отдельный компонент).
        line = lineGO.AddComponent<VerletLine>();
        // Якорь начала — кончик удочки: VerletLine читает его в своём LateUpdate,
        // когда RodBend уже изогнул бланк (иначе леска отставала бы на кадр).
        line.startAnchor = rodTip;
    }

    void EnsureBobber()
    {
        if (bobber) return;

        if (bobberPrefab)
        {
            bobber = Instantiate(bobberPrefab);
        }
        else
        {
            // Процедурный ваглер (тело+антенна+киль) — под стать процедурному спиннингу.
            bobber = ProceduralFloat.Build();
        }
        bobber.name = "Bobber";
        bobberFullScale = bobber.transform.localScale;

        // В покое поплавок не должен падать от собственной физики — он на леске.
        var rb = bobber.GetComponent<Rigidbody>();
        if (rb) rb.isKinematic = true;
    }

    void CacheWaterLevel()
    {
        var lake = GameObject.Find("Lake");
        if (lake)
        {
            var center = lake.transform.position;
            if (Physics.Raycast(center + Vector3.up * 50f, Vector3.down, out var hit, 100f))
                waterLevelY = hit.point.y;
        }
    }

    /// <summary>Точка, где снасть висит на кончике удочки (мировые координаты).</summary>
    Vector3 DanglePosition()
    {
        Vector3 basePos = rodTip ? rodTip.position
                                 : mainCamera.transform.position + mainCamera.transform.forward * 0.5f;
        return basePos + mainCamera.transform.forward * dangleForward + Vector3.down * dangleDrop;
    }

    Vector3 RodTipPosition()
    {
        return rodTip ? rodTip.position
                      : mainCamera.transform.position + mainCamera.transform.forward * 0.5f;
    }

    void Update()
    {
        if (mainCamera == null) return;

        IsReeling = false; // выставится в Floating, если подматываем

        // Магазин открыт — игровой ввод/логика рыбалки на паузе (клик уходит в UI).
        if (!EconomyHUD.ShopOpen)
        switch (State)
        {
            case FishingState.Idle: UpdateIdle(); break;
            case FishingState.Charging: UpdateCharging(); break;
            case FishingState.Casting: UpdateCasting(); break;
            case FishingState.Floating: UpdateFloating(); break;
            case FishingState.Bite: UpdateBite(); break;
            case FishingState.Fighting: UpdateFighting(); break;
            case FishingState.Caught: UpdateCaught(); break;
        }

        // Кормим живую леску концами: кончик удочки ↔ поплавок.
        if (line && bobber)
        {
            line.SetEndpoints(RodTipPosition(), bobber.transform.position);
            // Натяжение для визуала «струны»: только в вываживании (леска звенит к обрыву).
            line.Tension01 = (State == FishingState.Fighting) ? lineTension : 0f;
        }
    }

    void UpdateIdle()
    {
        DangleBobber();

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            State = FishingState.Charging;
            CurrentPower = minPower;
        }
    }

    void UpdateCharging()
    {
        // Снасть всё ещё висит на кончике, пока копим силу.
        DangleBobber();

        if (Mouse.current.leftButton.isPressed)
        {
            CurrentPower = Mathf.Min(CurrentPower + chargeSpeed * Time.deltaTime, maxPower);
        }
        else if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            StartCast();
        }
    }

    /// <summary>Плавно держит поплавок в висячем положении + лёгкое покачивание.</summary>
    void DangleBobber()
    {
        if (!bobber) return;
        Vector3 target = DanglePosition();
        target += Vector3.up * (Mathf.Sin(Time.time * 1.5f) * 0.01f);
        float k = dangleFollow * Time.deltaTime;
        bobber.transform.position = Vector3.Lerp(bobber.transform.position, target, k);
        bobber.transform.localScale = Vector3.Lerp(bobber.transform.localScale, bobberFullScale * dangleScale, k);
        bobber.transform.rotation = Quaternion.Slerp(bobber.transform.rotation, Quaternion.identity, k); // снова вертикально
    }

    void StartCast()
    {
        State = FishingState.Casting;
        castProgress = 0f;
        castHitWater = false;

        Ray ray = mainCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        float distance = Mathf.Lerp(5f, 30f, Mathf.InverseLerp(minPower, maxPower, CurrentPower));

        Vector3 forward = ray.direction;
        forward.y = 0f;
        forward.Normalize();

        // Точка приводнения по горизонтали.
        Vector3 aim = ray.origin + forward * distance;

        // Есть ли вода в этой точке? Рейкаст вниз по слою Water.
        int waterMask = LayerMask.GetMask("Water");
        RaycastHit wh;
        bool hasWater = Physics.Raycast(new Vector3(aim.x, aim.y + 200f, aim.z),
                                        Vector3.down, out wh, 500f, waterMask);
        float waterY = hasWater ? wh.point.y : float.NegativeInfinity;
        float groundY = surfaceTerrain
            ? surfaceTerrain.SampleHeight(aim) + surfaceTerrain.GetPosition().y
            : float.NegativeInfinity;

        // Вода — только если поверхность воды реально есть И рельеф под ней
        // (суша, торчащая над водой, считается землёй).
        landedOnWater = hasWater && groundY <= waterY + 0.03f;

        bobberTarget = aim;
        bobberTarget.y = landedOnWater ? waterY + 0.05f : groundY + bobberGroundOffset;

        // Стартуем полёт из текущего (висячего) положения поплавка — без рывка.
        // Возвращаем игровой размер: в мире (на воде) поплавок нормального масштаба.
        if (bobber)
        {
            bobber.transform.localScale = bobberFullScale;
            bobber.transform.rotation = Quaternion.identity; // в полёте — вертикально
        }
        bobberStart = bobber ? bobber.transform.position : RodTipPosition();
    }

    void UpdateCasting()
    {
        if (!bobber) { State = FishingState.Idle; return; }

        castProgress += Time.deltaTime * castSpeed;
        float t = Mathf.Clamp01(castProgress);

        Vector3 pos = Vector3.Lerp(bobberStart, bobberTarget, t);
        pos.y += arcHeight * Mathf.Sin(t * Mathf.PI);
        pos.y = Mathf.Max(pos.y, bobberTarget.y);
        bobber.transform.position = pos;

        if (t >= 1f)
        {
            if (!castHitWater)
            {
                pos.y = bobberTarget.y;
                bobber.transform.position = pos;
                castHitWater = true;
            }
            // Стравлено столько лески, на сколько закинули.
            LineOut = Vector3.Distance(RodTipPosition(), bobber.transform.position);
            State = FishingState.Floating;
            if (landedOnWater)
            {
                WaterImpact?.Invoke(bobberTarget);   // всплеск + рябь
                bobberOffsetY = -plungeDepth;        // поплавок ныряет — дальше всплывёт пружиной
                bobberVelY = 0f;
                ArmBite();                            // на воде — ждём поклёвку
            }
        }
    }

    void UpdateFloating()
    {
        if (!bobber) { State = FishingState.Idle; return; }

        Vector3 tip = RodTipPosition();

        // Подмотка: пока зажата ЛКМ — стравленной лески становится меньше.
        IsReeling = Mouse.current.leftButton.isPressed;
        if (IsReeling)
        {
            LineOut = Mathf.Max(minLineOut, LineOut - reelSpeed * Time.deltaTime);
            biteTimer = -1f; // дёргаем снасть — рыба пока не клюёт (сбросим/перевзведём при паузе)
        }
        else if (landedOnWater && !useExternalBite)
        {
            // Спокойно ждём: отсчитываем время до поклёвки (внутренний таймер).
            if (biteTimer < 0f) ArmBite();          // вернулись к покою — перевзвести таймер
            biteTimer -= Time.deltaTime;
            if (biteTimer <= 0f) { StartBite(); return; }
        }

        ConstrainBobberToLine(tip);

        // Смотали почти всё — снасть пришла к удочке, возврат в покой.
        if (LineOut <= minLineOut + 0.01f && Vector3.Distance(bobber.transform.position, tip) <= 1f)
            State = FishingState.Idle;
    }

    /// <summary>
    /// Держит поплавок согласно длине лески LineOut: на воде — скользит по поверхности
    /// (леска как гипотенуза), на земле — тянется по прямой, при слабине на воде — плавучесть.
    /// Вынесено, чтобы переиспользовать и в Floating, и в Fighting.
    /// </summary>
    void ConstrainBobberToLine(Vector3 tip)
    {
        Vector3 toBob = bobber.transform.position - tip;
        bool taut = toBob.magnitude > LineOut;

        // Волнение: смещение поверхности в точке поплавка (0, если воды/волн нет).
        // bobberTarget.y хранит СРЕДНИЙ уровень — волна добавляется поверх него,
        // так вся остальная логика (леска-гипотенуза и т.п.) остаётся без изменений.
        float waveOff = (landedOnWater && WaterSurface.Instance)
            ? WaterSurface.Instance.WaveOffsetAt(bobber.transform.position) : 0f;

        if (taut && landedOnWater)
        {
            // Вода: леска — гипотенуза от приподнятого кончика к воде.
            // Доступная горизонталь = sqrt(LineOut² − высота²).
            float height = tip.y - bobberTarget.y;
            if (LineOut > height)
            {
                float horiz = Mathf.Sqrt(LineOut * LineOut - height * height);
                Vector3 flatTip = new Vector3(tip.x, bobberTarget.y, tip.z);
                Vector3 flatDir = bobber.transform.position - flatTip; flatDir.y = 0f;
                float curH = flatDir.magnitude;
                Vector3 skim = flatTip + flatDir.normalized * Mathf.Min(curH, horiz);
                skim.y = bobberTarget.y + waveOff; // скользит по волнующейся поверхности
                bobber.transform.position = skim;
            }
            else
            {
                // Лески меньше высоты кончика — поплавок поднимается, вися под ним.
                bobber.transform.position = tip + Vector3.down * LineOut;
            }
        }
        else if (taut)
        {
            // Земля: просто тянем по прямой к кончику на радиус LineOut.
            bobber.transform.position = tip + toBob.normalized * LineOut;
        }
        else if (landedOnWater)
        {
            // Плавучесть: затухающая пружина к поверхности воды (нырнул → всплывает,
            // качается и успокаивается) + лёгкая фоновая качка.
            float force = -buoyancyStiffness * bobberOffsetY - buoyancyDamping * bobberVelY;
            bobberVelY += force * Time.deltaTime;
            bobberOffsetY += bobberVelY * Time.deltaTime;

            Vector3 p = bobber.transform.position;
            // Средний уровень + волна (поплавок следует поверхности) + пружина нырка.
            p.y = bobberTarget.y + waveOff + bobberOffsetY + Mathf.Sin(Time.time * 1.5f) * idleWobble;
            bobber.transform.position = p;
        }
        // (на земле со слабиной поплавок остаётся как лежал)

        // Ориентация: на воде — по нормали волны (наклоняется на склонах), на земле — на боку.
        Quaternion targetRot;
        if (landedOnWater)
        {
            Vector3 n = WaterSurface.Instance
                ? WaterSurface.Instance.NormalAt(bobber.transform.position) : Vector3.up;
            targetRot = Quaternion.FromToRotation(Vector3.up, n);
            // Лещовый «подъём»: огрузка снята — поплавок заваливается плашмя на воду.
            if (biteLieT > 0f)
                targetRot = Quaternion.Slerp(targetRot,
                    Quaternion.FromToRotation(Vector3.up, biteDragDir), biteLieT);
        }
        else targetRot = Quaternion.Euler(90f, 0f, 0f);
        bobber.transform.rotation = Quaternion.Slerp(bobber.transform.rotation, targetRot, 8f * Time.deltaTime);
    }

    // ─────────────────────────────────────────────────────────────────────────
    //  Поклёвка → подсечка → вываживание
    // ─────────────────────────────────────────────────────────────────────────

    /// <summary>Взводит таймер до следующей поклёвки по выбранной рыбе (или средний, если выбор позже).</summary>
    void ArmBite()
    {
        // Кто потенциально клюнет — определяем заранее, чтобы взять её диапазон задержки.
        pendingFish = PickFish();
        if (pendingFish != null)
            biteTimer = Random.Range(pendingFish.minBiteDelay, pendingFish.maxBiteDelay);
        else
            biteTimer = float.PositiveInfinity; // рыбы в водоёме нет — поклёвок не будет
    }

    /// <summary>Взвешенный случайный выбор вида по spawnWeight (чаще — у кого больше вес).</summary>
    FishData PickFish()
    {
        if (fishInLake == null || fishInLake.Length == 0) return null;

        float total = 0f;
        foreach (var f in fishInLake) if (f) total += Mathf.Max(0f, f.spawnWeight);
        if (total <= 0f) return null;

        float roll = Random.Range(0f, total);
        foreach (var f in fishInLake)
        {
            if (!f) continue;
            roll -= Mathf.Max(0f, f.spawnWeight);
            if (roll <= 0f) return f;
        }
        return fishInLake[fishInLake.Length - 1];
    }

    /// <summary>
    /// Внешний запуск поклёвки (вызывает FishSchool, когда подплывшая рыба достигла наживки).
    /// Возвращает true, если поклёвка принята (снасть на воде и ждёт).
    /// </summary>
    public bool TryStartBite(FishData fish)
    {
        if (fish == null || State != FishingState.Floating || !landedOnWater) return false;
        pendingFish = fish;
        StartBite();
        return true;
    }

    /// <summary>Поклёвка: поплавок «играет» по одному из паттернов, у игрока окно hookWindow на подсечку.</summary>
    void StartBite()
    {
        hookedFish = pendingFish;          // эта рыба сейчас теребит наживку
        State = FishingState.Bite;
        biteWindowTimer = hookedFish.hookWindow;

        // Вид поклёвки — по характерному стилю вида (см. PickBitePattern).
        bitePattern = PickBitePattern(hookedFish.biteStyle);

        float ang = Random.value * Mathf.PI * 2f;
        biteDragDir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
        biteLieT = 0f;
        // Первое событие паттерна: тычки сразу, погружение — после короткой паузы (рыба «пробует»).
        jerkTimer = bitePattern == BitePattern.Plunge ? Random.Range(0.2f, 0.5f) : 0.1f;
        OnBite?.Invoke();
    }

    /// <summary>Взвешенный выбор паттерна поплавка по стилю вида: [Nibble, Plunge, Drag, Lift].</summary>
    BitePattern PickBitePattern(FishData.BiteStyle style)
    {
        float[] w;
        switch (style)
        {
            case FishData.BiteStyle.Nibbler: w = new[] { 0.65f, 0.15f, 0.15f, 0.05f }; break; // бель теребит
            case FishData.BiteStyle.Plunger: w = new[] { 0.15f, 0.60f, 0.20f, 0.05f }; break; // окунь топит
            case FishData.BiteStyle.Dragger: w = new[] { 0.10f, 0.20f, 0.60f, 0.10f }; break; // карп/линь ведут
            case FishData.BiteStyle.Lifter:  w = new[] { 0.20f, 0.10f, 0.20f, 0.50f }; break; // лещ поднимает
            default:                         w = new[] { 0.35f, 0.30f, 0.20f, 0.15f }; break; // вперемешку
        }
        float roll = Random.value, acc = 0f;
        for (int i = 0; i < 4; i++) { acc += w[i]; if (roll <= acc) return (BitePattern)i; }
        return BitePattern.Nibble;
    }

    void UpdateBite()
    {
        if (!bobber) { State = FishingState.Idle; return; }
        Vector3 tip = RodTipPosition();

        // Поплавок «играет» по выбранному паттерну. Все нырки — импульсами в готовую
        // пружину плавучести (bobberVelY/bobberOffsetY): физика отыграет движение сама.
        jerkTimer -= Time.deltaTime;
        switch (bitePattern)
        {
            case BitePattern.Nibble: // мелкие частые тычки, нерегулярные
                if (jerkTimer <= 0f)
                {
                    bobberVelY -= biteJerk * Random.Range(0.25f, 0.5f);
                    jerkTimer = Random.Range(0.12f, 0.45f);
                }
                break;

            case BitePattern.Plunge: // редкие мощные погружения «с головой»
                if (jerkTimer <= 0f)
                {
                    bobberVelY -= biteJerk * 2.2f;
                    jerkTimer = Random.Range(0.8f, 1.3f);
                }
                break;

            case BitePattern.Drag:   // ведёт вбок, постепенно притапливая
                bobber.transform.position += biteDragDir * (biteDragSpeed * Time.deltaTime);
                bobberVelY -= 0.35f * Time.deltaTime; // мягкое притапливание (не импульс)
                break;

            case BitePattern.Lift:   // лещ поднял наживку — поплавок всплывает и ложится
                bobberOffsetY = Mathf.MoveTowards(bobberOffsetY, biteLiftHeight, 0.07f * Time.deltaTime);
                bobberVelY = 0f; // пружину глушим — подъём плавный, без качания
                biteLieT = Mathf.MoveTowards(biteLieT, 1f, 1.4f * Time.deltaTime);
                break;
        }
        ConstrainBobberToLine(tip);

        // Подсечка: нажатие ЛКМ в окне.
        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            StartFight();
            return;
        }

        // Окно вышло — рыба ушла с наживкой, продолжаем ждать новую поклёвку.
        biteWindowTimer -= Time.deltaTime;
        if (biteWindowTimer <= 0f)
        {
            FishEscaped?.Invoke();
            hookedFish = null;     // ушла с наживкой — на крючке никого
            biteLieT = 0f;         // поплавок встаёт обратно (Slerp ориентации отыграет)
            ArmBite();
            State = FishingState.Floating;
        }
    }

    /// <summary>Удачная подсечка: «рожаем» конкретную особь и входим в вываживание.</summary>
    void StartFight()
    {
        currentFishWeight = hookedFish.RollWeight();   // вес именно этой рыбы (runtime)
        currentFishLength = hookedFish.RollLength();
        vigor = 1f;                                    // бодрость на старте
        biteLieT = 0f;                                 // лежащий поплавок — снова в работу
        lineTension = 0f;
        fightPhase = FightPhase.Run;                   // подсечённая рыба сразу пошла
        surgeTimer = Random.Range(0.6f, 1.4f);
        slackTimer = 0f;
        Debug.Log($"[Fishing] Подсёк — вываживание: {hookedFish.fishName}, вес {currentFishWeight:0.00} кг, длина {currentFishLength:0} см");
        SpawnFishModel();
        State = FishingState.Fighting;
    }

    /// <summary>Создаёт визуальную модель рыбы у поплавка (если у вида она задана).</summary>
    void SpawnFishModel()
    {
        if (fishInstance) Destroy(fishInstance);
        fishInstance = null;
        if (!hookedFish) { Debug.LogWarning("[Fishing] SpawnFishModel: hookedFish == null"); return; }
        if (!hookedFish.modelPrefab) { Debug.LogWarning($"[Fishing] У '{hookedFish.fishName}' не задан modelPrefab"); return; }

        fishInstance = Instantiate(hookedFish.modelPrefab);
        fishInstance.name = "HookedFish";
        fishInstance.transform.localScale = Vector3.one;

        // Гасим возможную физику/коллайдеры модели — рыба ведётся вручную.
        foreach (var rb in fishInstance.GetComponentsInChildren<Rigidbody>()) rb.isKinematic = true;
        foreach (var col in fishInstance.GetComponentsInChildren<Collider>()) col.enabled = false;
        // Скиннед-меш у крючка/трофея виден крупно и под разными углами — пусть не
        // отсекается по устаревшим bounds (иначе мигает/пропадает при резких поворотах).
        foreach (var smr in fishInstance.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            smr.updateWhenOffscreen = true;

        // Авто-масштаб под длину особи (см → м): размер не зависит от единиц импорта FBX.
        float targetM = Mathf.Clamp(currentFishLength / 100f, 0.15f, 1.2f);
        FitModelToMeters(fishInstance, targetM);
    }

    void UpdateFighting()
    {
        if (!bobber || hookedFish == null) { State = FishingState.Idle; return; }
        Vector3 tip = RodTipPosition();
        float dt = Time.deltaTime;
        float strengthN = hookedFish.fightStrength;

        // 1) Бодрость рыбы падает со временем до порога (рыба устаёт → тянет слабее).
        vigor = Mathf.MoveTowards(vigor, vigorFloor, vigorDecayPerSec * dt);

        // 2) Фазы поведения: бодрая рыба чаще рвётся (Surge), уставшая — больше держит (Hold).
        surgeTimer -= dt;
        if (surgeTimer <= 0f)
        {
            float v01 = FishStamina01;                      // 1 = полна сил
            float roll = Random.value;
            if (roll < 0.30f + 0.40f * v01) fightPhase = FightPhase.Surge;
            else if (roll < 0.55f + 0.25f * v01) fightPhase = FightPhase.Run;
            else fightPhase = FightPhase.Hold;
            surgeTimer = fightPhase == FightPhase.Surge
                ? Random.Range(0.6f, 1.1f) : Random.Range(1.0f, 2.0f);
        }
        bool surging = fightPhase == FightPhase.Surge;

        // 3) ФИЗИКА ТЯГИ: тяга (кг) = вес × сила вида × бодрость(+рывок).
        //    Натяжение лески = тяга / прочность. Рывок добавляет всплеск бодрости.
        float vigorEff = vigor + (surging ? surgeVigorBonus : 0f);
        float pullKg = currentFishWeight * strengthN * vigorEff;
        float pullTension = pullKg / Mathf.Max(0.1f, lineStrengthKg);
        lastPullTension = pullTension; // для HUD (опасно ли тянуть)

        bool reeling = Mouse.current.leftButton.isPressed;
        IsReeling = reeling;

        // 4) Леска. Подмотка тянет натяжение к pullTension (если тяга > прочности → за 1 = ОБРЫВ).
        //    Слабина — натяжение падает; сильная рыба при этом сама стравливает леску (уходит).
        if (reeling)
        {
            lineTension = Mathf.MoveTowards(lineTension, pullTension, tensionRise * (1f + strengthN) * dt);
            LineOut -= landReelSpeed * dt;                  // подматываем — рыба ближе
        }
        else
        {
            lineTension = Mathf.MoveTowards(lineTension, 0f, tensionFall * dt);
            if (pullKg > lineStrengthKg * 0.4f)             // активная рыба на слабине забирает леску
                LineOut += pullTension * 0.18f * dt;
        }
        LineOut = Mathf.Max(minLineOut, LineOut);

        // Рыба тащит поплавок прочь (виляя), пока активна.
        if (surging || pullTension > 0.5f)
        {
            Vector3 away = bobber.transform.position - tip; away.y = 0f;
            if (away.sqrMagnitude > 0.01f)
            {
                Vector3 dir = (away.normalized
                    + new Vector3(Mathf.Sin(Time.time * 0.9f), 0f, Mathf.Cos(Time.time * 1.3f)) * 0.4f).normalized;
                bobber.transform.position += dir * (pullKg * 0.04f * dt);
            }
        }

        // 5) Долгая слабина → рыба выплёвывает крючок.
        if (lineTension < 0.1f)
        {
            slackTimer += dt;
            if (slackTimer > slackEscapeSeconds
                && Random.value < (0.2f + hookedFish.escapeRisk) * dt)
            {
                FishEscaped?.Invoke();
                EndFight();
                return;
            }
        }
        else slackTimer = 0f;

        // 6) Исходы.
        if (lineTension >= 1f)        // перетянул под рывком — обрыв
        {
            FishEscaped?.Invoke();
            EndFight();
            return;
        }

        ConstrainBobberToLine(tip);
        AnimateFishModel(tip);

        if (LineOut <= minLineOut + 0.01f)   // подвёл к кончику — поймал!
        {
            FishCaught?.Invoke(hookedFish, currentFishWeight);
            StartTrophy();
        }
    }

    /// <summary>Показ улова: модель рыбы прикрепляется перед камерой и медленно вращается.</summary>
    void StartTrophy()
    {
        IsReeling = false;
        if (fishInstance && mainCamera)
        {
            // Подгоняем размер под трофейный, затем крепим перед камерой.
            FitModelToMeters(fishInstance, trophySizeMeters);
            fishInstance.transform.SetParent(mainCamera.transform, false);
            fishInstance.transform.localPosition = new Vector3(0f, -0.05f, trophyDistance);
            fishInstance.transform.localRotation = Quaternion.Euler(0f, -90f, 0f); // боком к зрителю
        }
        State = FishingState.Caught;
    }

    void UpdateCaught()
    {
        // Медленно крутим трофей вокруг вертикали — рассмотреть со всех сторон.
        if (fishInstance)
            fishInstance.transform.Rotate(Vector3.up, trophyRotateSpeed * Time.deltaTime, Space.Self);

        // ЛКМ — закрыть показ и вернуться к рыбалке.
        if (Mouse.current.leftButton.wasPressedThisFrame)
            EndFight();
    }

    /// <summary>
    /// Равномерно масштабирует модель так, чтобы её наибольшая сторона ≈ targetM метров.
    /// Меряет по bounds МЕШ-АССЕТОВ (sharedMesh) — стабильны сразу, в отличие от
    /// Renderer.bounds у свежезаспавненного SkinnedMeshRenderer (скиннинг считается при
    /// первом рендере → мусорные bounds → микроскопическая рыба). ВАЖНО: меш-рендерер
    /// часто сидит на дочернем объекте со своим масштабом (у этих моделей body=0.25),
    /// поэтому bounds меша приводим в пространство корня через матрицу рендерер→корень.
    /// </summary>
    void FitModelToMeters(GameObject go, float targetM)
    {
        go.transform.localScale = Vector3.one;
        go.transform.rotation = Quaternion.identity; // ровный замер; поворот выставит вызывающий
        float maxDim = MeasureLocalMaxDim(go);
        if (maxDim > 0.0001f) go.transform.localScale = Vector3.one * (targetM / maxDim);
        else go.transform.localScale = Vector3.one * fishModelScale;
    }

    /// <summary>Наибольшая сторона модели в пространстве её корня (учитывает масштабы дочерних мешей).</summary>
    public static float MeasureLocalMaxDim(GameObject go)
    {
        Matrix4x4 toRoot = go.transform.worldToLocalMatrix;
        Bounds local = default; bool has = false;
        foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr.sharedMesh == null) continue;
            EncapsulateMesh(ref local, ref has, smr.sharedMesh.bounds, toRoot * smr.transform.localToWorldMatrix);
        }
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null) continue;
            EncapsulateMesh(ref local, ref has, mf.sharedMesh.bounds, toRoot * mf.transform.localToWorldMatrix);
        }
        return has ? Mathf.Max(local.size.x, local.size.y, local.size.z) : 0f;
    }

    /// <summary>Трансформирует 8 углов bounds меша матрицей m и добавляет в общий bounds.</summary>
    static void EncapsulateMesh(ref Bounds acc, ref bool has, Bounds mesh, Matrix4x4 m)
    {
        Vector3 c = mesh.center, e = mesh.extents;
        for (int i = 0; i < 8; i++)
        {
            var corner = m.MultiplyPoint3x4(c + new Vector3(
                (i & 1) == 0 ? -e.x : e.x,
                (i & 2) == 0 ? -e.y : e.y,
                (i & 4) == 0 ? -e.z : e.z));
            if (!has) { acc = new Bounds(corner, Vector3.zero); has = true; }
            else acc.Encapsulate(corner);
        }
    }

    /// <summary>Держит модель рыбы у поплавка, носом к удочке, с трепыханием (сильнее на рывке).</summary>
    void AnimateFishModel(Vector3 tip)
    {
        if (!fishInstance || !bobber) return;

        // Рыба у самой поверхности рядом с поплавком (чуть ниже, чтобы спинка виднелась).
        Vector3 pos = bobber.transform.position + Vector3.down * 0.03f;
        fishInstance.transform.position = pos;

        // Нос — к кончику удочки (по горизонтали).
        Vector3 toTip = tip - pos; toTip.y = 0f;
        if (toTip.sqrMagnitude > 0.0001f)
        {
            Quaternion look = Quaternion.LookRotation(toTip.normalized, Vector3.up);
            // Трепыхание: рыскание + лёгкий крен. На рывке — резче.
            float amp = thrashAngle * (FishSurging ? 1f : 0.4f);
            float wob = Mathf.Sin(Time.time * thrashSpeed) * amp;
            fishInstance.transform.rotation = look
                                            * Quaternion.Euler(fishModelForwardEuler)
                                            * Quaternion.Euler(0f, wob, wob * 0.5f);
        }
    }

    /// <summary>Сброс состояния борьбы и возврат снасти в покой.</summary>
    void EndFight()
    {
        if (fishInstance) Destroy(fishInstance);
        fishInstance = null;
        hookedFish = null;
        currentFishWeight = 0f;
        currentFishLength = 0f;
        vigor = 1f;
        lineTension = 0f;
        fightPhase = FightPhase.Hold;
        slackTimer = 0f;
        State = FishingState.Idle;
    }

}
