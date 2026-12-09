using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[RequireComponent (typeof(SpriteRenderer))]
	[DisallowMultipleComponent]
	public class ImageBinder : BinderBase
	{

		protected Image image;
		[HideInInspector]
		public BindingField spriteValue = new BindingField ("Image");

		public override void Init (bool forceInit)
		{
			if (CheckInit (forceInit)) {
				image = GetComponent<Image> ();
				SubscribeOnChangedEvent (spriteValue, OnUpdateSprite);
			}
		}

		public void OnUpdateSprite (object newImage)
		{
			if (newImage == null)
				return;
			image.sprite = (Sprite)newImage;
		}
	}
}