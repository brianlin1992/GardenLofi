using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.UI;
using DG.Tweening;

[RequireComponent(typeof(Image))]
public class AddressableImageObject : MonoBehaviour
{
    public string imageAddress;
    public bool autoCorrectSize;
    public List<Image> clone;
    private Image _image;
    
    void Start()
    {
        _image = GetComponent<Image>();
        if (_image == null && clone == null && clone.Count == 0)
        {
            return;
        }
        AddressablesManager.LoadAsset<Sprite>(imageAddress, OnLoadedCallback, OnLoadFailedCallback);
    }

    void OnLoadedCallback(string key, Sprite newSprite)
    {
        if (_image != null)
        {
            _image.sprite = newSprite;
            SetColorNormal(_image);
            if (autoCorrectSize)
            {
                _image.SetNativeSize();
            }
        }

        if (clone!= null && clone.Count > 0)
        {
            foreach (var c in clone)
            {
                c.sprite = newSprite;
                SetColorNormal(c);
                
                if (autoCorrectSize)
                    c.SetNativeSize();
            }
        }
    }

    void OnLoadFailedCallback(string key)
    {
        if (_image != null)
            SetColorBlank(_image);
        
        if (clone!= null && clone.Count > 0)
        {
            foreach (var c in clone)
            {
                SetColorBlank(c);
            }
        }
    }
    
    void SetColorBlank(Image target)
    {
        if(target != null)
            target.color = new Color(1f, 1f, 1f, 0f);
    }
    
    void SetColorNormal(Image target)
    {
        if(target != null)
            target.DOColor(new Color(1f, 1f, 1f, 1f), 0.5f);
    }
}
