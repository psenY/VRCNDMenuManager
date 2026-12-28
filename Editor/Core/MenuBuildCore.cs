using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Custom.NDMenuManager.Editor.Generators;
using Custom.NDMenuManager.Runtime;
using Object = UnityEngine.Object;

namespace Custom.NDMenuManager.Editor.Core
{
    public sealed class MenuBuildOptions
    {
        public bool StripSourceComponents = true;
        public bool UseNdmfErrorReport = true;
        public bool ScrubOrphanedParameters = false;
        public bool PromoteConflictingParameters = true;
        public Action<Object, Object> OnObjectReplaced;
        public Action<Object> OnAssetCreated;
    }

    public sealed class MenuBuildSummary
    {
        public int ComponentCount;
        public int MergedFolderCount;
        public int CreatedPageCount;
        public int SanitizedRepairCount;
        public WriteDefaultsAnalysis WriteDefaults;
        public AnimatorController FxController;
        public VRCExpressionsMenu RootMenu;
        public VRCExpressionParameters ExpressionParameters;
        public readonly List<AnimationClip> CreatedClips = new List<AnimationClip>();
        public readonly List<VRCExpressionsMenu> CreatedMenus = new List<VRCExpressionsMenu>();
    }

    /// <summary>
    /// Shared non-destructive build pipeline used by both NDMenuBuildPass (NDMF) and AssetBaker
    /// (Manual Bake to disk), guaranteeing identical output across both workflows.
    /// </summary>
    public static class MenuBuildCore
    {
        public static MenuBuildSummary Execute(VRCAvatarDescriptor descriptor, MenuBuildOptions options = null)
        {
            var summary = new MenuBuildSummary();
            if (descriptor == null) return summary;

            options = options ?? new MenuBuildOptions();
            var avatarRoot = descriptor.gameObject;

            var toggleItems = avatarRoot.GetComponentsInChildren<NDToggleItem>(true);
            var toggleGroups = avatarRoot.GetComponentsInChildren<NDToggleGroup>(true);
            var radialPuppets = avatarRoot.GetComponentsInChildren<NDRadialPuppet>(true);
            var subMenus = avatarRoot.GetComponentsInChildren<NDSubMenu>(true);
            var menuRoots = avatarRoot.GetComponentsInChildren<NDMenuRoot>(true);

            int totalComponents = toggleItems.Length + toggleGroups.Length + radialPuppets.Length + subMenus.Length;
            summary.ComponentCount = totalComponents;
            if (totalComponents == 0) return summary;

            var rootConfig = menuRoots.FirstOrDefault(r => r != null);
            bool overrideOriginal = rootConfig != null && rootConfig.overrideOriginalMenu;
            string rootPrefix = rootConfig != null ? rootConfig.rootMenuPrefix : "";
            bool autoSplit = rootConfig == null || rootConfig.autoSplitLargeMenus;
            bool autoBucket = rootConfig == null || rootConfig.autoBucketLargeMenus;
            int bucketThreshold = rootConfig != null ? Mathf.Max(9, rootConfig.bucketThreshold) : MenuPager.DefaultBucketThreshold;
            WriteDefaultsMode wdMode = rootConfig != null ? rootConfig.writeDefaultsMode : WriteDefaultsMode.Auto;

            // 1. Detect Write Defaults from the avatar's existing FX controller BEFORE mutating it
            summary.WriteDefaults = WriteDefaultsDetector.Analyze(descriptor, wdMode);
            if (summary.WriteDefaults.hasMixedStates && wdMode == WriteDefaultsMode.Auto)
            {
                NDMenuErrorReporter.ReportWarning(
                    "Mixed Write Defaults detected",
                    summary.WriteDefaults.summary + ". Consider setting WriteDefaultsMode on NDMenuRoot if needed.",
                    rootConfig != null ? (Object)rootConfig : descriptor,
                    options.UseNdmfErrorReport);
            }
            bool wd = summary.WriteDefaults.resolvedWriteDefaults;

            void NotifyAsset(Object asset)
            {
                if (asset == null) return;
                if (asset is AnimationClip clip) summary.CreatedClips.Add(clip);
                else if (asset is VRCExpressionsMenu menu) summary.CreatedMenus.Add(menu);
                options.OnAssetCreated?.Invoke(asset);
            }

            // 2. Non-destructively clone FX Controller, Expressions Menu (DEEP!), and Expression Parameters
            var fxController = EnsureFXAnimatorController(descriptor, options.OnObjectReplaced, NotifyAsset);
            var (expressionsMenu, expressionParameters) = EnsureExpressionsAssets(
                descriptor, overrideOriginal, options.OnObjectReplaced, NotifyAsset);

            summary.FxController = fxController;
            summary.RootMenu = expressionsMenu;
            summary.ExpressionParameters = expressionParameters;

            using (var orderContext = new MenuOrderContext())
            {
                // Optional root menu prefix (normalized multi-segment folder path)
                var effectiveRootMenu = expressionsMenu;
                if (!string.IsNullOrWhiteSpace(rootPrefix))
                {
                    effectiveRootMenu = MenuFolders.GetOrCreatePath(
                        expressionsMenu, rootPrefix, null, 0, rootConfig, out int prefixReused, orderContext, NotifyAsset);
                    summary.MergedFolderCount += prefixReused;
                }

                // 3. Map submenus hierarchically from root to leaves (supports slash-separated paths & merging)
                var subMenuMap = new Dictionary<NDSubMenu, VRCExpressionsMenu>();
                var explicitOwnerMap = new Dictionary<MonoBehaviour, NDSubMenu>();
                var orderedSubMenus = subMenus
                    .Where(sm => sm != null)
                    .OrderBy(sm => GetHierarchyDepth(sm.transform))
                    .ToList();

                foreach (var sm in orderedSubMenus)
                {
                    var parentMenu = FindParentMenu(sm.transform, subMenuMap, explicitOwnerMap, effectiveRootMenu);
                    var vrcSubMenu = MenuFolders.GetOrCreatePath(
                        parentMenu, sm.MenuName, sm.Icon, sm.OrderIndex, sm, out int reusedCount, orderContext, NotifyAsset);
                    summary.MergedFolderCount += reusedCount;
                    subMenuMap[sm] = vrcSubMenu;

                    if (sm.explicitMenuItems != null)
                    {
                        foreach (var explicitItem in sm.explicitMenuItems)
                        {
                            if (explicitItem != null && !explicitOwnerMap.ContainsKey(explicitItem))
                                explicitOwnerMap[explicitItem] = sm;
                        }
                    }
                }

                if (summary.MergedFolderCount > 0)
                {
                    NDMenuErrorReporter.ReportInfo(
                        "Merged duplicate folders",
                        $"Merged {summary.MergedFolderCount} sub-menu folder segment(s) sharing the same normalized name under the same parent.",
                        rootConfig != null ? (Object)rootConfig : descriptor,
                        options.UseNdmfErrorReport);
                }

                // 4. Partition Toggle Items into shared Int groups vs standard Bool toggles
                var standardToggles = new List<NDToggleItem>();
                var intToggleGroups = new Dictionary<string, List<NDToggleItem>>(StringComparer.Ordinal);

                foreach (var toggle in toggleItems)
                {
                    if (toggle == null) continue;
                    if (toggle.UseIntParameter)
                    {
                        string pName = AvatarParameterPolicy.NormalizeParameterName(toggle.ParameterName, "Wardrobe_Select");
                        if (!intToggleGroups.TryGetValue(pName, out var list))
                        {
                            list = new List<NDToggleItem>();
                            intToggleGroups[pName] = list;
                        }
                        list.Add(toggle);
                    }
                    else
                    {
                        standardToggles.Add(toggle);
                    }
                }

                // 5. Process Shared Int Toggles
                foreach (var kvp in intToggleGroups)
                {
                    string paramName = kvp.Key;
                    var groupToggles = kvp.Value;

                    int defaultVal = 0;
                    int defaultClaimCount = 0;
                    bool saved = groupToggles.Any(t => t.Saved);
                    bool synced = groupToggles.Any(t => t.Synced);
                    bool allowAllOff = groupToggles.Any(t => t.AllowAllOff);

                    if (groupToggles.Count > AvatarParameterPolicy.MaxIntOptionCount)
                    {
                        NDMenuErrorReporter.ReportError(
                            "Shared Int group exceeds 255 items",
                            $"Parameter '{paramName}' has {groupToggles.Count} toggles, exceeding VRChat's 8-bit Int capacity of {AvatarParameterPolicy.MaxIntOptionCount}.",
                            groupToggles[0],
                            options.UseNdmfErrorReport);
                    }

                    bool hasMixedSync = groupToggles.Any(t => t.Synced != synced);
                    bool hasMixedSaved = groupToggles.Any(t => t.Saved != saved);
                    if (hasMixedSync || hasMixedSaved)
                    {
                        NDMenuErrorReporter.ReportWarning(
                            "Mixed flags in shared Int group",
                            $"Toggles sharing Int parameter '{paramName}' have conflicting Saved/Synced flags; resolved to saved={saved}, synced={synced}.",
                            groupToggles[0],
                            options.UseNdmfErrorReport);
                    }

                    var seenSlotValues = new HashSet<int>();
                    foreach (var toggle in groupToggles)
                    {
                        if (toggle.DefaultValue)
                        {
                            defaultClaimCount++;
                            if (defaultClaimCount == 1)
                            {
                                defaultVal = toggle.ParameterValue;
                            }
                            else
                            {
                                NDMenuErrorReporter.ReportWarning(
                                    "Multiple default entries in Int group",
                                    $"Shared Int parameter '{paramName}' has multiple toggles with Default On (including '{toggle.MenuName}'). Keeping value {defaultVal}.",
                                    toggle,
                                    options.UseNdmfErrorReport);
                            }
                        }

                        if (!seenSlotValues.Add(toggle.ParameterValue))
                        {
                            NDMenuErrorReporter.ReportWarning(
                                "Duplicate Int slot value",
                                $"Shared Int parameter '{paramName}' has duplicate slot value {toggle.ParameterValue} on '{toggle.MenuName}'.",
                                toggle,
                                options.UseNdmfErrorReport);
                        }

                        var targetMenu = FindParentMenu(toggle.transform, subMenuMap, explicitOwnerMap, effectiveRootMenu, toggle);
                        MenuMerger.AddToggleControl(targetMenu, toggle, true, orderContext);
                    }

                    AnimationGenerator.CreateSharedIntGroupClips(
                        avatarRoot.transform,
                        paramName,
                        groupToggles,
                        out var allOffClip,
                        out var states,
                        NotifyAsset);

                    ParameterMerger.Add(
                        expressionParameters,
                        paramName,
                        VRCExpressionParameters.ValueType.Int,
                        defaultVal,
                        saved,
                        synced,
                        groupToggles[0],
                        options.PromoteConflictingParameters);

                    ControllerGenerator.AddSharedIntToggleLayer(
                        fxController, paramName, defaultVal, allOffClip, states, allowAllOff, wd, NotifyAsset);
                }

                // 6. Process Standard Bool Toggles
                foreach (var toggle in standardToggles)
                {
                    AnimationGenerator.CreateToggleClips(avatarRoot.transform, toggle, out var offClip, out var onClip, NotifyAsset);
                    ControllerGenerator.AddToggleLayer(fxController, toggle, offClip, onClip, wd, NotifyAsset);

                    string paramName = AvatarParameterPolicy.NormalizeParameterName(
                        string.IsNullOrEmpty(toggle.ParameterName) ? toggle.MenuName : toggle.ParameterName, "Toggle");
                    ParameterMerger.Add(
                        expressionParameters,
                        paramName,
                        VRCExpressionParameters.ValueType.Bool,
                        toggle.DefaultValue ? 1f : 0f,
                        toggle.Saved,
                        toggle.Synced,
                        toggle,
                        options.PromoteConflictingParameters);

                    var targetMenu = FindParentMenu(toggle.transform, subMenuMap, explicitOwnerMap, effectiveRootMenu, toggle);
                    MenuMerger.AddToggleControl(targetMenu, toggle, false, orderContext);
                }

                // 7. Process Toggle Groups (radio outfit groups)
                foreach (var group in toggleGroups)
                {
                    if (group == null) continue;

                    var optionClips = AnimationGenerator.CreateToggleGroupClips(avatarRoot.transform, group, NotifyAsset);
                    ControllerGenerator.AddToggleGroupLayer(fxController, group, optionClips, wd, NotifyAsset);

                    string paramName = AvatarParameterPolicy.NormalizeParameterName(
                        string.IsNullOrEmpty(group.ParameterName) ? group.MenuName : group.ParameterName, "Group");
                    int defaultVal = optionClips.Count > 0 ? Mathf.Clamp(group.DefaultIndex, 0, optionClips.Count - 1) : 0;
                    ParameterMerger.Add(
                        expressionParameters,
                        paramName,
                        VRCExpressionParameters.ValueType.Int,
                        defaultVal,
                        group.Saved,
                        group.Synced,
                        group,
                        options.PromoteConflictingParameters);

                    var targetMenu = FindParentMenu(group.transform, subMenuMap, explicitOwnerMap, effectiveRootMenu, group);
                    MenuMerger.AddToggleGroupControl(targetMenu, group, orderContext, NotifyAsset);
                }

                // 8. Process Radial Puppets (Float sliders)
                foreach (var puppet in radialPuppets)
                {
                    if (puppet == null) continue;

                    AnimationGenerator.CreateRadialPuppetClips(avatarRoot.transform, puppet, out var minClip, out var maxClip, NotifyAsset);
                    ControllerGenerator.AddRadialPuppetLayer(fxController, puppet, minClip, maxClip, wd, NotifyAsset);

                    string paramName = AvatarParameterPolicy.NormalizeParameterName(
                        string.IsNullOrEmpty(puppet.ParameterName) ? puppet.MenuName : puppet.ParameterName, "Radial");
                    ParameterMerger.Add(
                        expressionParameters,
                        paramName,
                        VRCExpressionParameters.ValueType.Float,
                        puppet.DefaultValue,
                        puppet.Saved,
                        puppet.Synced,
                        puppet,
                        options.PromoteConflictingParameters);

                    var targetMenu = FindParentMenu(puppet.transform, subMenuMap, explicitOwnerMap, effectiveRootMenu, puppet);
                    MenuMerger.AddRadialPuppetControl(targetMenu, puppet, orderContext);
                }

                // 9. Final ordering -> sanitize -> paginate (must remain last menu mutations in this pass)
                orderContext.Apply(expressionsMenu);
                summary.SanitizedRepairCount = MenuSanitizer.SanitizeAll(
                    expressionsMenu, expressionParameters, options.ScrubOrphanedParameters);

                if (autoSplit)
                {
                    summary.CreatedPageCount = MenuPager.SplitAll(
                        expressionsMenu,
                        MenuPager.DefaultNextPageText,
                        null,
                        autoBucket,
                        bucketThreshold,
                        NotifyAsset);
                }
            }

            // 10. Remove authoring components from avatar clone during NDMF builds
            if (options.StripSourceComponents)
            {
                foreach (var item in toggleItems) if (item != null) Object.DestroyImmediate(item);
                foreach (var item in toggleGroups) if (item != null) Object.DestroyImmediate(item);
                foreach (var item in radialPuppets) if (item != null) Object.DestroyImmediate(item);
                foreach (var item in subMenus) if (item != null) Object.DestroyImmediate(item);
                foreach (var item in menuRoots) if (item != null) Object.DestroyImmediate(item);
            }

            return summary;
        }

