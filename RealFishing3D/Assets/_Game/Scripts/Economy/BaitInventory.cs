using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Инвентарь наживки: каталог, владение, выбранная наживка, покупка. По структуре —
/// как TackleInventory, но эффект применяет не контроллер, а FishSchool (читает Equipped).
/// Владение/выбор сохраняются в PlayerPrefs.
/// </summary>
public class BaitInventory : MonoBehaviour
{
    [Tooltip("Каталог наживок. Бесплатные (price<=0) даются с начала.")]
    public BaitData[] catalog;

    public BaitData Equipped { get; private set; }
    public System.Action OnChanged;

    private readonly HashSet<string> owned = new HashSet<string>();

    void Start()
    {
        LoadOwned();
        var ss = SaveSystem.Instance;
        BaitData toEquip = FindByName(ss != null ? ss.Data.baitEquipped : "");
        if (toEquip == null || !IsOwned(toEquip)) toEquip = FirstOwned();
        if (toEquip != null) Equip(toEquip);
        OnChanged?.Invoke();
    }

    void LoadOwned()
    {
        owned.Clear();
        var ss = SaveSystem.Instance;
        if (ss != null && !ss.FreshSave && ss.Data.baitOwned != null && ss.Data.baitOwned.Length > 0)
        {
            foreach (var n in ss.Data.baitOwned) if (!string.IsNullOrEmpty(n)) owned.Add(n);
        }
        else
        {
            if (catalog != null)
                foreach (var b in catalog) if (b && b.price <= 0) owned.Add(b.baitName);
            if (owned.Count == 0 && catalog != null && catalog.Length > 0 && catalog[0]) owned.Add(catalog[0].baitName);
            SaveOwned();
        }
    }

    void SaveOwned()
    {
        var ss = SaveSystem.Instance;
        if (ss == null) return;
        ss.Data.baitOwned = new List<string>(owned).ToArray();
        ss.Save();
    }

    public bool IsOwned(BaitData b) => b != null && owned.Contains(b.baitName);
    public bool IsEquipped(BaitData b) => b != null && Equipped == b;

    public void Equip(BaitData b)
    {
        if (b == null || !IsOwned(b)) return;
        Equipped = b;
        if (SaveSystem.Instance != null) { SaveSystem.Instance.Data.baitEquipped = b.baitName; SaveSystem.Instance.Save(); }
        OnChanged?.Invoke();
    }

    public bool TryBuy(BaitData b, PlayerWallet wallet)
    {
        if (b == null || IsOwned(b) || wallet == null) return false;
        if (!wallet.TrySpend(b.price)) return false;
        owned.Add(b.baitName);
        SaveOwned();
        OnChanged?.Invoke();
        return true;
    }

    BaitData FindByName(string n)
    {
        if (catalog == null) return null;
        foreach (var b in catalog) if (b && b.baitName == n) return b;
        return null;
    }

    BaitData FirstOwned()
    {
        if (catalog == null) return null;
        foreach (var b in catalog) if (b && owned.Contains(b.baitName)) return b;
        return null;
    }
}
