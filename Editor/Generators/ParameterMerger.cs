using System.Collections.Generic;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using Custom.NDMenuManager.Editor.Core;

namespace Custom.NDMenuManager.Editor.Generators
{
    /// <summary>
    /// Adds generated expression parameters safely:
    /// - Skips predefined VRChat SDK parameters.
    /// - Handles type collisions either by promoting to Float (matching Modular Avatar) or
    ///   reporting a build error and preserving the existing parameter.
    /// - Reports mismatches via NDMF ErrorReport (with Debug fallback outside NDMF builds).
    /// </summary>
    public static class ParameterMerger
    {
        public enum MergeResult
        {
            Added,
            AlreadyPresent,
            SettingMismatch,
            TypeConflict,
            PromotedToFloat,
            SkippedPredefined
        }

        public static MergeResult Add(
            VRCExpressionParameters expParams,
            string name,
            VRCExpressionParameters.ValueType type,
            float defaultValue,
            bool saved,
            bool synced,
            Object context = null,
            bool promoteOnConflict = false)
        {
            if (expParams == null || string.IsNullOrEmpty(name)) return MergeResult.AlreadyPresent;

            if (AvatarParameterPolicy.IsPredefinedSdkParameter(name))
            {
                NDMenuErrorReporter.ReportWarning(
                    "Predefined VRChat parameter skipped",
                    $"'{name}' is a built-in VRChat SDK parameter and does not need to be added to Expression Parameters.",
                    context);
                return MergeResult.SkippedPredefined;
            }

            var existing = expParams.FindParameter(name);
            if (existing == null)
            {
                var parameters = new List<VRCExpressionParameters.Parameter>(
                    expParams.parameters ?? new VRCExpressionParameters.Parameter[0]);

                parameters.Add(new VRCExpressionParameters.Parameter
                {
                    name = name,
                    valueType = type,
                    defaultValue = defaultValue,
                    saved = saved,
                    networkSynced = synced
                });

                expParams.parameters = parameters.ToArray();
                return MergeResult.Added;
            }

            if (existing.valueType != type)
            {
                if (promoteOnConflict)
                {
                    var oldType = existing.valueType;
                    existing.valueType = AvatarParameterPolicy.ResolveConflictType(oldType, type);
                    existing.networkSynced = existing.networkSynced || synced;
                    existing.saved = existing.saved || saved;
                    NDMenuErrorReporter.ReportWarning(
                        "Expression parameter promoted to Float",
                        $"Parameter '{name}' conflicted ({oldType} vs {type}) and was promoted to {existing.valueType} to preserve compatibility.",
                        context);
                    return MergeResult.PromotedToFloat;
                }

                NDMenuErrorReporter.ReportError(
                    "Expression parameter type conflict",
                    $"Expression parameter '{name}' already exists as {existing.valueType}, but {type} was requested. Rename one of them to prevent silent failures in game.",
                    context);
                return MergeResult.TypeConflict;
            }

            if (existing.saved != saved || existing.networkSynced != synced ||
                !Mathf.Approximately(existing.defaultValue, defaultValue))
            {
                NDMenuErrorReporter.ReportWarning(
                    "Expression parameter setting mismatch",
                    $"Parameter '{name}' already exists with saved={existing.saved}, synced={existing.networkSynced}, default={existing.defaultValue}; keeping it instead of saved={saved}, synced={synced}, default={defaultValue}.",
                    context);
                return MergeResult.SettingMismatch;
            }

            return MergeResult.AlreadyPresent;
        }
    }
}
