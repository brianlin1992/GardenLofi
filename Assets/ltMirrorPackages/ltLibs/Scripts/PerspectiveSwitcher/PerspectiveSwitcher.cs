using UnityEngine;
using System.Collections;
 
[RequireComponent(typeof(MatrixBlender))]
public class PerspectiveSwitcher : MonoBehaviour {

    private MatrixBlender blender;
    Camera m_camera;
    public float duration = 1f;
    public float easing = 8;
    void Start() {

      
    }
 
    void Update() {

    }
    public void BlendToOrtho(bool bOrthoOn, float orthographicSize, float fov, float near, float far, System.Action onComplete)
    {
        //Debug.Log($"bOrthoOn {bOrthoOn} orthographicSize {orthographicSize} fov {fov}, near {near}, far {far}");
        var aspect = (float)Screen.width / (float)Screen.height;
        var ortho = Matrix4x4.Ortho(-orthographicSize * aspect, orthographicSize * aspect, -orthographicSize, orthographicSize, near, far);
        var perspective = Matrix4x4.Perspective(fov, aspect, near, far);
        blender = (MatrixBlender)GetComponent(typeof(MatrixBlender));

        var _duration = duration * Time.timeScale;
        //Debug.Log($"{duration} * {Time.timeScale}" +" _duration = " + _duration);
        if (bOrthoOn)
            blender.BlendToMatrix(ortho, _duration, easing, true, onComplete);
        else
            blender.BlendToMatrix(perspective, _duration, easing, false, onComplete);
    }
}
