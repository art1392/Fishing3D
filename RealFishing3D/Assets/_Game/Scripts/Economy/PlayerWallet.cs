using UnityEngine;

/// <summary>
/// Кошелёк игрока: текущие деньги + операции пополнения/траты. Сохраняется между
/// запусками через PlayerPrefs (простая персистентность для одиночной игры).
/// Другие системы находят его через FindFirstObjectByType и подписываются на OnMoneyChanged.
/// </summary>
public class PlayerWallet : MonoBehaviour
{
    [Tooltip("Стартовый баланс при самом первом запуске (когда сохранения ещё нет).")]
    public int startingMoney = 100;

    public int Money { get; private set; }

    /// <summary>Баланс изменился (аргумент — новое значение). Для UI.</summary>
    public System.Action<int> OnMoneyChanged;

    void Awake()
    {
        var ss = SaveSystem.Instance;
        if (ss != null)
        {
            if (ss.FreshSave) { ss.Data.money = startingMoney; ss.Save(); }
            Money = ss.Data.money;
        }
        else Money = startingMoney; // нет SaveSystem — стартовый баланс (без персистентности)
    }

    /// <summary>Начислить деньги (например, за продажу улова).</summary>
    public void Add(int amount)
    {
        if (amount == 0) return;
        Money = Mathf.Max(0, Money + amount);
        Save();
        OnMoneyChanged?.Invoke(Money);
    }

    /// <summary>Списать сумму, если хватает. true — успех.</summary>
    public bool TrySpend(int amount)
    {
        if (amount < 0 || amount > Money) return false;
        Money -= amount;
        Save();
        OnMoneyChanged?.Invoke(Money);
        return true;
    }

    public bool CanAfford(int amount) => amount <= Money;

    void Save()
    {
        var ss = SaveSystem.Instance;
        if (ss != null) { ss.Data.money = Money; ss.Save(); }
    }
}
