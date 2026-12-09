using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[RequireComponent(typeof(CanvasGroup))]
	[DisallowMultipleComponent]
	public class CanvasAlphaBinder : BinderBase
	{

		protected CanvasGroup target;
		[HideInInspector]
		public BindingField textValue = new BindingField("Text");

		public override void Init(bool forceInit)
		{
			if (CheckInit(forceInit))
			{
				target = GetComponent<CanvasGroup>();

				SubscribeOnChangedEvent(textValue, OnUpdateText);
			}
		}

		public void OnUpdateText(object newText)
		{
			if (newText == null)
				return;
			target.alpha = int.Parse(newText.ToString()) / 100f; 
		
		}
	}
}