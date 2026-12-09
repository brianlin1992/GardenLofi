using System;
using System.Collections;
using System.Linq;
using UnityEngine;
using static UnityEngine.ParticleSystem;

public class AutoDestroyParticle : MonoBehaviour
{
	public float m_TotalScale = 1f;
	
	public bool m_OnlyDeactivate;
	
	public float m_AutoDestroyTime;

	private float m_CurrentTime;

	public float PlayTime;
	public float CalculateDuration;

	public mEvent OnDestroy;
	
	private void OnEnable()
	{
		m_CurrentTime = 0f;
		PlayTime = GetPlayTime();
		//Debug.Log(PlayTime);
		//ScaleAll();
		StartCoroutine(CheckIfAlive());
	}
	
	private void Start()
	{
		
	}
	
	private void ScaleAll()
	{
		var componentsInChildren = transform.GetComponentsInChildren<ParticleSystem>();
		foreach (var ps in componentsInChildren)
		{
			var main = ps.main;
			main.startSizeMultiplier *= m_TotalScale;
			main.startSpeedMultiplier *= m_TotalScale;
		}
	}

    private float GetPlayTime()
    {
        if (m_AutoDestroyTime > 0.01f)
        {
            return m_AutoDestroyTime;
        }

        var componentsInChildren = transform.GetComponentsInChildren<ParticleSystem>();
        //var num = m_AutoDestroyTime;
        //DebugLog($"{gameObject.name} componentsInChildren => {componentsInChildren.Length}");
        if (componentsInChildren == null || componentsInChildren.Length == 0)
        {
            return m_AutoDestroyTime;
        }

        CalculateDuration = 0f;

        foreach (var ps in componentsInChildren)
        {
            var main = ps.main;
            var emission = ps.emission;

            float baseTime = emission.rateOverTime.constant <= 0f
               ? main.startDelay.constant + main.startLifetime.constantMax
               : main.startDelay.constant + Mathf.Max(main.duration, main.startLifetime.constantMax);
            //Debug.Log($"baseTime of {ps.gameObject.name} = " + baseTime);
            float burstMaxEndTime = GetBurstMaxEndTime(ps);

            float maxTime = Mathf.Max(baseTime, burstMaxEndTime);

            if (maxTime > 0 && main.loop && emission.enabled)
            {
                return m_AutoDestroyTime; // Infinite duration; do not auto-destroy
            }

            if (maxTime > CalculateDuration)
            {
                CalculateDuration = maxTime;
            }
        }
        return CalculateDuration;
    }

    private float GetBurstMaxEndTime(ParticleSystem ps)
    {
        var main = ps.main;
        var emission = ps.emission;
        float burstMaxEndTime = 0;

        // Handle burst timing
        int burstCount = emission.burstCount;
        if (burstCount > 0)
        {
            Burst[] bursts = new Burst[burstCount];
            emission.GetBursts(bursts);

            foreach (var burst in bursts)
            {
                // Each burst has a time; consider that plus lifetime
                float burstEndTime = burst.time + main.startLifetime.constantMax;
                //Debug.Log($"{ps.gameObject.name} => {burst.time} + {main.startLifetime.constantMax} = {burstEndTime}");
                if (burst.repeatInterval > 0 && burst.cycleCount > 1)
                {
                    // Calculate the final repeated burst end time
                    float lastRepeatTime = burst.time + (burst.repeatInterval * (burst.cycleCount - 1));
                    burstEndTime = lastRepeatTime + main.startLifetime.constantMax;
                }

                if (burstEndTime > burstMaxEndTime)
                {
                    burstMaxEndTime = burstEndTime;
                }
            }
        }
        return burstMaxEndTime;
    }

    private IEnumerator CheckIfAlive()
	{
		do
		{
			yield return null;
			m_CurrentTime += Time.deltaTime;
		}
		while (m_CurrentTime < PlayTime && (m_AutoDestroyTime <= 0.01f || m_CurrentTime < m_AutoDestroyTime));
		OnDestroy.Invoke();
		if (m_OnlyDeactivate)
		{
			gameObject.SetActive(false);
		}
		else
		{
			Destroy(gameObject);
		}
	}
}
