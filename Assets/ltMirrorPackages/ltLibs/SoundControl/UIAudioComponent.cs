using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnuGames;
[DisallowMultipleComponent]
public class UIAudioComponent : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler, IPointerDownHandler
{
    public enum UIAudioComponentType
    {
        NONE = 0,
        MENU_BTN = 1,
        MENU_BTN_BACK = 2,
        BTN_TAB = 3,

        UIMAN_SCREEN = 101,
        UIMAN_DIALOG,
    }
    public UIAudioComponentType UIType;

    public const string MENU_BTN_HOVER = "ButtonHover";
    public const string MENU_BTN_CLICK = "ButtonClick";
    public const string MENU_BTN_BACK = "Back";
    public const string MENU_BTN_TAB = "NextTab";

    public const string SCREEN_SHOW = "PanelOpen";
    public const string SCREEN_HIDE = "PanelClose";

    Action PointerEnterDel;
    Action PointerDownDel;
    // Start is called before the first frame update
    void Awake()
    {
        switch (UIType)
        {
            case UIAudioComponentType.MENU_BTN:
                SetupButton(MENU_BTN_HOVER, MENU_BTN_CLICK);
                break;
            case UIAudioComponentType.MENU_BTN_BACK:
                SetupButton(MENU_BTN_HOVER, MENU_BTN_BACK);
                break;
            case UIAudioComponentType.BTN_TAB:
                SetupButton(MENU_BTN_HOVER, MENU_BTN_TAB);
                break;
            case UIAudioComponentType.UIMAN_SCREEN:
                SetupUIScreen(SCREEN_SHOW, SCREEN_HIDE);
                break;
            case UIAudioComponentType.UIMAN_DIALOG:
                break;
            default:
                break;
        }
    }

    public void SetupButton(string sndHover, string sndClick)
    {
        if(AudioControl.Instance != null) //truong code hide
        {
            PointerEnterDel = () => { AudioControl.Instance.CheckAndPlayAudioCodename(sndHover); };
            PointerDownDel = () => { AudioControl.Instance.CheckAndPlayAudioCodename(sndClick); };
        }
      
    }

    public void SetupUIScreen(string sndShow, string sndHide)
    {
        UIManScreen screen = GetComponent<UIManScreen>();
        screen.OnShowDel.AddListener(() => {
            AudioControl.Instance.CheckAndPlayAudioCodename(sndShow);
        });
        screen.OnHideDel.AddListener(() => {
            AudioControl.Instance.CheckAndPlayAudioCodename(sndHide);
        });
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        PointerEnterDel?.Invoke();
    }
    public void OnPointerExit(PointerEventData eventData)
    {
        //do more stuff
    }
    public void OnPointerDown(PointerEventData eventData)
    {
        PointerDownDel?.Invoke();
    }
    public void OnPointerClick(PointerEventData eventData)
    {
        //do random stuff
    }

}
