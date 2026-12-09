using UnityEditor;
using UnityEngine;

public class ParticleStartDelayEditor : EditorWindow
{
    private GameObject targetObject;
    private float additionalDelay = 0f;

    [MenuItem("ltTools/Particle System StartDelay Tool")]
    public static void ShowWindow()
    {
        GetWindow<ParticleStartDelayEditor>("Particle Start Delay Tool");
    }

    private void OnGUI()
    {
        GUILayout.Label("Add to StartDelay for Particle Systems", EditorStyles.boldLabel);

        targetObject = (GameObject)EditorGUILayout.ObjectField("Target GameObject", targetObject, typeof(GameObject), true);
        additionalDelay = EditorGUILayout.FloatField("Additional Start Delay (sec)", additionalDelay);

        GUI.enabled = targetObject != null;
        if (GUILayout.Button("Add StartDelay to All Particle Systems"))
        {
            ApplyAdditionalStartDelay();
        }
        GUI.enabled = true;
    }

    private void ApplyAdditionalStartDelay()
    {
        if (targetObject == null)
        {
            Debug.LogWarning("No GameObject selected.");
            return;
        }

        int count = 0;
        var particleSystems = targetObject.GetComponentsInChildren<ParticleSystem>(true);
        Undo.RecordObjects(particleSystems, "Add to Particle Start Delay");

        foreach (var ps in particleSystems)
        {
            var main = ps.main;
            float original = main.startDelay.constant;
            main.startDelay = new ParticleSystem.MinMaxCurve(original + additionalDelay);
            count++;
        }

        Debug.Log($"Added {additionalDelay} sec to StartDelay on {count} ParticleSystems in '{targetObject.name}'");
        EditorUtility.SetDirty(targetObject);
    }
}
