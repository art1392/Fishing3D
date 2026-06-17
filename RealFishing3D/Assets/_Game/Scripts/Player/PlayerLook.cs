using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Осмотр от первого лица: горизонтальный поворот тела (yaw) + вертикальный
/// наклон камеры (pitch) с клампом. Плюс блокировка курсора и зум по FOV.
/// </summary>
public class PlayerLook : MonoBehaviour
{
    [Header("References")]
    public Transform cameraTransform;

    [Header("Look")]
    [Tooltip("Градусов поворота на пиксель смещения мыши. Дельту мыши НЕ умножаем на Time.deltaTime — это уже смещение за кадр, а не скорость.")]
    public float mouseSensitivity = 0.1f;
    public float minPitch = -80f;
    public float maxPitch = 80f;

    [Header("Zoom")]
    public float normalFov = 70f;
    public float zoomedFov = 40f;
    public Key zoomKey = Key.Z;

    private float pitch;
    private bool isZoomed;
    private Camera cam;

    void Awake()
    {
        Cursor.lockState = CursorLockMode.Locked;
        if (cameraTransform) cam = cameraTransform.GetComponent<Camera>();
    }

    void Update()
    {
        if (EconomyHUD.ShopOpen) return; // магазин открыт — мышь управляет UI, не камерой
        Look();
        Zoom();
    }

    void Look()
    {
        var mouse = Mouse.current;
        if (mouse == null || cameraTransform == null) return;

        Vector2 delta = mouse.delta.ReadValue();
        float yaw = delta.x * mouseSensitivity;
        pitch -= delta.y * mouseSensitivity;
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);

        transform.Rotate(Vector3.up * yaw);
        cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void Zoom()
    {
        var kb = Keyboard.current;
        if (kb == null || cam == null) return;

        if (kb[zoomKey].wasPressedThisFrame)
        {
            isZoomed = !isZoomed;
            cam.fieldOfView = isZoomed ? zoomedFov : normalFov;
        }
    }
}