        private static int GetHierarchyDepth(Transform t)
        {
            int depth = 0;
            while (t != null)
            {
                depth++;
                t = t.parent;
            }
            return depth;
        }

        private static VRCExpressionsMenu FindParentMenu(
            Transform transform,
            Dictionary<NDSubMenu, VRCExpressionsMenu> subMenuMap,
            Dictionary<MonoBehaviour, NDSubMenu> explicitOwnerMap,
            VRCExpressionsMenu rootMenu,
            MonoBehaviour selfComponent = null)
        {
            if (selfComponent != null &&
                explicitOwnerMap.TryGetValue(selfComponent, out var explicitSm) &&
                explicitSm != null &&
                subMenuMap.TryGetValue(explicitSm, out var explicitMenu))
            {
                return explicitMenu;
            }

            var parent = transform != null ? transform.parent : null;
            while (parent != null)
            {
                var parentSubMenu = parent.GetComponent<NDSubMenu>();
                if (parentSubMenu != null && subMenuMap.TryGetValue(parentSubMenu, out var targetMenu))
                    return targetMenu;
                parent = parent.parent;
            }
            return rootMenu;
        }

        private static AnimatorController EnsureFXAnimatorController(
            VRCAvatarDescriptor descriptor,
            Action<Object, Object> onReplaced,
            Action<Object> onAssetCreated)
        {
            var layers = descriptor.baseAnimationLayers;
            if (layers != null)
            {
                for (int i = 0; i < layers.Length; i++)
                {
                    if (layers[i].type != VRCAvatarDescriptor.AnimLayerType.FX) continue;

                    var animLayer = layers[i];
                    if (animLayer.animatorController == null || animLayer.isDefault)
                    {
                        var newController = new AnimatorController { name = "Generated_FX_Controller" };
                        newController.AddLayer("Base Layer");
                        onAssetCreated?.Invoke(newController);
                        animLayer.animatorController = newController;
                        animLayer.isDefault = false;
                        layers[i] = animLayer;
                        descriptor.baseAnimationLayers = layers;
                        return newController;
                    }

                    if (animLayer.animatorController is AnimatorController existingController)
                    {
                        var clonedController = Object.Instantiate(existingController);
                        clonedController.name = existingController.name;
                        onReplaced?.Invoke(existingController, clonedController);
                        onAssetCreated?.Invoke(clonedController);
                        animLayer.animatorController = clonedController;
                        layers[i] = animLayer;
                        descriptor.baseAnimationLayers = layers;
                        return clonedController;
                    }
                }
            }

            var fallbackController = new AnimatorController { name = "Generated_FX_Controller" };
            fallbackController.AddLayer("Base Layer");
            onAssetCreated?.Invoke(fallbackController);

            var list = layers != null
                ? new List<VRCAvatarDescriptor.CustomAnimLayer>(layers)
                : new List<VRCAvatarDescriptor.CustomAnimLayer>();
            list.Add(new VRCAvatarDescriptor.CustomAnimLayer
            {
                type = VRCAvatarDescriptor.AnimLayerType.FX,
                animatorController = fallbackController,
                isDefault = false,
                isEnabled = true
            });
            descriptor.baseAnimationLayers = list.ToArray();
            return fallbackController;
        }

