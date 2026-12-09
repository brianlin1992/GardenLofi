using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[DisallowMultipleComponent]
	public class VisibleCountBinder : BinderBase
	{

		public GameObject[] visibleArray;
		[HideInInspector]
		public BindingField sliderValue = new BindingField("Text");


		public override void Init(bool forceInit)
		{
			if (CheckInit(forceInit))
			{
				if(visibleArray!= null)
				if (visibleArray.Length > 0)
				{
					foreach (var item in visibleArray)
					{
						item.SetActive(false);
					}
				}
				SubscribeOnChangedEvent(sliderValue, OnUpdateText);
			}
		}

		public void OnUpdateText(object newText)
		{
			if (newText == null)
				return;
			int val = int.Parse(newText.ToString());
			if (visibleArray != null)
				if (visibleArray.Length > 0)
			{
				foreach (var item in visibleArray)
				{
					item.SetActive(false);
				}
				for (int i = 0; i < val; i++)
				{
					if (visibleArray.Length > i && visibleArray[i] != null)
					{
						visibleArray[i].SetActive(true);
					}
				}
			}

		}

	}
}