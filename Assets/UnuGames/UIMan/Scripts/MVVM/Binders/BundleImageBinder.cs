using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[RequireComponent(typeof(Image))]
	[DisallowMultipleComponent]
	public class BundleImageBinder : BinderBase
	{

		protected Image image;
		[HideInInspector]
		public BindingField imageValue = new BindingField ("Image");
		[HideInInspector]
		public BindingField imageColor = new BindingField ("Color");
        public string assetBundle = "";

		public bool autoCorrectSize;
		public bool zeroAlphaOnImageNull;

		public override void Init (bool forceInit)
		{
			if (CheckInit (forceInit)) {
				image = GetComponent<Image> ();

				SubscribeOnChangedEvent (imageValue, OnUpdateImage);
				SubscribeOnChangedEvent (imageColor, OnUpdateColor);
			}
		}

		public void OnUpdateImage (object newImage)
		{
			if (string.IsNullOrEmpty(newImage.ToString())) {
				image.color = new Color (image.color.r, image.color.g, image.color.b, 0);
			} else {
				image.color = Color.white;
                //AssetBundleKeeper.Instance.Load<Texture2D>(assetBundle, newImage.ToString(), (tex) => {
                    
                //    Sprite mySprite = Sprite.Create(tex, new Rect(0.0f, 0.0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100.0f);
                //    image.sprite = mySprite;
                //    if (autoCorrectSize)
                //        image.SetNativeSize();
                //}, (error) => { });
				
			}
		}

		public void OnUpdateColor (object newColor)
		{
			if (newColor == null)
				return;
			try {
				image.color = (Color)newColor;
			} catch {
				UnuLogger.LogWarning ("Binding field is not a color!");
			}
		}
	}
}