        private static (VRCExpressionsMenu menu, VRCExpressionParameters parameters) EnsureExpressionsAssets(
            VRCAvatarDescriptor descriptor,
            bool overrideOriginalMenu,
            Action<Object, Object> onReplaced,
            Action<Object> onAssetCreated)
        {
            VRCExpressionsMenu menu;
            if (overrideOriginalMenu || descriptor.expressionsMenu == null)
            {
                menu = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
                menu.name = "Generated_ExpressionsMenu";
                menu.controls = new List<VRCExpressionsMenu.Control>();
                onAssetCreated?.Invoke(menu);
            }
            else
            {
                menu = MenuCloner.DeepClone(descriptor.expressionsMenu, (src, dst) =>
                {
                    onReplaced?.Invoke(src, dst);
                    onAssetCreated?.Invoke(dst);
                });
            }
            descriptor.expressionsMenu = menu;

            VRCExpressionParameters expParams;
            if (descriptor.expressionParameters == null)
            {
                expParams = ScriptableObject.CreateInstance<VRCExpressionParameters>();
                expParams.name = "Generated_ExpressionParameters";
                expParams.parameters = Array.Empty<VRCExpressionParameters.Parameter>();
                onAssetCreated?.Invoke(expParams);
            }
            else
            {
                var orig = descriptor.expressionParameters;
                expParams = Object.Instantiate(orig);
                expParams.name = orig.name;
                onReplaced?.Invoke(orig, expParams);
                onAssetCreated?.Invoke(expParams);
            }
            descriptor.expressionParameters = expParams;

            return (menu, expParams);
        }
    }
}
