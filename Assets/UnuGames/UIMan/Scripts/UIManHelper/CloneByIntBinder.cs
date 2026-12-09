
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnuGames.MVVM
{
    public class CloneByIntBinder : BinderBase
    {
        public GameObject Template;
        public List<GameObject> CloneList = new List<GameObject>();
        protected Transform Holder;
        [HideInInspector]
        public BindingField textValue = new BindingField("Text");



        public override void Init(bool forceInit)
        {
            if (CheckInit(forceInit))
            {
                Holder = GetComponent<Transform>();
                Template.SetActive(false);
                SubscribeOnChangedEvent(textValue, OnUpdateInt);
              
            }
        }

        public void OnUpdateInt(object newValue)
        {
            if (newValue == null)
                return;
            int count = newValue.ToString().ParseIntInvariantCulture();

            while(CloneList.Count < count)
            {
                var obj = Instantiate(Template,Holder);
                obj.SetActive(true);
                CloneList.Add(obj);
            }

            while(CloneList.Count > count)
            {
                var obj = CloneList[0];
                CloneList.Remove(obj);
                Destroy(obj);
            }
           
        }

      
    }
}
