using UnityEngine;

/// <summary>
/// Процедурный обхват: сгибает кости пальцев правой руки Y-Bot в LateUpdate
/// (поверх анимации), чтобы кисть «обхватывала» удочку. IK пальцы не трогает.
/// Ось сгиба зависит от рига — подбирается полями fingerAxis/thumbAxis.
/// </summary>
[RequireComponent(typeof(Animator))]
public class HandGrip : MonoBehaviour
{
    [Header("4 пальца")]
    [Range(0f, 90f)] public float fingerCurl = 40f;   // градусов на каждую фалангу
    public Vector3 fingerAxis = new Vector3(0f, 0f, 1f);

    [Header("Большой палец")]
    [Range(0f, 90f)] public float thumbCurl = 25f;
    public Vector3 thumbAxis = new Vector3(0f, 1f, 0f);

    private Transform[] fingerBones;
    private Transform[] thumbBones;

    void Start()
    {
        var anim = GetComponent<Animator>();

        var fingers = new[]
        {
            HumanBodyBones.RightIndexProximal,  HumanBodyBones.RightIndexIntermediate,  HumanBodyBones.RightIndexDistal,
            HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
            HumanBodyBones.RightRingProximal,   HumanBodyBones.RightRingIntermediate,   HumanBodyBones.RightRingDistal,
            HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal,
        };
        var thumbs = new[]
        {
            HumanBodyBones.RightThumbProximal, HumanBodyBones.RightThumbIntermediate, HumanBodyBones.RightThumbDistal,
        };

        fingerBones = Collect(anim, fingers);
        thumbBones = Collect(anim, thumbs);
    }

    Transform[] Collect(Animator anim, HumanBodyBones[] bones)
    {
        var list = new System.Collections.Generic.List<Transform>();
        foreach (var b in bones)
        {
            var t = anim.GetBoneTransform(b);
            if (t) list.Add(t);
        }
        return list.ToArray();
    }

    // Сгибаем ПОСЛЕ анимации/IK (анимация каждый кадр ставит пальцы прямо — мы догибаем).
    void LateUpdate()
    {
        if (fingerBones != null)
            foreach (var b in fingerBones)
                b.localRotation = b.localRotation * Quaternion.AngleAxis(fingerCurl, fingerAxis.normalized);

        if (thumbBones != null)
            foreach (var b in thumbBones)
                b.localRotation = b.localRotation * Quaternion.AngleAxis(thumbCurl, thumbAxis.normalized);
    }
}
