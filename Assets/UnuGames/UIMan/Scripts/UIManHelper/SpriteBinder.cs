using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[RequireComponent (typeof(SpriteRenderer))]
	[DisallowMultipleComponent]
	public class SpriteBinder : BinderBase
	{

		protected SpriteRenderer spriteRenderer;
		[HideInInspector]
		public BindingField spriteValue = new BindingField ("Sprite");

		public override void Init (bool forceInit)
		{
			if (CheckInit (forceInit)) {
				spriteRenderer = GetComponent<SpriteRenderer> ();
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