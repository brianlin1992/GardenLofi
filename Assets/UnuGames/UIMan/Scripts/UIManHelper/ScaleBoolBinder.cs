using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using DG.Tweening;

namespace UnuGames.MVVM
{
	public class ScaleBoolBinder : BinderBase
	{
		public List<GameObject> TargetGOList = new List<GameObject> ();
		public float ScaleOnTrue = 1;
		public float ScaleOnFalse = 1;
		public bool bUseDoScale;
		public float doScaleDuration;
		[HideInInspector]
		public BindingField
			Value = new BindingField ("bool");

		public override void Init (bool forceInit)
		{
			if (CheckInit (forceInit)) {
				SubscribeOnChangedEvent (Value, OnUpdateValue);
			}
		}

		public void OnUpdateValue (object val)
		{
			if (val == null)
				return;

			bool valChange = (bool)val;

			if (TargetGOList != null && TargetGOList.Count > 0) {
				for (int i = 0; i < TargetGOList.Count; i++) {
					if (TargetGOList[i] == null)
						Debug.LogError(gameObject);
					else
					{
						float toSize = valChange ? ScaleOnTrue : ScaleOnFalse;
						if (TargetGOList[i].transform.localScale.x == toSize)
							continue;
						if (!bUseDoScale)
							TargetGOList[i].transform.localScale = Vector3.one * toSize;
						else
						{
							DOTween.Kill(TargetGOList[i].transform);
							TargetGOList[i].transform.DOScale(toSize, doScaleDuration);
						}
					}
				}
			}
		}
	}
}