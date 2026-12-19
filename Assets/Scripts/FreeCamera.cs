using UnityEngine;
using UnityEngine.InputSystem;

public class FreeCamera : MonoBehaviour
{
    public float moveSpeed = 12f;
    public float lookSensitivity = 0.2f;

    private float yaw;
    private float pitch;

    void Start()
    {
        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        pitch = angles.x;
    }

    void Update()
    {
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb == null || mouse == null) return;

        // Obrót kamerą przy trzymaniu PPM
        if (mouse.rightButton.isPressed)
        {
            Vector2 delta = mouse.delta.ReadValue();
            yaw += delta.x * lookSensitivity;
            pitch -= delta.y * lookSensitivity;
            pitch = Mathf.Clamp(pitch, -85f, 85f);
            transform.eulerAngles = new Vector3(pitch, yaw, 0f);
        }

        // Ruch WASD / Strzałki + Q/E (Spacja/Shift)
        Vector3 dir = Vector3.zero;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) dir += transform.forward;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) dir -= transform.forward;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) dir += transform.right;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) dir -= transform.right;
        if (kb.eKey.isPressed || kb.spaceKey.isPressed) dir += Vector3.up;
        if (kb.qKey.isPressed || kb.leftShiftKey.isPressed) dir -= Vector3.up;

        transform.position += dir.normalized * (moveSpeed * Time.deltaTime);
    }
}