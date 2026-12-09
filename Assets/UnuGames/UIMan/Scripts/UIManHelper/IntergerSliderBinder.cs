using UnityEngine;
using UnityEngine.UI;

//DunaFoo
namespace UnuGames.MVVM
{
    [RequireComponent(typeof(Slider))]
    [DisallowMultipleComponent]
    public class IntergerSliderBinder : BinderBase
    {
        protected Slider slider;
        [HideInInspector]
        public BindingField minValue = new BindingField("Min");
        [HideInInspector]
        public BindingField maxValue = new BindingField("Max");
        [HideInInspector]
        public BindingField sliderValue = new BindingField("Value");
        
        private int _min = 0;
        private int _max = 1;
        private int _value = 0;
        
        public override void Init(bool forceInit)
        {
            if (CheckInit(forceInit))
            {
                slider = GetComponent<Slider>();

                SubscribeOnChangedEvent(minValue, OnUpdateMin);
                SubscribeOnChangedEvent(maxValue, OnUpdateMax);
                SubscribeOnChangedEvent(sliderValue, OnUpdateValue);
            }
        }

        public void OnUpdateMin(object newText)
        {
            if (newText == null)
                return;
            bool parseMin = int.TryParse(newText.ToString(), out _min);
            if (parseMin)
                slider.minValue = _min;
            else 
                slider.minValue = 0;
        }
        
        public void OnUpdateMax(object newText)
        {
            if (newText == null)
                return;
            bool parseMax = int.TryParse(newText.ToString(), out _max);
            if (parseMax)
                slider.maxValue = _max;
            else 
                slider.maxValue = slider.minValue + 1;
        }
        
        public void OnUpdateValue(object newText)
        {
            if (newText == null)
                return;
            bool parseValue = int.TryParse(newText.ToString(), out _value);
            if (parseValue)
                slider.value = _value;
            else 
                slider.value = slider.minValue;
        }
    }
}
