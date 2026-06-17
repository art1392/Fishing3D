using UnityEngine;

/// <summary>
/// Поверхность воды как сервис: «какая высота/нормаль воды в этой точке прямо сейчас?»
/// Висит на объекте воды (Lake). Базовый уровень — Y самого объекта, волнение — из
/// WaveProfile (общие данные), масштабируется энергией (её крутит погода: штиль/дождь).
///
/// Доступ через статический Instance (в сцене один водоём): потребители — плавучесть
/// поплавка (FishingController), позже леска (VerletLine) и вершинные волны шейдера.
/// Все методы безопасны при отсутствии профиля — вернут плоскую воду.
/// </summary>
public class WaterSurface : MonoBehaviour
{
    public static WaterSurface Instance { get; private set; }

    [Tooltip("Набор волн (общие данные — тот же профиль позже уйдёт в шейдер).")]
    public WaveProfile profile;

    [Tooltip("Энергия волнения: 0 — зеркало, 1 — профиль как есть, >1 — раздуто ветром. Управляется WeatherSystem.")]
    [Range(0f, 2f)] public float energy = 0.7f;

    void OnEnable() { Instance = this; }
    void OnDisable() { if (Instance == this) Instance = null; }

    /// <summary>Смещение поверхности от базового уровня в точке (только волны, м).</summary>
    public float WaveOffsetAt(Vector3 worldPos)
    {
        return profile ? profile.SampleOffset(worldPos.x, worldPos.z, Time.time) * energy : 0f;
    }

    /// <summary>Абсолютная высота воды в точке (базовый уровень + волна).</summary>
    public float HeightAt(Vector3 worldPos)
    {
        return transform.position.y + WaveOffsetAt(worldPos);
    }

    /// <summary>Нормаль поверхности в точке (для наклона плавающих объектов).</summary>
    public Vector3 NormalAt(Vector3 worldPos)
    {
        return profile ? profile.SampleNormal(worldPos.x, worldPos.z, Time.time, energy) : Vector3.up;
    }
}
