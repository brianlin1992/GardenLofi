using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
    [RequireComponent(typeof(Text))]
    [DisallowMultipleComponent]
    public class BoolTextBinder : BinderBase
    {

        protected Text text;
        public string trueText;
        public string falseText;
        [HideInInspector]
        public BindingField
            Value = new BindingField("bool");

        public override void Init(bool forceInit)
        {
            if (CheckInit(forceInit))
            {
                text = GetComponent<Text>();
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