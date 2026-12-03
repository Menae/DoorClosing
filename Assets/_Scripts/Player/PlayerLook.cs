using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerLook : MonoBehaviour
{
    [Header("参照")]
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private CharacterController characterController;

    [Header("視点")]
    [SerializeField, Min(0f)] private float mouseSensitivity = 0.12f;
    [SerializeField, Range(0f, 89f)] private float pitchLimit = 80f;

    [Header("移動の速さ")]
    [SerializeField, Min(0f)] private float moveSpeed = 2.5f;
    [SerializeField, Min(0f)] private float sprintSpeed = 4f;
    [SerializeField] private bool enableSprint;

    [Header("操作と物理")]
    [SerializeField] private bool lockCursorOnStart = true;
    [SerializeField] private bool applyGravity;

    private float pitch;
    private float verticalSpeed;
    private bool invertY;

    internal void SetLookSettings(float sensitivity, bool inverted)
    {
        mouseSensitivity = sensitivity;
        invertY = inverted;
    }

    private void Awake()
    {
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (characterController == null)
        {
            characterController = GetComponent<CharacterController>();
        }
    }

    private void Start()
    {
        if (lockCursorOnStart && !DemoSession.BlocksGameplay)
        {
            LockCursor();
        }
    }

    private void Update()
    {
        if (DemoSession.BlocksGameplay) return;
        HandleCursorLock();

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Look();
        }

        Move();
    }

    private void HandleCursorLock()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            UnlockCursor();
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
        {
            LockCursor();
        }
    }

    private void Look()
    {
        if (Mouse.current == null || cameraTransform == null)
        {
            return;
        }

        Vector2 mouseDelta = Mouse.current.delta.ReadValue();
        float yaw = mouseDelta.x * mouseSensitivity;
        float pitchDelta = mouseDelta.y * mouseSensitivity * (invertY ? -1f : 1f);

        transform.Rotate(Vector3.up, yaw, Space.Self);

        pitch = Mathf.Clamp(pitch - pitchDelta, -pitchLimit, pitchLimit);
        cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    private void Move()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        Vector2 input = Vector2.zero;
        if (keyboard.aKey.isPressed) input.x -= 1f;
        if (keyboard.dKey.isPressed) input.x += 1f;
        if (keyboard.sKey.isPressed) input.y -= 1f;
        if (keyboard.wKey.isPressed) input.y += 1f;

        input = Vector2.ClampMagnitude(input, 1f);
        Vector3 move = transform.right * input.x + transform.forward * input.y;
        bool sprinting = enableSprint && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed);
        float speed = sprinting ? sprintSpeed : moveSpeed;
        move *= speed * Time.deltaTime;

        if (characterController != null)
        {
            if (applyGravity)
            {
                if (characterController.isGrounded && verticalSpeed < 0f) verticalSpeed = -2f;
                verticalSpeed += Physics.gravity.y * Time.deltaTime;
                move.y = verticalSpeed * Time.deltaTime;
            }
            characterController.Move(move);
            return;
        }

        transform.position += move;
    }

    public void ResetView(Quaternion bodyRotation)
    {
        transform.rotation = bodyRotation;
        pitch = 0f;
        verticalSpeed = 0f;
        if (cameraTransform != null)
        {
            cameraTransform.localRotation = Quaternion.identity;
        }
    }

    internal System.Action<float> CreateFocusTransition(Vector3 target)
    {
        if (cameraTransform == null) return null;
        Vector3 direction = target - cameraTransform.position;
        Vector3 horizontal = Vector3.ProjectOnPlane(direction, Vector3.up);
        Quaternion fromRotation = transform.rotation;
        Quaternion toRotation = horizontal.sqrMagnitude > .0001f ? Quaternion.LookRotation(horizontal) : fromRotation;
        float fromPitch = pitch;
        float toPitch = Mathf.Clamp(-Mathf.Atan2(direction.y, horizontal.magnitude) * Mathf.Rad2Deg, -pitchLimit, pitchLimit);
        return progress =>
        {
            transform.rotation = Quaternion.Slerp(fromRotation, toRotation, progress);
            pitch = Mathf.Lerp(fromPitch, toPitch, progress);
            cameraTransform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        };
    }

    private static void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private static void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
}
