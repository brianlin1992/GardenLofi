using Sirenix.OdinInspector;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnuGames;

public class NotifyItemGroup : MonoBehaviour
{
    [System.Serializable]
    public class NotifyItem
    {
        public string NotifyID;
        public GameObject NotifyObj;
        public bool ShowOnce = false;
    }
    public string ReceiverID = "DefaultReceiver";
    public List<NotifyItem> ListNotifyItem = new List<NotifyItem>(); 

    public virtual void Refresh()
    {
        //foreach (var item in ListNotifyItem)
        //{
        //    if(item.SetOffIfTrue)
        //        NotifyManager.Instance.UpdateNotfyItem(item.NotifyObj, item.NotifyID);
        //    else
        //        NotifyManager.Instance.UpdateNotfyItemAndSetOff(item.NotifyObj, item.NotifyID);
        //}
    }
    [Button]
    public void UpdateReceiverID()
    {
        ReceiverID = GetComponentInParent<UIManBase>()?.name + "_NotifyGroup";
    }
}
