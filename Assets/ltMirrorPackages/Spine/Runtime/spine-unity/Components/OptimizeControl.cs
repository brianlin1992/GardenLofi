using System;
using System.Collections.Generic;
using UnityEngine;
namespace Spine.Unity
{
    public class OptimizeSpineData
    {
        //public MonoBehaviour Target;
        public int Index;
        public string CurrentAnim;
        public int CheckTick;
        public bool bCanRun;
    }
    public class OptimizeControl : SpineSingleton<OptimizeControl>
    {
        public bool bOff_BuildMesh;
        public bool bOff_LateUpdateMesh;
        public bool bOff_ApplyAnimation;
        [Header("Bake Mesh")]
        public bool bUseBakeMesh;
        public bool bDisablePrebakeMesh;
        public float BakeMeshInterval = 0.05f;
        public Func<GameObject, bool> CheckUsingMeshBakingDel;
        [Header("Skip frame")]
        public bool bSkipFrame;
        public bool bApplyForAll = false;

        public int Tick;
        public int TickMax = 1;
        public void ChangeTickMax(int val)
        {
            //TickMax = val;
        }

        private void Update()
        {
            Tick++;
            if (Tick > TickMax)
                Tick = 0;
        }
        public Dictionary<MonoBehaviour, OptimizeSpineData> animDict = new Dictionary<MonoBehaviour, OptimizeSpineData>();
        //public Dictionary<MonoBehaviour, string> charDict = new Dictionary<MonoBehaviour, string>();
        public bool CheckSkeletonAnimationCanRun(MonoBehaviour target, string animation = "", bool bUseSkipTickSkeAnim = false)
        {
            if (TickMax == 0) return true;
            if (!bUseSkipTickSkeAnim && !bApplyForAll) return true;
            if (bSkipFrame)
            {
                OptimizeSpineData data = null;
                animDict.TryGetValue(target, out data);
                if (data == null)
                {
                    data = new OptimizeSpineData() { Index = animDict.Count, CurrentAnim = "", CheckTick = Tick, bCanRun = true };
                    animDict.Add(target, data);
                    return data.bCanRun;
                }
                if (data.CurrentAnim != animation)
                {
                    data.CurrentAnim = animation;
                    data.CheckTick = Tick;
                    data.bCanRun = true;
                    return data.bCanRun;
                }
                else
                {
                    if (data.CheckTick != Tick)
                    {
                        data.bCanRun = data.Index % (TickMax + 1) == Tick;
                        data.CheckTick = Tick;
                    }
                    return data.bCanRun;
                }
            }
            return true;

        }
        public bool Contains(MonoBehaviour id, List<MonoBehaviour> list)
        {
            return IndexOf(id, list) >= 0;
        }
        public int IndexOf(MonoBehaviour id, List<MonoBehaviour> list)
        {
            int i, count;

            count = list.Count;
            for (i = 0; i < count; i++)
                if (list[i] == id)
                    return i;
            return -1;
        }
        public bool Remove(MonoBehaviour id, List<MonoBehaviour> list)
        {
            int i;

            i = IndexOf(id, list);
            if (i < 0)
                return false;
            list.RemoveAt(i);

            return true;
        }

        public bool CheckUsingMeshBaking(GameObject target)
        {
            if (!bUseBakeMesh) return false;
            bool MeshBakingReady = CheckUsingMeshBakingDel?.Invoke(target) == true;
            //Debug.Log($"MeshBakingReady {CheckUsingMeshBakingDel == null}: {id} = {MeshBakingReady}");
            return MeshBakingReady;
        }
    }
}

public abstract class SpineSingleton<T> : MonoBehaviour
    where T : SpineSingleton<T>
{
    protected static T _sharedInstance = null;
    public static T Instance
    {
        get
        {
            //if (_sharedInstance == null)
            //{
            //	_sharedInstance = GameObject.FindObjectOfType(typeof(T)) as T;
            //}
            return _sharedInstance;
        }
    }

    protected virtual void OnDestroy()
    {
        if (_sharedInstance == this)
        {
            _sharedInstance = null;
        }
    }
    private void Awake()
    {
        _sharedInstance = this as T;
    }
}
