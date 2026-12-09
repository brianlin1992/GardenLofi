using UnityEngine;

public class LineParticleConnector : MonoBehaviour
{
    public Transform endpoint1;
    public Transform endpoint2;
    private LineRenderer lineRenderer;

    void Start()
    {
        // Get the Line Renderer component
        lineRenderer = GetComponent<LineRenderer>();
    }

    void Update()
    {
        if (endpoint1 != null && endpoint2 != null)
        {
            // Update the positions of the Line Renderer
            lineRenderer.SetPosition(0, endpoint1.position);
            lineRenderer.SetPosition(1, endpoint2.position);
        }

        // Update the Particle System's position or shape as needed
        var particleSystem = GetComponentInChildren<ParticleSystem>();
        if (particleSystem != null)
        {
            var shape = particleSystem.shape;
            shape.position = Vector3.Lerp(endpoint1.position, endpoint2.position, 0.5f);
            shape.scale = new Vector3(Vector3.Distance(endpoint1.position, endpoint2.position), 0, 0);
        }
    }
}
