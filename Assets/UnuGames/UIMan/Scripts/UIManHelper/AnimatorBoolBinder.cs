using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace UnuGames.MVVM
{
	public class AnimatorBoolBinder : BinderBase
	{
#if UNITY_EDITOR
		public bool Val;
#endif
		public Animator Target;
		public string BoolName;
		public bool CurrentVal;
		public bool bReverseValue;
		[HideInInspector]
		public BindingField
			Value = new BindingField("bool");

		public override void Init(bool forceInit)
		{
			if (CheckInit(forceInit))
			{
				SubscribeOnChangedEvent(Value, OnUpdateValue);
			}
		}

		public void OnUpdateValue(object val)
		{
			if (val == null)
				return;

			bool valChange = (bool)val;
			if (bReverseValue) valChange = !valChange;
#if UNITY_EDITOR
			Val = valChange;
#endif
			Target.SetBool(BoolName, valChange);
			CurrentVal = valChange;
		}
		private void Update()
		{
			if(Target.GetBool(BoolName) != CurrentVal)
			{
				Target.SetBool(BoolName, CurrentVal);
			}
		}
	}
}