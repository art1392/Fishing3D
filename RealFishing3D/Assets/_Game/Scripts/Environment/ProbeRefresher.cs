using UnityEngine;

/// <summary>
/// Периодически перерисовывает realtime Reflection Probe (отражения неба/холмов в воде).
/// Каждый кадр рендерить кубмап дорого (6 камер), а день/ночь меняются медленно —
/// обновляем раз в refreshSeconds (и сразу при смене погоды, её ловим по изменению
/// энергии волн — дешёвый прокси без событий).
/// </summary>
[RequireComponent(typeof(ReflectionProbe))]
public class ProbeRefresher : MonoBehaviour
{
    [Tooltip("Период обновления кубмапа, сек (день/ночь плавные — часто не нужно).")]
    public float refreshSeconds = 8f;

    private ReflectionProbe probe;
    private float timer;
    private float lastEnergy = -1f;

    void Start()
    {
        probe = GetComponent<ReflectionProbe>();
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
        probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.IndividualFaces; // размазать кост по кадрам
        probe.RenderProbe();
    }

    void Update()
    {
        timer += Time.deltaTime;
        float energy = WaterSurface.Instance ? WaterSurface.Instance.energy : 0f;
        bool weatherShift = lastEnergy >= 0f && Mathf.Abs(energy - lastEnergy) > 0.15f;
        if (timer >= refreshSeconds || weatherShift)
        {
            timer = 0f;
            lastEnergy = energy;
            probe.RenderProbe();
        }
        if (lastEnergy < 0f) lastEnergy = energy;
    }
}
