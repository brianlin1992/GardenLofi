using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class AnimatorActionEvent : MonoBehaviour
{
    [System.Serializable]
    public class ActionData
    {
        public string Id;
        public mEvent Action;
    }
    public List<ActionData> actionDataList;
    public void RunActionById(string id)
    {
        actionDataList.Find(m => m.Id == id)?.Action.Invoke();
    }
   
}
