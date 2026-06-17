using UnityEngine;

[CreateAssetMenu(menuName = "Fishing/Rod Data")]
public class RodData : ScriptableObject
{
    [Header("Идентичность")]
    public string rodName = "Default Rod";

    [Header("Характеристики снасти")]
    public float length = 2f;
    [Tooltip("Сила заброса → дальность/максимальная мощь (ложится в FishingController.maxPower).")]
    public float castPower = 10f;
    [Tooltip("Прочность лески: чем больше, тем медленнее растёт натяжение (легче тащить крупную рыбу).")]
    public float maxLineWeight = 5f;

    [Header("Экономика")]
    [Tooltip("Цена в магазине. 0 — стартовая снасть (есть с начала).")]
    public int price = 0;

    [Header("Визуал на экипировке")]
    [Tooltip("Цвет-тинт удочки в руках (применяется к материалам при экипировке).")]
    public Color tintColor = Color.white;
    [Tooltip("Множитель размера удочки в руках на эту снасть (рука следует за рукоятью автоматически).")]
    public float visualScale = 1f;

    [Header("Визуал (опционально, на будущее)")]
    public Material rodMaterial;
    public GameObject tipPrefab;
    public GameObject reelPrefab;
}
