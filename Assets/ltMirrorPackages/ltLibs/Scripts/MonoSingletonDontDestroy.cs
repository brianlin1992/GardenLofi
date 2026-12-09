using UnityEngine;
using System.Collections;

public abstract class MonoSingletonDontDestroy<T> : MonoBehaviour 
	where T : MonoSingletonDontDestroy<T>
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
		if(_sharedInstance != null && _sharedInstance != this)
		{
			Destroy(gameObject);
		}
		_sharedInstance = this as T;
		DontDestroyOnLoad(gameObject);
	}
}