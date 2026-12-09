using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[RequireComponent(typeof(Toggle))]
	[DisallowMultipleComponent]
	public class ToggleBinder : BinderBase
	{

		protected Toggle toggle;
		[HideInInspector]
		public BindingField boolValue = new BindingField("bool");

		public override void Init(bool forceInit)
		{
			if (CheckInit(forceInit))
			{
				toggle = GetComponent<Toggle>();
				SubscribeOnChangedEvent(boolValue, OnUpdateBool);
			}
		}

		public void OnUpdateBool(object val)
		{
			if (val == null)
				return;

			bool valChange = (bool)val;
			toggle.isOn = valChange;
		}
	}
}