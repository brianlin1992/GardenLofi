using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Builds the garden mascot's animation set (MASCOT_SYSTEM.md, sections 7 and 8) from the
/// PROTOFACTOR Ultimate Animation Collection, and the MageGirl prefab from the rigged DarkHairCharacter model.
/// Clips are copied out of the pack's FBX files into Animations/Mascot/ (so the pack's import
/// settings stay untouched), renamed to the doc's clip ids, and looped or trimmed as needed.
/// Rerun it any time: it overwrites everything it made.
/// </summary>
public static class MascotAnimationBuilder
{
    const string PackRoot = "Assets/PROTOFACTOR/UltimateAnimationCollection/Animations";
    const string OutDir = "Assets/_ChillLofi/Garden/Animations/Mascot";
    const string ControllerPath = OutDir + "/Mascot.controller";
    const string MaskPath = OutDir + "/MascotUpper.mask";
    const string PrefabPath = "Assets/_ChillLofi/Garden/Resources/Mascot/MageGirl.prefab";
    const string ConfigPath = "Assets/_ChillLofi/Garden/Resources/Mascot/MascotConfig.asset";
    const string BodyPrefab = "Assets/_ChillLofi/Models/DarkHairCharacter/DarkHairCharacter.fbx";
    const string GirlHairPrefab = "Assets/_ChillLofi/Garden/Resources/Mascot/WavyLob.fbx";
    const string WandPrefab = "Assets/Bitgem/D&D Heroes/Mage - Proto Series/Prefabs/wand.prefab";

    // Preserve the wand's garden size on the one-metre character.
    const float WandScale = 0.55f;

    enum Kind { Loop, OneShot }
    enum Layer { Base, Upper }

    class Entry
    {
        public string Id, Source; public Kind Kind; public Layer Layer;
        public float Speed = 1, TrimStart = -1, TrimEnd = -1;
        /// <summary>Body height comes from the clip (sit, crouch, lie). Off for hops: MascotMotor moves her up and down.</summary>
        public bool BakeY = true;
        public string Next; public float NextBlend = 0.25f; // where a one-shot or enter clip goes when it ends
        public Entry(string id, string source, Kind kind, Layer layer = Layer.Base) { Id = id; Source = source; Kind = kind; Layer = layer; }
    }

