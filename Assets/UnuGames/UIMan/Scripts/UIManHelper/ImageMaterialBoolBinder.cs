using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using UnuGames.MVVM;

namespace UnuGames.MVVM
{
	[RequireComponent(typeof(Image))]
	public class ImageMaterialBoolBinder : BinderBase
	{

		public Image target;
		public Material matOnTrue;
		public Material matOnFalse;
		[HideInInspector]
		public BindingField
			Value = new BindingField("bool");

		public override void Init(bool forceInit)
		{
			if (CheckInit(forceInit))
			{
				if(target == null) target = GetComponent<Image>();
				SubscribeOnChangedEvent(Value, OnUpdateValue);
			}
		}

		public void OnUpdateValue(object val)
		{
			if (val == null)
				return;

			bool valChange = (bool)val;

			if (target != null)
			{
				target.material = valChange ? matOnTrue : matOnFalse;
			}
		}
	}
}