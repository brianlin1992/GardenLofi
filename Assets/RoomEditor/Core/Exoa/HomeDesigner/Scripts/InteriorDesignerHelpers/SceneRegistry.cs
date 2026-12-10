using System.Collections.Generic;
using UnityEngine;
using static Exoa.Designer.DataModel;

namespace Exoa.Designer
{
    public class SceneRegistry
    {
        private readonly Dictionary<string, SceneObject> sceneById = new();
        private readonly Dictionary<string, GameObject> goById = new();

        public IEnumerable<SceneObject> AllSceneObjects => sceneById.Values;

        public bool Contains(string id) => sceneById.ContainsKey(id);

        public void Register(string id, SceneObject so, GameObject go)
        {
            sceneById[id] = so;
            goById[id] = go;
        }

        public bool TryGetSceneObject(string id, out SceneObject so) => sceneById.TryGetValue(id, out so);
        public bool TryGetGameObject(string id, out GameObject go) => goById.TryGetValue(id, out go);

        public void UpdateTransform(string id, Transform t)
        {
            if (!sceneById.TryGetValue(id, out SceneObject so))
                return;

            so.position = t.localPosition;
            so.rotation = t.rotation.eulerAngles;
            so.scale = t.localScale;

            sceneById[id] = so;
        }

        public void Remove(string id)
        {
            sceneById.Remove(id);
            goById.Remove(id);
        }

        public void Clear()
        {
            sceneById.Clear();
            goById.Clear();
        }
    }
}
