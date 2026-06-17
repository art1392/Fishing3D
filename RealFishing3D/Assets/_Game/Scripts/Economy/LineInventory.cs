using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Инвентарь лески: каталог, владение, выбранная леска, покупка. По структуре — как
/// TackleInventory/BaitInventory. Экипированная леска задаёт прочность в бою через
/// FishingController.SetLineStrength (эффективная = min с лимитом удилища).
/// Владение/выбор сохраняются в PlayerPrefs.
/// </summary>
public class LineInventory : MonoBehaviour
{
    [Tooltip("Каталог лесок. Бесплатные (price<=0) даются с начала.")]
    public LineData[] catalog;

    public LineData Equipped { get; private set; }
    public System.Action OnChanged;

    private readonly HashSet<string> owned = new HashSet<string>();
    private FishingController controller;

    void Start()
    {
        controller = Object.FindFirstObjectByType<FishingController>();
        LoadOwned();
        var ss = SaveSystem.Instance;
        LineData toEquip = FindByName(ss != null ? ss.Data.lineEquipped : "");
        if (toEquip == null || !IsOwned(toEquip)) toEquip = FirstOwned();
        if (toEquip != null) Equip(toEquip);
        OnChanged?.Invoke();
    }

    void LoadOwned()
    {
        owned.Clear();
        var ss = SaveSystem.Instance;
        if (ss != null && !ss.FreshSave && ss.Data.lineOwned != null && ss.Data.lineOwned.Length > 0)
        {
            foreach (var n in ss.Data.lineOwned) if (!string.IsNullOrEmpty(n)) owned.Add(n);
        }
        else
        {
            if (catalog != null)
                foreach (var l in catalog) if (l && l.price <= 0) owned.Add(l.lineName);
            if (owned.Count == 0 && catalog != null && catalog.Length > 0 && catalog[0]) owned.Add(catalog[0].lineName);
            SaveOwned();
        }
    }

    void SaveOwned()
    {
        var ss = SaveSystem.Instance;
        if (ss == null) return;
        ss.Data.lineOwned = new List<string>(owned).ToArray();
        ss.Save();
    }

    public bool IsOwned(LineData l) => l != null && owned.Contains(l.lineName);
    public bool IsEquipped(LineData l) => l != null && Equipped == l;

    public void Equip(LineData l)
    {
        if (l == null || !IsOwned(l)) return;
        Equipped = l;
        if (SaveSystem.Instance != null) { SaveSystem.Instance.Data.lineEquipped = l.lineName; SaveSystem.Instance.Save(); }
        if (controller != null) controller.SetLineStrength(l.strengthKg);
        OnChanged?.Invoke();
    }

    public bool TryBuy(LineData l, PlayerWallet wallet)
    {
        if (l == null || IsOwned(l) || wallet == null) return false;
        if (!wallet.TrySpend(l.price)) return false;
        owned.Add(l.lineName);
        SaveOwned();
        OnChanged?.Invoke();
        return true;
    }

    /// <summary>Переключить на следующую/предыдущую СВОЮ леску (dir = +1/-1).</summary>
    public void EquipNextOwned(int dir)
    {
        var list = OwnedList();
        if (list.Count == 0) return;
        int idx = Equipped ? list.IndexOf(Equipped) : 0;
        idx = ((idx + dir) % list.Count + list.Count) % list.Count;
        Equip(list[idx]);
    }

    public List<LineData> OwnedList()
    {
        var l = new List<LineData>();
        if (catalog != null)
            foreach (var x in catalog) if (x && owned.Contains(x.lineName)) l.Add(x);
        return l;
    }

    LineData FindByName(string n)
    {
        if (catalog == null) return null;
        foreach (var l in catalog) if (l && l.lineName == n) return l;
        return null;
    }

    LineData FirstOwned()
    {
        if (catalog == null) return null;
        foreach (var l in catalog) if (l && owned.Contains(l.lineName)) return l;
        return null;
    }
}
