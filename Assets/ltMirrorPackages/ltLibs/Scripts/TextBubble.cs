using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class TextBubble : MonoBehaviour
{
    public Animator TextBubbleAnimator;
    public Text TextBubbleTM;
    public bool bRunTextShowAnim;
    public float TextShowSpeed = 0.02f;
    // Start is called before the first frame update
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {

    }
    public void SetText(string text)
    {
        if (TextBubbleAnimator != null)
            TextBubbleAnimator.SetTrigger("Show");
        if (!bRunTextShowAnim || gameObject.activeInHierarchy == false)
        {
            TextBubbleTM.text = text;
        }
        else
        {
            if (UpdateDialogCoroutine != null) StopCoroutine(UpdateDialogCoroutine);
            if (string.IsNullOrEmpty(text))
            {
                TextBubbleTM.text = "";
            }
            else
                UpdateDialogCoroutine = StartCoroutine(displayDialogText(text));
        }
    }


    Coroutine UpdateDialogCoroutine;
    IEnumerator displayDialogText(string dialog)
    {
        Debug.Log("displayDialogText: " + dialog);
        if (TextBubbleTM == null)
            yield break;

        TextBubbleTM.text = "";
        float startTime = Time.time;

        while (TextBubbleTM.text.Length != dialog.Length)
        {
            float elapsedTime = Time.time - startTime;
            int subStringLen = Mathf.Min(Mathf.FloorToInt(elapsedTime / TextShowSpeed), dialog.Length);

            // Apply the transparent color effect to the remaining text
            TextBubbleTM.text = dialog.Substring(0, subStringLen) +
                $"<color=#0000ff00>{dialog.Substring(subStringLen, dialog.Length - subStringLen)}</color>";

            yield return null; // Wait for the next frame
        }
        UpdateDialogCoroutine = null;
    }
}
