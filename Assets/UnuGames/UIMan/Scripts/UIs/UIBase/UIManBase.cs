/// <summary>
/// UnuGames - UIMan - Fast and flexible solution for development and UI management with MVVM pattern
/// @Author: Dang Minh Du
/// @Email: cp.dev.minhdu@gmail.com
/// </summary>
using System;
using UnityEngine;
using System.Collections;
using Sirenix.OdinInspector;
using UnuGames.MVVM;
using UnuGames;

namespace UnuGames
{
	[RequireComponent(typeof(CanvasGroup))]
	[Serializable]
	public class UIManBase : ViewModelBehaviour
	{
		[HideInInspector]
		public UIMotion motionShow;
		[HideInInspector]
		public UIMotion motionHide;
		[HideInInspector]
		public UIMotion motionIdle;
		[HideInInspector]
		public Animator animRoot;
		[HideInInspector]
		public Vector3 showPosition = Vector3.zero;
		[HideInInspector]
		public float animTime = 0.25f;

		[HideInInspector]
		public float animShowTime = 0.25f;

		[HideInInspector]
		public float animHideTime = 0.25f;
		public float AnimTime { get { return animTime; } }

		[Space(10)]
#if ODIN_INSPECTOR || ODIN_INSPECTOR_3
		[FoldoutGroup("On Show Delegate", Expanded = false)]
#endif
		public mEvent OnShowDel;
#if ODIN_INSPECTOR || ODIN_INSPECTOR_3
		[FoldoutGroup("On Show Complete Delegate", Expanded = false)]
#endif
		public mEvent OnShowCompleteDel;
#if ODIN_INSPECTOR || ODIN_INSPECTOR_3
		[FoldoutGroup("On Hide Delegate", Expanded = false)]
#endif
		public mEvent OnHideDel;
#if ODIN_INSPECTOR || ODIN_INSPECTOR_3
		[FoldoutGroup("On Hide Complete Delegate", Expanded = false)]
#endif
		public mEvent OnHideCompleteDel;

		Type _uiType;
		public Type UIType
		{
			get
			{
				if (_uiType == null)
					_uiType = this.GetType();
				return _uiType;
			}
		}

		public UIState State { get; private set; }

		private CanvasGroup mCanvasGroup;

		public CanvasGroup GroupCanvas
		{
			get
			{
				if (mCanvasGroup == null)
					mCanvasGroup = GetComponent<CanvasGroup>();
				if (mCanvasGroup == null)
					mCanvasGroup = gameObject.AddComponent<CanvasGroup>();
				return mCanvasGroup;
			}
		}

		private RectTransform mRectTrans;

		public RectTransform RectTrans
		{
			get
			{
				if (mRectTrans == null)
					mRectTrans = GetComponent<RectTransform>();
				return mRectTrans;
			}
		}

		private Transform mTrans;

		public Transform Trans
		{
			get
			{
				if (mTrans == null)
					mTrans = GetComponent<Transform>();
				return mTrans;
			}
		}

		private bool _isReady = false;

		public bool IsActive
		{
			get { return _isReady; }
			set { _isReady = value; }
		}

		bool _isCheat = false;
		[UIManProperty]
		public bool IsCheat
		{
			get { return _isCheat; }
			set { _isCheat = value; OnPropertyChanged(); }
		}

		/// <summary>
		/// Gets the type of the user interface.
		/// </summary>
		/// <returns>The user interface type.</returns>
		public virtual UIBaseType GetUIBaseType()
		{
			return default(UIBaseType);
		}

		protected Transform Root;
		public static float SCROLL_SENSITIVITY = 40f;
		/// <summary>
		/// Raises the show event.
		/// </summary>
		/// <param name="args">Arguments.</param>
		public virtual void OnShow(params object[] args)
		{
			if (GroupCanvas.alpha != 0 && (motionShow != UIMotion.CUSTOM_MECANIM_ANIMATION && motionShow != UIMotion.CUSTOM_SCRIPT_ANIMATION))
				GroupCanvas.alpha = 0;
			State = UIState.BUSY;
			IsActive = false;
			OnShowDel.Invoke();

			var scrollrects = GetComponentsInChildren<UnityEngine.UI.ScrollRect>(true);
			foreach (var sr in scrollrects)
			{
				sr.scrollSensitivity = SCROLL_SENSITIVITY;
			}

			foreach (var item in GetComponentsInChildren<UIManChildComponent>())
			{
				item.OnShow();
			}
			foreach (var item in GetComponentsInChildren<ButtonDelayEnable>())
			{
				item.Refresh();
			}
            foreach (var item in GetComponentsInChildren<CaptureScreenToTexture>())
            {
                item.Refresh();
            }
			if (Root == null)
				Root = TransformUtility.FindTransform(Trans, "Root");
			//if (Root != null)
			//	Root.gameObject.SetActive(true);
#if CHEAT
			IsCheat = true;
#else
            IsCheat = false;
#endif
		}

