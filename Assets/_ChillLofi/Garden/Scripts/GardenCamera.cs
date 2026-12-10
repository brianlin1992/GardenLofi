using Exoa.Common;
using Exoa.Designer;
using UnityEngine;

/// <summary>
/// Isometric orthographic camera for the garden: right/middle drag or WASD/arrows pan, wheel zooms,
/// Q/E turn the view a quarter, F flies back to the magic pot.
/// </summary>
[RequireComponent(typeof(Camera))]
public class GardenCamera : MonoBehaviour
{
    /// <summary>True from the press where a right/middle drag moved the camera until the next press.</summary>
    public static bool DraggedThisPress { get; private set; }

    public Vector3 Pivot = Vector3.zero;
    public float Pitch = 35f;
    public float Yaw = 45f;
    public float Distance = 30f;
    public float Zoom = 4f;
    public float MinZoom = 2.5f;
    public float MaxZoom = 12f;
    public float ZoomStep = 0.6f;
    public float Smooth = 12f;
    public float PanLimit = 20f;
    [Tooltip("Keyboard pan speed, in screen heights per second")]
    public float KeyPanSpeed = 1.1f;
    [Tooltip("Keep the camera on whole screen pixels, so baked billboards stay sharp (no half-pixel blur) while panning.")]
    public bool PixelSnap = true;

