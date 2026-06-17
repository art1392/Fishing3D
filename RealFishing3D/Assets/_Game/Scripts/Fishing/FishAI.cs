using UnityEngine;

/// <summary>
/// Поведение одной рыбы. В обычном режиме — стайность (boids: разделение, выравнивание,
/// сплочение) + блуждание (wander) + мягкое удержание в объёме косяка. В режиме подплытия
/// (BeginApproach) идёт прямо к наживке и при достижении сообщает менеджеру.
///
/// Параметры и список соседей хранит общий FishSchool — рыба лишь читает их.
/// Нос модели считаем по +Z (у рабочих Quaternius-моделей длина вдоль Z).
/// </summary>
public class FishAI : MonoBehaviour
{
    public FishData Data { get; private set; }
    public Vector3 Velocity { get; private set; }
    public bool IsApproaching { get; private set; }

    private FishSchool school;
    private Vector3 wanderDir;
    private float wanderTimer;
    private float prevY;

    public void Init(FishSchool s, FishData d, Vector3 startVel)
    {
        school = s;
        Data = d;
        Velocity = startVel;
        wanderDir = startVel.sqrMagnitude > 0.0001f ? startVel.normalized : Random.onUnitSphere;
        prevY = transform.position.y;
    }

    public void BeginApproach() => IsApproaching = true;
    public void StopApproach() => IsApproaching = false;

    void Update()
    {
        if (school == null) return;
        float dt = Time.deltaTime;

        // 1) Накапливаем ускорение по правилам поведения.
        Vector3 accel;
        if (IsApproaching)
        {
            Vector3 toBait = school.BaitPos - transform.position;
            accel = (toBait.sqrMagnitude > 0.0001f ? toBait.normalized : transform.forward) * school.approachAccel;
        }
        else
        {
            accel = SchoolingAccel() + WanderAccel(dt) + BoundsAccel();
        }

        // 2) Интегрируем скорость с ограничением.
        Velocity += accel * dt;
        float spd = Velocity.magnitude;
        float maxS = IsApproaching ? school.maxSpeed * 1.3f : school.maxSpeed;
        if (spd > maxS) Velocity = Velocity / spd * maxS;
        else if (spd < school.minSpeed) Velocity = (spd > 0.0001f ? Velocity / spd : transform.forward) * school.minSpeed;

        // 3) Двигаемся и держимся в объёме.
        transform.position += Velocity * dt;
        school.ClampToVolume(transform);

        // Вышли спинкой на поверхность — лёгкий всплеск (без подплытия к наживке).
        float wy = school.WaterSurfaceY;
        if (!IsApproaching && prevY <= wy && transform.position.y > wy)
            school.NotifyBreach(transform.position);
        prevY = transform.position.y;

        // 4) Нос — по направлению движения, но рыба НЕ задирает нос вертикально:
        // сильно гасим Y у направления взгляда (реальная рыба идёт почти горизонтально,
        // даже когда всплывает). Без этого у поверхности рыба вставала «на дыбы».
        Vector3 look = Velocity; look.y *= 0.15f;
        if (look.sqrMagnitude > 0.0001f)
        {
            Quaternion want = Quaternion.LookRotation(look.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, want, school.turnSpeed * dt);
        }

        // 5) Доплыли до наживки — сообщаем менеджеру.
        if (IsApproaching && Vector3.Distance(transform.position, school.BaitPos) <= school.biteReachDistance)
            school.OnFishReachedBait(this);
    }

    /// <summary>Три классических правила стайности по соседям в радиусе.</summary>
    Vector3 SchoolingAccel()
    {
        Vector3 sep = Vector3.zero, aliVel = Vector3.zero, cohPos = Vector3.zero;
        int neighbors = 0, separators = 0;

        var list = school.Fishes;
        for (int i = 0; i < list.Count; i++)
        {
            var other = list[i];
            if (other == this || other == null || !other.isActiveAndEnabled) continue;

            Vector3 offset = transform.position - other.transform.position;
            float dist = offset.magnitude;
            if (dist > school.neighborRadius || dist < 0.0001f) continue;

            aliVel += other.Velocity;
            cohPos += other.transform.position;
            neighbors++;

            if (dist < school.separationRadius) { sep += offset / dist; separators++; } // отталкивание тем сильнее, чем ближе
        }

        Vector3 a = Vector3.zero;
        if (separators > 0)
            a += (sep / separators).normalized * (school.wSeparation * school.maxSpeed);
        if (neighbors > 0)
        {
            a += (aliVel / neighbors).normalized * (school.wAlignment * school.maxSpeed);
            Vector3 toCenter = (cohPos / neighbors) - transform.position;
            if (toCenter.sqrMagnitude > 0.0001f)
                a += toCenter.normalized * (school.wCohesion * school.maxSpeed);
        }
        return a;
    }

    /// <summary>Блуждание: медленно поворачивающийся вектор «куда плыть просто так».</summary>
    Vector3 WanderAccel(float dt)
    {
        wanderTimer -= dt;
        if (wanderTimer <= 0f)
        {
            wanderTimer = Random.Range(1.5f, 3.5f);
            Vector3 jitter = Random.insideUnitSphere;
            jitter.y *= 0.5f; // по вертикали гуляем умеренно — рыба иногда выходит к поверхности
            wanderDir = (wanderDir + jitter * 0.7f).normalized;
        }
        return wanderDir * (school.wWander * school.maxSpeed);
    }

    /// <summary>Мягкий возврат к центру у границ объёма.</summary>
    Vector3 BoundsAccel()
    {
        return school.BoundsPush(transform.position) * (school.wBounds * school.maxSpeed);
    }
}