    // Source names are FBX file names without extension. "Protof-Actress@" files are the female set.
    static List<Entry> Entries() => new List<Entry>
    {
        // 7.1 Locomotion
        new Entry("Idle", "Protof-Actress@IdleNormal", Kind.Loop),
        new Entry("Walk", "Protof-Actress@WalkNormal", Kind.Loop),
        new Entry("Run", "Protof-Actress@JogNormal", Kind.Loop),
        new Entry("HopUp", "Protof-Actress@StepUpLeft", Kind.OneShot) { BakeY = false },
        new Entry("HopDown", "Protof-Actress@LandingLight", Kind.OneShot) { BakeY = false },
        // No teleport clip in the pack: a quick wand flourish, sped up. Code adds the spin, shrink and sparkles.
        new Entry("TeleportOut", "Humanoid@CastSpell6Wizard", Kind.OneShot) { Speed = 2f },
        new Entry("TeleportIn", "Humanoid@CastSpell6Wizard", Kind.OneShot) { Speed = 2f },
        new Entry("TurnLeft", "Protof-Actress@Turn90LeftNormal", Kind.OneShot),
        new Entry("TurnRight", "Protof-Actress@Turn90RightNormal", Kind.OneShot),

        // 7.2 Idle variations (no standing stretch in the pack: waking uses Nap_Exit)
        new Entry("Idle_LookAround", "Protof-Actress@IdleLookAroundNormal", Kind.OneShot),
        new Entry("Idle_Yawn", "Humanoid@IdleLookAroundScratchYawnUnarmed", Kind.OneShot) { TrimStart = 10.75f, TrimEnd = 13.5f },
        new Entry("Idle_Scratch", "Protof-Actress@IdleScratchNormal", Kind.OneShot),
        new Entry("Idle_CheckBook", "Protof-Actress@IdleCheckTimeContraposto_A", Kind.OneShot),
        new Entry("Idle_FootTap", "Humanoid@Idle1FootTap", Kind.OneShot),

        // 7.3 Activities
        new Entry("Sit_Enter", "Protof-Actress@IdleNormal", Kind.OneShot) { Next = "Sit_Loop", NextBlend = 0.5f },
        new Entry("Sit_Loop", "Humanoid@IdleSit2", Kind.Loop),
        new Entry("Sit_Exit", "Humanoid@IdleSit2", Kind.OneShot) { Next = "Idle", NextBlend = 0.5f },
        new Entry("Sit_Stretch", "Humanoid@IdleSit12Stretch", Kind.OneShot) { Next = "Sit_Loop" },
        new Entry("Sit_Yawn", "Humanoid@IdleSit13YawnA", Kind.OneShot) { Next = "Sit_Loop" },
        new Entry("SitRead_Loop", "Humanoid@IdleSitPhone", Kind.Loop),
        new Entry("Read_PageTurn", "Humanoid@IdleSitPhoneTextMessage", Kind.OneShot) { Next = "SitRead_Loop" },
        new Entry("SitTea_Loop", "Humanoid@IdleSit2TakeASip", Kind.Loop),
        new Entry("Crouch_Enter", "Protof-Actress@IdleNormalToCrouchIdle", Kind.OneShot) { Next = "Crouch_Loop" },
        new Entry("Crouch_Loop", "Protof-Actress@IdleLookAroundCrouch", Kind.Loop),
        new Entry("Crouch_Exit", "Protof-Actress@IdleCrouchToIdleNormal", Kind.OneShot),
        new Entry("Cast_Loop", "Humanoid@CastSpell3Wizard", Kind.Loop),
        new Entry("Nap_Enter", "Humanoid@StandToSleepCampfire", Kind.OneShot) { Next = "Nap_Loop" },
        new Entry("Nap_Loop", "Humanoid@IdleSleepCampfire", Kind.Loop),
        new Entry("Nap_Exit", "Humanoid@IdleSleepToStandCampfire", Kind.OneShot),
        new Entry("WarmHands_Loop", "Humanoid@IdleKneelCampfire", Kind.Loop),
        new Entry("SitByFire_Loop", "Humanoid@IdleSitCampfire", Kind.Loop),
        new Entry("SkipStone", "Humanoid@ThrowGrenadeUnarmed1", Kind.OneShot),

        // 7.4 Reactions. Jumps are full body; the rest play on the Upper layer.
        new Entry("React_Cheer", "Humanoid@Cheer14", Kind.OneShot),
        new Entry("React_Celebrate", "Humanoid@Cheer15", Kind.OneShot),
        new Entry("React_Clap", "Humanoid@Cheer3", Kind.OneShot, Layer.Upper) { Speed = 1.3f },
        new Entry("React_Surprised", "Humanoid@Idle1SurprisedA", Kind.OneShot, Layer.Upper),
        new Entry("React_Wave", "Humanoid@Idle1Wave", Kind.OneShot, Layer.Upper),
        new Entry("React_Point", "Humanoid@Idle1PointOut", Kind.OneShot, Layer.Upper),
        new Entry("React_Nod", "Humanoid@Idle1AgreeA", Kind.OneShot, Layer.Upper),
        new Entry("React_Oops", "Humanoid@Idle1Apologize", Kind.OneShot, Layer.Upper),
        new Entry("React_Giggle", "Humanoid@Idle1LaughA", Kind.OneShot, Layer.Upper),
        new Entry("React_WandFlick", "Humanoid@CastSpell6Wizard", Kind.OneShot, Layer.Upper) { Speed = 1.5f },
    };

