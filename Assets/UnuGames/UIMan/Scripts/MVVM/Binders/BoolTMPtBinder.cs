using TMPro;
using UnityEngine;

namespace UnuGames.MVVM
{
    [RequireComponent(typeof(TextMeshProUGUI))]
    [DisallowMultipleComponent]
    public class BoolTMPBinder : BinderBase
    {

        protected TextMeshProUGUI text;
        public string trueText;
        public string falseText;
        [HideInInspector]
        public BindingField
            Value = new BindingField("bool");

        public override void Init(bool forceInit)
        {
            if (CheckInit(forceInit))
            {
                text = GetComponent<TextMeshProUGUI>();
                SubscribeOnChangedEvent(Value, OnUpdateValue);
            }
        }

        public void OnUpdateValue(object val)
        {
            if (val == null)
                return;

            bool valChange = (bool)val;
            text.text = valChange ? trueText : falseText;

        }
    }
}