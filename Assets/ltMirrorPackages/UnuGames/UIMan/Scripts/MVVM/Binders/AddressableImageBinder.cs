using DG.Tweening;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.UI;
using UnuGames.MVVM;

[RequireComponent(typeof(Image))]
[DisallowMultipleComponent]
public class AddressableImageBinder : BinderBase
{
    protected Image image;
    public string AddressableKey;
    public string AddressableKeyIfEmpty;

    [HideInInspector] public BindingField imageValue = new BindingField("Image");
    [HideInInspector] public BindingField imageColor = new BindingField("Color");

    [Space]
    public bool autoCorrectSize;
    public bool autoScaleRatio;
    public Vector2 maxSize;

    [Space]
    public bool bDisableRaycastOnNull = false;
    public bool useTween = true;

    [Space]
    public mEvent OnImageChanged;
    private string bindingAddress = default;
    private string bindedAddress = default;
    private bool isBinding = false;

    private Color savedColor;
    private Tweener colorTweener;
    public override void Init(bool forceInit)
    {
        if (CheckInit(forceInit))
        {
            image = GetComponent<Image>();
            savedColor = image.color;

            SubscribeOnChangedEvent(imageValue, OnUpdateImage);
            SubscribeOnChangedEvent(imageColor, OnUpdateColor);
        }
    }

    public void OnUpdateImage(object newImage)
    {
        string key = newImage.ToString();
        AddressableKey = key;
        if (string.IsNullOrEmpty(key))
        {
            isBinding = false;
            bindedAddress = string.Empty;
            bindingAddress = string.Empty;
            SetColorBlank();
            ClearOldSpriteRef();
            //Debug.Log(this.gameObject.name +  "  Bind empty");
        }
        else
        {
            bool needNewBind = false;
            if (isBinding)
            {
                needNewBind = !string.Equals(key, bindingAddress);
            }
            else
            {
                needNewBind = !string.Equals(key, bindedAddress);
            }

            if (needNewBind)
            {
                //Debug.Log($"{gameObject.name} - Try to bind new: <color=green>{key}{key}</color>");
                SetColorBlank();
                isBinding = true;
                bindingAddress = key;
                AddressablesManager.LoadAsset<Sprite>(key, OnLoadedCallback, OnLoadFailedCallback);
            }
            // #if UNITY_EDITOR
            //             else
            //             {
            //                 Debug.Log($"{gameObject.name} - useless recall to bind: <color=red>{key}</color>");
            //             }
            // #endif
        }
    }


    void OnLoadedCallback(string key, Sprite newSprite)
    {
        if (isBinding) // !isBinding mean called to bind a empty string before this callback.
        {
            if (string.Equals(key, bindingAddress))
            {
                image.sprite = newSprite;
                SetColorNormal();

                if (autoCorrectSize)
                    image.SetNativeSize();
                else
                {
                    if (autoScaleRatio && maxSize.x > 0 && maxSize.y > 0)
                    {
                        image.ScaleToFitSize(maxSize);
                    }
                }
                OnImageChanged.Invoke();
                if (bDisableRaycastOnNull)
                {
                    image.raycastTarget = true;
                }

                isBinding = false;
                bindedAddress = key;
                bindingAddress = string.Empty;
            }
        }
    }

    void OnLoadFailedCallback(string key)
    {
        if (isBinding) // !isBinding mean called to bind a empty string before this callback.
        {
            if (string.Equals(key, bindingAddress))
            {
                UnuLogger.LogError("Addressable Image Binding FAILED:: " + key);
                SetColorBlank();
                isBinding = false;
                bindedAddress = key;
                bindingAddress = string.Empty;
                if (key != AddressableKeyIfEmpty)
                    OnUpdateImage(AddressableKeyIfEmpty);
            }
        }
    }

    public void OnUpdateColor(object newColor)
    {
        if (newColor == null)
            return;
        try
        {
            image.color = (Color)newColor;
        }
        catch
        {
            //UnuLogger.LogWarning ("Binding field is not a color!");
        }
    }

    void SetColorBlank()
    {
        colorTweener?.Kill();
        var color = image.color;
        color.a = 0;
        image.color = color;
        if (bDisableRaycastOnNull)
        {
            image.raycastTarget = false;
        }
    }

    void SetColorNormal()
    {
        if (useTween)
            colorTweener = image.DOColor(savedColor, 0.5f);
        else
        {
            image.color = savedColor;
        }
    }

    void ClearOldSpriteRef()
    {
        image.sprite = null;
    }
}