		/// <summary>
		/// Raises the hide event.
		/// </summary>
		public virtual void OnHide()
		{
			if (GroupCanvas.alpha != 1 && motionHide != UIMotion.CUSTOM_MECANIM_ANIMATION && motionHide != UIMotion.CUSTOM_SCRIPT_ANIMATION)
				GroupCanvas.alpha = 1;
			State = UIState.BUSY;
			IsActive = false;
			On_VisibleUpdate -= VisibleUpdate;
			OnHideDel.Invoke();
		}

		/// <summary>
		/// Raises the show complete event.
		/// </summary>
		public virtual void OnShowComplete()
		{
			State = UIState.SHOW;
			IsActive = true;
			OnShowCompleteDel.Invoke();
			On_VisibleUpdate += VisibleUpdate;
			RefreshNotify();
        }


		/// <summary>
		/// Raises the hide complete event.
		/// </summary>
		public virtual void OnHideComplete()
		{
			State = UIState.HIDE;
			OnHideCompleteDel.Invoke();
			foreach (var item in GetComponentsInChildren<UIManChildComponent>())
			{
				item.OnHideComplete();
			}

			//if (Root != null && SaveSetting.Current.OptimizedMode == 1)
			//	Root.gameObject.SetActive(false);

		}

		/// <summary>
		/// Updates the alpha.
		/// </summary>
		/// <param name="alpha">Alpha.</param>
		public void UpdateAlpha(float alpha)
		{
			GroupCanvas.alpha = alpha;
		}

		/// <summary>
		/// Internal function for hide current ui
		/// </summary>
		public void HideMe()
		{
			if (GetUIBaseType() == UIBaseType.SCREEN)
			{
				UIMan.Instance.HideScreen(UIType);
			}
			else
			{
				UIMan.Instance.HideDialog(UIType);
			}
		}
		public void BackScreen()
		{
			UIMan.Instance.BackScreen();
		}

		/// <summary>
		/// Raisesd the activate event before <see cref="OnShow(object[])"/>.
		/// </summary>
		public virtual void Activate()
		{
			if (!this.gameObject.activeSelf)
				this.gameObject.SetActive(true);
		}

		/// <summary>
		/// Raises the deactivate event after <see cref="OnHideComplete"/>.
		/// </summary>
		public virtual void Deactivate()
		{
			if (this.gameObject.activeSelf)
				this.gameObject.SetActive(false);
		}

		public void SetInvisible()
		{
			UpdateAlpha(0f);
			LockInput();
		}

		public void SetVisible()
		{
			UpdateAlpha(1f);
			UnlockInput();
		}


		/// <summary>
		/// Animations the show.
		/// </summary>
		public virtual IEnumerator AnimationShow()
		{
			yield return null;
		}

		/// <summary>
		/// Animations the hide.
		/// </summary>
		public virtual IEnumerator AnimationHide()
		{
			yield return null;
		}

		/// <summary>
		/// Animations the idle.
		/// </summary>
		public virtual IEnumerator AnimationIdle()
		{
			yield return null;
		}

		/// <summary>
		/// Locks the input.
		/// </summary>
		public void LockInput()
		{
			GroupCanvas.interactable = false;
			GroupCanvas.blocksRaycasts = false;
		}

		/// <summary>
		/// Unlocks the input.
		/// </summary>
		public void UnlockInput()
		{
			GroupCanvas.interactable = true;
			GroupCanvas.blocksRaycasts = true;
		}

		public void Visible(bool visible)
		{
			if (visible)
			{
				GroupCanvas.alpha = 1;
				UnlockInput();
			}
			else
			{
				GroupCanvas.alpha = 0;
				LockInput();
			}
		}

		/// <summary>
		/// Forces the state.
		/// </summary>
		/// <param name="state">State.</param>
		public void ForceState(UIState state)
		{
			State = state;
		}

		#region delegate
		protected delegate void OnVisisble();
		#endregion

		#region event
		protected event OnVisisble On_VisibleUpdate;
		#endregion
		public void Update()
		{
			On_VisibleUpdate?.Invoke();
		}
		protected virtual void VisibleUpdate()
		{

		}

		public virtual bool CheckCanBack()
        {
			return true;
        }
		public virtual void RefreshNotify()
		{

		}
	}
}
