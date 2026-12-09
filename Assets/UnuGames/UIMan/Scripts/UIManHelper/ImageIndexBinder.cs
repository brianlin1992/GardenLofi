using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[RequireComponent (typeof(Image))]
	[DisallowMultipleComponent]
	public class ImageIndexBinder : BinderBase
	{

		protected Image image;
		public int IndexOffset = 0;
		public bool autoCorrectSize;
		public bool zeroAlphaOnImageNull = true;
		[HideInInspector]
		public BindingField indexValue = new BindingField("Text");

		public Sprite[] spriteList;

		public override void Init (bool forceInit)
		{
			if (CheckInit (forceInit)) {
				image = GetComponent<Image> ();
				SubscribeOnChangedEvent(indexValue, OnUpdateText);
			}
		}

		public void OnUpdateText(object newText)
		{
			if (newText == null)
				return;
			int index = int.Parse(newText.ToString());
			image.sprite = spriteList[Mathf.Clamp(index + IndexOffset, 0, spriteList.Length - 1)];
			if (autoCorrectSize)
				image.SetNativeSize();
			if(zeroAlphaOnImageNull)
			{
				var color = image.color;
				color.a = image.sprite == null ? 0 : 1f;
				image.color = color;
			}
		}
	}
}