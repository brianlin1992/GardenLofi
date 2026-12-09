using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class CaptureScreenToTexture : MonoBehaviour
{
    public Image TargetImage; // Assign this in the Inspector
    public CanvasGroup TargetCG;
    public int downscaleFactor = 4;
    void Start()
    {

    }
    public void Refresh()
    {
        TargetCG.alpha = 0;
        StartCoroutine(CaptureScreen());
    }
    IEnumerator CaptureScreen()
    {
        TargetCG.alpha = 0;

        yield return new WaitForEndOfFrame(); // Wait until frame rendering is done

        // Create a new texture
        Texture2D texture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGBA32, false);

        // Read pixels from the screen
        texture.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
        texture.Apply();

        // Convert Texture2D to Sprite
        Sprite newSprite = TextureToSprite(texture);

        // Set the sprite to the UI Image
        TargetImage.sprite = newSprite;
        TargetCG.alpha = 1;

    }

    Sprite TextureToSprite(Texture2D texture)
    {
        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f));
    }
}
