using System;
using System.Collections.Generic;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using Custom.NDMenuManager.Editor.Core;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Editor.Generators
{
    public static class ControllerGenerator
    {
        public static AnimatorControllerParameterType AddParameterIfMissing(
            AnimatorController controller,
            string paramName,
            AnimatorControllerParameterType type,
            object defaultValue = null)
        {
            if (controller == null || string.IsNullOrEmpty(paramName)) return type;

            var existingParams = controller.parameters;
            for (int i = 0; i < existingParams.Length; i++)
            {
                var existing = existingParams[i];
                if (existing.name != paramName) continue;

                if (existing.type != type)
                {
                    var promoted = AvatarParameterPolicy.ResolveConflictAnimatorType(existing.type, type);
                    NDMenuErrorReporter.ReportWarning(
                        "Animator parameter type promoted",
                        $"Animator parameter '{paramName}' existed as {existing.type} but {type} was requested; promoted to {promoted}.",
                        controller);

                    if (promoted != existing.type)
                    {
                        float promotedDefault = existing.type == AnimatorControllerParameterType.Bool
                            ? (existing.defaultBool ? 1f : 0f)
                            : existing.type == AnimatorControllerParameterType.Int
                                ? existing.defaultInt
                                : existing.defaultFloat;

                        var updated = new List<AnimatorControllerParameter>(existingParams);
                        updated[i] = new AnimatorControllerParameter
                        {
                            name = paramName,
                            type = promoted,
                            defaultFloat = promotedDefault
                        };
                        controller.parameters = updated.ToArray();
                    }
                    return promoted;
                }

                return existing.type;
            }

            var param = new AnimatorControllerParameter
            {
                name = paramName,
                type = type
            };

            if (defaultValue != null)
            {
                if (defaultValue is bool b) param.defaultBool = b;
                else if (defaultValue is int iVal) param.defaultInt = iVal;
                else if (defaultValue is float f) param.defaultFloat = f;
            }

            controller.AddParameter(param);
            return type;
        }

        public static void AddToggleLayer(
            AnimatorController controller,
            NDToggleItem toggle,
            AnimationClip offClip,
            AnimationClip onClip,
            bool writeDefaults = false,
            Action<UnityEngine.Object> onAssetCreated = null)
        {
            string paramName = AvatarParameterPolicy.NormalizeParameterName(
                string.IsNullOrEmpty(toggle.ParameterName) ? toggle.MenuName : toggle.ParameterName, "Toggle");
            var actualType = AddParameterIfMissing(controller, paramName, AnimatorControllerParameterType.Bool, toggle.DefaultValue);

            var layerName = MakeUniqueLayerName(controller, $"ND_{toggle.MenuName}");
            var stateMachine = new AnimatorStateMachine { name = layerName, hideFlags = HideFlags.HideInHierarchy };
            onAssetCreated?.Invoke(stateMachine);

            var layer = new AnimatorControllerLayer
            {
                name = layerName,
                defaultWeight = 1f,
                stateMachine = stateMachine
            };

            var offState = stateMachine.AddState("Off");
            offState.motion = offClip;
            offState.writeDefaultValues = writeDefaults;
            onAssetCreated?.Invoke(offState);

            var onState = stateMachine.AddState("On");
            onState.motion = onClip;
            onState.writeDefaultValues = writeDefaults;
            onAssetCreated?.Invoke(onState);

            stateMachine.defaultState = toggle.DefaultValue ? onState : offState;

            var transToOn = stateMachine.AddAnyStateTransition(onState);
            transToOn.hasExitTime = false;
            transToOn.duration = 0f;
            transToOn.canTransitionToSelf = false;
            AddBoolCondition(transToOn, paramName, actualType, true);

            var transToOff = stateMachine.AddAnyStateTransition(offState);
            transToOff.hasExitTime = false;
            transToOff.duration = 0f;
            transToOff.canTransitionToSelf = false;
            AddBoolCondition(transToOff, paramName, actualType, false);

            controller.AddLayer(layer);
        }

        public static void AddToggleGroupLayer(
            AnimatorController controller,
            NDToggleGroup group,
            List<AnimationClip> optionClips,
            bool writeDefaults = false,
            Action<UnityEngine.Object> onAssetCreated = null)
        {
            if (group == null || group.options == null || group.options.Count == 0 || optionClips == null || optionClips.Count == 0)
                return;

            string paramName = AvatarParameterPolicy.NormalizeParameterName(
                string.IsNullOrEmpty(group.ParameterName) ? group.MenuName : group.ParameterName, "Group");
            int defaultVal = Mathf.Clamp(group.DefaultIndex, 0, optionClips.Count - 1);

            var actualType = AddParameterIfMissing(controller, paramName, AnimatorControllerParameterType.Int, defaultVal);

            var layerName = MakeUniqueLayerName(controller, $"ND_{group.MenuName}");
            var stateMachine = new AnimatorStateMachine { name = layerName, hideFlags = HideFlags.HideInHierarchy };
            onAssetCreated?.Invoke(stateMachine);

            var layer = new AnimatorControllerLayer
            {
                name = layerName,
                defaultWeight = 1f,
                stateMachine = stateMachine
            };

            AnimatorState defaultState = null;

            for (int i = 0; i < optionClips.Count; i++)
            {
                string stateName;
                if (group.AllowAllOff && i == 0)
                {
                    stateName = "All_Off";
                }
                else
                {
                    int optIdx = group.AllowAllOff ? i - 1 : i;
                    var opt = optIdx >= 0 && optIdx < group.options.Count ? group.options[optIdx] : null;
                    stateName = opt != null && !string.IsNullOrEmpty(opt.optionName) ? opt.optionName : $"Option_{i}";
                }

                var state = stateMachine.AddState(stateName);
                state.motion = optionClips[i];
                state.writeDefaultValues = writeDefaults;
                onAssetCreated?.Invoke(state);

                if (i == defaultVal)
                    defaultState = state;

                var trans = stateMachine.AddAnyStateTransition(state);
                trans.hasExitTime = false;
                trans.duration = 0f;
                trans.canTransitionToSelf = false;
                AddIntCondition(trans, paramName, actualType, i);
            }

            stateMachine.defaultState = defaultState ?? (stateMachine.states.Length > 0 ? stateMachine.states[0].state : null);
            controller.AddLayer(layer);
        }

        public static void AddSharedIntToggleLayer(
            AnimatorController controller,
            string paramName,
            int defaultVal,
            AnimationClip allOffClip,
            List<(int val, string name, AnimationClip clip)> states,
            bool allowAllOff = false,
            bool writeDefaults = false,
            Action<UnityEngine.Object> onAssetCreated = null)
        {
            if (states == null || states.Count == 0) return;

            var actualType = AddParameterIfMissing(controller, paramName, AnimatorControllerParameterType.Int, defaultVal);

            var layerName = MakeUniqueLayerName(controller, $"ND_{paramName}");
            var stateMachine = new AnimatorStateMachine { name = layerName, hideFlags = HideFlags.HideInHierarchy };
            onAssetCreated?.Invoke(stateMachine);

            var layer = new AnimatorControllerLayer
            {
                name = layerName,
                defaultWeight = 1f,
                stateMachine = stateMachine
            };

            AnimatorState defaultState = null;

            if (allowAllOff)
            {
                var offState = stateMachine.AddState("All_Off");
                offState.motion = allOffClip;
                offState.writeDefaultValues = writeDefaults;
                onAssetCreated?.Invoke(offState);

                var transToOff = stateMachine.AddAnyStateTransition(offState);
                transToOff.hasExitTime = false;
                transToOff.duration = 0f;
                transToOff.canTransitionToSelf = false;
                AddIntCondition(transToOff, paramName, actualType, 0);

                var seenValues = new HashSet<int>();
                foreach (var (val, name, clip) in states)
                {
                    if (!seenValues.Add(val))
                    {
                        NDMenuErrorReporter.ReportWarning(
                            "Duplicate Int slot skipped in controller",
                            $"Shared Int parameter '{paramName}' already has a state for value {val}; skipping duplicate transition for '{name}'.",
                            controller);
                        continue;
                    }

                    var state = stateMachine.AddState(string.IsNullOrEmpty(name) ? $"Val_{val}" : name);
                    state.motion = clip;
                    state.writeDefaultValues = writeDefaults;
                    onAssetCreated?.Invoke(state);

                    if (val == defaultVal) defaultState = state;

                    var trans = stateMachine.AddAnyStateTransition(state);
                    trans.hasExitTime = false;
                    trans.duration = 0f;
                    trans.canTransitionToSelf = false;
                    AddIntCondition(trans, paramName, actualType, val);
                }

                stateMachine.defaultState = defaultState ?? offState;
            }
            else
            {
                var seenValues = new HashSet<int>();
                foreach (var (val, name, clip) in states)
                {
                    if (!seenValues.Add(val))
                    {
                        NDMenuErrorReporter.ReportWarning(
                            "Duplicate Int slot skipped in controller",
                            $"Shared Int parameter '{paramName}' already has a state for value {val}; skipping duplicate transition for '{name}'.",
                            controller);
                        continue;
                    }

                    if (val == 0)
                    {
                        NDMenuErrorReporter.ReportError(
                            "Invalid Int slot value 0",
                            $"Shared Int parameter '{paramName}' has an entry '{name}' with value 0 while Allow All Off is disabled. Value 0 is reserved for protection recovery; skipping recovery loop for this entry.",
                            controller);
                    }

                    var safeName = string.IsNullOrEmpty(name) ? $"Val_{val}" : name;
                    var state = stateMachine.AddState(safeName);
                    state.motion = clip;
                    state.writeDefaultValues = writeDefaults;
                    onAssetCreated?.Invoke(state);

                    if (val == defaultVal) defaultState = state;

                    var trans = stateMachine.AddAnyStateTransition(state);
                    trans.hasExitTime = false;
                    trans.duration = 0f;
                    trans.canTransitionToSelf = false;
                    AddIntCondition(trans, paramName, actualType, val);

                    if (val == 0) continue;

                    var recoveryState = stateMachine.AddState($"{safeName}_KeepActive");
                    recoveryState.motion = clip;
                    recoveryState.writeDefaultValues = writeDefaults;
                    onAssetCreated?.Invoke(recoveryState);

                    var driver = recoveryState.AddStateMachineBehaviour<VRCAvatarParameterDriver>();
                    if (driver != null)
                    {
                        if (driver.parameters == null)
                            driver.parameters = new List<VRCAvatarParameterDriver.Parameter>();

                        driver.parameters.Add(new VRCAvatarParameterDriver.Parameter
                        {
                            name = paramName,
                            value = val,
                            type = VRC.SDKBase.VRC_AvatarParameterDriver.ChangeType.Set
                        });
                        onAssetCreated?.Invoke(driver);
                    }

                    var transToRecovery = state.AddTransition(recoveryState);
                    transToRecovery.hasExitTime = false;
                    transToRecovery.duration = 0f;
                    AddIntCondition(transToRecovery, paramName, actualType, 0);

                    var transBack = recoveryState.AddTransition(state);
                    transBack.hasExitTime = false;
                    transBack.duration = 0f;
                    AddIntCondition(transBack, paramName, actualType, val);
                }

                stateMachine.defaultState = defaultState ?? (stateMachine.states.Length > 0 ? stateMachine.states[0].state : null);
            }

            controller.AddLayer(layer);
        }

        public static void AddRadialPuppetLayer(
            AnimatorController controller,
            NDRadialPuppet puppet,
            AnimationClip minClip,
            AnimationClip maxClip,
            bool writeDefaults = false,
            Action<UnityEngine.Object> onAssetCreated = null)
        {
            string paramName = AvatarParameterPolicy.NormalizeParameterName(
                string.IsNullOrEmpty(puppet.ParameterName) ? puppet.MenuName : puppet.ParameterName, "Radial");
            AddParameterIfMissing(controller, paramName, AnimatorControllerParameterType.Float, puppet.DefaultValue);

            var layerName = MakeUniqueLayerName(controller, $"ND_{puppet.MenuName}");
            var stateMachine = new AnimatorStateMachine { name = layerName, hideFlags = HideFlags.HideInHierarchy };
            onAssetCreated?.Invoke(stateMachine);

            var layer = new AnimatorControllerLayer
            {
                name = layerName,
                defaultWeight = 1f,
                stateMachine = stateMachine
            };

            var blendTree = new BlendTree
            {
                name = $"{puppet.MenuName}_BlendTree",
                blendType = BlendTreeType.Simple1D,
                blendParameter = paramName,
                useAutomaticThresholds = false,
                hideFlags = HideFlags.HideInHierarchy
            };
            blendTree.AddChild(minClip, 0f);
            blendTree.AddChild(maxClip, 1f);
            onAssetCreated?.Invoke(blendTree);

            var state = stateMachine.AddState("Blend");
            state.motion = blendTree;
            state.writeDefaultValues = writeDefaults;
            onAssetCreated?.Invoke(state);
            stateMachine.defaultState = state;

            controller.AddLayer(layer);
        }

        public static string MakeUniqueLayerName(AnimatorController controller, string baseName)
        {
            if (controller == null) return baseName;
            var existing = new HashSet<string>(StringComparer.Ordinal);
            foreach (var l in controller.layers)
            {
                if (l != null && !string.IsNullOrEmpty(l.name)) existing.Add(l.name);
            }

            if (!existing.Contains(baseName)) return baseName;

            int suffix = 2;
            while (existing.Contains($"{baseName}_{suffix}")) suffix++;
            return $"{baseName}_{suffix}";
        }

        private static void AddBoolCondition(AnimatorStateTransition trans, string paramName, AnimatorControllerParameterType type, bool targetOn)
        {
            if (type == AnimatorControllerParameterType.Float)
                trans.AddCondition(targetOn ? AnimatorConditionMode.Greater : AnimatorConditionMode.Less, 0.5f, paramName);
            else if (type == AnimatorControllerParameterType.Int)
                trans.AddCondition(targetOn ? AnimatorConditionMode.Greater : AnimatorConditionMode.Equals, 0, paramName);
            else
                trans.AddCondition(targetOn ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, paramName);
        }

        private static void AddIntCondition(AnimatorStateTransition trans, string paramName, AnimatorControllerParameterType type, int value)
        {
            if (type == AnimatorControllerParameterType.Float)
            {
                trans.AddCondition(AnimatorConditionMode.Greater, value - 0.5f, paramName);
                trans.AddCondition(AnimatorConditionMode.Less, value + 0.5f, paramName);
            }
            else
            {
                trans.AddCondition(AnimatorConditionMode.Equals, value, paramName);
            }
        }
    }
}
