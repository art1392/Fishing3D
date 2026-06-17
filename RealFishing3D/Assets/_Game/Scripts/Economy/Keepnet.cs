using System.Collections.Generic;
using UnityEngine;

/// <summary>Запись об одной пойманной рыбе в садке (снимок на момент поимки).</summary>
[System.Serializable]
public struct CaughtFish
{
    public string name;
    public float weightKg;
    public int value;
}

/// <summary>
/// Садок: накапливает пойманную рыбу за выход. Подписан на FishingController.FishCaught.
/// Считает суммарный вес/ценность, имеет ёмкость. SellAll переводит ценность в кошелёк
/// и очищает садок.
/// </summary>
public class Keepnet : MonoBehaviour
{
    [Tooltip("Максимум рыб в садке.")]
    public int capacity = 30;

    private readonly List<CaughtFish> fish = new List<CaughtFish>();
    public IReadOnlyList<CaughtFish> Fish => fish;
    public int Count => fish.Count;
    public bool IsFull => fish.Count >= capacity;
    public float TotalWeight { get; private set; }
    public int TotalValue { get; private set; }

    /// <summary>Состав садка изменился (добавили/продали) — для UI.</summary>
    public System.Action OnChanged;
    /// <summary>Рыба добавлена в садок (для тоста). null-аргумент не бывает.</summary>
    public System.Action<CaughtFish> OnAdded;
    /// <summary>Садок полон — рыбу отпустили (для подсказки).</summary>
    public System.Action OnFull;

    private FishingController controller;

    void Start()
    {
        controller = Object.FindFirstObjectByType<FishingController>();
        if (controller != null) controller.FishCaught += OnFishCaught;
    }

    void OnDestroy()
    {
        if (controller != null) controller.FishCaught -= OnFishCaught;
    }

    void OnFishCaught(FishData data, float weightKg)
    {
        if (data == null) return;
        if (IsFull) { OnFull?.Invoke(); return; }

        var entry = new CaughtFish
        {
            name = data.fishName,
            weightKg = weightKg,
            value = data.GetValue(weightKg)
        };
        fish.Add(entry);
        Recalc();
        if (SaveSystem.Instance != null) SaveSystem.Instance.RecordCatch(entry.name, entry.weightKg);
        OnAdded?.Invoke(entry);
        OnChanged?.Invoke();
    }

    void Recalc()
    {
        float w = 0f; int v = 0;
        for (int i = 0; i < fish.Count; i++) { w += fish[i].weightKg; v += fish[i].value; }
        TotalWeight = w; TotalValue = v;
    }

    /// <summary>Продать весь садок: ценность → кошелёк, садок очищается. Возвращает выручку.</summary>
    public int SellAll(PlayerWallet wallet)
    {
        int v = TotalValue;
        if (v > 0 && wallet != null) wallet.Add(v);
        if (v > 0 && SaveSystem.Instance != null) SaveSystem.Instance.RecordEarned(v);
        fish.Clear();
        Recalc();
        OnChanged?.Invoke();
        return v;
    }
}
