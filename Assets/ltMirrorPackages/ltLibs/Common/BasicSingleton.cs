using Sirenix.OdinInspector;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR

public abstract class BasicSingleton<T> : SerializedMonoBehaviour
#else
public abstract class BasicSingleton<T> : MonoBehaviour
#endif
where T : BasicSingleton<T>
{
    protected static T _sharedInstance = null;
    public static T Instance
    {
        get
        {
            if (_sharedInstance == null)
            {
                _sharedInstance = GameObject.FindObjectOfType(typeof(T)) as T;
                if (_sharedInstance == null)
                {
                    var obj = new GameObject(typeof(T).ToString());
                    _sharedInstance = obj.AddComponent<T>();
                }
            }
            return _sharedInstance;
        }
    }

    protected virtual void OnDestroy()
    {
        if (_sharedInstance == this)
        {
            _sharedInstance = null;
        }
    }
    private void Awake()
    {
        _sharedInstance = this as T;
    }
}