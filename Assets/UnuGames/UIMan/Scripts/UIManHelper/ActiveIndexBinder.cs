using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[DisallowMultipleComponent]
	public class ActiveIndexBinder : BinderBase
	{
		public int curIndex = -999;
		public int IndexOffset = 0;
		[HideInInspector]
		public BindingField indexValue = new BindingField("Text");

		public GameObject[] goList;

		public override void Init (bool forceInit)
		{
			if (CheckInit (forceInit)) {
				SubscribeOnChangedEvent(indexValue, OnUpdateText);
			}
		}

		public void OnUpdateText(object newText)
		{
			if (newText == null)
				return;
			int index = int.Parse(newText.ToString()) + IndexOffset;
			if (index != curIndex)
			{
				curIndex = index;
				foreach (var item in goList)
				{
					item.SetActive(false);
				}
				var go = goList[Mathf.Clamp(index, 0, goList.Length - 1)];
				go.SetActive(true);
			}
		}
	}
}