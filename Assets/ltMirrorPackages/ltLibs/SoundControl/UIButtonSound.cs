using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

#if UNITY_EDITOR
#endif

public class UIButtonSound : MonoBehaviour
{
    public enum UIType
    {
        MENU_BTN,
        BACK_BTN,
        SFX_UNIQUE
    }

    [Header("Type")]
    public UIType Typ;

    [Header("SFX Codenames")]
    public string HoverSFX = "btnHover";
    public string ClickSFX = "btnClick";
    public string BackSFX = "BackSFX";
    public string UniqueSFX = "btnClickSFX";

    [Header("References")]
    public Button Btn;
    public EventTrigger EvtTrigger;

    [Header("Optional Button Animator")]
    public bool bAddBtnAnimator;

    public RuntimeAnimatorController AssignedAnimator;

    public Animator TargetAnimator;
    public string NormalStateTrigger = "normal";
    public string HoverStateTrigger = "hover";
    public string PressedTrigger = "pressed";

    // One UnityEvent per trigger type (this is the "event parameter" bucket)
    private readonly Dictionary<EventTriggerType, UnityEvent> _evtMap = new Dictionary<EventTriggerType, UnityEvent>();

    // One dispatcher listener per trigger type (the ONLY listener added into EventTrigger per type)
    private readonly Dictionary<EventTriggerType, UnityAction<BaseEventData>> _dispatchers =
        new Dictionary<EventTriggerType, UnityAction<BaseEventData>>();

    private void Awake()
    {
        if (Btn == null) Btn = GetComponent<Button>();

        EvtTrigger = GetComponent<EventTrigger>();
        if (EvtTrigger == null)
            EvtTrigger = gameObject.AddComponent<EventTrigger>();

        if (EvtTrigger.triggers == null)
            EvtTrigger.triggers = new List<EventTrigger.Entry>();
    }

    private void Start()
    {
        // ---- SFX wiring ----
        switch (Typ)
        {
            case UIType.MENU_BTN:
                AddAction(EventTriggerType.PointerEnter, () => AudioControl.Instance.PlayAudioCodename(HoverSFX));
                AddAction(EventTriggerType.PointerClick, () => AudioControl.Instance.PlayAudioCodename(ClickSFX));
                break;

            case UIType.BACK_BTN:
                AddAction(EventTriggerType.PointerEnter, () => AudioControl.Instance.PlayAudioCodename(HoverSFX));
                AddAction(EventTriggerType.PointerClick, () => AudioControl.Instance.PlayAudioCodename(BackSFX));
                break;

            case UIType.SFX_UNIQUE:
                AddAction(EventTriggerType.PointerEnter, () => AudioControl.Instance.PlayAudioCodename(HoverSFX));
                AddAction(EventTriggerType.PointerClick, () => AudioControl.Instance.PlayAudioCodename(UniqueSFX));
                break;
        }

        // ---- Animator wiring ----
        if (bAddBtnAnimator && AssignedAnimator != null)
        {
            TargetAnimator = GetComponent<Animator>();
            if (TargetAnimator == null)
                TargetAnimator = gameObject.AddComponent<Animator>();

            TargetAnimator.runtimeAnimatorController = AssignedAnimator;

            AddAction(EventTriggerType.PointerExit, () => TargetAnimator.SetTrigger(NormalStateTrigger));
            AddAction(EventTriggerType.PointerEnter, () => TargetAnimator.SetTrigger(HoverStateTrigger));
            AddAction(EventTriggerType.PointerDown, () => TargetAnimator.SetTrigger(PressedTrigger));
        }
    }

    /// <summary>
    /// Adds an action into our per-type UnityEvent bucket.
    /// Only ONE dispatcher per EventTriggerType is ever added into the actual EventTrigger.
    /// </summary>
    public void AddAction(EventTriggerType typ, UnityAction act)
    {
        if (act == null) return;

        EnsureEventTriggerDispatcher(typ);

        var uevt = GetOrCreateUnityEvent(typ);
        uevt.AddListener(act);
    }

    /// <summary>
    /// Removes a previously added action from the per-type UnityEvent bucket.
    /// </summary>
    public void RemoveAction(EventTriggerType typ, UnityAction act)
    {
        if (act == null) return;

        if (_evtMap.TryGetValue(typ, out var uevt) && uevt != null)
        {
            uevt.RemoveListener(act);
        }
    }

    /// <summary>
    /// Clears all actions for a given type (dispatcher remains installed).
    /// </summary>
    public void ClearActions(EventTriggerType typ)
    {
        if (_evtMap.TryGetValue(typ, out var uevt) && uevt != null)
        {
            uevt.RemoveAllListeners();
        }
    }

    /// <summary>
    /// Clears all actions for all types (dispatchers remain installed).
    /// </summary>
    public void ClearAllActions()
    {
        foreach (var kv in _evtMap)
        {
            kv.Value?.RemoveAllListeners();
        }
    }

    // =========================
    // Internals
    // =========================

    private UnityEvent GetOrCreateUnityEvent(EventTriggerType typ)
    {
        if (!_evtMap.TryGetValue(typ, out var uevt) || uevt == null)
        {
            uevt = new UnityEvent();
            _evtMap[typ] = uevt;
        }
        return uevt;
    }

    private void EnsureEventTriggerDispatcher(EventTriggerType typ)
    {
        if (EvtTrigger == null) return;

        if (EvtTrigger.triggers == null)
            EvtTrigger.triggers = new List<EventTrigger.Entry>();

        // If dispatcher already installed, done
        if (_dispatchers.ContainsKey(typ))
            return;

        // Find or create entry
        EventTrigger.Entry entry = FindOrCreateEntry(typ);

        // Create ONE dispatcher listener for this type
        UnityAction<BaseEventData> dispatcher = (eventData) =>
        {
            if (Btn != null && !Btn.interactable) return;

            if (_evtMap.TryGetValue(typ, out var uevt) && uevt != null)
                uevt.Invoke();
        };

        _dispatchers[typ] = dispatcher;
        entry.callback.AddListener(dispatcher);
    }

    private EventTrigger.Entry FindOrCreateEntry(EventTriggerType typ)
    {
        // Find
        for (int i = 0; i < EvtTrigger.triggers.Count; i++)
        {
            var e = EvtTrigger.triggers[i];
            if (e != null && e.eventID == typ)
            {
                if (e.callback == null)
                    e.callback = new EventTrigger.TriggerEvent();
                return e;
            }
        }

        // Create
        var entry = new EventTrigger.Entry
        {
            eventID = typ,
            callback = new EventTrigger.TriggerEvent()
        };
        EvtTrigger.triggers.Add(entry);
        return entry;
    }

    private void OnDestroy()
    {
        // Cleanly remove our dispatchers (important for pooling / reinit / domain reload quirks)
        if (EvtTrigger?.triggers != null)
        {
            foreach (var kv in _dispatchers)
            {
                var typ = kv.Key;
                var disp = kv.Value;

                for (int i = 0; i < EvtTrigger.triggers.Count; i++)
                {
                    var e = EvtTrigger.triggers[i];
                    if (e != null && e.eventID == typ && e.callback != null)
                        e.callback.RemoveListener(disp);
                }
            }
        }

        _dispatchers.Clear();
        _evtMap.Clear();
    }
}
