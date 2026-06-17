using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Горизонтальное движение (WASD) + гравитация через CharacterController.
/// Публикует прочитанный ввод в MoveInput, чтобы другие компоненты
/// (например, PlayerAnimator) могли его читать без дублирования опроса клавиш.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    public float walkSpeed = 4f;
    public float gravity = -9.81f;

    /// <summary>Нормализованный ввод движения за кадр: x = strafe, y = forward.</summary>
    public Vector2 MoveInput { get; private set; }

    private CharacterController controller;
    private float velocityY;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    void Update()
    {
        ReadInput();
        Move();
    }

    void ReadInput()
    {
        var kb = Keyboard.current;
        if (kb == null) { MoveInput = Vector2.zero; return; }

        Vector2 input = Vector2.zero;
        if (kb.wKey.isPressed) input.y += 1f;
        if (kb.sKey.isPressed) input.y -= 1f;
        if (kb.aKey.isPressed) input.x -= 1f;
        if (kb.dKey.isPressed) input.x += 1f;

        // Чтобы диагональ не была быстрее (sqrt(2)), ограничиваем длину вектора.
        if (input.sqrMagnitude > 1f) input.Normalize();
        MoveInput = input;
    }

    void Move()
    {
        if (!controller.enabled) return;

        Vector3 horizontal = (transform.right * MoveInput.x + transform.forward * MoveInput.y) * walkSpeed;
        controller.Move(horizontal * Time.deltaTime);

        // Прижимаем к земле, пока стоим, иначе копим падение.
        if (controller.isGrounded && velocityY < 0f)
            velocityY = -2f;
        velocityY += gravity * Time.deltaTime;
        controller.Move(Vector3.up * velocityY * Time.deltaTime);
    }
}
