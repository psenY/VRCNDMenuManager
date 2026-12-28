using System;
using System.Collections.Generic;
using UnityEngine;
using Custom.NDMenuManager.Editor.Core;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Editor.Generators
{
    public static class AnimationGenerator
    {
        public static string GetRelativePath(Transform root, Transform target)
        {
            if (target == null || root == null) return "";
            if (target == root) return "";
            if (!target.IsChildOf(root)) return "";

            var path = target.name;
            var parent = target.parent;
            while (parent != null && parent != root)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }
            return path;
        }

        public static void CreateToggleClips(
            Transform avatarRoot,
            NDToggleItem toggle,
            out AnimationClip offClip,
            out AnimationClip onClip,
            Action<AnimationClip> onClipCreated = null)
        {
            string safeLabel = string.IsNullOrEmpty(toggle.MenuName) ? toggle.name : toggle.MenuName;
            offClip = new AnimationClip { name = $"{safeLabel}_Off" };
            onClip = new AnimationClip { name = $"{safeLabel}_On" };

            if (toggle.objectTargets != null)
            {
                foreach (var target in toggle.objectTargets)
                {
                    if (target == null || target.targetObject == null) continue;
                    if (!TryGetValidPath(avatarRoot, target.targetObject.transform, toggle, out var relativePath)) continue;

                    float offValue = target.activeWhenOn ? 0f : 1f;
                    float onValue = target.activeWhenOn ? 1f : 0f;

                    SetConstantCurve(offClip, relativePath, typeof(GameObject), "m_IsActive", offValue);
                    SetConstantCurve(onClip, relativePath, typeof(GameObject), "m_IsActive", onValue);
                }
            }

            if (toggle.blendShapeTargets != null)
            {
                foreach (var target in toggle.blendShapeTargets)
                {
                    if (target == null || target.skinnedMeshRenderer == null || string.IsNullOrEmpty(target.blendShapeName)) continue;
                    if (!TryGetValidPath(avatarRoot, target.skinnedMeshRenderer.transform, toggle, out var relativePath)) continue;

                    var property = $"blendShape.{target.blendShapeName}";
                    SetConstantCurve(offClip, relativePath, typeof(SkinnedMeshRenderer), property, target.valueWhenOff);
                    SetConstantCurve(onClip, relativePath, typeof(SkinnedMeshRenderer), property, target.valueWhenOn);
                }
            }

            if (toggle.materialTargets != null)
            {
                foreach (var target in toggle.materialTargets)
                {
                    if (target == null || target.renderer == null || string.IsNullOrEmpty(target.propertyName)) continue;
                    if (!TryGetValidPath(avatarRoot, target.renderer.transform, toggle, out var relativePath)) continue;
                    WarnIfNonZeroMaterialSlot(target.materialIndex, target.propertyName, toggle);

                    var property = $"material.{target.propertyName}";
                    SetConstantCurve(offClip, relativePath, target.renderer.GetType(), property, target.valueWhenOff);
                    SetConstantCurve(onClip, relativePath, target.renderer.GetType(), property, target.valueWhenOn);
                }
            }

            onClipCreated?.Invoke(offClip);
            onClipCreated?.Invoke(onClip);
        }

        public static void CreateSharedIntGroupClips(
            Transform avatarRoot,
            string groupName,
            List<NDToggleItem> toggles,
            out AnimationClip allOffClip,
            out List<(int val, string name, AnimationClip clip)> stateClips,
            Action<AnimationClip> onClipCreated = null)
        {
            allOffClip = new AnimationClip { name = $"{groupName}_AllOff" };
            stateClips = new List<(int val, string name, AnimationClip clip)>();

            var allObjects = new HashSet<GameObject>();
            var allBlendShapes = new Dictionary<(Transform smrTransform, string shapeName), float>();
            var allMaterials = new Dictionary<(Transform rendTransform, string propName, Type rendType), float>();

            foreach (var toggle in toggles)
            {
                if (toggle == null) continue;

                if (toggle.objectTargets != null)
                {
                    foreach (var obj in toggle.objectTargets)
                    {
                        if (obj != null && obj.targetObject != null && IsInsideAvatar(avatarRoot, obj.targetObject.transform, toggle))
                            allObjects.Add(obj.targetObject);
                    }
                }

                if (toggle.blendShapeTargets != null)
                {
                    foreach (var bs in toggle.blendShapeTargets)
                    {
                        if (bs != null && bs.skinnedMeshRenderer != null && !string.IsNullOrEmpty(bs.blendShapeName) &&
                            IsInsideAvatar(avatarRoot, bs.skinnedMeshRenderer.transform, toggle))
                        {
                            var key = (bs.skinnedMeshRenderer.transform, bs.blendShapeName);
                            if (allBlendShapes.TryGetValue(key, out float prevOff) && !Mathf.Approximately(prevOff, bs.valueWhenOff))
                            {
                                NDMenuErrorReporter.ReportWarning(
                                    "Conflicting BlendShape off-value",
                                    $"Shared Int group '{groupName}' has conflicting valueWhenOff ({prevOff} vs {bs.valueWhenOff}) for '{bs.blendShapeName}' on '{bs.skinnedMeshRenderer.name}'. Keeping {prevOff}.",
                                    toggle);
                            }
                            else
                            {
                                allBlendShapes[key] = bs.valueWhenOff;
                            }
                        }
                    }
                }

                if (toggle.materialTargets != null)
                {
                    foreach (var mat in toggle.materialTargets)
                    {
                        if (mat != null && mat.renderer != null && !string.IsNullOrEmpty(mat.propertyName) &&
                            IsInsideAvatar(avatarRoot, mat.renderer.transform, toggle))
                        {
                            WarnIfNonZeroMaterialSlot(mat.materialIndex, mat.propertyName, toggle);
                            var key = (mat.renderer.transform, mat.propertyName, mat.renderer.GetType());
                            if (allMaterials.TryGetValue(key, out float prevOff) && !Mathf.Approximately(prevOff, mat.valueWhenOff))
                            {
                                NDMenuErrorReporter.ReportWarning(
                                    "Conflicting material off-value",
                                    $"Shared Int group '{groupName}' has conflicting valueWhenOff ({prevOff} vs {mat.valueWhenOff}) for '{mat.propertyName}' on '{mat.renderer.name}'. Keeping {prevOff}.",
                                    toggle);
                            }
                            else
                            {
                                allMaterials[key] = mat.valueWhenOff;
                            }
                        }
                    }
                }
            }

            // State 0: All Off
            foreach (var go in allObjects)
            {
                var path = GetRelativePath(avatarRoot, go.transform);
                SetConstantCurve(allOffClip, path, typeof(GameObject), "m_IsActive", 0f);
            }
            foreach (var kvp in allBlendShapes)
            {
                var path = GetRelativePath(avatarRoot, kvp.Key.smrTransform);
                SetConstantCurve(allOffClip, path, typeof(SkinnedMeshRenderer), $"blendShape.{kvp.Key.shapeName}", kvp.Value);
            }
            foreach (var kvp in allMaterials)
            {
                var path = GetRelativePath(avatarRoot, kvp.Key.rendTransform);
                SetConstantCurve(allOffClip, path, kvp.Key.rendType, $"material.{kvp.Key.propName}", kvp.Value);
            }
            onClipCreated?.Invoke(allOffClip);

            // Active state clip per outfit toggle
            foreach (var activeToggle in toggles)
            {
                if (activeToggle == null) continue;
                var clip = new AnimationClip { name = $"{groupName}_{activeToggle.MenuName}_On" };

                var activeObjDict = new Dictionary<GameObject, float>();
                if (activeToggle.objectTargets != null)
                {
                    foreach (var t in activeToggle.objectTargets)
                    {
                        if (t != null && t.targetObject != null && allObjects.Contains(t.targetObject))
                            activeObjDict[t.targetObject] = t.activeWhenOn ? 1f : 0f;
                    }
                }

                foreach (var go in allObjects)
                {
                    var path = GetRelativePath(avatarRoot, go.transform);
                    float val = activeObjDict.TryGetValue(go, out float v) ? v : 0f;
                    SetConstantCurve(clip, path, typeof(GameObject), "m_IsActive", val);
                }

                var activeBsDict = new Dictionary<(Transform, string), float>();
                if (activeToggle.blendShapeTargets != null)
                {
                    foreach (var bs in activeToggle.blendShapeTargets)
                    {
                        if (bs != null && bs.skinnedMeshRenderer != null && !string.IsNullOrEmpty(bs.blendShapeName))
                            activeBsDict[(bs.skinnedMeshRenderer.transform, bs.blendShapeName)] = bs.valueWhenOn;
                    }
                }

                foreach (var kvp in allBlendShapes)
                {
                    var path = GetRelativePath(avatarRoot, kvp.Key.smrTransform);
                    float val = activeBsDict.TryGetValue(kvp.Key, out float v) ? v : kvp.Value;
                    SetConstantCurve(clip, path, typeof(SkinnedMeshRenderer), $"blendShape.{kvp.Key.shapeName}", val);
                }

                var activeMatDict = new Dictionary<(Transform, string, Type), float>();
                if (activeToggle.materialTargets != null)
                {
                    foreach (var mat in activeToggle.materialTargets)
                    {
                        if (mat != null && mat.renderer != null && !string.IsNullOrEmpty(mat.propertyName))
                            activeMatDict[(mat.renderer.transform, mat.propertyName, mat.renderer.GetType())] = mat.valueWhenOn;
                    }
                }

                foreach (var kvp in allMaterials)
                {
                    var path = GetRelativePath(avatarRoot, kvp.Key.rendTransform);
                    float val = activeMatDict.TryGetValue(kvp.Key, out float v) ? v : kvp.Value;
                    SetConstantCurve(clip, path, kvp.Key.rendType, $"material.{kvp.Key.propName}", val);
                }

                onClipCreated?.Invoke(clip);
                stateClips.Add((activeToggle.ParameterValue, activeToggle.MenuName, clip));
            }
        }

        public static List<AnimationClip> CreateToggleGroupClips(
            Transform avatarRoot,
            NDToggleGroup group,
            Action<AnimationClip> onClipCreated = null)
        {
            var clips = new List<AnimationClip>();
            if (group == null || group.options == null) return clips;

            if (group.options.Count > AvatarParameterPolicy.MaxIntOptionCount)
            {
                NDMenuErrorReporter.ReportError(
                    "ToggleGroup exceeds Int limit",
                    $"ToggleGroup '{group.MenuName}' has {group.options.Count} options, exceeding VRChat's 8-bit Int limit of {AvatarParameterPolicy.MaxIntOptionCount}. Only the first {AvatarParameterPolicy.MaxIntOptionCount} options will be generated.",
                    group);
            }

            int optionCount = Mathf.Min(group.options.Count, AvatarParameterPolicy.MaxIntOptionCount);

            if (group.AllowAllOff)
            {
                // Index 0 = All Off
                var offClip = BuildToggleGroupStateClip(avatarRoot, group, optionCount, -1, $"{group.MenuName}_AllOff");
                onClipCreated?.Invoke(offClip);
                clips.Add(offClip);
            }

            for (int i = 0; i < optionCount; i++)
            {
                var option = group.options[i];
                string optName = option != null && !string.IsNullOrEmpty(option.optionName) ? option.optionName : $"Option_{i}";
                var clip = BuildToggleGroupStateClip(avatarRoot, group, optionCount, i, $"{group.MenuName}_Option_{i}_{optName}");
                onClipCreated?.Invoke(clip);
                clips.Add(clip);
            }

            return clips;
        }

        private static AnimationClip BuildToggleGroupStateClip(
            Transform avatarRoot,
            NDToggleGroup group,
            int optionCount,
            int activeIndex,
            string clipName)
        {
            var clip = new AnimationClip { name = clipName };

            for (int j = 0; j < optionCount; j++)
            {
                var opt = group.options[j];
                if (opt == null) continue;
                bool isCurrent = (j == activeIndex);

                if (opt.objectTargets != null)
                {
                    foreach (var target in opt.objectTargets)
                    {
                        if (target == null || target.targetObject == null) continue;
                        if (!TryGetValidPath(avatarRoot, target.targetObject.transform, group, out var relativePath)) continue;
                        float val = isCurrent ? (target.activeWhenOn ? 1f : 0f) : (target.activeWhenOn ? 0f : 1f);
                        SetConstantCurve(clip, relativePath, typeof(GameObject), "m_IsActive", val);
                    }
                }

                if (opt.blendShapeTargets != null)
                {
                    foreach (var target in opt.blendShapeTargets)
                    {
                        if (target == null || target.skinnedMeshRenderer == null || string.IsNullOrEmpty(target.blendShapeName)) continue;
                        if (!TryGetValidPath(avatarRoot, target.skinnedMeshRenderer.transform, group, out var relativePath)) continue;
                        float val = isCurrent ? target.valueWhenOn : target.valueWhenOff;
                        SetConstantCurve(clip, relativePath, typeof(SkinnedMeshRenderer), $"blendShape.{target.blendShapeName}", val);
                    }
                }
            }

            return clip;
        }

        public static void CreateRadialPuppetClips(
            Transform avatarRoot,
            NDRadialPuppet puppet,
            out AnimationClip minClip,
            out AnimationClip maxClip,
            Action<AnimationClip> onClipCreated = null)
        {
            string safeLabel = string.IsNullOrEmpty(puppet.MenuName) ? puppet.name : puppet.MenuName;
            minClip = new AnimationClip { name = $"{safeLabel}_Min" };
            maxClip = new AnimationClip { name = $"{safeLabel}_Max" };

            if (puppet.blendShapeTargets != null)
            {
                foreach (var target in puppet.blendShapeTargets)
                {
                    if (target == null || target.skinnedMeshRenderer == null || string.IsNullOrEmpty(target.blendShapeName)) continue;
                    if (!TryGetValidPath(avatarRoot, target.skinnedMeshRenderer.transform, puppet, out var relativePath)) continue;

                    var property = $"blendShape.{target.blendShapeName}";
                    SetConstantCurve(minClip, relativePath, typeof(SkinnedMeshRenderer), property, target.minValue);
                    SetConstantCurve(maxClip, relativePath, typeof(SkinnedMeshRenderer), property, target.maxValue);
                }
            }

            if (puppet.materialTargets != null)
            {
                foreach (var target in puppet.materialTargets)
                {
                    if (target == null || target.renderer == null || string.IsNullOrEmpty(target.propertyName)) continue;
                    if (!TryGetValidPath(avatarRoot, target.renderer.transform, puppet, out var relativePath)) continue;
                    WarnIfNonZeroMaterialSlot(target.materialIndex, target.propertyName, puppet);

                    var property = $"material.{target.propertyName}";
                    SetConstantCurve(minClip, relativePath, target.renderer.GetType(), property, target.minValue);
                    SetConstantCurve(maxClip, relativePath, target.renderer.GetType(), property, target.maxValue);
                }
            }

            onClipCreated?.Invoke(minClip);
            onClipCreated?.Invoke(maxClip);
        }

        private static bool IsInsideAvatar(Transform avatarRoot, Transform target, UnityEngine.Object context)
        {
            if (avatarRoot == null || target == null) return false;
            if (target == avatarRoot || target.IsChildOf(avatarRoot)) return true;

            NDMenuErrorReporter.ReportWarning(
                "Target outside avatar hierarchy",
                $"Target '{target.name}' is outside avatar root '{avatarRoot.name}' and will be skipped.",
                context);
            return false;
        }

        private static bool TryGetValidPath(Transform avatarRoot, Transform target, UnityEngine.Object context, out string path)
        {
            path = "";
            if (!IsInsideAvatar(avatarRoot, target, context)) return false;
            path = GetRelativePath(avatarRoot, target);
            return true;
        }

        private static void WarnIfNonZeroMaterialSlot(int materialIndex, string propName, UnityEngine.Object context)
        {
            if (materialIndex > 0)
            {
                NDMenuErrorReporter.ReportWarning(
                    "Material slot index > 0",
                    $"Unity animation curves using 'material.{propName}' target slot 0 (or shared material). Slot index {materialIndex} cannot be targeted individually by standard material curves.",
                    context);
            }
        }

        private static void SetConstantCurve(AnimationClip clip, string path, Type type, string propertyName, float value)
        {
            var curve = AnimationCurve.Constant(0f, 1f / 60f, value);
            clip.SetCurve(path, type, propertyName, curve);
        }
    }
}
