using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Единый сейв игрока (сериализуется в JSON). Версионируется для будущих миграций.</summary>
[Serializable]
public class SaveData
{
    public int version = 1;
    public int money = 100;
    public string[] tackleOwned = new string[0];
    public string tackleEquipped = "";
    public string[] lineOwned = new string[0];
    public string lineEquipped = "";
    public string[] baitOwned = new string[0];
    public string baitEquipped = "";
    // Окружение (восстанавливается при загрузке; старые сейвы без этих полей → дефолты).
    public float timeOfDay = 0.5f;   // 0..1, полдень по умолчанию
    public int weather;              // индекс WeatherSystem.Weather (0 = Clear)
    // Статистика (для рекордов/прогресса).
    public int statCaught;
    public int statEarned;
    public string statBestName = "";
    public float statBestKg;
}

/// <summary>
/// Единая система сохранений: один JSON-файл в Application.persistentDataPath вместо
/// разрозненных PlayerPrefs. Грузится в Awake РАНЬШЕ всех ([DefaultExecutionOrder(-100)]),
/// так что кошелёк/инвентари читают готовый `Data` в своих Awake/Start. Доступ — `Instance`.
/// `FreshSave` = файла не было (первый запуск) → потребители ставят дефолты (деньги/бесплатные предметы).
/// Сохранение — по изменениям (потребители зовут `Save()`) и на выходе из игры. F9 — сброс (в EconomyHUD).
/// </summary>
[DefaultExecutionOrder(-100)]
public class SaveSystem : MonoBehaviour
{
    public static SaveSystem Instance { get; private set; }
    public SaveData Data { get; private set; }
    /// <summary>true — сохранения ещё не было (первый запуск): ставить стартовые значения.</summary>
    public bool FreshSave { get; private set; }

    string FilePath => Path.Combine(Application.persistentDataPath, "fishing_save.json");

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        Load();
    }

    void Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                Data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                FreshSave = false;
            }
        }
        catch (Exception e) { Debug.LogWarning("[SaveSystem] чтение сейва не удалось: " + e.Message); }

        if (Data == null) { Data = new SaveData(); FreshSave = true; }
    }

    /// <summary>Записать текущий Data на диск (зовут потребители при изменениях).</summary>
    public void Save()
    {
        if (Data == null) return;
        try { File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true)); }
        catch (Exception e) { Debug.LogWarning("[SaveSystem] запись сейва не удалась: " + e.Message); }
    }

    /// <summary>Записать поимку в статистику (рекорд по весу).</summary>
    public void RecordCatch(string fishName, float weightKg)
    {
        Data.statCaught++;
        if (weightKg > Data.statBestKg) { Data.statBestKg = weightKg; Data.statBestName = fishName; }
        Save();
    }

    /// <summary>Записать выручку в статистику.</summary>
    public void RecordEarned(int amount)
    {
        if (amount <= 0) return;
        Data.statEarned += amount;
        Save();
    }

    /// <summary>Сброс прогресса: удалить файл и перезагрузить сцену (всё переинициализируется с дефолтов).</summary>
    public void ResetProgress()
    {
        try { if (File.Exists(FilePath)) File.Delete(FilePath); }
        catch (Exception e) { Debug.LogWarning("[SaveSystem] удаление сейва не удалось: " + e.Message); }
        Data = new SaveData();
        FreshSave = true;
        Instance = null; // новый экземпляр после перезагрузки переинициализируется
        var sc = SceneManager.GetActiveScene();
        if (sc.buildIndex >= 0) SceneManager.LoadScene(sc.buildIndex);
        else SceneManager.LoadScene(sc.name); // сцена должна быть в Build Settings
    }

    void OnApplicationQuit() => Save();
}
