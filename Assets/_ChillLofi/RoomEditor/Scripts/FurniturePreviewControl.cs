using UnityEngine;

public class FurniturePreviewControl : MonoBehaviour
{
    public GameObject RootObj;
    private GameObject currentPreview; 
    public static FurniturePreviewControl Instance { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    public GameObject SpawnPreviewObj(GameObject prefab)
    {
        if (prefab == null || RootObj == null) return null;

        ClearPreview(); 

        currentPreview = Instantiate(prefab, RootObj.transform);
        currentPreview.transform.localPosition = Vector3.zero;
        currentPreview.transform.localRotation = Quaternion.identity;

        int layer = LayerMask.NameToLayer("FurniturePreview");
        SetLayerRecursive(currentPreview, layer);

        return currentPreview;
    }

    public void ClearPreview()
    {
        if (currentPreview != null)
        {
            Destroy(currentPreview);
            currentPreview = null;
        }

        foreach (Transform child in RootObj.transform) Destroy(child.gameObject);
    }

    public void SetLayerRecursive(GameObject obj, int newLayer)
    {
        if (obj == null) return;
        obj.layer = newLayer;
        foreach (Transform child in obj.transform)
        {
            SetLayerRecursive(child.gameObject, newLayer);
        }
    }
}