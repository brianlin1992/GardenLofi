using Sirenix.Utilities;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class NotifyManager<T> : Core.Utilities.Singleton<T>
    where T : NotifyManager<T>
{
    public virtual Dictionary<string, List<string>> ListNotifyStatus => null;
    public virtual void SetNotifyOn(string notifyID)
    {
        if(ListNotifyStatus.ContainsKey(notifyID))
        {
            if (ListNotifyStatus[notifyID] != null)
                ListNotifyStatus[notifyID].Clear();
            else
                ListNotifyStatus[notifyID] = new List<string>();
        }
        else
        {
            ListNotifyStatus.Add(notifyID, new List<string>());
        }
    }

    public virtual void SetNotifyOff(string notifyID, string receiverID)
    {
        if (ListNotifyStatus.ContainsKey(notifyID))
        {
            if (!ListNotifyStatus[notifyID].Contains(receiverID))
                ListNotifyStatus[notifyID].Add(receiverID);
        }
    }
    public virtual bool GetNotifyStatus(string notifyID, string receiverID)
    {
        if (ListNotifyStatus.ContainsKey(notifyID))
        {
            if(ListNotifyStatus[notifyID] == null)
            {
                ListNotifyStatus[notifyID] = new List<string>();
            }
            return !ListNotifyStatus[notifyID].Contains(receiverID);
        }
        else
        {
            return false;
        }
    }
    public virtual bool UpdateNotfyItem(GameObject notifyItem, string notifyID, string receiverID)
    {
        if (notifyItem == null) return false;
        var status = GetNotifyStatus(notifyID, receiverID);
        notifyItem.SetActive(status);
        return status;
    }
    public virtual bool UpdateNotfyItemAndSetOff(GameObject notifyItem, string notifyID, string receiverID)
    {
        if (notifyItem == null) return false;
        var status = GetNotifyStatus(notifyID, receiverID);
        notifyItem.SetActive(status);
        SetNotifyOff(notifyID, receiverID);
        return status;
    }
}
