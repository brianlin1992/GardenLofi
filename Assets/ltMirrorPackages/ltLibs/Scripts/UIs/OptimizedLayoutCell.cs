using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class OptimizedLayoutCell : MonoBehaviour
{
    public ScrollRect sr;
    public RectTransform Content;
    RectTransform srRect;
    RectTransform curRect;

    public List<GameObject> EnableOnShowList;
    public bool hasEnabled;
    // Start is called before the first frame update
    void Start()
    {
        srRect = (sr.transform as RectTransform);
        curRect = (this.transform as RectTransform);
    }

    // Update is called once per frame
    void Update()
    {
        if (hasEnabled) return;
        float y = (-curRect.localPosition.y) - (Content.localPosition.y);
      
        if (y< srRect.rect.height)
            CheckAndEnable();
    }
    public void CheckAndEnable()
    {
        if (hasEnabled) return;
        Debug.Log("Enable " + gameObject.name);
        hasEnabled = true;
        foreach (var item in EnableOnShowList)
        {
            item.SetActive(true);
        }
    }
}
