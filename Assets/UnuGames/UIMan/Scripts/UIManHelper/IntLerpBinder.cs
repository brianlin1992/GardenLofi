using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
    [RequireComponent(typeof(Text))]
    [DisallowMultipleComponent]
    public class IntLerpBinder : BinderBase
    {
        protected Text text;
        [HideInInspector]
        public BindingField textValue = new BindingField("Text");
        public bool bUseCustomString = true;
        public mEvent OnUpdate;
        private int ToVal;
        private int FromVal;
        private int CurVal;

        Coroutine CurrentTask;
        public float LerpTime = 1;
        float Timer = 0;

        public enum LerpDir
        {
            LerpBoth,
            LerpUp,
            LerpDown
        }
        public LerpDir IntLerpDir;
        public override void Init(bool forceInit)
        {
            if (CheckInit(forceInit))
            {
                text = GetComponent<Text>();
                FromVal = 0;
                SubscribeOnChangedEvent(textValue, OnUpdateText);
                CurVal = 0;
            }
        }
        private void OnEnable()
        {
            ResetToZero();
        }
        public void ResetToZero()
        {
            FromVal = 0;
            CurVal = 0;
            OnUpdate.Invoke();
            if (text != null)
                text.text = TransformUtility.customNumberToString(CurVal);
        }
        public void OnUpdateText(object newText)
        {
            if (newText == null)
                return;
            SetTextVal(0);
            ToVal = int.Parse(newText.ToString());
            Timer = 0;
            FromVal = CurVal;
            if (CurrentTask != null)
                UIMan.Instance.StopCoroutine(CurrentTask);
            switch (IntLerpDir)
            {
                case LerpDir.LerpBoth:
                    break;
                case LerpDir.LerpUp:
                    {
                        if (ToVal < FromVal)
                        {
                            CurVal = ToVal;
                            SetTextVal(CurVal);
                            OnUpdate.Invoke();
                            return;
                        }
                    }
                    break;
                case LerpDir.LerpDown:
                    {
                        if (FromVal < ToVal)
                        {
                            CurVal = ToVal;
                            SetTextVal(CurVal);
                            OnUpdate.Invoke();
                            return;
                        }
                    }
                    break;
                default:
                    break;
            }
            OnUpdate.Invoke();
            CurrentTask = UIMan.Instance.StartCoroutine(UpdateInt());
        }
        IEnumerator UpdateInt()
        {
            while (Timer < LerpTime)
            {
                if (this == null) yield break; // runs on UIMan, outlives this binder's scene
                while (!gameObject.activeInHierarchy)
                {
                    yield return 0;
                    if (this == null) yield break;
                }
                Timer += Time.deltaTime;
                if (Timer > LerpTime)
                    Timer = LerpTime;
                var ratio = Timer / LerpTime;
                CurVal = Mathf.CeilToInt(Mathf.Lerp(FromVal, ToVal, ratio));
                SetTextVal(CurVal);
                yield return 0;
            }
        }

        private void SetTextVal(int toInt)
        {
            if (bUseCustomString)
                text.text = TransformUtility.customNumberToString(toInt);
            else
                text.text = toInt + "";
        }

        void OnDestroy()
        {
            if (CurrentTask != null)
                UIMan.Instance.StopCoroutine(CurrentTask);
        }
    }
}