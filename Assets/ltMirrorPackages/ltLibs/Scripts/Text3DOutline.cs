using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Text3DOutline : MonoBehaviour
{

    public float pixelSize = 1;
    public Color outlineColor = Color.black;
    public bool resolutionDependant = false;
    public int doubleResolution = 1024;
    public float offsetZ = 1f;

    private TextMesh textMesh;
    private MeshRenderer meshRenderer;
    TextMesh[] shadowList;
    void Start()
    {
        textMesh = GetComponent<TextMesh>();
        meshRenderer = GetComponent<MeshRenderer>();
        shadowList = new TextMesh[8];
        for (int i = 0; i < 8; i++)
        {
            GameObject outline = new GameObject("outline", typeof(TextMesh));
            outline.transform.parent = transform;
            outline.transform.localScale = new Vector3(1, 1, 1);

            MeshRenderer otherMeshRenderer = outline.GetComponent<MeshRenderer>();
            otherMeshRenderer.material = new Material(meshRenderer.material);
            otherMeshRenderer.receiveShadows = false;
            otherMeshRenderer.sortingLayerID = meshRenderer.sortingLayerID;
            otherMeshRenderer.sortingLayerName = meshRenderer.sortingLayerName;
            shadowList[i] = outline.GetComponent<TextMesh>();
        }
    }

    void LateUpdate()
    {
        Vector3 screenPoint = Camera.main.WorldToScreenPoint(transform.position);

        outlineColor.a = textMesh.color.a * textMesh.color.a;

        // copy attributes
        for (int i = 0; i < shadowList.Length; i++)
        {

            TextMesh other = shadowList[i];
            if (other.text != textMesh.text)
            {
                other.color = outlineColor;
                other.text = textMesh.text;
                other.alignment = textMesh.alignment;
                other.anchor = textMesh.anchor;
                other.characterSize = textMesh.characterSize;
                other.font = textMesh.font;
                other.fontSize = textMesh.fontSize;
                other.fontStyle = textMesh.fontStyle;
                other.richText = textMesh.richText;
                other.tabSize = textMesh.tabSize;
                other.lineSpacing = textMesh.lineSpacing;
                other.offsetZ = textMesh.offsetZ;
                MeshRenderer rend = other.GetComponentInChildren<MeshRenderer>();
                rend.material = other.font.material;

                bool doublePixel = resolutionDependant && (Screen.width > doubleResolution || Screen.height > doubleResolution);
                Vector3 pixelOffset = GetOffset(i) * (doublePixel ? 2.0f * pixelSize : pixelSize);
                Vector3 worldPoint = Camera.main.ScreenToWorldPoint(screenPoint + pixelOffset);
                other.transform.position = worldPoint;

                MeshRenderer otherMeshRenderer = transform.GetChild(i).GetComponent<MeshRenderer>();
                otherMeshRenderer.sortingLayerID = meshRenderer.sortingLayerID;
                otherMeshRenderer.sortingLayerName = meshRenderer.sortingLayerName;
            }
        }
    }

    Vector3 GetOffset(int i)
    {
        switch (i % 8)
        {
            case 0: return new Vector3(0, 1, offsetZ);
            case 1: return new Vector3(1, 1, offsetZ);
            case 2: return new Vector3(1, 0, offsetZ);
            case 3: return new Vector3(1, -1, offsetZ);
            case 4: return new Vector3(0, -1, offsetZ);
            case 5: return new Vector3(-1, -1, offsetZ);
            case 6: return new Vector3(-1, 0, offsetZ);
            case 7: return new Vector3(-1, 1, offsetZ);
            default: return Vector3.zero;
        }
    }
}