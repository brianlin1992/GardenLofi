using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
	[RequireComponent (typeof(Text))]
	[DisallowMultipleComponent]
	public class TwoTextBinder : BinderBase
	{

		protected Text text;
		[HideInInspector]
		public BindingField textValue = new BindingField ("Text");
		[HideInInspector]
		public BindingField textValue2 = new BindingField("Text2");
		[HideInInspector]
		public BindingField textColor = new BindingField ("Color", true);
		public string Format;
		string text1;
		string text2;
		public mEvent OnUpdate;

		public override void Init (bool forceInit)
		{
			if (CheckInit (forceInit)) {
				text = GetComponent<Text> ();

				SubscribeOnChangedEvent(textValue, OnUpdateText);
				SubscribeOnChangedEvent(textValue2, OnUpdateText2);
				SubscribeOnChangedEvent (textColor, OnUpdateColor);
			}
		}

		public void OnUpdateText (object newText)
		{
			if (newText == null)
				return;
			text1 = newText.ToString();
			
			if (string.IsNullOrEmpty (Format)) {
				text.text = newText.ToString ();
			} else {
				text.text = string.Format(Format, text1, text2);
			}
			OnUpdate.Invoke();
		}
		public void OnUpdateText2(object newText)
		{
			if (newText == null)
				return;
			text2 = newText.ToString();
			
			if (string.IsNullOrEmpty(Format))
			{
				text.text = newText.ToString();
			}
			else
			{
				text.text = string.Format(Format, text1, text2);
			}
			OnUpdate.Invoke();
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