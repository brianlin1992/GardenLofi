using System.Collections;
using System.Collections.Generic;
using UnityEngine;
public class InstantiateObject : FactoryItemBase
{
	public bool bRunOnStart;
	public GameObject Prefab;
	public Transform ParentTo;
	public bool DetachOnSpawn;
	public Vector3 OffsetSpawn;
	public Vector3 RandomOffsetSpawn;

	public bool bInstanitateOfStartIfCheat = false;

	private void OnEnable()
	{
		if (bRunOnStart)
		{
			RunInstantiateObject();
		}
		else
		{
#if CHEAT
			if (bInstanitateOfStartIfCheat)
				RunInstantiateObject();
#endif
		}
	}

	public void RunInstantiateObject()
	{
		//Debug.Log("RunInstantiateObject");
		if (Prefab != null)
		{
			var obj = ltPoolManager.Instance.GetObject(Prefab);
			obj.transform.SetParent(ParentTo != null? ParentTo: DefaultContainer);

			var pos = OffsetSpawn;
			if (RandomOffsetSpawn.magnitude > 0)
			{
				pos.x += (Random.value > 0.5f ? -1 : 1) * Random.value * RandomOffsetSpawn.x;
				pos.y += (Random.value > 0.5f ? -1 : 1) * Random.value * RandomOffsetSpawn.y;
			}

			obj.transform.localPosition = pos;
			obj.transform.localScale = Vector3.one;
			obj.SetActive(true);
			if (DetachOnSpawn)
				obj.transform.parent = DefaultContainer;
		}
	}
}