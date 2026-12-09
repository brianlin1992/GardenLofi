using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class GameObjectSlider : MonoBehaviour
{
    [Serializable]
    public class SlideData
    {
        public GameObject Object;
        public Button TargetButton;
    }
    public SlideData[] DataList;
    public Image ProgressBar;

    public float Interval = 2f;
    public bool PlayOnStart = true;
    public bool Loop = true;

    private int currentIndex = 0;
    private Coroutine routine;

    private void Start()
    {
        Show(currentIndex);

        if (PlayOnStart)
            Play();
    }
    public void TriggerCurrentButton()
    {
        DataList[currentIndex].TargetButton?.onClick?.Invoke();
    }
    public void Play()
    {
        if (routine == null)
            routine = StartCoroutine(SliderRoutine());
    }

    public void Stop()
    {
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }

        SetProgress(0f);
    }

    public void Next()
    {
        if (DataList == null || DataList.Length == 0)
            return;

        currentIndex++;

        if (Loop)
            currentIndex %= DataList.Length;
        else
            currentIndex = Mathf.Min(currentIndex, DataList.Length - 1);

        Show(currentIndex);
    }

    public void Previous()
    {
        if (DataList == null || DataList.Length == 0)
            return;

        currentIndex--;

        if (Loop)
            currentIndex = (currentIndex + DataList.Length) % DataList.Length;
        else
            currentIndex = Mathf.Max(currentIndex, 0);

        Show(currentIndex);
    }

    public void Show(int index)
    {
        if (DataList == null || DataList.Length == 0)
            return;

        currentIndex = Mathf.Clamp(index, 0, DataList.Length - 1);

        for (int i = 0; i < DataList.Length; i++)
        {
            if (DataList[i] != null)
            {
                DataList[i].Object.SetActive(i == currentIndex);
            }
        }

        SetProgress(0f);
    }

    private IEnumerator SliderRoutine()
    {
        while (true)
        {
            float timer = 0f;
            SetProgress(0f);

            while (timer < Interval)
            {
                timer += Time.deltaTime;
                SetProgress(timer / Interval);
                yield return null;
            }

            SetProgress(1f);

            if (!Loop && currentIndex >= DataList.Length - 1)
            {
                routine = null;
                yield break;
            }

            Next();
        }
    }

    private void SetProgress(float value)
    {
        if (ProgressBar != null)
            ProgressBar.fillAmount = Mathf.Clamp01(value);
    }
}