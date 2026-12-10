using UnityEngine;

// The character root billboards to the camera, so keep this child flat on the floor.
// Runs after Billboard.LateUpdate. Scale still comes from the parent.
[DefaultExecutionOrder(100)]
public class RoomGroundShadow : MonoBehaviour
{
    public float groundOffset = 0.02f;

    void LateUpdate()
    {
        transform.SetPositionAndRotation(
            transform.parent.position + Vector3.up * groundOffset,
            Quaternion.Euler(90f, 0f, 0f));
    }
}
