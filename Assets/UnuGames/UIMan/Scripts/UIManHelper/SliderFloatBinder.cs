using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[RequireComponent(typeof(Slider))]
	[DisallowMultipleComponent]
	public class SliderFloatBinder : BinderBase
	{

		protected Slider slider;
		[HideInInspector]
		public BindingField sliderValue = new BindingField("Text");


		public override void Init(bool forceInit)
		{
			if (CheckInit(forceInit))
			{
				slider = GetComponent<Slider>();

				SubscribeOnChangedEvent(sliderValue, OnUpdateText);
			}
		}

		public void OnUpdateText(object newText)
		{
			if (newText == null)
				return;
			float val = ltFloat.Parse(newText);
			slider.value = val;

		}
		
	}
}