using System;
using UnityEngine;

namespace Core.Utilities
{
    /// <summary>
    /// Singleton class
    /// </summary>
    /// <typeparam name="T">Type of the singleton</typeparam>
    public abstract class Singleton<T> : MonoBehaviour where T : Singleton<T>
    {
        static T _instance;
        /// <summary>
        /// The static reference to the instance
        /// </summary>
        public static T Instance
        {
            get { if (_instance == null) _instance = FindObjectOfType<T>();
                if (_instance == null)
                {
                    var singletonObject = new GameObject($"[Empty {typeof(T).ToString()}]");
                    _instance = singletonObject.AddComponent<T>();
                    _instance.SetupDefault();
                }
                return _instance; }
            set { _instance = value; }
        }

        protected virtual void SetupDefault()
        {

        }

        /// <summary>
        /// Gets whether an instance of this singleton exists
        /// </summary>
        public static bool instanceExists
        {
            get { return Instance != null; }
        }

        /// <summary>
        /// Awake method to associate singleton with instance
        /// </summary>
        protected virtual void Awake()
        {
            if (this != Instance)
            {
                Destroy(gameObject);
            }
            else
            {
                Instance = (T)this;
            }
            DontDestroyOnLoad(gameObject);
        }

        /// <summary>
        /// OnDestroy method to clear singleton association
        /// </summary>
        protected virtual void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }
    }
}