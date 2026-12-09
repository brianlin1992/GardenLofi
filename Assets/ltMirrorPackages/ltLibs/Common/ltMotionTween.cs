using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ltMotionTween : MonoBehaviour {

    
    public bool bPosTween;
    public bool bRotTween;
    public bool bScaleTween;
    public bool bReverseLoop;
    public MyEaseType easeType;
    public Vector3 fromPos;
    public Vector3 toPos;
    public Vector3 fromRot;
    public Vector3 toRot;
    public Vector3 fromScale;
    public Vector3 toScale;
    public float duration = 1f;
    public float delay = 0f;
    float _delay;
    float deltaTime;

    public bool bPosFromStart;
    Vector3 startPos;

    public bool bDestroyOnFinish;

    void Awake()
    {
       
    }
    // Use this for initialization
    void Start () {
        
        //transform.localPosition = fromPos;
        //transform.localRotation = Quaternion.Euler(fromRot);
    }
	void OnEnable()
    {
        _delay = delay;
        startPos = transform.position;
        if (bScaleTween)
            transform.localScale = fromScale;
        deltaTime = 0;
        if (bScaleTween)
            transform.localScale = fromScale;
    }
	// Update is called once per frame
	void Update () {
        if (_delay > 0)
        {
            _delay -= Time.deltaTime;
            startPos = transform.position;
            return;
        }
        deltaTime += Time.deltaTime;
        float ratio = MyEase.easeTween(easeType, Mathf.Clamp(deltaTime / duration, 0, 1), 0, 1, 1);
        if (bPosTween) transform.localPosition = Vector3.Lerp(fromPos, toPos, ratio) + (bPosFromStart ? startPos : Vector3.zero);
        if(bRotTween) transform.localRotation = Quaternion.Euler(Vector3.Lerp(fromRot, toRot, ratio));
        if(bScaleTween) transform.localScale = Vector3.Lerp(fromScale, toScale, ratio);
        if (deltaTime > duration)
        {
            if (bReverseLoop)
            {
                deltaTime = 0;
                Vector3 holder = fromPos;
                fromPos = toPos;
                toPos = holder;

                Vector3 holderRot = fromRot;
                fromRot = toRot;
                toRot = holderRot;

                Vector3 holderScale = fromScale;
                fromScale = toScale;
                toScale = holderScale;
            }
            else
            {
                if (bDestroyOnFinish)
                    Destroy(gameObject);
            }
        }

    }
}
