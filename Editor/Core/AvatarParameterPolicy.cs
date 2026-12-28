using System;
using System.Collections.Generic;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace Custom.NDMenuManager.Editor.Core
{
    /// <summary>
    /// VRChat Expression Parameter policy: bit costs, predefined SDK parameters, PhysBone suffix
    /// detection, and parameter type collision promotion matching Modular Avatar conventions.
    /// </summary>
    public static class AvatarParameterPolicy
    {
        public const int FallbackMaxBits = 256;
        public const int MaxIntOptionCount = 255;

        private static readonly HashSet<string> PredefinedParameters = new HashSet<string>(StringComparer.Ordinal)
        {
            "IsLocal",
            "PreviewMode",
            "Viseme",
            "Voice",
            "GestureLeft",
            "GestureRight",
            "GestureLeftWeight",
            "GestureRightWeight",
            "AngularY",
            "VelocityX",
            "VelocityY",
            "VelocityZ",
            "VelocityMagnitude",
            "Upright",
            "Grounded",
            "Seated",
            "AFK",
            "TrackingType",
            "VRMode",
            "MuteSelf",
            "InStation",
            "Earmuffs",
            "IsOnFriendsList",
            "AvatarVersion",
            "ScaleModified",
            "ScaleFactor",
            "ScaleFactorInverse",
            "EyeHeightAsMeters",
            "EyeHeightAsPercent"
        };

        private static readonly string[] PhysBoneSuffixes =
        {
            "_IsGrabbed",
            "_IsPosed",
            "_Angle",
            "_Stretch",
            "_Squish"
        };

        public static int MaxSyncedBits
        {
            get
            {
                int cost = VRCExpressionParameters.MAX_PARAMETER_COST;
                return cost > 0 && cost <= 4096 ? cost : FallbackMaxBits;
            }
        }

        public static int GetBitCost(VRCExpressionParameters.ValueType valueType, bool networkSynced)
        {
            if (!networkSynced) return 0;

            switch (valueType)
            {
                case VRCExpressionParameters.ValueType.Bool:
                    return 1;
                case VRCExpressionParameters.ValueType.Int:
                case VRCExpressionParameters.ValueType.Float:
                    return 8;
                default:
                    return 0;
            }
        }

        public static bool IsPredefinedSdkParameter(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            return PredefinedParameters.Contains(name);
        }

        public static bool IsPhysBoneSuffixParameter(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < PhysBoneSuffixes.Length; i++)
            {
                if (name.EndsWith(PhysBoneSuffixes[i], StringComparison.Ordinal))
                    return true;
            }
            return false;
        }

        public static bool IsExcludedFromBudget(string name)
        {
            return IsPredefinedSdkParameter(name) || IsPhysBoneSuffixParameter(name);
        }

        /// <summary>
        /// Promotes conflicting expression parameter types following Modular Avatar rules:
        /// identical types stay as-is; any mismatch promotes to Float.
        /// </summary>
        public static VRCExpressionParameters.ValueType ResolveConflictType(
            VRCExpressionParameters.ValueType a,
            VRCExpressionParameters.ValueType b)
        {
            return a == b ? a : VRCExpressionParameters.ValueType.Float;
        }

        public static UnityEngine.AnimatorControllerParameterType ToAnimatorType(VRCExpressionParameters.ValueType valueType)
        {
            switch (valueType)
            {
                case VRCExpressionParameters.ValueType.Bool:
                    return UnityEngine.AnimatorControllerParameterType.Bool;
                case VRCExpressionParameters.ValueType.Int:
                    return UnityEngine.AnimatorControllerParameterType.Int;
                default:
                    return UnityEngine.AnimatorControllerParameterType.Float;
            }
        }

        public static UnityEngine.AnimatorControllerParameterType ResolveConflictAnimatorType(
            UnityEngine.AnimatorControllerParameterType a,
            UnityEngine.AnimatorControllerParameterType b)
        {
            if (a == b) return a;
            if (a == UnityEngine.AnimatorControllerParameterType.Trigger ||
                b == UnityEngine.AnimatorControllerParameterType.Trigger)
                return a;
            return UnityEngine.AnimatorControllerParameterType.Float;
        }

        public static string NormalizeParameterName(string candidate, string fallbackPrefix = "Param")
        {
            if (string.IsNullOrWhiteSpace(candidate))
                return fallbackPrefix;
            return candidate.Trim().Replace(" ", "_");
        }

        /// <summary>
        /// Calculates bits saved when packing N mutually exclusive items into one 8-bit Int
        /// rather than N separate 1-bit Bools. Returns 0 when N &lt;= 8.
        /// </summary>
        public static int CalculateIntPackingSavings(int optionCount)
        {
            if (optionCount <= 8) return 0;
            return optionCount - 8;
        }
    }
}
