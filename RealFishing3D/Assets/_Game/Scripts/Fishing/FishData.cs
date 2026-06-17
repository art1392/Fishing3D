using UnityEngine;

/// <summary>
/// Определение вида рыбы (data-only ScriptableObject).
/// Хранит то, что ОДИНАКОВО для всех особей вида (имя, диапазоны размера, повадки).
/// ВАЖНО: конкретный вес особи и её усталость на вываживании — это runtime-состояние,
/// оно живёт в FishingController, а НЕ здесь. Если положить изменяемое поле в ассет,
/// все особи вида разделят одно значение, и оно «протечёт» между забросами
/// (и даже сохранится в редакторе между запусками).
/// </summary>
[CreateAssetMenu(menuName = "Fishing/Fish Data", fileName = "FishData")]
public class FishData : ScriptableObject
{
    [Header("Идентичность")]
    public string fishName = "Рыба";
    [Tooltip("Визуальная модель особи (Quaternius FBX). Появляется на крючке при вываживании.")]
    public GameObject modelPrefab;

    [Header("Размер — ДИАПАЗОН (конкретное значение разыгрывается при поимке)")]
    public float minWeightKg = 0.2f;
    public float maxWeightKg = 2f;
    public float minLengthCm = 15f;
    public float maxLengthCm = 40f;

    /// <summary>Характерный стиль поклёвки вида (смещает вероятности паттернов поплавка).</summary>
    public enum BiteStyle { Mixed, Nibbler, Plunger, Dragger, Lifter }

    [Header("Поклёвка")]
    [Tooltip("Характерная игра поплавка: Mixed — вперемешку, Nibbler — мелкие тычки (бель), Plunger — резко топит (окунь), Dragger — ведёт (карп/линь), Lifter — поднимает и кладёт (лещ).")]
    public BiteStyle biteStyle = BiteStyle.Mixed;
    [Tooltip("Относительный вес при случайном выборе, кто клюнет (больше = чаще этот вид).")]
    public float spawnWeight = 1f;
    [Tooltip("Минимальная задержка до поклёвки после приводнения, сек.")]
    public float minBiteDelay = 4f;
    [Tooltip("Максимальная задержка до поклёвки, сек.")]
    public float maxBiteDelay = 12f;
    [Tooltip("Сколько секунд у игрока есть на подсечку (ЛКМ) после поклёвки.")]
    public float hookWindow = 1.2f;
    [Tooltip("Множитель клёва НОЧЬЮ: 0 — ночью не клюёт; 1 — как днём; >1 — активнее (влияет и на шанс выбора, и на частоту). Напр.: бель 0, карповые 5.")]
    public float nightBiteFactor = 1f;

    [Header("Экономика")]
    [Tooltip("Базовая ценность улова (валюта) за особь СРЕДНЕГО веса. Итоговая цена масштабируется реальным весом (см. GetValue).")]
    public int baseValue = 5;

    [Header("Вываживание")]
    [Tooltip("Сила сопротивления: насколько активно рыба тянет леску от берега.")]
    public float fightStrength = 4f;
    [Tooltip("Запас сил рыбы (сек активного сопротивления). Иссякнет — подвести легче.")]
    public float stamina = 6f;
    [Range(0f, 1f)]
    [Tooltip("Базовый риск схода/обрыва при чрезмерном натяжении.")]
    public float escapeRisk = 0.15f;

    /// <summary>Случайный вес конкретной особи (кг) в пределах диапазона вида.</summary>
    public float RollWeight() => Random.Range(minWeightKg, maxWeightKg);

    /// <summary>Случайная длина конкретной особи (см) в пределах диапазона вида.</summary>
    public float RollLength() => Random.Range(minLengthCm, maxLengthCm);

    /// <summary>Средний вес вида (кг) — опорная точка для расчёта ценности.</summary>
    public float MidWeightKg => (minWeightKg + maxWeightKg) * 0.5f;

    /// <summary>
    /// Ценность конкретной пойманной особи: baseValue масштабируется её весом
    /// относительно среднего веса вида (крупный экземпляр стоит дороже). Минимум 1.
    /// </summary>
    public int GetValue(float weightKg)
    {
        float mid = MidWeightKg;
        float factor = mid > 0.0001f ? weightKg / mid : 1f;
        return Mathf.Max(1, Mathf.RoundToInt(baseValue * factor));
    }
}
