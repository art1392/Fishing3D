using UnityEngine;

/// <summary>
/// Спавнит "view model" удочки (от первого лица) как дочерний объект камеры.
/// Делает это в Awake, чтобы FishingController (в Start) гарантированно нашёл
/// компонент FishingRod через GetComponentInChildren.
/// </summary>
public class RodViewModel : MonoBehaviour
{
    [Header("References")]
    public Transform cameraTransform;
    public GameObject rodPrefab;
    [Tooltip("Собрать процедурный спиннинг (ProceduralRod) вместо префаба: бланк+катушка+кольца+леска одной иерархией.")]
    public bool buildProcedural = true;

    [Header("Placement (local to camera)")]
    public Vector3 localPosition = new Vector3(0.15f, -0.3f, 0.4f);
    public Vector3 localRotation = new Vector3(5f, -5f, 0f);
    [Tooltip("Множитель размера удочки в руках (1 = как в префабе).")]
    public float rodScale = 1.6f;

    [Header("Camera")]
    [Tooltip("Маленький near clip plane, чтобы удочка у самой камеры не обрезалась.")]
    public float nearClipPlane = 0.01f;
    [Tooltip("Сдвиг камеры ВПЕРЁД тела — голова/торс уходят ЗА камеру и не рендерятся ни под каким углом. Удочка компенсируется (остаётся на месте в мире, рука дотягивается). Держать < localPosition.z.")]
    public float cameraForwardOffset = 0.3f;

    private GameObject spawnedRod;
    private Vector3 baseLocalScale;

    void Awake()
    {
        if (cameraTransform == null || (rodPrefab == null && !buildProcedural))
        {
            Debug.LogWarning("[RodViewModel] cameraTransform или rodPrefab не назначены — удочка не создана.");
            return;
        }

        var cam = cameraTransform.GetComponent<Camera>();
        if (cam) cam.nearClipPlane = nearClipPlane;

        // Камеру — вперёд тела: голова/торс окажутся ПОЗАДИ камеры (не рисуются ни под каким углом).
        cameraTransform.localPosition += new Vector3(0f, 0f, cameraForwardOffset);

        GameObject rod;
        if (buildProcedural)
        {
            rod = new GameObject("FishingRod");
            rod.AddComponent<ProceduralRod>(); // Awake соберёт иерархию сразу
            rod.AddComponent<RodBend>();       // процедурный изгиб бланка по натяжению/замаху
        }
        else rod = Instantiate(rodPrefab);
        rod.name = "FishingRod";
        rod.transform.SetParent(cameraTransform);
        // Компенсируем сдвиг камеры по Z → удочка остаётся на прежнем месте в мире (рука дотягивается).
        var rodLocal = localPosition;
        rodLocal.z -= cameraForwardOffset;
        rod.transform.localPosition = rodLocal;
        rod.transform.localRotation = Quaternion.Euler(localRotation);
        rod.transform.localScale *= rodScale; // крупнее, чтобы не «волшебная палочка»

        // Префаб Quaternius уже содержит FishingRod с настроенным tipPoint;
        // подстраховка на случай примитивного/чистого префаба.
        if (!rod.GetComponent<FishingRod>())
            rod.AddComponent<FishingRod>();

        spawnedRod = rod;
        baseLocalScale = rod.transform.localScale;
    }

    /// <summary>
    /// Применить визуал экипированной снасти: тинт материалов + масштаб удочки.
    /// IK-цель — дочерний объект удочки у рукояти, поэтому рука следует за рукоятью сама.
    /// Вызывает TackleInventory при экипировке.
    /// </summary>
    public void ApplyStyle(RodData rod)
    {
        if (spawnedRod == null || rod == null) return;
        spawnedRod.transform.localScale = baseLocalScale * Mathf.Max(0.1f, rod.visualScale);

        // Процедурный спиннинг: тонируем ТОЛЬКО бланк (пробка/катушка/кольца — родные цвета).
        var pr = spawnedRod.GetComponent<ProceduralRod>();
        var targets = pr != null ? pr.BlankRenderers : spawnedRod.GetComponentsInChildren<Renderer>(true);
        foreach (var r in targets)
        {
            // Инстанс-материал (не трогаем ассет); красим базовый цвет URP/Lit.
            var m = r.material;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", rod.tintColor);
            else if (m.HasProperty("_Color")) m.SetColor("_Color", rod.tintColor);
        }
    }
}
