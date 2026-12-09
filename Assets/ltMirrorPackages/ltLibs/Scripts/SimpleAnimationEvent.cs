using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SimpleAnimationEvent : MonoBehaviour
{
    public mEvent evt;
   public void Run()
   {
        evt.Invoke();
   }
}
