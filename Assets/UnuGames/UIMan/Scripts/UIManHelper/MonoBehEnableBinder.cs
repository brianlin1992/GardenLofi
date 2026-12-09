using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace UnuGames.MVVM
{
	public class MonoBehEnableBinder : BinderBase
	{
		public MonoBehaviour target;
		public bool bReversedValue;
		[HideInInspector]
		public BindingField
			Value = new BindingField ("bool");

		public override void Init (bool forceInit)
		{
			if (CheckInit (forceInit) && target != null) {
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
			if (target != null)
			{
				target.enabled = valChange;
			}
		}
	}
}