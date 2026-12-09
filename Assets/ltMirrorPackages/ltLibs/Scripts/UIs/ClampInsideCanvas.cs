using UnityEngine;
using UnuGames;

public class ClampInsideCanvas : MonoBehaviour
{
    RectTransform rectTransformToCheck;
    Canvas canvas;
    Vector3 SaveLocalPos;
    Vector3[] SavedObjectCorners;
    Vector3 OriginLocalPos;

    private void OnEnable()
    {
        if (rectTransformToCheck == null)
        {
            rectTransformToCheck = GetComponent<RectTransform>();
            OriginLocalPos = rectTransformToCheck.localPosition;
            if (canvas == null) canvas = UIMan.Instance.GetComponent<Canvas>();
        }


        if (rectTransformToCheck != null && canvas != null)
        {
            // Get the corners of the RectTransform in world space
            Vector3[] objectCorners = new Vector3[4];
            rectTransformToCheck.GetWorldCorners(objectCorners);

            if (!CheckNeedRefresh(objectCorners))
                return;

            rectTransformToCheck.localPosition = OriginLocalPos;
            rectTransformToCheck.GetWorldCorners(objectCorners);
            Vector4 offsets = GetOffsetsOutsideCanvas(objectCorners, canvas);

            if (offsets != Vector4.zero)
            {
                MoveRectTransformInsideCanvas(rectTransformToCheck, offsets);

                SavedObjectCorners = new Vector3[4];
                rectTransformToCheck.GetWorldCorners(SavedObjectCorners);
                SaveLocalPos = rectTransformToCheck.localPosition;
            }
        }
    }

    private bool CheckNeedRefresh(Vector3[] objectCorners)
    {
        if (SaveLocalPos != rectTransformToCheck.localPosition)
            return true;

        return !(SavedObjectCorners.AreEqual(objectCorners));
    }

    public Vector4 GetOffsetsOutsideCanvas(Vector3[] objectCorners, Canvas canvas)
    {
        // Convert world corners to Canvas local space
        RectTransform canvasRectTransform = canvas.GetComponent<RectTransform>();
        for (int i = 0; i < 4; i++)
        {
            objectCorners[i] = canvasRectTransform.InverseTransformPoint(objectCorners[i]);
        }

        // Get the canvas rect in local space
        Rect canvasRect = canvasRectTransform.rect;

        float leftOffset = 0;
        float rightOffset = 0;
        float topOffset = 0;
        float bottomOffset = 0;

        foreach (Vector3 corner in objectCorners)
        {
            if (corner.x < canvasRect.xMin)
                leftOffset = Mathf.Max(leftOffset, canvasRect.xMin - corner.x);
            if (corner.x > canvasRect.xMax)
                rightOffset = Mathf.Max(rightOffset, corner.x - canvasRect.xMax);
            if (corner.y < canvasRect.yMin)
                bottomOffset = Mathf.Max(bottomOffset, canvasRect.yMin - corner.y);
            if (corner.y > canvasRect.yMax)
                topOffset = Mathf.Max(topOffset, corner.y - canvasRect.yMax);
        }

        return new Vector4(leftOffset, rightOffset, topOffset, bottomOffset);
    }

    public void MoveRectTransformInsideCanvas(RectTransform rectTransform, Vector4 offsets)
    {
        Vector3 position = rectTransform.localPosition;

        // Adjust position based on offsets
        position.x += offsets.x - offsets.y; // Move right if left offset, move left if right offset
        position.y += offsets.w - offsets.z; // Move up if bottom offset, move down if top offset

        rectTransform.localPosition = position;
    }
}