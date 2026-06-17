using UnityEngine;

/// <summary>
/// Описание волнения поверхности воды как суммы синусоид (sum-of-sines).
///
/// Почему sum-of-sines, а не полный Gerstner: у Герстнера вершины смещаются ещё и
/// ГОРИЗОНТАЛЬНО (заострённые гребни), из-за чего «высота воды в точке (x,z)» требует
/// обратной задачи (итеративный поиск). Для пологих волн озера разница невидима, зато
/// высота считается прямой формулой — её можно дёшево сэмплировать на CPU для поплавка
/// и позже воспроизвести ту же формулу в Shader Graph (вершинные волны): один и тот же
/// профиль волн = идеальная синхронизация физики и картинки без чтения с GPU.
///
/// Скорость волны не задаётся руками — берётся из дисперсионного соотношения глубокой
/// воды: ω = sqrt(g·k), k = 2π/L. Длинные волны бегут быстрее коротких, как в природе.
/// </summary>
[CreateAssetMenu(menuName = "Fishing/Wave Profile", fileName = "WaveProfile")]
public class WaveProfile : ScriptableObject
{
    [System.Serializable]
    public struct Wave
    {
        [Tooltip("Куда бежит волна — азимут в градусах (0 = +Z, 90 = +X).")]
        public float directionDeg;
        [Tooltip("Длина волны, м — расстояние между гребнями.")]
        public float wavelength;
        [Tooltip("Амплитуда, м — высота гребня над средним уровнем.")]
        public float amplitude;
        [Tooltip("Начальная фаза, рад — чтобы волны не стартовали хором.")]
        public float phase;
    }

    [Tooltip("Слагаемые волнения: одна длинная пологая зыбь + пара короткой ряби.")]
    public Wave[] waves =
    {
        new Wave { directionDeg = 20f,  wavelength = 7.0f, amplitude = 0.035f, phase = 0.0f },
        new Wave { directionDeg = 130f, wavelength = 3.4f, amplitude = 0.020f, phase = 1.7f },
        new Wave { directionDeg = 265f, wavelength = 1.6f, amplitude = 0.012f, phase = 4.2f },
    };

    const float G = 9.81f;

    /// <summary>
    /// Вертикальное смещение поверхности от базового уровня в точке (x,z) в момент времени t.
    /// h = Σ aᵢ · sin(kᵢ·(Dᵢ·p) − ωᵢ·t + φᵢ)
    /// </summary>
    public float SampleOffset(float x, float z, float t)
    {
        float h = 0f;
        for (int i = 0; i < waves.Length; i++)
        {
            Wave w = waves[i];
            if (w.wavelength < 0.01f) continue;
            float k = 2f * Mathf.PI / w.wavelength;          // волновое число
            float omega = Mathf.Sqrt(G * k);                  // дисперсия глубокой воды
            float rad = w.directionDeg * Mathf.Deg2Rad;
            float dx = Mathf.Sin(rad), dz = Mathf.Cos(rad);   // направление бега волны
            h += w.amplitude * Mathf.Sin(k * (dx * x + dz * z) - omega * t + w.phase);
        }
        return h;
    }

    /// <summary>
    /// Нормаль поверхности в точке — из аналитических частных производных высоты
    /// (без численного дифференцирования): n = normalize(−∂h/∂x, 1, −∂h/∂z).
    /// energy — общий множитель волнения (его же применяет WaterSurface к высоте).
    /// </summary>
    public Vector3 SampleNormal(float x, float z, float t, float energy)
    {
        float ddx = 0f, ddz = 0f;
        for (int i = 0; i < waves.Length; i++)
        {
            Wave w = waves[i];
            if (w.wavelength < 0.01f) continue;
            float k = 2f * Mathf.PI / w.wavelength;
            float omega = Mathf.Sqrt(G * k);
            float rad = w.directionDeg * Mathf.Deg2Rad;
            float dx = Mathf.Sin(rad), dz = Mathf.Cos(rad);
            float c = w.amplitude * k * Mathf.Cos(k * (dx * x + dz * z) - omega * t + w.phase);
            ddx += c * dx;
            ddz += c * dz;
        }
        return new Vector3(-ddx * energy, 1f, -ddz * energy).normalized;
    }
}
