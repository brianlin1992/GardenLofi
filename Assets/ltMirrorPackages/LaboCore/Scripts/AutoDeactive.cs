using UnityEngine;

public class AutoDeactive : MonoBehaviour
{
    public float duration = 3f;

    private float currentDuration;
    // Start is called before the first frame update
    void OnEnable()
    {
        currentDuration = duration;
    }

    // Update is called once per frame
    void FixedUpdate()
    {
        currentDuration -= Time.fixedDeltaTime;
        if (currentDuration < 0)
        {
            gameObject.SetActive(false);
        }
    }
}
