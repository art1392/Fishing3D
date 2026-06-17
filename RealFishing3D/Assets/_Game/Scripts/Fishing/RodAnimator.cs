using UnityEngine;

/// <summary>
/// Процедурная анимация удочки: замах при забросе + вращение катушки при сматывании.
/// Читает состояние из FishingController. Катушки в модели Quaternius нет (единый меш),
/// поэтому создаётся процедурная катушка-цилиндр (положение настраивается).
/// </summary>
[RequireComponent(typeof(FishingController))]
public class RodAnimator : MonoBehaviour
{
    [Header("Cast swing (замах)")]
    [Tooltip("Угол отклонения назад при полном заряде, градусы.")]
    public float chargeBackAngle = 22f;
    [Tooltip("Угол хлыста вперёд в момент заброса, градусы.")]
    public float castForwardAngle = 38f;
    public float castDuration = 0.4f;
    public float followSpeed = 14f;

    [Header("Reel (катушка)")]
    public bool createReel = true;
    public Vector3 reelLocalPosition = new Vector3(0f, 0f, 0.88f);
    public Vector3 reelLocalScale = new Vector3(0.5f, 0.12f, 0.5f);
    public Vector3 reelEulerOffset = new Vector3(0f, 0f, 90f);
    public Vector3 reelSpinAxis = Vector3.up;
    public float reelSpinSpeed = 720f;

    private FishingController fc;
    private Transform rod;
    private Quaternion baseLocalRot;
    private Transform reel;
    private FishingState prevState;
    private float castTimer = -1f;
    private float currentAngle;

    void Start()
    {
        fc = GetComponent<FishingController>();
        var fr = GetComponentInChildren<FishingRod>();
        if (fr)
        {
            rod = fr.transform;
            baseLocalRot = rod.localRotation;
            // У процедурного спиннинга катушка уже есть — крутим его шпулю
            // (её ось Y направлена вдоль удочки), цилиндр-заглушку не создаём.
            var pr = fr.GetComponent<ProceduralRod>();
            if (pr != null && pr.ReelSpool != null) reel = pr.ReelSpool;
            else if (createReel) reel = CreateReel(rod);
        }
        prevState = fc.State;
    }

    Transform CreateReel(Transform rodRoot)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "Reel";
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(rodRoot, false);
        go.transform.localPosition = reelLocalPosition;
        go.transform.localScale = reelLocalScale;
        go.transform.localRotation = Quaternion.Euler(reelEulerOffset);

        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.color = new Color(0.15f, 0.15f, 0.18f);
        go.GetComponent<MeshRenderer>().material = mat;
        return go.transform;
    }

    void Update()
    {
        if (rod == null || fc == null) return;

        FishingState s = fc.State;
        // Поймали момент заброса — запускаем хлыст.
        if (s == FishingState.Casting && prevState != FishingState.Casting) castTimer = 0f;
        prevState = s;

        float targetAngle = 0f;

        if (s == FishingState.Charging)
        {
            // Чем больше заряд, тем сильнее отводим удочку назад.
            float pw = Mathf.InverseLerp(fc.minPower, fc.maxPower, fc.CurrentPower);
            targetAngle = -chargeBackAngle * pw;
        }

        if (castTimer >= 0f)
        {
            castTimer += Time.deltaTime;
            float u = castTimer / castDuration;
            if (u >= 1f) { castTimer = -1f; targetAngle = 0f; }
            else if (u < 0.45f)
                // фаза разгона: из положения "назад" резко вперёд
                targetAngle = Mathf.Lerp(-chargeBackAngle, castForwardAngle, Mathf.SmoothStep(0f, 1f, u / 0.45f));
            else
                // фаза возврата: из "вперёд" в нейтраль
                targetAngle = Mathf.Lerp(castForwardAngle, 0f, (u - 0.45f) / 0.55f);
        }

        currentAngle = Mathf.Lerp(currentAngle, targetAngle, followSpeed * Time.deltaTime);
        rod.localRotation = baseLocalRot * Quaternion.Euler(currentAngle, 0f, 0f);

        // Катушка крутится, пока идёт подмотка.
        if (reel && fc.IsReeling)
            reel.Rotate(reelSpinAxis, reelSpinSpeed * Time.deltaTime, Space.Self);
    }
}
