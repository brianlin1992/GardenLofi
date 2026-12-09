using System;
using UnityEngine;
public class SafeUnityAction
{
    private Action _action;

    public void Add(Action callback) => _action += callback;
    public void Remove(Action callback) => _action -= callback;

    public void Invoke()
    {
        if (_action == null) return;

        foreach (var del in _action.GetInvocationList())
        {
            var callback = (Action)del;

            if (IsUnityObjectDestroyed(callback.Target))
            {
                _action -= callback;
                continue;
            }

            callback();
        }
    }

    public void Clear() => _action = null;

    public static SafeUnityAction operator +(SafeUnityAction e, Action cb)
    {
        e.Add(cb);
        return e;
    }

    public static SafeUnityAction operator -(SafeUnityAction e, Action cb)
    {
        e.Remove(cb);
        return e;
    }

    protected static bool IsUnityObjectDestroyed(object target)
    {
        return target is MonoBehaviour mb && mb == null;
    }
}
public class SafeUnityAction<T>
{
    private Action<T> _action;

    public static SafeUnityAction<T> operator +(SafeUnityAction<T> e, Action<T> callback)
    {
        e.Add(callback);
        return e;
    }

    public static SafeUnityAction<T> operator -(SafeUnityAction<T> e, Action<T> callback)
    {
        e.Remove(callback);
        return e;
    }

    public void Add(Action<T> callback)
    {
        _action += callback;
    }

    public void Remove(Action<T> callback)
    {
        _action -= callback;
    }

    public void Invoke(T arg)
    {
        if (_action == null) return;

        foreach (var del in _action.GetInvocationList())
        {
            var callback = (Action<T>)del;
            var target = callback.Target;

            if (target is MonoBehaviour mb && mb == null)
            {
                _action -= callback; // auto-clean destroyed Unity object
                continue;
            }

            callback(arg);
        }
    }

    public void Clear()
    {
        _action = null;
    }
}