using System;
using UnityEngine;

namespace UnuGames.MVVM
{
    [DisallowMultipleComponent]
    public class VisibleListIndexBinder : BinderBase
    {
        [Serializable]
        public class VisibleListIndexBinderData
        {
            public int Index;
            public GameObject[] GOList;
        }
        public int curIndex = -999;
        public int IndexOffset = 0;
        [HideInInspector]
        public BindingField indexValue = new BindingField("Text");

        public VisibleListIndexBinderData[] DataList;

        public override void Init(bool forceInit)
        {
            if (CheckInit(forceInit))
            {
                SubscribeOnChangedEvent(indexValue, OnUpdateText);
            }
        }

        public void OnUpdateText(object newText)
        {
            if (newText == null)
                return;
            int index = int.Parse(newText.ToString()) + IndexOffset;
            if (index != curIndex)
            {
                curIndex = index;
                foreach (var data in DataList)
                {
                    foreach (var item in data.GOList)
                    {
                        item.SetActive(false);
                    }
                }
                foreach (var data in DataList)
                {
                    if (data.Index == index)
                    {
                        Debug.Log("Show index " + index);
                        foreach (var item in data.GOList)
                        {
                            item.SetActive(true);
                        }
                        return;
                    }
                }
            }
        }
    }
}