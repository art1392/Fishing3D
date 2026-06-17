using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Инвентарь снастей: каталог удочек (RodData), какие в собственности, какая экипирована,
/// покупка за деньги и переключение. Экипированная снасть применяет свои характеристики
/// к FishingController (сила заброса → maxPower, прочность лески → множитель натяжения).
/// Владение и выбор сохраняются в PlayerPrefs.
/// </summary>
public class TackleInventory : MonoBehaviour
{
    [Tooltip("Каталог всех снастей (для магазина и старта). Бесплатные (price<=0) даются с начала.")]
    public RodData[] catalog;

    public RodData Equipped { get; private set; }
    /// <summary>Владение/экипировка изменились — для UI.</summary>
    public System.Action OnChanged;

    private readonly HashSet<string> owned = new HashSet<string>();
    private FishingController controller;
    private RodViewModel viewModel;

    void Start()
    {
        controller = Object.FindFirstObjectByType<FishingController>();
        viewModel = Object.FindFirstObjectByType<RodViewModel>();
        LoadOwned();

        var ss = SaveSystem.Instance;
        RodData toEquip = FindByName(ss != null ? ss.Data.tackleEquipped : "");
        if (toEquip == null || !IsOwned(toEquip)) toEquip = FirstOwned();
        if (toEquip != null) Equip(toEquip);
        OnChanged?.Invoke();
    }

    void LoadOwned()
    {
        owned.Clear();
        var ss = SaveSystem.Instance;
        if (ss != null && !ss.FreshSave && ss.Data.tackleOwned != null && ss.Data.tackleOwned.Length > 0)
        {
            foreach (var n in ss.Data.tackleOwned) if (!string.IsNullOrEmpty(n)) owned.Add(n);
        }
        else
        {
            // Первый запуск: владеем всеми бесплатными снастями.
            if (catalog != null)
                foreach (var r in catalog) if (r && r.price <= 0) owned.Add(r.rodName);
            if (owned.Count == 0 && catalog != null && catalog.Length > 0 && catalog[0]) owned.Add(catalog[0].rodName);
            SaveOwned();
        }
    }

    void SaveOwned()
    {
        var ss = SaveSystem.Instance;
        if (ss == null) return;
        ss.Data.tackleOwned = new List<string>(owned).ToArray();
        ss.Save();
    }

    public bool IsOwned(RodData r) => r != null && owned.Contains(r.rodName);
    public bool IsEquipped(RodData r) => r != null && Equipped == r;

    public void Equip(RodData r)
    {
        if (r == null || !IsOwned(r)) return;
        Equipped = r;
        if (SaveSystem.Instance != null) { SaveSystem.Instance.Data.tackleEquipped = r.rodName; SaveSystem.Instance.Save(); }
        Apply(r);
        OnChanged?.Invoke();
    }

    void Apply(RodData r)
    {
        if (controller == null) return;
        controller.maxPower = Mathf.Max(controller.minPower + 1f, r.castPower);
        // Удилище задаёт ЛИМИТ лески (макс. которую держит). Саму прочность даёт LineInventory.
        // Эффективная прочность в бою = min(леска, лимит удилища).
        controller.SetRodLineCap(r.maxLineWeight);
        if (viewModel != null) viewModel.ApplyStyle(r);
    }

    /// <summary>Купить снасть, если хватает денег и её ещё нет. true — успех.</summary>
    public bool TryBuy(RodData r, PlayerWallet wallet)
    {
        if (r == null || IsOwned(r) || wallet == null) return false;
        if (!wallet.TrySpend(r.price)) return false;
        owned.Add(r.rodName);
        SaveOwned();
        OnChanged?.Invoke();
        return true;
    }

    /// <summary>Переключить на следующую/предыдущую СВОЮ снасть (dir = +1/-1).</summary>
    public void EquipNextOwned(int dir)
    {
        var list = OwnedList();
        if (list.Count == 0) return;
        int idx = Equipped ? list.IndexOf(Equipped) : 0;
        idx = ((idx + dir) % list.Count + list.Count) % list.Count;
        Equip(list[idx]);
    }

    public List<RodData> OwnedList()
    {
        var l = new List<RodData>();
        if (catalog != null)
            foreach (var r in catalog) if (r && owned.Contains(r.rodName)) l.Add(r);
        return l;
    }

    RodData FindByName(string n)
    {
        if (catalog == null) return null;
        foreach (var r in catalog) if (r && r.rodName == n) return r;
        return null;
    }

    RodData FirstOwned()
    {
        if (catalog == null) return null;
        foreach (var r in catalog) if (r && owned.Contains(r.rodName)) return r;
        return null;
    }
}