    Camera cam;
    float yawTarget;
    float zoomTarget;
    Vector3 pivotTarget;
    Vector2 lastMouse;
    bool panning;
    float pressTravel;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true;
        yawTarget = Yaw;
        zoomTarget = Zoom;
        pivotTarget = Pivot;
        Apply();
    }

    void LateUpdate()
    {
        Vector2 mouse = BaseTouchInput.GetMousePosition();
        bool overUI = HDInputs.IsOverUI;

        if (!overUI && (BaseTouchInput.GetMouseWentDown(1) || BaseTouchInput.GetMouseWentDown(2)))
        {
            panning = true;
            pressTravel = 0f;
            DraggedThisPress = false;
            lastMouse = mouse;
        }
        if (panning && (BaseTouchInput.GetMouseIsHeld(1) || BaseTouchInput.GetMouseIsHeld(2)))
        {
            Vector2 delta = mouse - lastMouse;
            lastMouse = mouse;
            pressTravel += delta.magnitude;
            if (pressTravel > 6f) DraggedThisPress = true;
            if (DraggedThisPress)
            {
                // Pixels -> world on the ground plane
                float unitsPerPixel = cam.orthographicSize * 2f / Screen.height;
                Vector3 right = Quaternion.Euler(0f, Yaw, 0f) * Vector3.right;
                Vector3 forward = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
                pivotTarget -= (right * delta.x + forward * delta.y / Mathf.Sin(Pitch * Mathf.Deg2Rad)) * unitsPerPixel;
                pivotTarget = Vector3.ClampMagnitude(pivotTarget, PanLimit);
                GardenDesigner.FireAction("Pan");
            }
        }
        else panning = false;

        if (!overUI)
        {
            float wheel = BaseTouchInput.GetMouseWheelDelta();
            if (Mathf.Abs(wheel) > 0.01f)
            {
                zoomTarget = Mathf.Clamp(zoomTarget - Mathf.Sign(wheel) * ZoomStep, MinZoom, MaxZoom);
                GardenDesigner.FireAction("Zoom");
            }
        }

        if (BaseTouchInput.GetKeyWentDown(KeyCode.Q)) RotateView(1);
        if (BaseTouchInput.GetKeyWentDown(KeyCode.E)) RotateView(-1);
        if (BaseTouchInput.GetKeyWentDown(KeyCode.F)) ReturnToPot();

        // WASD / arrows pan along the ground, relative to the view
        Vector2 keys = Vector2.zero;
        if (BaseTouchInput.GetKeyIsHeld(KeyCode.W) || BaseTouchInput.GetKeyIsHeld(KeyCode.UpArrow)) keys.y += 1f;
        if (BaseTouchInput.GetKeyIsHeld(KeyCode.S) || BaseTouchInput.GetKeyIsHeld(KeyCode.DownArrow)) keys.y -= 1f;
        if (BaseTouchInput.GetKeyIsHeld(KeyCode.D) || BaseTouchInput.GetKeyIsHeld(KeyCode.RightArrow)) keys.x += 1f;
        if (BaseTouchInput.GetKeyIsHeld(KeyCode.A) || BaseTouchInput.GetKeyIsHeld(KeyCode.LeftArrow)) keys.x -= 1f;
        if (keys != Vector2.zero) PanBy(keys.normalized * KeyPanSpeed * Zoom * 2f * Time.unscaledDeltaTime);

        float k = 1f - Mathf.Exp(-Smooth * Time.unscaledDeltaTime);
        Yaw = Mathf.Lerp(Yaw, yawTarget, k);
        Zoom = Mathf.Lerp(Zoom, zoomTarget, k);
        Pivot = Vector3.Lerp(Pivot, pivotTarget, k);
        // Land exactly, so the view counts as still (the billboards bake once it is)
        if (Mathf.Abs(Yaw - yawTarget) < 0.02f) Yaw = yawTarget;
        if (Mathf.Abs(Zoom - zoomTarget) < 0.002f) Zoom = zoomTarget;
        if ((Pivot - pivotTarget).sqrMagnitude < 1e-6f) Pivot = pivotTarget;
        Apply();
    }

    /// <summary>Turns the view a quarter: +1 = Q, -1 = E.</summary>
    public void RotateView(int quarters)
    {
        yawTarget += 90f * quarters;
        GardenDesigner.FireAction("Rotate");
    }

    /// <summary>Pans by a ground distance along the view (x right, y away from the camera).</summary>
    public void PanBy(Vector2 ground)
    {
        Vector3 right = Quaternion.Euler(0f, yawTarget, 0f) * Vector3.right;
        Vector3 forward = Quaternion.Euler(0f, yawTarget, 0f) * Vector3.forward;
        pivotTarget = Vector3.ClampMagnitude(pivotTarget + right * ground.x + forward * ground.y, PanLimit);
        GardenDesigner.FireAction("Pan");
    }

    /// <summary>Centres the view on the magic pot ("if you get lost, you can return to me").</summary>
    public void ReturnToPot()
    {
        var pot = GardenDesigner.Instance != null ? GardenDesigner.Instance.Pot : null;
        Vector3 p = pot != null ? pot.transform.position : Vector3.zero;
        pivotTarget = new Vector3(p.x, 0f, p.z);
        GardenDesigner.FireAction("Return");
    }

    void Apply()
    {
        if (cam == null) cam = GetComponent<Camera>();
        Quaternion rot = Quaternion.Euler(Pitch, Yaw, 0f);
        transform.rotation = rot;
        Vector3 pos = Pivot - rot * Vector3.forward * Distance;
        if (PixelSnap && Application.isPlaying && cam.pixelHeight > 0)
        {
            // Put the screen's pixel edges on a world grid of one pixel
            float s = 2f * Zoom / cam.pixelHeight;
            Vector3 right = rot * Vector3.right, up = rot * Vector3.up;
            float offX = (cam.pixelWidth & 1) * 0.5f * s, offY = (cam.pixelHeight & 1) * 0.5f * s;
            float x = Vector3.Dot(pos, right), y = Vector3.Dot(pos, up);
            pos += right * (Mathf.Round((x - offX) / s) * s + offX - x) + up * (Mathf.Round((y - offY) / s) * s + offY - y);
        }
        transform.position = pos;
        cam.orthographicSize = Zoom;
    }

    void OnValidate()
    {
        if (!Application.isPlaying) Apply();
    }
}
