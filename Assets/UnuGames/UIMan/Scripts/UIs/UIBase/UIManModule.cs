using UnityEngine;
using System.Collections;
using UnuGames.MVVM;
namespace UnuGames
{
	public class UIManModule<T> : ViewModelBehaviour, IModule where T : new()
	{

		T _dataInstance = new T();
		protected System.Action OnDataUpdate;
		[UIManProperty]
		public virtual T DataInstance {
			get {
				return _dataInstance;
			}
			set {
				_dataInstance = value;
				NotifyModelChange (DataInstance);
				OnDataUpdate?.Invoke();
			}
		}

		public object OriginalData {
			get {
				return (object)DataInstance;
			}
			set {
				DataInstance = (T)value;
				OnDataUpdate?.Invoke();
			}
		}
		public virtual void UpdateModule()
		{
			OriginalData = DataInstance;
		}

		public ViewModelBehaviour VM {
			get {
				return this;
			}
		}
	}
}