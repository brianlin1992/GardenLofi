using Sirenix.OdinInspector;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
#endif

public class CombinedIdleDetector : MonoBehaviour
{
    public bool bUseDefaultUpdate;
    [Header("Idle Settings")]
    [SerializeField] private float idleDelay = 8f;

    [Header("Controller Settings")]
    [SerializeField] private float gamepadStickDeadzone = 0.15f;
    [SerializeField] private float triggerDeadzone = 0.1f;

    [Header("Events")]
    public mEvent onIdleStarted;
    public mEvent onInputDetected;

    public float LastInputTime;
    public bool IsIdle;

    private void Start()
    {
        Reset();
    }
    [Button]
    public void Reset()
    {
        LastInputTime = Time.time;
        IsIdle = false;
        lastMousePosition = Input.mousePosition;
    }

    private void Update()
    {
        if (bUseDefaultUpdate) DoUpdate();
    }
    public bool HasInput;
    public void DoUpdate()
    {
        HasInput = DetectAnyInput();

        if (HasInput)
        {
            RegisterActivity();
        }

        if (!IsIdle && Time.time - LastInputTime >= idleDelay)
        {
            IsIdle = true;
            onIdleStarted?.Invoke();
        }
    }

    private bool DetectAnyInput()
    {
        return DetectLegacyInputManager();// DetectNewInputSystem() || 
    }

    private void RegisterActivity()
    {
        LastInputTime = Time.time;

        if (IsIdle)
        {
            IsIdle = false;
            onInputDetected?.Invoke();
        }
    }
    /*
    #if ENABLE_INPUT_SYSTEM
        private bool DetectNewInputSystem()
        {
            // Keyboard
            if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
                return true;

            // Mouse
            if (Mouse.current != null)
            {
                if (Mouse.current.leftButton.wasPressedThisFrame ||
                    Mouse.current.rightButton.wasPressedThisFrame ||
                    Mouse.current.middleButton.wasPressedThisFrame ||
                    Mouse.current.forwardButton.wasPressedThisFrame ||
                    Mouse.current.backButton.wasPressedThisFrame)
                    return true;

                if (Mouse.current.delta.ReadValue() != Vector2.zero)
                    return true;

                if (Mouse.current.scroll.ReadValue() != Vector2.zero)
                    return true;
            }

            // Gamepad
            if (Gamepad.current != null)
            {
                if (Gamepad.current.buttonSouth.wasPressedThisFrame ||
                    Gamepad.current.buttonNorth.wasPressedThisFrame ||
                    Gamepad.current.buttonEast.wasPressedThisFrame ||
                    Gamepad.current.buttonWest.wasPressedThisFrame ||
                    Gamepad.current.startButton.wasPressedThisFrame ||
                    Gamepad.current.selectButton.wasPressedThisFrame ||
                    Gamepad.current.leftShoulder.wasPressedThisFrame ||
                    Gamepad.current.rightShoulder.wasPressedThisFrame ||
                    Gamepad.current.leftStickButton.wasPressedThisFrame ||
                    Gamepad.current.rightStickButton.wasPressedThisFrame)
                    return true;

                if (Gamepad.current.dpad.ReadValue() != Vector2.zero)
                    return true;

                if (Gamepad.current.leftStick.ReadValue().magnitude > gamepadStickDeadzone)
                    return true;

                if (Gamepad.current.rightStick.ReadValue().magnitude > gamepadStickDeadzone)
                    return true;

                if (Gamepad.current.leftTrigger.ReadValue() > triggerDeadzone)
                    return true;

                if (Gamepad.current.rightTrigger.ReadValue() > triggerDeadzone)
                    return true;
            }

            return false;
        }
    #else
        private bool DetectNewInputSystem()
        {
            return false;
        }
    #endif
    */
    private Vector3 lastMousePosition;
    private bool DetectLegacyInputManager()
    {
        // Keyboard / button press
        if (Input.anyKeyDown)
            return true;

        // Mouse movement (using position delta)
        if ((Input.mousePosition - lastMousePosition).sqrMagnitude > 0.01f)
        {
            lastMousePosition = Input.mousePosition;
            return true;
        }

        // Mouse buttons
        if (Input.GetMouseButtonDown(0) ||
            Input.GetMouseButtonDown(1) ||
            Input.GetMouseButtonDown(2))
            return true;

        // Mouse scroll
        if (Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f)
            return true;

        return false;
    }

    public void ForceResetTimer()
    {
        LastInputTime = Time.time;

        if (IsIdle)
        {
            IsIdle = false;
            onInputDetected?.Invoke();
        }
    }
}