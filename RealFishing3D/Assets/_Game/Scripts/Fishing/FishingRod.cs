using UnityEngine;

public class FishingRod : MonoBehaviour
{
    public RodData rodData;
    public Transform gripPoint;
    public Transform tipPoint;

    public float Length => rodData ? rodData.length : 2f;

    void Awake()
    {
        if (rodData != null)
            ApplyRodVisuals();
    }

    void ApplyRodVisuals()
    {
        var renderer = GetComponentInChildren<Renderer>();
        if (renderer && rodData.rodMaterial)
            renderer.material = rodData.rodMaterial;
    }

    void OnDrawGizmosSelected()
    {
        if (gripPoint && tipPoint)
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(gripPoint.position, tipPoint.position);
        }
    }
}
