using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnuGames;

[RequireComponent(typeof(Button))]
public class ButtonDelayEnable : MonoBehaviour
{
    Button _target;
    Button Target
    {
        get {
           
            if (_target == null)
            {
                if (this != null) if (this.gameObject != null)
                        _target = GetComponent<Button>();
            }
            return _target;
        }
    }
    public bool bAutoAdd = true;
    public float DefaultDelay = 0.5f;
    [SerializeField]
    bool HasAdded;

    private void OnEnable()
    {
        Refresh();
    }

    public void Refresh()
    {
        if (bAutoAdd && !HasAdded)
        {
            StartCoroutine(AddTrigger(0.5f));
        }
    }

    IEnumerator AddTrigger(float delay)
    {
        yield return new WaitForSeconds(delay);
        if(Target.interactable && !HasAdded)
        {
            Target.onClick.AddListener(() => DelayEnable());
            HasAdded = true;
        }
    }
    public void DelayEnable()
    {
        DelayEnableBy(DefaultDelay);
    }
    public void DelayEnableBy(float time)
    {
        if (!gameObject.activeSelf) return;
        Target.interactable = false;
        UIMan.Instance.StartCoroutine(_delayEnable(time));
    }

    IEnumerator _delayEnable(float time)
    {
        yield return new WaitForSecondsRealtime(time);
        if(this == null || gameObject == null || Target == null) yield break;
        Target.interactable = true;
    }
}
