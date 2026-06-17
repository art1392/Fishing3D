using UnityEngine;
using UnityEngine.Animations.Rigging;

/// <summary>
/// Прижимает правую кисть Y-Bot к рукояти удочки через Two-Bone IK (Animation Rigging).
/// Риг строится в рантайме (Start), т.к. удочка спавнится RodViewModel в Awake.
///
/// КАК ТЮНИТЬ: войди в Play, выдели "Y Bot" → RodHandIK и крути поля ниже —
/// цель/локоть применяются КАЖДЫЙ КАДР, поэтому результат виден сразу.
/// Нашёл хорошие значения — запиши их (они и есть сохраняемое состояние).
/// </summary>
[RequireComponent(typeof(Animator))]
public class RodHandIK : MonoBehaviour
{
    [Header("Хват: смещение цели от рукояти (в осях удочки)")]
    public Vector3 gripOffset = Vector3.zero;
    [Header("Хват: поворот кисти (градусы, относительно удочки)")]
    public Vector3 gripEuler = Vector3.zero;
    [Header("Локоть: куда направлен (смещение от плеча)")]
    public Vector3 hintOffset = new Vector3(0.3f, -0.4f, -0.3f);

    [Header("FP: спрятать голову (чтобы не лезла в кадр)")]
    public bool hideHead = true;

    [Header("Weights (меняются вживую в Play)")]
    [Range(0f, 1f)] public float positionWeight = 1f;
    [Range(0f, 1f)] public float rotationWeight = 1f;
    [Range(0f, 1f)] public float hintWeight = 1f;

    private FishingRod rod;
    private Transform root;       // плечо
    private Transform target;     // цель кисти
    private Transform hint;       // подсказка локтя
    private TwoBoneIKConstraint constraint;

    // последние применённые значения — чтобы НЕ затирать ручной драг цели в сцене
    private Vector3 _lastGripOffset, _lastGripEuler, _lastHintOffset;

    void Start()
    {
        var anim = GetComponent<Animator>();
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; // кости позируются даже когда тело не видно

        rod = Object.FindFirstObjectByType<FishingRod>();
        if (rod == null) { Debug.LogWarning("[RodHandIK] FishingRod не найдена (ещё не заспавнена?)"); return; }

        root = anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var mid = anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
        var tip = anim.GetBoneTransform(HumanBodyBones.RightHand);
        if (!root || !mid || !tip) { Debug.LogWarning("[RodHandIK] кости руки не найдены"); return; }

        // Прячем голову (FP): схлопываем кость головы — лицо/затылок не лезут в кадр.
        if (hideHead)
        {
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head) head.localScale = Vector3.zero;
        }

        // убрать прошлый риг, если был (на случай повторной сборки)
        var oldRig = transform.Find("Rig");
        if (oldRig) Destroy(oldRig.gameObject);

        var rigGO = new GameObject("Rig");
        rigGO.transform.SetParent(transform, false);
        var rig = rigGO.AddComponent<Rig>();

        var ikGO = new GameObject("RightHandIK");
        ikGO.transform.SetParent(rigGO.transform, false);
        var ik = ikGO.AddComponent<TwoBoneIKConstraint>();
        constraint = ik;

        target = new GameObject("RightHandTarget").transform;
        target.SetParent(rod.transform, true);
        hint = new GameObject("RightHandHint").transform;
        hint.SetParent(transform, true);
        ApplyTargets(); // первичная установка из полей

        var d = ik.data;
        d.root = root; d.mid = mid; d.tip = tip;
        d.target = target; d.hint = hint;
        d.targetPositionWeight = positionWeight;
        d.targetRotationWeight = rotationWeight;
        d.hintWeight = hintWeight;
        ik.data = d;

        var rb = GetComponent<RigBuilder>();
        if (!rb) rb = gameObject.AddComponent<RigBuilder>();
        rb.layers.Clear();
        rb.layers.Add(new RigLayer(rig, true));
        rb.Build();
    }

    // Применяем поля ТОЛЬКО когда они изменились. Иначе цель не трогаем —
    // тогда её можно свободно таскать гизмо в сцене (драг держится), а при свинге
    // удочки цель едет вместе с ней (она — дочерний объект удочки).
    void LateUpdate()
    {
        if (rod == null || target == null) return;
        if (gripOffset != _lastGripOffset || gripEuler != _lastGripEuler || hintOffset != _lastHintOffset)
            ApplyTargets();

        // Веса — вживую, чтобы крутить силу хвата/поворота прямо в Play.
        if (constraint != null)
        {
            var d = constraint.data;
            d.targetPositionWeight = positionWeight;
            d.targetRotationWeight = rotationWeight;
            d.hintWeight = hintWeight;
            constraint.data = d;
        }
    }

    void ApplyTargets()
    {
        Vector3 grip = rod.gripPoint ? rod.gripPoint.position : rod.transform.position;
        // rotation*offset (без масштаба корня удочки) → gripOffset в метрах, по осям удочки.
        target.position = grip + rod.transform.rotation * gripOffset;
        target.rotation = rod.transform.rotation * Quaternion.Euler(gripEuler);
        if (hint && root) hint.position = root.position + hintOffset;

        _lastGripOffset = gripOffset; _lastGripEuler = gripEuler; _lastHintOffset = hintOffset;
    }
}
