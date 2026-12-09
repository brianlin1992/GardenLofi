using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[RequireComponent(typeof(Slider))]
	[DisallowMultipleComponent]
	public class Slider2IntBinder : BinderBase
	{

		protected Slider slider;
		[HideInInspector]
		public BindingField divident = new BindingField("Text");
		[HideInInspector]
		public BindingField divisor = new BindingField("Text2");
		int text1 = 0;
		int text2 = 1;

		public override void Init(bool forceInit)
		{
			if (CheckInit(forceInit))
			{
				slider = GetComponent<Slider>();

				SubscribeOnChangedEvent(divident, OnUpdateText);
				SubscribeOnChangedEvent(divisor, OnUpdateText2);
			}
		}

		public void OnUpdateText(object newText)
		{
			if (newText == null)
				return;
			text1 = int.Parse(newText.ToString());
			slider.value = text1 * 1f / text2;

		}
		public void OnUpdateText2(object newText)
		{
			if (newText == null)
				return;
			text2 = int.Parse(newText.ToString());
			slider.value = text1 * 1f / text2;

		}
	}
}