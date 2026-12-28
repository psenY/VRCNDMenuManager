using System.Collections.Generic;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Editor.Core
{
    public struct WriteDefaultsAnalysis
    {
        public bool resolvedWriteDefaults;
        public bool hasMixedStates;
        public int onStateCount;
        public int offStateCount;
        public int exemptLayerCount;
        public string summary;
    }

    /// <summary>
    /// Detects the avatar's FX controller Write Defaults convention following Modular Avatar rules:
    /// - Exempts Additive layers.
    /// - Exempts single-state layers with no sub-state-machines, no AnyState transitions, no outgoing
    ///   transitions on the default state, and a Direct BlendTree motion (VRChat requires WD ON on those).
    /// - Votes across all remaining states in the FX controller.
    /// </summary>
    public static class WriteDefaultsDetector
    {
        public static WriteDefaultsAnalysis Analyze(VRCAvatarDescriptor descriptor, WriteDefaultsMode mode = WriteDefaultsMode.Auto)
        {
            AnimatorController fx = FindFxController(descriptor);
            return Analyze(fx, mode);
        }

        public static WriteDefaultsAnalysis Analyze(AnimatorController controller, WriteDefaultsMode mode = WriteDefaultsMode.Auto)
        {
            var result = new WriteDefaultsAnalysis
            {
                resolvedWriteDefaults = false,
                hasMixedStates = false,
                onStateCount = 0,
                offStateCount = 0,
                exemptLayerCount = 0,
                summary = "Default WD OFF"
            };

            if (controller != null && controller.layers != null)
            {
                for (int i = 0; i < controller.layers.Length; i++)
                {
                    var layer = controller.layers[i];
                    if (layer == null || layer.stateMachine == null) continue;

                    if (IsWriteDefaultsRequiredLayer(layer))
                    {
                        result.exemptLayerCount++;
                        continue;
                    }

                    CountStatesRecursive(layer.stateMachine, new HashSet<AnimatorStateMachine>(), ref result.onStateCount, ref result.offStateCount);
                }
            }

            result.hasMixedStates = result.onStateCount > 0 && result.offStateCount > 0;

            if (mode == WriteDefaultsMode.ForceOn)
            {
                result.resolvedWriteDefaults = true;
                result.summary = $"Forced WD ON (detected ON={result.onStateCount}, OFF={result.offStateCount}, exemptLayers={result.exemptLayerCount})";
                return result;
            }

            if (mode == WriteDefaultsMode.ForceOff)
            {
                result.resolvedWriteDefaults = false;
                result.summary = $"Forced WD OFF (detected ON={result.onStateCount}, OFF={result.offStateCount}, exemptLayers={result.exemptLayerCount})";
                return result;
            }

            // Auto mode: unanimous wins; if mixed, pick majority (ties default to OFF for VRChat best practice).
            if (result.onStateCount > 0 && result.offStateCount == 0)
            {
                result.resolvedWriteDefaults = true;
                result.summary = $"Auto-detected WD ON ({result.onStateCount} states, exemptLayers={result.exemptLayerCount})";
            }
            else if (result.offStateCount > 0 && result.onStateCount == 0)
            {
                result.resolvedWriteDefaults = false;
                result.summary = $"Auto-detected WD OFF ({result.offStateCount} states, exemptLayers={result.exemptLayerCount})";
            }
            else if (result.hasMixedStates)
            {
                result.resolvedWriteDefaults = result.onStateCount > result.offStateCount;
                string picked = result.resolvedWriteDefaults ? "ON" : "OFF";
                result.summary = $"Mixed WD detected (ON={result.onStateCount}, OFF={result.offStateCount}, exemptLayers={result.exemptLayerCount}); auto-selected WD {picked}";
            }
            else
            {
                result.resolvedWriteDefaults = false;
                result.summary = $"No non-exempt FX states found (exemptLayers={result.exemptLayerCount}); defaulting to WD OFF";
            }

            return result;
        }

        public static bool IsWriteDefaultsRequiredLayer(AnimatorControllerLayer layer)
        {
            if (layer == null || layer.stateMachine == null) return false;
            if (layer.blendingMode == AnimatorLayerBlendingMode.Additive) return true;

            var sm = layer.stateMachine;
            if (sm.stateMachines != null && sm.stateMachines.Length > 0) return false;
            if (sm.anyStateTransitions != null && sm.anyStateTransitions.Length > 0) return false;
            if (sm.states == null || sm.states.Length != 1) return false;

            var state = sm.defaultState ?? sm.states[0].state;
            if (state == null) return false;
            if (state.transitions != null && state.transitions.Length > 0) return false;

            return ContainsDirectBlendTree(state.motion, new HashSet<BlendTree>());
        }

        public static AnimatorController FindFxController(VRCAvatarDescriptor descriptor)
        {
            if (descriptor == null || descriptor.baseAnimationLayers == null) return null;
            for (int i = 0; i < descriptor.baseAnimationLayers.Length; i++)
            {
                var layer = descriptor.baseAnimationLayers[i];
                if (layer.type == VRCAvatarDescriptor.AnimLayerType.FX &&
                    !layer.isDefault &&
                    layer.animatorController is AnimatorController ac)
                {
                    return ac;
                }
            }
            return null;
        }

        private static bool ContainsDirectBlendTree(Motion motion, HashSet<BlendTree> visited)
        {
            if (!(motion is BlendTree bt) || !visited.Add(bt)) return false;
            if (bt.blendType == BlendTreeType.Direct) return true;

            var children = bt.children;
            if (children == null) return false;
            for (int i = 0; i < children.Length; i++)
            {
                if (ContainsDirectBlendTree(children[i].motion, visited))
                    return true;
            }
            return false;
        }

        private static void CountStatesRecursive(AnimatorStateMachine sm, HashSet<AnimatorStateMachine> visited, ref int onCount, ref int offCount)
        {
            if (sm == null || !visited.Add(sm)) return;

            if (sm.states != null)
            {
                for (int i = 0; i < sm.states.Length; i++)
                {
                    var state = sm.states[i].state;
                    if (state == null) continue;
                    if (state.writeDefaultValues) onCount++;
                    else offCount++;
                }
            }

            if (sm.stateMachines != null)
            {
                for (int i = 0; i < sm.stateMachines.Length; i++)
                {
                    CountStatesRecursive(sm.stateMachines[i].stateMachine, visited, ref onCount, ref offCount);
                }
            }
        }
    }
}
