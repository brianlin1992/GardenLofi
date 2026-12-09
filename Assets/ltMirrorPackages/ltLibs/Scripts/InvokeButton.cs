using UnityEngine;
using UnityEngine.UI;
using UnuGames;

public class InvokeButton : MonoBehaviour
{
    public Button Target;
    public bool bConfirmPopup;
    public string UIManConfirmationMsg;
    public void Run()
    {
        if (!IsButtonValid(Target)) return;
        if (!bConfirmPopup)
            Target?.onClick?.Invoke();
        else
        {
            UIMan.Instance.ShowPopup(LocalizeManager.GetLocalizedText("alert"),
                   string.Format(LocalizeManager.GetLocalizedText(UIManConfirmationMsg)),
                   LocalizeManager.GetLocalizedText("yes"),
                   LocalizeManager.GetLocalizedText("no"),
                   (args) =>
                   {
                       // YES
                       Target?.onClick?.Invoke();
                   },
                   (brgs) =>
                   {
                       // NO 

                   });
        }
    }
    protected virtual bool IsButtonValid(Button btn)
    {
        if (btn == null) return false;
        if (!btn.gameObject.activeInHierarchy) return false;
        if (!btn.interactable) return false;
        return true;
    }
}
