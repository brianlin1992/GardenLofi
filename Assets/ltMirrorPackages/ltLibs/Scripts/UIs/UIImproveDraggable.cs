using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public class UIImproveDraggable : MonoBehaviour, IDragHandler
{
    public bool allowZoom;
    public float zoomDelta = 0.1f;
    public float maxZoom = 3f;

    public Vector2 targetScreen = new Vector2(1920, 1080);
    private RectTransform rectTransform;
    private Image img;
    void Start()
    {
        rectTransform = GetComponent<RectTransform>();
        img = GetComponent<Image>();
    }

    // Update is called once per frame
    void Update()
    {
        if (allowZoom)
        {
            if (Input.GetAxis("Mouse ScrollWheel") > 0f)
            {
                if (rectTransform.localScale.x >= maxZoom)
                {
                    return;
                }

                Vector3 newScale = this.transform.localScale + new Vector3(zoomDelta, zoomDelta, 0);
                this.transform.localScale = newScale;
            }
            else if (Input.GetAxis("Mouse ScrollWheel") < 0f)
            {
                Vector3 newScale = this.transform.localScale - new Vector3(zoomDelta, zoomDelta, 0);

                float realSizeX = rectTransform.sizeDelta.x * newScale.x;
                float realSizeY = rectTransform.sizeDelta.y * newScale.y;
                if (realSizeX < targetScreen.x && realSizeY < targetScreen.y)
                {
                    img.ScaleToFitSize(targetScreen);
                    VerifyPosition();
                    return;
                }

                this.transform.localScale = newScale;
                VerifyPosition();
            }
        }
    }

    #region IDragHandler implementation

    public void OnDrag(PointerEventData eventData)
    {
        this.transform.position += (Vector3) eventData.delta;
        VerifyPosition();
    }

    public void ResetPosition()
    {
        rectTransform.anchoredPosition = Vector3.zero;
    }


    void VerifyPosition()
    {
        float posX, posY;
        float realSizeX = rectTransform.sizeDelta.x * rectTransform.localScale.x;
        float realSizeY = rectTransform.sizeDelta.y * rectTransform.localScale.y;
        if (realSizeX <= targetScreen.x)
        {
            posX = 0;
        }
        else
        {
            float delta = (realSizeX - targetScreen.x) / 2;
            posX = Mathf.Clamp(rectTransform.anchoredPosition.x, -delta, delta);
        }

        if (realSizeY <= targetScreen.y)
        {
            posY = 0;
        }
        else
        {
            float delta = (realSizeY - targetScreen.y) / 2;
            posY = Mathf.Clamp(rectTransform.anchoredPosition.y, -delta, delta);
        }

        rectTransform.anchoredPosition = new Vector2(posX, posY);
    }

    #endregion
}
