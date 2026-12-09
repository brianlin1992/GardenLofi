using Spine;
using Spine.Unity;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SpineSkinControl : MonoBehaviour
{
    public SkeletonAnimation _skel;
    public string[] InitSkinList;

    void Start()
    {
      
        //var clothes = "Set" + Random.Range(1, 3);
        //var head = "hair_" + Random.Range(1, 7);
        //SetSkinList(new string[] {clothes, head });
    }

    // Update is called once per frame
    public void SetSkinList(string[] skinList)
    {
        if(_skel == null)
            _skel = GetComponentInChildren<SkeletonAnimation>();
        Skin newSkin = new Skin("some special custom skin");
        SkeletonData data = _skel.skeletonDataAsset.GetSkeletonData(false);

        if (!InitSkinList.IsNullOrEmpty())
            foreach (var skinName in InitSkinList)
            {
                Skin skin = data.FindSkin(skinName);
                if (skin != null)
                    newSkin.AddSkin(skin);
            }

        if (!skinList.IsNullOrEmpty())
            foreach (var skinName in skinList)
            {
                if (Array.IndexOf(InitSkinList, skinName) == -1)
                {
                    Skin skin = data.FindSkin(skinName);
                    if (skin != null)
                        newSkin.AddSkin(skin);
                }
            }        

        _skel.skeleton.SetSkin(newSkin);
        _skel.skeleton.SetSlotsToSetupPose();
        Debug.Log("SetSkinList: " + string.Join(" - ", skinList));
    }
    public void RemoveSkinList(string[] skinList)
    {
        if (_skel == null)
            _skel = GetComponentInChildren<SkeletonAnimation>();
        Skin newSkin = new Skin("some special custom skin");
        SkeletonData data = _skel.skeletonDataAsset.GetSkeletonData(false);
        if (!InitSkinList.IsNullOrEmpty())
            foreach (var skinName in InitSkinList)
            {
                if (Array.IndexOf(skinList, skinName) == -1)
                {
                    Skin skin = data.FindSkin(skinName);
                    if (skin != null)
                        newSkin.AddSkin(skin);
                }
            }
        _skel.skeleton.SetSkin(newSkin);
        _skel.skeleton.SetSlotsToSetupPose();
    }
    public void RemoveSkin(string skinToRemove)
    {
        if (_skel == null)
            _skel = GetComponentInChildren<SkeletonAnimation>();
        Skin newSkin = new Skin("some special custom skin");
        SkeletonData data = _skel.skeletonDataAsset.GetSkeletonData(false);
        if (!InitSkinList.IsNullOrEmpty())
            foreach (var skinName in InitSkinList)
            {
                if (skinName != skinToRemove)
                {
                    Skin skin = data.FindSkin(skinName);
                    if (skin != null)
                    {
                        newSkin.AddSkin(skin);
                        Debug.Log("add skin: " + skinName);
                    }
                }
                else
                {
                    Debug.Log("Found RemoveSkin: " + skinToRemove);
                }
            }

        _skel.skeleton.SetSkin(newSkin);
        _skel.skeleton.SetSlotsToSetupPose();
    }
}
