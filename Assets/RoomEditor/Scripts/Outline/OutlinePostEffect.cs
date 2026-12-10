using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteInEditMode]
[RequireComponent(typeof(Camera))]
public class OutlinePostEffect : MonoBehaviour
{
    public Material outlineMaterial;

    [Header("Thickness (px) by zoom")]
    [Range(0.5f, 5f)]
    public float minThickness = 0.5f;
    [Range(0.5f, 5f)]
    public float maxThickness = 1.5f;

    [Tooltip("World height visible at floor level where the outline reaches Max Thickness")]
    public float zoomedInViewHeight = 3f;
    [Tooltip("World height visible at floor level where the outline reaches Min Thickness")]
    public float zoomedOutViewHeight = 15f;

    [ColorUsage(false, true)]
    public Color outlineColor = Color.black;

    [Header("Depth → Opacity mapping")]
    public float minDepthDiff = 0.01f;
    public float maxDepthDiff = 1.0f;

    [Range(0f, 2f)]
    public float baseOpacity = 1.0f;

    public static readonly List<MeshRenderer> SpineMaskRenderers = new List<MeshRenderer>();

    private const int OutlinePass = 0;
    private const int SpineMaskPass = 1;
    private static readonly int SpineMaskId = Shader.PropertyToID("_OutlineSpineMask");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");

    private Camera _cam;
    private CommandBuffer _spineMaskBuffer;
    private MaterialPropertyBlock _spineMaskProps;

    void OnEnable()
    {
        _cam = GetComponent<Camera>();
        // We need depth texture for depth-based outline
        _cam.depthTextureMode |= DepthTextureMode.Depth;

        _spineMaskBuffer = new CommandBuffer { name = "Outline Spine Mask" };
        _spineMaskProps = new MaterialPropertyBlock();
        _cam.AddCommandBuffer(CameraEvent.AfterForwardAlpha, _spineMaskBuffer);
    }

    void OnDisable()
    {
        _cam.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, _spineMaskBuffer);
        _spineMaskBuffer.Release();
    }

    // Spine is transparent so it never reaches the depth texture, and the outline would draw over it.
    // Its coverage goes in a mask instead, which keeps it out of the outline and AO edges.
    void OnPreRender()
    {
        _spineMaskBuffer.Clear();
        if (outlineMaterial == null)
            return;

        _spineMaskBuffer.GetTemporaryRT(SpineMaskId, -1, -1, 0, FilterMode.Bilinear, RenderTextureFormat.R8);
        _spineMaskBuffer.SetRenderTarget(SpineMaskId);
        _spineMaskBuffer.ClearRenderTarget(false, true, Color.clear);

        foreach (var spineRenderer in SpineMaskRenderers)
        {
            if (!spineRenderer.isVisible)
                continue;

            var mesh = spineRenderer.GetComponent<MeshFilter>().sharedMesh;
            var materials = spineRenderer.sharedMaterials;
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                _spineMaskProps.SetTexture(MainTexId, materials[sub].mainTexture);
                _spineMaskBuffer.DrawMesh(mesh, spineRenderer.localToWorldMatrix, outlineMaterial, sub, SpineMaskPass, _spineMaskProps);
            }
        }

        _spineMaskBuffer.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
    }

    // View height works the same for the perspective and ortho camera modes
    float GetZoomThickness()
    {
        float viewHeight = _cam.orthographicSize * 2f;
        if (!_cam.orthographic)
        {
            var ray = new Ray(transform.position, transform.forward);
            float distance = new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float hit) ? hit : _cam.farClipPlane;
            viewHeight = 2f * distance * Mathf.Tan(_cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        }

        float zoomOut = Mathf.InverseLerp(zoomedInViewHeight, zoomedOutViewHeight, viewHeight);
        return Mathf.Lerp(maxThickness, minThickness, zoomOut);
    }

    void OnRenderImage(RenderTexture src, RenderTexture dest)
    {
        if (outlineMaterial == null)
        {
            Graphics.Blit(src, dest);
            return;
        }

        outlineMaterial.SetColor("_OutlineColor", outlineColor);
        outlineMaterial.SetFloat("_Thickness", GetZoomThickness());
        outlineMaterial.SetFloat("_MinDepthDiff", minDepthDiff);
        outlineMaterial.SetFloat("_MaxDepthDiff", maxDepthDiff);
        outlineMaterial.SetFloat("_BaseOpacity", baseOpacity);

        Graphics.Blit(src, dest, outlineMaterial, OutlinePass);
    }
}
