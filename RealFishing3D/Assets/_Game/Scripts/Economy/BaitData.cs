using UnityEngine;

/// <summary>
/// Наживка (data-only ScriptableObject). Влияет на ловлю: ускоряет клёв и/или
/// сильнее привлекает определённые виды. Только данные — применяет FishSchool.
/// </summary>
[CreateAssetMenu(menuName = "Fishing/Bait Data")]
public class BaitData : ScriptableObject
{
    [Header("Идентичность")]
    public string baitName = "Наживка";

    [Header("Экономика")]
    [Tooltip("Цена в магазине. 0 — базовая наживка (есть с начала).")]
    public int price = 0;

    [Header("Эффект")]
    [Tooltip("Множитель задержки клёва: <1 — клюёт быстрее, >1 — реже. 1 — без эффекта.")]
    public float biteSpeedMultiplier = 1f;
    [Tooltip("Виды, которые эта наживка привлекает сильнее (их вес при выборе клюнувшего ×attractMultiplier).")]
    public FishData[] preferredSpecies;
    [Tooltip("Во сколько раз повышается шанс предпочитаемых видов.")]
    public float attractMultiplier = 2f;

    /// <summary>Множитель «привлекательности» для конкретного вида (1, если не предпочитаемый).</summary>
    public float WeightMultiplierFor(FishData fish)
    {
        if (fish != null && preferredSpecies != null)
            for (int i = 0; i < preferredSpecies.Length; i++)
                if (preferredSpecies[i] == fish) return Mathf.Max(0.01f, attractMultiplier);
        return 1f;
    }
}