    [MenuItem("ChillLofi/Garden/Build Mascot Animations")]
    public static void Build()
    {
        Directory.CreateDirectory(OutDir);
        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));

        var sources = IndexPackModels();
        var entries = Entries();
        var clips = new Dictionary<string, AnimationClip>();
        foreach (var e in entries)
        {
            if (!sources.TryGetValue(e.Source, out var src)) { Debug.LogError($"[Mascot] {e.Id}: source {e.Source} not found in {PackRoot}"); continue; }
            clips[e.Id] = CopyClip(src, e);
        }

        var mask = BuildUpperMask();
        BuildController(entries, clips, mask);
        BuildPrefab();
        // Tuning asset: created once, never overwritten (it holds hand-tuned values)
        if (AssetDatabase.LoadAssetAtPath<MascotConfig>(ConfigPath) == null)
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<MascotConfig>(), ConfigPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Mascot] Built {clips.Count} clips, {ControllerPath} and {PrefabPath}");
    }

    static Dictionary<string, string> IndexPackModels()
    {
        var map = new Dictionary<string, string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { PackRoot }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            map[Path.GetFileNameWithoutExtension(p)] = p;
        }
        return map;
    }

    static AnimationClip CopyClip(string fbxPath, Entry e)
    {
        var src = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
        bool trim = e.TrimStart >= 0;
        float t0 = trim ? e.TrimStart : 0, t1 = trim ? Mathf.Min(e.TrimEnd, src.length) : src.length;

        string path = $"{OutDir}/{e.Id}.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
        clip.ClearCurves();
        clip.frameRate = src.frameRate;

        foreach (var b in AnimationUtility.GetCurveBindings(src))
        {
            var curve = AnimationUtility.GetEditorCurve(src, b);
            if (trim) curve = Resample(curve, t0, t1, src.frameRate);
            AnimationUtility.SetEditorCurve(clip, b, curve);
        }

        // Keep the source's root settings, then: loop or not; body height comes from the clip
        // (sitting, crouching and lying need it); XZ travel and turning are left as root motion,
        // which the Animator discards because applyRootMotion is off (doc section 8).
        var s = AnimationUtility.GetAnimationClipSettings(src);
        s.startTime = 0; s.stopTime = t1 - t0;
        s.loopTime = e.Kind == Kind.Loop;
        s.loopBlend = false;
        s.loopBlendPositionY = e.BakeY; s.keepOriginalPositionY = true;
        s.loopBlendPositionXZ = false;
        s.loopBlendOrientation = false;
        AnimationUtility.SetAnimationClipSettings(clip, s);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    static AnimationCurve Resample(AnimationCurve c, float t0, float t1, float fps)
    {
        var keys = new List<Keyframe>();
        float step = 1f / Mathf.Max(fps, 30f);
        for (float t = t0; t < t1 + step * 0.5f; t += step)
            keys.Add(new Keyframe(Mathf.Min(t, t1) - t0, c.Evaluate(Mathf.Min(t, t1))));
        var r = new AnimationCurve(keys.ToArray());
        for (int i = 0; i < r.length; i++) AnimationUtility.SetKeyLeftTangentMode(r, i, AnimationUtility.TangentMode.ClampedAuto);
        for (int i = 0; i < r.length; i++) AnimationUtility.SetKeyRightTangentMode(r, i, AnimationUtility.TangentMode.ClampedAuto);
        return r;
    }

    static AvatarMask BuildUpperMask()
    {
        var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(MaskPath);
        if (mask == null) { mask = new AvatarMask(); AssetDatabase.CreateAsset(mask, MaskPath); }
        for (var p = AvatarMaskBodyPart.Root; p < AvatarMaskBodyPart.LastBodyPart; p++)
        {
            bool upper = p == AvatarMaskBodyPart.Body || p == AvatarMaskBodyPart.Head
                || p == AvatarMaskBodyPart.LeftArm || p == AvatarMaskBodyPart.RightArm
                || p == AvatarMaskBodyPart.LeftFingers || p == AvatarMaskBodyPart.RightFingers
                || p == AvatarMaskBodyPart.LeftHandIK || p == AvatarMaskBodyPart.RightHandIK;
            mask.SetHumanoidBodyPartActive(p, upper);
        }
        EditorUtility.SetDirty(mask);
        return mask;
    }

    static void BuildController(List<Entry> entries, Dictionary<string, AnimationClip> clips, AvatarMask mask)
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter("WalkSpeed", AnimatorControllerParameterType.Float);
        var ps = ctrl.parameters; ps[0].defaultFloat = 1; ctrl.parameters = ps;

        // Base layer (created with the controller)
        var layers = ctrl.layers;
        layers[0].name = "Base";
        layers[0].iKPass = true; // MascotLook: head look-at in OnAnimatorIK
        ctrl.layers = layers;

        ctrl.AddLayer(new AnimatorControllerLayer
        {
            name = "Upper",
            stateMachine = new AnimatorStateMachine { name = "Upper", hideFlags = HideFlags.HideInHierarchy },
            avatarMask = mask,
            blendingMode = AnimatorLayerBlendingMode.Override,
            defaultWeight = 0, // MascotAnimator fades it to 1 for a reaction, then back to 0
            iKPass = true,     // hand IK for React_Point
        });
        AssetDatabase.AddObjectToAsset(ctrl.layers[1].stateMachine, ctrl);

        var baseSm = ctrl.layers[0].stateMachine;
        var upperSm = ctrl.layers[1].stateMachine;
        var empty = upperSm.AddState("Empty", new Vector3(300, -100));
        upperSm.defaultState = empty;

        var states = new Dictionary<string, AnimatorState>();
        int row = 0, urow = 0;
        foreach (var e in entries)
        {
            if (!clips.TryGetValue(e.Id, out var clip)) continue;
            bool upper = e.Layer == Layer.Upper;
            var sm = upper ? upperSm : baseSm;
            var pos = upper ? new Vector3(550, urow++ * 55 - 100) : new Vector3(300 + (row / 18) * 250, (row++ % 18) * 55);
            var st = sm.AddState(e.Id, pos);
            st.motion = clip;
            st.speed = e.Speed;
            st.writeDefaultValues = false;
            if (e.Id == "Walk" || e.Id == "Run") { st.speedParameterActive = true; st.speedParameter = "WalkSpeed"; }
            states[(upper ? "U:" : "B:") + e.Id] = st;
        }
        empty.writeDefaultValues = false;
        baseSm.defaultState = states["B:Idle"];

        // Exit-time chains only (doc section 8): one-shots return to Idle (Base) or Empty (Upper).
        foreach (var e in entries)
        {
            if (e.Kind != Kind.OneShot || !clips.ContainsKey(e.Id)) continue;
            bool upper = e.Layer == Layer.Upper;
            var from = states[(upper ? "U:" : "B:") + e.Id];
            var to = upper ? empty : states["B:" + (e.Next ?? "Idle")];
            float len = clips[e.Id].length / Mathf.Max(0.01f, e.Speed);
            var tr = from.AddTransition(to);
            tr.hasExitTime = true;
            tr.hasFixedDuration = true;
            tr.duration = e.NextBlend;
            // Sit_Enter / Sit_Exit have no real clip: start blending almost at once.
            bool blendOnly = e.Id == "Sit_Enter" || e.Id == "Sit_Exit";
            tr.exitTime = blendOnly ? 0.01f : Mathf.Clamp01(1f - e.NextBlend / Mathf.Max(len, 0.01f));
        }
        EditorUtility.SetDirty(ctrl);
    }

    static void BuildPrefab()
    {
        var body = AssetDatabase.LoadAssetAtPath<GameObject>(BodyPrefab);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(body);
        try
        {
            go.name = "MageGirl";

            var anim = go.GetComponent<Animator>();
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            var hair = head.Find("Hair");
            var lobAsset = AssetDatabase.LoadAssetAtPath<GameObject>(GirlHairPrefab);
            var lob = (GameObject)PrefabUtility.InstantiatePrefab(lobAsset, head);
            lob.transform.SetLocalPositionAndRotation(hair.localPosition, hair.localRotation);
            lob.transform.localScale = hair.localScale;
            lob.SetActive(false);

            AttachWand(anim);
            go.AddComponent<MascotController>();
            PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        }
        finally { Object.DestroyImmediate(go); }
    }

    /// <summary>
    /// Puts the Mage pack's wand in her right fist. In the bind (T) pose the fingers point along
    /// the arm and a held rod runs front to back, so the wand's long axis (mesh Y) goes along the
    /// character's forward, gripped a third of the way up.
    /// </summary>
    static void AttachWand(Animator anim)
    {
        var hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
        var root = anim.transform;

        var socket = new GameObject("WandSocket").transform;
        socket.SetParent(hand, false);
        // The hand bone starts at the wrist. Place the grip in the palm.
        socket.localPosition = new Vector3(0.04f, 0f, 0.004f);
        socket.localScale = Vector3.one * WandScale;
        socket.rotation = Quaternion.LookRotation(root.up, root.forward); // socket +Y = character forward

        var wandAsset = AssetDatabase.LoadAssetAtPath<GameObject>(WandPrefab);
        var wand = (GameObject)PrefabUtility.InstantiatePrefab(wandAsset, socket);
        wand.name = "Wand";
        wand.transform.localRotation = Quaternion.identity;
        // wand mesh is centred, 0.68 m long on Y: hold it a third of the way from the bottom
        var mf = wand.GetComponentInChildren<MeshFilter>();
        Vector3 meshOffset = mf.transform == wand.transform ? Vector3.zero : mf.transform.localPosition;
        float half = mf.sharedMesh.bounds.extents.y;
        wand.transform.localPosition = -meshOffset + new Vector3(0, half * 0.33f, 0) - mf.sharedMesh.bounds.center;
        wand.transform.localScale = Vector3.one;
        foreach (var c in wand.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c); // clicks go through her
    }
}
