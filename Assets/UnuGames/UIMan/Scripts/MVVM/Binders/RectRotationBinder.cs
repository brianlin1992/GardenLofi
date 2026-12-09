
using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[RequireComponent(typeof(RectTransform))]
	[DisallowMultipleComponent]
	public class RectRotationBinder : BinderBase
	{
		protected RectTransform rect;
		public float XMultiplier = 1;
		public float YMultiplier = 1;
		public float ZMultiplier = 1;

		[HideInInspector]
		public BindingField rotX = new BindingField ("Text");
		[HideInInspector]
		public BindingField rotY = new BindingField("Text");
		[HideInInspector]
		public BindingField rotZ = new BindingField("Text");

		public override void Init (bool forceInit)
		{
			if (CheckInit (forceInit)) {
				rect = GetComponent<RectTransform> ();
				SubscribeOnChangedEvent(rotX, OnUpdateRotX);
				SubscribeOnChangedEvent(rotY, OnUpdateRotY);
				SubscribeOnChangedEvent(rotZ, OnUpdateRotZ);
			}
		}

		public void OnUpdateRotX (object newText)
		{
			if (newText == null)
				return;
			var current = rect.localEulerAngles;
			rect.localEulerAngles = new Vector3((float)newText * XMultiplier, current.y, current.z);
		}
		public void OnUpdateRotY(object newText)
		{
			if (newText == null)
				return;
			var current = rect.localEulerAngles;
			rect.localEulerAngles = new Vector3(current.x, (float)newText * YMultiplier, current.z);
		}
		public void OnUpdateRotZ(object newText)
		{
			if (newText == null)
				return;
			var current = rect.localEulerAngles;
			rect.localEulerAngles = new Vector3(current.x, current.y, (float)newText * ZMultiplier);
		}
	}
}