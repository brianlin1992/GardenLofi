using UnityEngine;
using System.Collections;
using System.Collections.Generic;

public class FactoryItem<T> : FactoryItemBase
    where T : FactoryItem<T>
{
    public static List<T> TList = new List<T>();
    public static GameObject Template;
	// Use this for initialization
    public static GameObject getFreeItem()
    {
        if (Template == null)
        {
            Debug.LogError("Template of " + typeof(T).Name + " has not assigned");
        }
        GameObject obj = null;
        TList.RemoveAll(item => item == null);
        foreach (var item in TList)
        {
            if (item.gameObject.activeSelf == false && obj == null)
            {
                obj = item.gameObject;
                obj.SetActive(true);
            }
        }
        if (obj == null)
        {
            obj = Instantiate(Template, DefaultContainer);
            TList.Add(obj.GetComponent<T>());
        }
        obj.GetComponent<FactoryItem<T>>().reset();
        
        return obj;
    }
    public virtual void reset()
    {
        
    }
    public static void Clear()
    {
        foreach (T item in TList)
        {
            if (item != null) if (item.gameObject != null)
                Destroy(item.gameObject);
        }
        TList.Clear();
    }
}