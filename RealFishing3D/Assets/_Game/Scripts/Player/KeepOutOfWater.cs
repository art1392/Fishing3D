using UnityEngine;

/// <summary>
/// Не пускает игрока в открытую воду. В LateUpdate (после движения) проверяет:
/// если игрок оказался над "мокрой" зоной (рельеф у/ниже уровня воды) и на уровне
/// воды — откатывает горизонтальную позицию на последнюю "сушу".
/// Следует естественной линии берега; приподнятые поверхности (берег, мостки),
/// где ноги выше воды, остаются проходимыми. Отдельный компонент → не трогает
/// логику движения (SRP).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class KeepOutOfWater : MonoBehaviour
{
    [Tooltip("Уровень поверхности воды (Y). Автоопределяется из объекта Lake, если найден.")]
    public float waterLevelY = 0f;
    [Tooltip("Рельеф у/ниже (уровень воды + margin) считается дном водоёма — туда нельзя. Меньше = ближе к кромке пускает.")]
    public float waterEdgeMargin = 0.05f;

    private Terrain terrain;
    private CharacterController controller;
    private Vector3 lastSafePosition;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        terrain = Terrain.activeTerrain;

        var lake = GameObject.Find("Lake");
        if (lake)
        {
            var r = lake.GetComponent<Renderer>();
            if (r) waterLevelY = r.bounds.center.y;
        }

        lastSafePosition = transform.position;
    }

    void LateUpdate()
    {
        Vector3 p = transform.position;

        // Глубинный детектор: дно водоёма = рельеф у/ниже уровня воды.
        // Берег/мостки стоят на рельефе ВЫШЕ воды → проходимы. Спавн на берегу свободен.
        float terrainTop = terrain
            ? terrain.SampleHeight(p) + terrain.GetPosition().y
            : float.NegativeInfinity;

        bool overWater = terrainTop <= waterLevelY + waterEdgeMargin;

        if (overWater)
        {
            // Откатываем только по горизонтали — гравитацию/высоту не трогаем.
            Vector3 corrected = new Vector3(lastSafePosition.x, p.y, lastSafePosition.z);
            controller.enabled = false;       // CharacterController игнорирует прямую установку transform
            transform.position = corrected;
            controller.enabled = true;
        }
        else
        {
            lastSafePosition = p;
        }
    }
}
