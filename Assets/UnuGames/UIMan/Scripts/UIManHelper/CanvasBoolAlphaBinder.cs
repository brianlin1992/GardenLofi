using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[RequireComponent(typeof(CanvasGroup))]
	[DisallowMultipleComponent]
	public class CanvasBoolAlphaBinder : BinderBase
	{

		protected CanvasGroup target;
		public float AlphaOnTrue;
		public float AlphaOnFalse;
		public bool bReverse;
		public bool bBindingInteractable;
		public bool bReverseBindingInteractable;
		[HideInInspector]
		public BindingField Value = new BindingField("bool");

		public override void Init(bool forceInit)
		{
			if (CheckInit(forceInit))
			{
				target = GetComponent<CanvasGroup>();

				SubscribeOnChangedEvent(Value, OnUpdate);
			}
		}

		public void OnUpdate(object val)
		{
			if (val == null)
				return;

			bool valChange = (bool)val;
			if (bReverse) valChange = !valChange;
			target.alpha = valChange ? AlphaOnTrue : AlphaOnFalse;
			if(bBindingInteractable)
			{
				target.interactable = bReverseBindingInteractable ? (!(bool)val) : (bool)val;
				target.blocksRaycasts = target.interactable;
			}
		}
	}
}