using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[RequireComponent(typeof(Image))]
	[DisallowMultipleComponent]
	public class InternalImageBinder : BinderBase
	{
		protected Image image;
		[HideInInspector]
		public BindingField imageValue = new BindingField ("Image");
		[HideInInspector]
		public BindingField imageColor = new BindingField ("Color");
		[HideInInspector]
		public BindingField imageFill = new BindingField("Text");

		public string resourcePath = "Images/";

		public bool autoCorrectSize;
		public bool zeroAlphaOnImageNull;

		public mEvent OnImageChanged;

		public string imgName;

		public override void Init (bool forceInit)
		{
			if (CheckInit (forceInit)) {
				image = GetComponent<Image> ();

				SubscribeOnChangedEvent (imageValue, OnUpdateImage);
				SubscribeOnChangedEvent (imageColor, OnUpdateColor);
				SubscribeOnChangedEvent(imageFill, OnUpdateFill);
			}
		}

		public void OnUpdateImage (object newImage)
		{
			if (string.IsNullOrEmpty(newImage.ToString())) {
				image.color = new Color (image.color.r, image.color.g, image.color.b, 0);
			} else {
				image.color = Color.white;
				image.sprite = ResourceFactory.Load<Sprite> (resourcePath + newImage.ToString ());
				imgName = newImage.ToString();
				if (image.sprite == null)
				{
					Debug.LogWarning("Cannot find resouce image: "+ resourcePath + newImage.ToString());
				}
				if (autoCorrectSize)
					image.SetNativeSize ();
				OnImageChanged.Invoke();
			}
		}

		public void OnUpdateColor (object newColor)
		{
			if (newColor == null)
				return;
			try {
				image.color = (Color)newColor;
			} catch {
				//UnuLogger.LogWarning ("Binding field is not a color!");
			}
		}
		public void OnUpdateFill(object newFill)
		{
			float valueChange = (float)newFill;
			image.fillAmount = valueChange;
		}
	}
}