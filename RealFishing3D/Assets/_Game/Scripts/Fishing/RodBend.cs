using UnityEngine;

/// <summary>
/// Процедурный изгиб бланка: поворачивает цепочку пивотов ProceduralRod.BlankPivots
/// с весом, растущим к кончику (квадратично = «быстрый строй» удилища).
///
/// Источники изгиба:
///  1) ЛЕСКА — тянет кончик к поплавку/рыбе: в Fighting сила = LineTension (главный
///     визуальный индикатор вываживания), в остальных состояниях — лёгкая статика.
///  2) ЗАМАХ — whip-эффект из УГЛОВОЙ СКОРОСТИ удочки: при быстром взмахе кончик
///     отстаёт от комля (инерция). Берётся из реального вращения (RodAnimator),
///     поэтому хлыст при забросе получается сам, без отдельной анимации.
///
/// Сглаживание SmoothDamp — бланк «дышит»: отрабатывает рывки с запаздыванием и
/// пружинит обратно. Кольца и леска (GuideLine) едут за пивотами автоматически.
/// Порядок кадра: RodAnimator.Update (замах) → RodBend.LateUpdate (изгиб) →
/// ProceduralRod.LateUpdate (леска по кольцам; добавлен после этого компонента).
/// </summary>
[DefaultExecutionOrder(5)] // LateUpdate ДО ProceduralRod(10): сначала изгиб, потом леска по кольцам
[RequireComponent(typeof(ProceduralRod))]
public class RodBend : MonoBehaviour
{
    [Header("Сила изгиба (градусы суммарно по бланку)")]
    [Tooltip("Максимальный изгиб при натяжении 1.0 (на грани обрыва).")]
    public float maxBendAngle = 55f;
    [Tooltip("Статический прогиб от веса снасти в покое/ожидании.")]
    public float idleBend = 3f;
    [Tooltip("Дополнительный изгиб при подмотке (леска сопротивляется).")]
    public float reelingBend = 10f;
    [Tooltip("Изгиб при поклёвке (поплавок дёргает леску).")]
    public float biteBend = 9f;

    [Header("Хлыст от замаха")]
    [Tooltip("Градусы изгиба на (градус/сек) угловой скорости удочки.")]
    public float whipFactor = 0.06f;
    [Tooltip("Потолок хлыста, градусы.")]
    public float whipMax = 18f;

    [Header("Отклик")]
    [Tooltip("Время сглаживания (меньше = жёстче бланк).")]
    public float smoothTime = 0.12f;

    [Tooltip("Строй: показатель веса к кончику (2 = быстрый, 1 = медленный/параболик).")]
    [Range(1f, 3f)] public float actionPower = 2f;

    [Header("Отладка")]
    [Tooltip("Принудительный изгиб 0..1 для тюнинга в Play (-1 = выкл).")]
    [Range(-1f, 1f)] public float debugOverride = -1f;

    private ProceduralRod rod;
    private FishingController fc;
    private float[] weights;          // доля изгиба на пивот (Σ=1)
    private Vector2 bend, bendVel;    // текущий изгиб в локальных осях удочки (x вправо, y вверх)
    private float prevSwingX;         // прошлый угол X удочки — для угловой скорости замаха
    private bool hasPrevSwing;

    void Start()
    {
        rod = GetComponent<ProceduralRod>();
        fc = GetComponentInParent<FishingController>();
        if (fc == null) Debug.LogWarning("[RodBend] FishingController не найден в родителях — изгиб только статический.");

        int n = rod.BlankPivots.Length;
        weights = new float[n];
        float sum = 0f;
        for (int i = 0; i < n; i++) { weights[i] = Mathf.Pow(i + 1f, actionPower); sum += weights[i]; }
        for (int i = 0; i < n; i++) weights[i] /= sum;
    }

    void LateUpdate()
    {
        if (rod == null || rod.BlankPivots == null) return;

        // ── 1. Целевой изгиб от лески: куда и насколько ──────────────────────
        float lineAngle = idleBend;
        if (fc != null)
        {
            switch (fc.State)
            {
                case FishingState.Fighting: lineAngle = Mathf.Lerp(idleBend, maxBendAngle, fc.LineTension); break;
                case FishingState.Bite:     lineAngle = biteBend; break;
                case FishingState.Floating: lineAngle = idleBend + (fc.IsReeling ? reelingBend : 2f); break;
                case FishingState.Casting:  lineAngle = 1f; break; // снасть летит — леска не тянет
                default:                    lineAngle = idleBend; break;
            }
        }
        if (debugOverride >= 0f) lineAngle = debugOverride * maxBendAngle;

        // Направление тяги: к поплавку, в локальных осях удочки (проекция на плоскость XY).
        Vector2 dir = Vector2.down; // нет цели — гнёт вниз (вес снасти)
        if (fc != null && fc.BobberPosition != Vector3.zero)
        {
            Vector3 local = transform.InverseTransformDirection(
                (fc.BobberPosition - transform.position).normalized);
            var d2 = new Vector2(local.x, local.y);
            if (d2.sqrMagnitude > 0.001f) dir = d2.normalized;
            else dir = Vector2.down;
        }

        // ── 2. Хлыст от замаха: угловая скорость вокруг локальной X ──────────
        float whip = 0f;
        float swingX = transform.localEulerAngles.x;
        if (hasPrevSwing && Time.deltaTime > 0.0001f)
        {
            float angVel = Mathf.DeltaAngle(prevSwingX, swingX) / Time.deltaTime; // °/сек
            // Удочка пошла вверх (angVel<0) → кончик отстаёт ВНИЗ, и наоборот.
            whip = Mathf.Clamp(angVel * whipFactor, -whipMax, whipMax);
        }
        prevSwingX = swingX; hasPrevSwing = true;

        // ── 3. Сглаживание и применение по цепочке ───────────────────────────
        Vector2 target = dir * lineAngle + new Vector2(0f, whip);
        bend = Vector2.SmoothDamp(bend, target, ref bendVel, smoothTime);

        float angle = Mathf.Min(bend.magnitude, maxBendAngle);
        if (angle < 0.01f) angle = 0f;
        // Ось поворота, отклоняющая кончик (+Z) в сторону bend: cross(Z, (bx,by,0)).
        var axis = new Vector3(-bend.y, bend.x, 0f).normalized;

        for (int i = 0; i < rod.BlankPivots.Length; i++)
        {
            rod.BlankPivots[i].localRotation = (angle > 0f)
                ? Quaternion.AngleAxis(angle * weights[i], axis)
                : Quaternion.identity;
        }
    }
}
