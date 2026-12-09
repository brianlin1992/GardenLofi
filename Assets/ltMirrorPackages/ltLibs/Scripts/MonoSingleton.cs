using UnityEngine;
using System.Collections;

public abstract class MonoSingleton<T> : MonoBehaviour 
	where T : MonoSingleton<T>
{
	protected static T _sharedInstance = null;
	public static T Instance
	{
		get
		{
			if( _sharedInstance == null )
			{
				_sharedInstance = GameObject.FindObjectOfType(typeof(T)) as T;
			}
			return _sharedInstance;
		}
	}

	protected virtual void OnDestroy()
	{
		if (_sharedInstance == this)
		{
			_sharedInstance = null;
		}
	}
	private void Awake()
	{
		_sharedInstance = this as T;
	}
}