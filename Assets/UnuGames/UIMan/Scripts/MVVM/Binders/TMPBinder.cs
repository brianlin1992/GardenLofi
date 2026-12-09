using TMPro;
using UnityEngine;

namespace UnuGames.MVVM
{
	[RequireComponent (typeof(TextMeshProUGUI))]
	[DisallowMultipleComponent]
	public class TMPBinder : BinderBase
	{

		protected TextMeshProUGUI text;
		[HideInInspector]
		public BindingField textValue = new BindingField ("Text");
		[HideInInspector]
		public BindingField textColor = new BindingField ("Color", true);
		public string Format;

		public override void Init (bool forceInit)
		{
			if (CheckInit (forceInit)) {
				text = GetComponent<TextMeshProUGUI> ();

				SubscribeOnChangedEvent (textValue, OnUpdateText);
				SubscribeOnChangedEvent (textColor, OnUpdateColor);
			}
		}

		public void OnUpdateText (object newText)
		{
			if (newText == null)
				return;

			if (string.IsNullOrEmpty (Format)) {
				text.text = newText.ToString ();
			} else {
				text.text = string.Format (Format, newText.ToString ());
			}
		}

		public void OnUpdateColor (object newColor)
		{
			if (newColor == null)
				return;
			try {
				text.color = (Color)newColor;
			} catch {
				UnuLogger.LogWarning ("Binding field is not a color!");
			}
		}
	}
}