using UnityEngine;
using System;

namespace Exoa.Designer
{
    [DisallowMultipleComponent]
    public class ModuleId : MonoBehaviour
    {
        [SerializeField] private string id;

        public string Id => id;

        public void EnsureId()
        {
            if (string.IsNullOrEmpty(id))
                id = Guid.NewGuid().ToString("N");
        }

        public void ForceId(string newId)
        {
            id = newId;
        }
    }
}
