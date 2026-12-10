using UnityEngine;

[ExecuteInEditMode]
[RequireComponent(typeof(Camera))]
public class SSAOPostEffect : MonoBehaviour
{
    public Material ssaoMaterial;

    [Header("AO Settings")]
    [Range(0.05f, 2f)]
    public float radius = 0.5f;

    [Range(0f, 3f)]
    public float intensity = 1.0f;

    [Range(0f, 0.1f)]
    public float bias = 0.01f;

    [Range(4, 32)]
    public int sampleCount = 12;

    private Camera _cam;

    void OnEnable()
    {
        _cam = GetComponent<Camera>();
        // We need depth for SSAO
        _cam.depthTextureMode |= DepthTextureMode.Depth;
    }

    void OnRenderImage(RenderTexture src, RenderTexture dest)
    {
        if (ssaoMaterial == null)
        {
            Graphics.Blit(src, dest);
            return;
        }

        ssaoMaterial.SetFloat("_Radius", radius);
        ssaoMaterial.SetFloat("_Intensity", intensity);
        ssaoMaterial.SetFloat("_Bias", bias);
        ssaoMaterial.SetInt("_SampleCount", sampleCount);

        Graphics.Blit(src, dest, ssaoMaterial);
    }
}
