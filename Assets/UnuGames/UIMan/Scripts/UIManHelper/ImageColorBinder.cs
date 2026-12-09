using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[DisallowMultipleComponent]
	public class ImageColorBinder : BinderBase
	{

		protected Image image;
		protected Text uiText;
		[HideInInspector]
		public BindingField imageColor = new BindingField ("Color");

		public override void Init (bool forceInit)
		{
			if (CheckInit (forceInit)) {
				image = GetComponent<Image> ();
				uiText = GetComponent<Text>();
				SubscribeOnChangedEvent (imageColor, OnUpdateColor);
			}
		}
		public void OnUpdateColor (object newColor)
		{
			if (newColor == null)
				return;
			try {
				if(image != null)
					image.color = (Color)newColor;
				if (uiText != null)
					uiText.color = (Color)newColor;
			} catch {
				//UnuLogger.LogWarning ("Binding field is not a color!");
			}
		}
	}
}