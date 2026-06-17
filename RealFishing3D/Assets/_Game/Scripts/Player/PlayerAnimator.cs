using UnityEngine;

/// <summary>
/// Связывает ввод движения с blend tree аниматора.
/// Читает PlayerMovement.MoveInput и плавно подаёт его в параметры SpeedZ/SpeedX
/// (2D Simple Directional blend tree локомоции Y-Bot).
/// </summary>
[RequireComponent(typeof(PlayerMovement))]
public class PlayerAnimator : MonoBehaviour
{
    [Header("References")]
    public Animator animator;

    [Header("Smoothing")]
    [Range(0.01f, 1f)] public float smoothing = 0.15f;

    private PlayerMovement movement;
    private float speedZ;
    private float speedX;

    void Awake()
    {
        movement = GetComponent<PlayerMovement>();
    }

    void Update()
    {
        if (!animator) return;

        Vector2 input = movement.MoveInput;
        speedZ = Mathf.Lerp(speedZ, input.y, smoothing);
        speedX = Mathf.Lerp(speedX, input.x, smoothing);

        animator.SetFloat("SpeedZ", speedZ);
        animator.SetFloat("SpeedX", speedX);
    }
}
