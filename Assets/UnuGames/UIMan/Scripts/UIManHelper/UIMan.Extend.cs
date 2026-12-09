using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace UnuGames
{
    public partial class UIMan
    {
        public static bool CheckScreenOnTop(UIManScreen target)
        {
            if (target == null)
                return false;
            if (Instance.CurrentScreen != target)
                return false;
            if (Instance.TopDialog != null)
                return false;
            if (Instance.IsInDialogTransition)
                return false;
            return true;
        }
        public void ReIndexCover()
        {
            //Debug.Log("ReIndexCover".AddColor("blue"));
            int siblingIndex = -1;
            foreach (var item in dialogDict.Keys)
            {
                UIManDialog dialog = null;
                if (dialogDict.TryGetValue(item, out dialog))
                {
                    if (dialog.State == UIState.HIDE)
                        return;
                    else
                    {
                        if (siblingIndex < dialog.transform.GetSiblingIndex())
                        {
                            siblingIndex = dialog.transform.GetSiblingIndex();
                            //Debug.Log("Set sibling index to below " + dialog.gameObject.name);
                        }
                    }

                }
            }
            if (siblingIndex != -1)
            {
                BringToLayer(dialogRoot, cover, siblingIndex - 1);
                //Debug.Log("bring cover to " + siblingIndex);
            }

        }
        public bool IsShowingDialogs()
        {
            foreach (KeyValuePair<System.Type, UIManDialog> dlg in dialogDict)
            {
                if (dlg.Value.IsActive)
                    return true;
            }
            return false;
        }

        public bool IsShowingScreenOrDialog()
        {
            if (IsShowingDialogs()) return true;
            if (CurrentScreen != null) return true;
            return false;
        }
    }
}