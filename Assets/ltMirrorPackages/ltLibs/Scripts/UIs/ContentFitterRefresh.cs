using Sirenix.OdinInspector;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class ContentFitterRefresh : MonoBehaviour
{
    void OnEnable()
    {
        RefreshContentFitters();
    }

    [Button(ButtonSizes.Large)]
    public void RefreshContentFitters()
    {
        if (gameObject.activeInHierarchy)
            StartCoroutine(_refreshContentFitters());
        else
        {
            var rectTransform = (RectTransform)transform;
            RefreshContentFitter(rectTransform);
        }
    }



    private IEnumerator _refreshContentFitters()
    {
        yield return 0;
        var rectTransform = (RectTransform)transform;
        RefreshContentFitter(rectTransform);
    }


    private void RefreshContentFitter(RectTransform transform)
    {
        if (transform == null || !transform.gameObject.activeSelf)
        {
            return;
        }

        foreach (RectTransform child in transform)
        {
            RefreshContentFitter(child);
        }

        var layoutGroup = transform.GetComponent<LayoutGroup>();
        var contentSizeFitter = transform.GetComponent<ContentSizeFitter>();
        if (layoutGroup != null)
        {
            layoutGroup.SetLayoutHorizontal();
            layoutGroup.SetLayoutVertical();
        }

        if (contentSizeFitter != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(transform);
        }
    }
}
