using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace UnuGames.MVVM
{
	[RequireComponent(typeof(CanvasGroup))]
	public class CanvasEnableBinder : BinderBase
	{
		protected CanvasGroup canvas = new CanvasGroup();
		public bool bReversedValue;
		public float alphaOnTrue;
		public float alphaOnFalse;
		public bool bSkipOverrideInteractable;
		[HideInInspector]
		public BindingField
			Value = new BindingField ("bool");

		public override void Init (bool forceInit)
		{
			if (CheckInit (forceInit)) {
				canvas = GetComponent<CanvasGroup>();
				SubscribeOnChangedEvent (Value, OnUpdateValue);
			}
		}

		public void OnUpdateValue (object val)
		{
			if (val == null)
				return;

			bool valChange = (bool)val;
			if (bReversedValue)
				valChange = !valChange;
			if (canvas != null)
			{
				if(!bSkipOverrideInteractable) canvas.interactable = valChange;
				canvas.alpha = valChange ? alphaOnTrue : alphaOnFalse;
			}
		}
	}
}