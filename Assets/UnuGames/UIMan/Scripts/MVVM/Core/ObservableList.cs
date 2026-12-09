using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;

namespace UnuGames.MVVM
{
	public class ObservableList<T> : IEnumerable<T>, IEnumerable, IObservaleCollection where T: new ()
	{

		protected List<T> _list = new List<T> ();
		Action<object> _onAddObject = delegate {
		};

		public event Action<object> OnAddObject {
			add {
				_onAddObject = (Action<object>)Delegate.Combine (_onAddObject, value);
			}
			remove {
				_onAddObject = (Action<object>)Delegate.Remove (_onAddObject, value);
			}
		}

		Action<int, object> _onInsertObject = delegate {
		};

		public event Action<int, object> OnInsertObject {
			add {
				_onInsertObject = (Action<int, object>)Delegate.Combine (_onInsertObject, value);
			}
			remove {
				_onInsertObject = (Action<int, object>)Delegate.Remove (_onInsertObject, value);
			}
		}

		Action<object> _onRemoveObject = delegate {
		};

		public event Action<object> OnRemoveObject {
			add {
				_onRemoveObject = (Action<object>)Delegate.Combine (_onRemoveObject, value);
			}
			remove {
				_onRemoveObject = (Action<object>)Delegate.Remove (_onRemoveObject, value);
			}
		}

		Action<int> _onRemoveAt = delegate {
		};

		public event Action<int> OnRemoveAt {
			add {
				_onRemoveAt = (Action<int>)Delegate.Combine (_onRemoveAt, value);
			}
			remove {
				_onRemoveAt = (Action<int>)Delegate.Remove (_onRemoveAt, value);
			}
		}

		Action _onClearObjects = delegate {
		};

		public event Action OnClearObjects {
			add {
				_onClearObjects = (Action)Delegate.Combine (_onClearObjects, value);
			}
			remove {
				_onClearObjects = (Action)Delegate.Remove (_onClearObjects, value);
			}
		}

		Action<int, object> _onChangeObject = delegate {
		};

		public event Action<int, object> OnChangeObject {
			add {
				_onChangeObject = (Action<int, object>)Delegate.Combine (_onChangeObject, value);
			}
			remove {
				_onChangeObject = (Action<int, object>)Delegate.Remove (_onChangeObject, value);
			}
		}

		Action<object> _onUpdateObject = delegate {
		};

		public event Action<object> OnUpdateObject
		{
			add
			{
				_onUpdateObject = (Action<object>)Delegate.Combine(_onUpdateObject, value);
			}
			remove
			{
				_onUpdateObject = (Action<object>)Delegate.Remove(_onUpdateObject, value);
			}
		}

		Action _onUpdateAllObject = delegate {
		};

		public event Action OnUpdateAll
		{
			add
			{
				_onUpdateAllObject = (Action)Delegate.Combine(_onUpdateAllObject, value);
			}
			remove
			{
				_onUpdateAllObject = (Action)Delegate.Remove(_onUpdateAllObject, value);
			}
		}

		Action<T> _onAdd = delegate {
		};
		Action<T> _onUpdate = delegate {
		};
		Action _onUpdateAll = delegate {
		};
		Action<int, T> _onInsert = delegate {
		};
		Action<T> _onRemove = delegate {
		};
		Action _onClear = delegate {
		};

		public int Count {
			get {
				return _list.Count;
			}
		}

		public T this [int i] {
			get {
				return _list [i];
			}
			set {
				_list [i] = value;
				if (_onChangeObject != null)
					_onChangeObject (i, value);
			}
		}

		public ObservableList ()
		{
		}
	
		public ObservableList (IEnumerable<T> set)
		{
			AddRange (set);
		}

		public void Add (T o)
		{
			_list.Add (o);
			if (_onAdd != null) {
				_onAdd (o);
			}
			if (_onAddObject != null) {
				_onAddObject (o);
			}
		}

		public void AddRange (IEnumerable<T> list)
		{
			IEnumerator ienumerator = list.GetEnumerator ();
			while (ienumerator.MoveNext()) {
				Add ((T)ienumerator.Current);
			}
		}

		public void UpdateUI(T o)
		{
			if (_onUpdate != null)
			{
				_onUpdate(o);
			}
			if (_onUpdateObject != null)
			{
				_onUpdateObject(o);
			}
		}
		public void UpdateAllUI()
		{
			if (_onUpdateAll != null)
			{
				_onUpdateAll();
			}
			if (_onUpdateAllObject != null)
			{
				_onUpdateAllObject();
			}
		}

		public void Clear ()
		{
			_list.Clear ();
			if (_onClear != null) {
				_onClear ();
			}
			_onClearObjects ();
		}
	
		public bool Contains (T item)
		{
			return _list.Contains (item);
		}
	
		IEnumerator IEnumerable.GetEnumerator ()
		{
			return _list.GetEnumerator ();
		}
	
		IEnumerator<T> IEnumerable<T>.GetEnumerator ()
		{
			return _list.GetEnumerator ();
		}
	
		public List<T>.Enumerator GetEnumerator ()
		{
			return _list.GetEnumerator ();
		}

		public void Insert (int index, T o)
		{
			_list.Insert (index, o);
			if (_onInsert != null) {
				_onInsert (index, o);
			}
			if (_onInsertObject != null) {
				_onInsertObject (index, o);
			}
		}

		public void Remove (T o)
		{
			if (_list.Remove (o)) {
				if (_onRemove != null) {
					_onRemove (o);
				}
				if (_onRemoveObject != null) {
					_onRemoveObject (o);
				}
			}
		}

		public void RemoveAt (int index)
		{
			T o = _list [index];
			_list.RemoveAt (index);
			if (_onRemove != null) {
				_onRemove (o);
			}
			if (_onRemoveAt != null) {
				_onRemoveAt (index);
			}
		}
	
		public void RemoveRange (IEnumerable<T> list)
		{
			IEnumerator ienumerator = list.GetEnumerator ();
			while (ienumerator.MoveNext()) {
				Remove ((T)ienumerator.Current);
			}
		}

		public int IndexOf (object obj)
		{
			return _list.IndexOf ((T)obj);
		}

		public void SetSize(int size) 
		{
			if (this == null) return;
			int offset = this.Count - size;
			if (offset > 0)
				for (int i = 0; i < offset; i++)
				{
					this.RemoveAt(this.Count - 1);
				}
			if (offset < 0)
			{
				for (int i = 0; i < UnityEngine.Mathf.Abs(offset); i++)
				{
					this.Add(new T());
				}
			}
		}
		public List<T> GetList()
		{
			return _list;
		}
	}
}
