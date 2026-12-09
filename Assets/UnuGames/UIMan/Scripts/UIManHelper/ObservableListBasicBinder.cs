using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace UnuGames.MVVM
{
    [DisallowMultipleComponent]
    public class ObservableListBasicBinder : BinderBase
    {
        public struct Cell
        {
            public int column;
            public int row;
            public override string ToString()
            {
                return string.Format("({0},{1})", column, row);
            }

            public static bool operator !=(Cell c1, Cell c2)
            {
                return (c1.column != c2.column || c1.row != c2.row);
            }

            public static bool operator ==(Cell c1, Cell c2)
            {
                return (c1.column == c2.column && c1.row == c2.row);
            }

            public override bool Equals(object obj)
            {
                return base.Equals(obj);
            }

            public override int GetHashCode()
            {
                return base.GetHashCode();
            }
        }

        const int BOUND_BUFFERS = 3;

        public RectTransform contentRect;

        [HideInInspector]
        public BindingField observableList = new BindingField("Data Source");
        public GameObject contentPrefab;
        public int poolSize = 30;
        IObservaleCollection dataList;
        Queue<IModule> modulesPool = new Queue<IModule>();
        List<IModule> listModules = new List<IModule>();
        List<object> orgDataList = new List<object>();
        MemberInfo sourceMember;
        Vector3 HIDE_POSITION = new Vector3(999999999, 999999999, 0);

#if UNITY_EDITOR
        void Update()
        {

        }
#endif

        public override void Init(bool forceInit)
        {
            if (CheckInit(forceInit))
            {
                InitPool();

                sourceMember = mDataContext.viewModel.GetMemberInfo(observableList.member);
                //Debug.Log($"sourceMember = {sourceMember} observableList = {observableList.member}");
                if (sourceMember is FieldInfo)
                {
                    FieldInfo sourceField = sourceMember.ToField();
                    dataList = (IObservaleCollection)sourceField.GetValue(mDataContext.viewModel);

                }
                else
                {

                    PropertyInfo sourceProperty = sourceMember.ToProperty();
                    if (sourceProperty == null)
                        Debug.Log($"[{mDataContext.gameObject}] sourceProperty is NULL");
                    dataList = (IObservaleCollection)sourceProperty.GetValue(mDataContext.viewModel, null);
                }
                if (dataList != null)
                {
                    //Debug.Log("Setup dataList delegate");
                    dataList.OnAddObject += HandleOnAdd;
                    dataList.OnRemoveObject += HandleOnRemove;
                    dataList.OnRemoveAt += HandleOnRemoveAt;
                    dataList.OnInsertObject += HandleOnInsert;
                    dataList.OnClearObjects += HandleOnClear;
                    dataList.OnChangeObject += HandleOnChange;
                    dataList.OnUpdateObject += HandleOnUpdate;
                    dataList.OnUpdateAll += HandleOnUpdateAll;
                }

                contentPrefab.SetActive(false);
            }
        }
        public void InitFromList(bool forceInit, IObservaleCollection list)
        {
            if (!CheckInit(forceInit))
                return;

            InitPool();

            dataList = list;
            Debug.Log($"InitFromList null: {dataList == null}".AddColor("orange"));
            if (dataList != null)
            {
                //Debug.Log("Setup dataList delegate");
                dataList.OnAddObject += HandleOnAdd;
                dataList.OnRemoveObject += HandleOnRemove;
                dataList.OnRemoveAt += HandleOnRemoveAt;
                dataList.OnInsertObject += HandleOnInsert;
                dataList.OnClearObjects += HandleOnClear;
                dataList.OnChangeObject += HandleOnChange;
                dataList.OnUpdateObject += HandleOnUpdate;
                dataList.OnUpdateAll += HandleOnUpdateAll;
            }

            contentPrefab.SetActive(false);

        }
        #region Pooling

        void InitPool()
        {
            for (int i = 0; i < poolSize; i++)
            {
                modulesPool.Enqueue(CreateModule());
            }
        }
        static int ItemCnt = 0;
        IModule CreateModule()
        {
            GameObject obj = Instantiate(contentPrefab, HIDE_POSITION, Quaternion.identity) as GameObject;
            //obj.name = "Item_" + ItemCnt;
            ItemCnt++;
            ViewModelBehaviour vm = obj.GetComponent<ViewModelBehaviour>();
            IModule module = (IModule)vm;
            vm.Recttransform.SetParent(contentRect);
            vm.Recttransform.localScale = Vector3.one;
            vm.Recttransform.rotation = contentPrefab.GetComponent<RectTransform>().rotation;
            obj.SetActive(true);
            obj.SetActive(false);
            return module;
        }

        IModule GetModuleFromPool(out bool bCreateNew)
        {
            if (modulesPool.Count > 0)
            {
                bCreateNew = false;
                return modulesPool.Dequeue();
            }
            bCreateNew = true;
            return CreateModule();
        }

        void ReleaseModule(IModule module)
        {
            modulesPool.Enqueue(module);
            listModules.Remove(module);
            module.VM.gameObject.SetActive(false);
            module.VM.transform.SetAsLastSibling();
        }

        #endregion



        Cell GetCellByIndex(int targetIndex)
        {
            Cell cell = new Cell();
            //int index = 0;
            //int pageCount = Mathf.CeilToInt(orgDataList.Count / (grouping.x * grouping.y));
            //for(int page=0; page < pageCount; page++) {
            //	for (int i = 0; i < grouping.y; i++) {
            //		for (int j = 0; j < grouping.x; j++) {
            //			if (index == targetIndex) {
            //				if (scrollRect.horizontal) {
            //					cell.row = i;
            //					cell.column = page * (int)grouping.x + j;
            //				} else if (scrollRect.vertical) {
            //					cell.row = page * (int)grouping.y + i;
            //					cell.column = j;
            //				}
            //				return cell;
            //			}
            //			index++;
            //		}
            //	}
            //}
            return cell;
        }
        void RefreshDataDict(int index = 0)
        {
            UIMan.Instance.StartCoroutine(_RefreshDataDict());
        }
        IEnumerator _RefreshDataDict(int index = 0)
        {
            int offset = listModules.Count - orgDataList.Count;
            if (offset > 0)
                for (int i = 0; i < offset; i++)
                {
                    ReleaseModule(listModules[0]);
                }
            if (offset < 0)
            {
                bool hasCreatNew = false;
                for (int i = 0; i < -offset; i++)
                {
                    var module = GetModuleFromPool(out hasCreatNew);
                    listModules.Add(module);
                }
            }
            if (offset != 0)
                yield return 0;
            for (int i = 0; i < orgDataList.Count; i++)
            {
                var obj = orgDataList[i];

                var module = listModules[i];

                module.VM.gameObject.gameObject.name = "Item_" + i;
                module.OriginalData = obj;

                module.VM.gameObject.SetActive(true);
                module.VM.transform.SetSiblingIndex(i);
            }
        }
        void HandleOnInsert(int index, object obj)
        {
            orgDataList.Insert(index, obj);
            bool bCreateNew;
            IModule module = GetModuleFromPool(out bCreateNew);
            if (module != null)
            {
                listModules.Add(module);
                module.VM.transform.SetSiblingIndex(index);
                //UIMan.Instance.StartCoroutine(_updateModule(obj, module));
                module.VM.transform.gameObject.SetActive(true);
                module.OriginalData = obj;
            }

        }

        void HandleOnClear()
        {
            while (listModules.Count > 0)
            {
                HandleOnRemoveAt(0);
            }
        }

        void HandleOnRemove(object obj)
        {
            int indexToRemove = -1;
            for (int i = 0; i < listModules.Count; i++)
            {
                if (listModules[i].OriginalData == obj)
                {
                    indexToRemove = i;
                    break;
                }
            }
            if (indexToRemove >= 0)
                HandleOnRemoveAt(indexToRemove);
        }

        void HandleOnRemoveAt(int index)
        {
            ReleaseModule(listModules[index]);
            orgDataList.RemoveAt(index);
        }

        void HandleOnAdd(object obj)
        {
            orgDataList.Add(obj);
            bool bCreateNew;
            IModule module = GetModuleFromPool(out bCreateNew);
            if (module != null)
            {
                listModules.Add(module);
                module.VM.transform.gameObject.transform.SetSiblingIndex(orgDataList.Count - 1);
                //UIMan.Instance.StartCoroutine(_updateModule(obj, module));
                module.VM.transform.gameObject.SetActive(true);
                module.OriginalData = obj;
            }
        }

        //IEnumerator _updateModule(object obj, IModule module)
        //{
        //	yield return 0;
        //	module.VM.transform.gameObject.SetActive(true);
        //	module.OriginalData = obj;
        //}

        void HandleOnChange(int index, object obj)
        {
            //Debug.Log("HandleOnChange: "+index);
            orgDataList[index] = obj;
            RefreshDataDict();
            //listModules [index].OriginalData = obj;
            //orgDataList [index] = obj;
            //Cell cell = GetCellByIndex (index);
            //dataDict[cell] = obj;
        }
        public List<Transform> GetAllVisibleCell()
        {
            var cellList = new List<Transform>();

            foreach (var module in listModules)
            {

                if (module.VM.transform.gameObject.activeSelf)
                {
                    cellList.Add(module.VM.transform);
                }
            }
            return cellList;
        }
        private void HandleOnUpdate(object obj)
        {
            var module = listModules.Find(m => m.OriginalData == obj);
            if (module != null)
                module.UpdateModule();
        }
        public void HandleOnUpdateAll()
        {
            foreach (var module in listModules)
            {
                module.UpdateModule();
            }
        }

        public IModule GetModuleByData(object obj) //truong code
        {
            var module = listModules.Find(m => m.OriginalData == obj);
            return module;
        }
    }
}