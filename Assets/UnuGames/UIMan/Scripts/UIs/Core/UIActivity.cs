using UnityEngine;
using System.Collections;
using UnityEngine.UI;
using System;
using DG.Tweening;
using Object = UnityEngine.Object;
using System.Collections.Generic;

namespace UnuGames
{
	public enum FadeStatus
	{
		Idle = 0,
		FadeIn = 1,
		FadeOut = 2
	}
	
	public class UIActivity : MonoBehaviour
	{
		public Animator loadingIcon;
		public Image backgroundImage;
		public Image loadingCover;
		public Text progressValue;
		public Text tipText;
		public List<GameObject> RandomArtworkList = new List<GameObject>();

		private FadeStatus _fadeStatus;

		private float fadeDuration = 0.75f;
		
		public bool isLoading = false;
		public bool IsLoading
		{
			get { return isLoading; }
			private set
			{
				UnuLogger.Log($"<color=yellow>UI Activity Loading</color>: <color=red>{value}</color>");
				if (isLoading == value)
				{
					return;
				}
				isLoading = value;
				if (_fadeStatus != FadeStatus.Idle)
				{
					DOTween.Kill(CanvasGroup, false);
				}
				BlockInput(true);
				_fadeStatus = isLoading ? FadeStatus.FadeIn : FadeStatus.FadeOut;
				CanvasGroup.DOFade(isLoading ? 1f : 0f,isLoading ? fadeDuration : 1.25f).OnComplete(() =>
				{
					if (!isLoading)
					{
						BlockInput(false);
						Setting (false, false, false, false, "");
					}

					_fadeStatus = FadeStatus.Idle;
				});
			}
		}
		
		Action<object[]> loadingCallback;
		object[] loadingCallbackArgs;

		float progress;
		public float Progress {
			get {
				return progress;
			}
		}

		private CanvasGroup CanvasGroup;

		void BlockInput(bool block)
		{
			CanvasGroup.interactable = block;
			CanvasGroup.blocksRaycasts = block;
		}
		public void Setup (Transform root) {
			transform.SetParent (root, false);
			CanvasGroup = GetComponent<CanvasGroup>();
			CanvasGroup.alpha = 0;
			BlockInput(false);
		}

		IEnumerator WaitTask(Action action, bool autoHide = true)
		{
			yield return new WaitForSeconds(fadeDuration);
			action.Invoke();
			if (autoHide)
			{
				Hide();
				yield return new WaitForSeconds(fadeDuration);
				DoCallback();
			}
		}

		IEnumerator WaitTask(IEnumerator coroutine, bool autoHide = true)
		{
			yield return new WaitForSeconds(fadeDuration);
			yield return StartCoroutine(coroutine);
			if (autoHide)
			{
				Hide();
				yield return new WaitForSeconds(fadeDuration);
				DoCallback();
			}
		}

		IEnumerator WaitTask(AsyncOperation asyncTask, bool autoHide = true)
		{
			while (!asyncTask.isDone)
			{
				progress = asyncTask.progress;
				if (progressValue.enabled)
					ShowValue(Mathf.FloorToInt(progress).ToString() + "%");
				yield return null;
			}

			if (autoHide)
			{
				Hide();
				yield return new WaitForSeconds(fadeDuration);
				DoCallback();
			}
		}

		void DoCallback () {
			if (loadingCallback != null) {
				loadingCallback (loadingCallbackArgs);
				loadingCallback = null;
			}
		}

		void Setting (bool showIcon, bool showCover, bool showBackground, bool showProgress, string tip) {
			loadingIcon.gameObject.SetActive(showIcon);
			if (showIcon)
			{
				loadingIcon.Play("Show");
			}
			loadingCover.enabled = showCover;
			backgroundImage.enabled  = showBackground;
			progressValue.enabled = showProgress;
			tipText.text = tip;
			foreach (var artwork in RandomArtworkList)
			{
				artwork.SetActive(false);
			}
			RandomArtworkList.Random().SetActive(true);
		}

		public void Show (bool showIcon = true, bool showCover = true, bool showBackground = false, bool showProgress = false, string tip = "")
		{
			IsLoading = true;
			Setting(showIcon, showCover, showBackground, showProgress, tip);
		}
	
		public void Show (AsyncOperation task, bool showIcon = true, bool showCover = true, bool showBackground = false, bool showProgress = false, string tip = "", Action<object[]> callBacks = null, params object[] args)
		{
			loadingCallback = callBacks;
			loadingCallbackArgs = args;
			IsLoading = true;
			Setting(showIcon, showCover, showBackground, showProgress, tip);
			StartCoroutine (WaitTask (task));
		}

		public void Show (IEnumerator task, bool showIcon = true, bool showCover = true, bool showBackground = false, bool showProgress = false, string tip = "", Action<object[]> callBacks = null, params object[] args)
		{
			loadingCallback = callBacks;
			loadingCallbackArgs = args;
			IsLoading = true;
			Setting(showIcon, showCover, showBackground, showProgress, tip);
			StartCoroutine (WaitTask (task));
		}
		
		/// <summary>
		/// Useful: Auto Hide + Hide complete callback
		/// </summary>
		/// <param name="action"></param>
		/// <param name="showIcon"></param>
		/// <param name="showCover"></param>
		/// <param name="showBackground"></param>
		/// <param name="showProgress"></param>
		/// <param name="tip"></param>
		/// <param name="autoHide"></param>
		/// <param name="callBacks"></param>
		/// <param name="args"></param>
		public void Show (Action action, bool showIcon = true, bool showCover = true, bool showBackground = false, bool showProgress = false, string tip = "", bool autoHide=true, Action<object[]> callBacks = null, params object[] args)
		{
			loadingCallback = callBacks;
			loadingCallbackArgs = args;
			IsLoading = true;
			Setting(showIcon, showCover, showBackground, showProgress, tip);
			StartCoroutine (WaitTask (action , autoHide));
		}
		
		/// <summary>
		/// Useful: NOT Auto Hide
		/// </summary>
		/// <param name="action"></param>
		/// <param name="showIcon"></param>
		/// <param name="showCover"></param>
		/// <param name="showBackground"></param>
		/// <param name="showProgress"></param>
		/// <param name="tip"></param>
		public void Show (Action action, bool showIcon = true, bool showCover = true, bool showBackground = false, bool showProgress = false, string tip = "")
		{
			loadingCallback = null;
			loadingCallbackArgs = null;
			IsLoading = true;
			Setting(showIcon, showCover, showBackground, showProgress, tip);
			StartCoroutine (WaitTask (action,false));
		}
		

		public void Hide ()
		{
			IsLoading = false;
			if (loadingIcon.isActiveAndEnabled)
				loadingIcon.Play("Hide");
		}

		public void ShowTip (string tip)
		{
			tipText.text = tip;
		}

		public void ShowValue (string value)
		{
			progressValue.text = value;
		}

		public void ShowImage (Sprite sprite) {
			backgroundImage.enabled = true;
			backgroundImage.sprite = sprite;
		}

		public void ShowImage (string spritePath) {
			backgroundImage.enabled = true;
			ResourceFactory.LoadAsync<Sprite> (spritePath, OnLoadBackground);
			//UIManLoader.Load<Sprite>(spritePath, ((s, o) =>
			//{
			//	backgroundImage.sprite = o as Sprite;
			//}));
		}

		public void HideImage () {
			backgroundImage.enabled = false;
		}

		void OnLoadBackground (Sprite sprite, object[] args) {
			backgroundImage.sprite = sprite;
		}

		void OnLoadBackground(string key, Object result)
		{
			
		}
	}
}
