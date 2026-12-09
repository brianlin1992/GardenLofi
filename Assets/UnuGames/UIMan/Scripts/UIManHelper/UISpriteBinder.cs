using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[RequireComponent (typeof(Image))]
	[DisallowMultipleComponent]
	public class UISpriteBinder : BinderBase
	{

		protected Image spriteRenderer;
		[HideInInspector]
		public BindingField spriteValue = new BindingField ("Sprite");

		public override void Init (bool forceInit)
		{
			if (CheckInit (forceInit)) {
				spriteRenderer = GetComponent<Image> ();
				SubscribeOnChangedEvent (spriteValue, OnUpdateSprite);
			}
		}

		public void OnUpdateSprite (object newSprite)
		{
			if (newSprite == null)
				return;
			spriteRenderer.sprite = (Sprite)newSprite;
		}
	}
}