using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

namespace UnuGames.MVVM
{
    [RequireComponent(typeof(Image))]
    public class ImageGrayBinder : BinderBase
    {
        protected Image image;
        public Material grayMaterial;
        
        [HideInInspector]
        public BindingField Value = new BindingField ("bool");

        public override void Init (bool forceInit)
        {
            if (CheckInit(forceInit))
            {
                image = GetComponent<Image>();
                SubscribeOnChangedEvent(Value, OnUpdateValue);
            }
        }

        public void OnUpdateValue (object val)
        {
            if (val == null)
                return;

            bool valChange = (bool)val;
            image.material = valChange ? grayMaterial : null;
        }
    }
}
