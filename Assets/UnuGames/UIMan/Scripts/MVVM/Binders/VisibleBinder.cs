using System.Collections.Generic;
using UnityEngine;

namespace UnuGames.MVVM
{
    public class VisibleBinder : BinderBase
    {
#if UNITY_EDITOR
        public bool Val;
#endif
        public List<GameObject> enableOnTrue = new List<GameObject>();
        public List<GameObject> disableOnTrue = new List<GameObject>();
        [HideInInspector]
        public BindingField
            Value = new BindingField("bool");

        public override void Init(bool forceInit)
        {
            if (CheckInit(forceInit))
            {
                SubscribeOnChangedEvent(Value, OnUpdateValue);
            }
        }

        public void OnUpdateValue(object val)
        {
            if (val == null)
                return;

            bool valChange = (bool)val;
#if UNITY_EDITOR
            Val = valChange;
#endif
            if (enableOnTrue != null && enableOnTrue.Count > 0)
            {
                for (int i = 0; i < enableOnTrue.Count; i++)
                {
                    if (enableOnTrue[i] == null)
                        Debug.LogError($"{gameObject} ({GetComponentInParent<UIManBase>()?.gameObject})");
                    else
                        enableOnTrue[i].SetActive(valChange);
                }
            }

            if (disableOnTrue != null && disableOnTrue.Count > 0)
            {
                for (int i = 0; i < disableOnTrue.Count; i++)
                {
                    if (disableOnTrue[i] == null)
                        Debug.LogError($"{transform.GetComponentInParent<UIManBase>().gameObject.name}>{gameObject.name}");
                    else
                        disableOnTrue[i].SetActive(!valChange);
                }
            }
        }
    }
}