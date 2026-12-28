using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Custom.NDMenuManager.Editor.Core;
using Custom.NDMenuManager.Runtime;
using Object = UnityEngine.Object;

namespace Custom.NDMenuManager.Editor.UI
{
    public class ParameterDetailInfo
    {
        public string Name;
        public string ValueType; // "Bool", "Int", "Float"
        public int BitCost;      // 0, 1, 8
        public bool IsSynced;
        public bool IsSaved;
        public string DefaultValue;
        public string Category;
        public string SourcePath;
        public GameObject SourceGameObject;
        public Object SourceComponent;
        public bool IsOptimizable;
        public string OptimizationTip;
        public bool HasTypeConflict;
        public int IntGroupOptionCount;
        public int BitsSavedByIntPacking;
    }

    public struct BitBudgetResult
    {
        public int baseBits;
        public int addedBits;
        public int localOnlyCount;
        public int savedBits;
        public int totalBitsSavedByPacking;
        public int excludedSdkCount;
        public int typeConflictCount;
        public int totalUsedBits;
        public int maxBits;
        public int uniqueParamCount;
        public float percentage;
        public bool isExceeded;
        public string statusText;
        public Color barColor;
        public List<ParameterDetailInfo> parameters;
    }

    /// <summary>
    /// Accurate VRChat Expression Parameter bit budget calculator:
    /// - Bool = 1 bit, Int = 8 bits, Float = 8 bits, LocalOnly (not synced) = 0 bits.
    /// - Excludes predefined VRChat SDK & PhysBone suffix parameters from bit counting.
    /// - Counts distinct items per shared Int parameter so Int packing only flags Bool optimization
    ///   when option count &lt;= 7 and accurately reports bits saved (N - 8) when N &gt; 8.
    /// - Promotes colliding types (Bool/Int vs Float) to Float for accurate worst-case bit accounting.
    /// </summary>
    public static class BitBudgetCalculator
    {
        public static int MaxBits => AvatarParameterPolicy.MaxSyncedBits;

        public static BitBudgetResult Calculate(VRCAvatarDescriptor descriptor)
        {
            var parameterMap = new Dictionary<string, ParameterDetailInfo>(StringComparer.Ordinal);
            var intGroupMembers = new Dictionary<string, HashSet<int>>(StringComparer.Ordinal);
            int baseBits = 0;
            int excludedSdkCount = 0;
            int typeConflictCount = 0;

            if (descriptor != null)
            {
                // 1. Existing Expression Parameters on avatar descriptor
                if (descriptor.expressionParameters != null && descriptor.expressionParameters.parameters != null)
                {
                    foreach (var param in descriptor.expressionParameters.parameters)
                    {
                        if (param == null || string.IsNullOrEmpty(param.name)) continue;

                        if (AvatarParameterPolicy.IsExcludedFromBudget(param.name))
                        {
                            excludedSdkCount++;
                            continue;
                        }

                        int bits = AvatarParameterPolicy.GetBitCost(param.valueType, param.networkSynced);
                        if (param.networkSynced) baseBits += bits;

                        string defVal = param.valueType == VRCExpressionParameters.ValueType.Bool
                            ? (param.defaultValue > 0.5f ? "True" : "False")
                            : param.defaultValue.ToString("0.##", CultureInfo.InvariantCulture);

                        parameterMap[param.name] = new ParameterDetailInfo
                        {
                            Name = param.name,
                            ValueType = param.valueType.ToString(),
                            BitCost = bits,
                            IsSynced = param.networkSynced,
                            IsSaved = param.saved,
                            DefaultValue = defVal,
                            Category = "Avatar Base (ExpressionParams)",
                            SourcePath = descriptor.gameObject.name,
                            SourceGameObject = descriptor.gameObject,
                            SourceComponent = descriptor.expressionParameters
                        };
                    }
                }

                // 2. Collect ND menu authoring components
                var items = descriptor.GetComponentsInChildren<INDMenuItem>(true);

                // First pass: count distinct slot values per shared Int parameter
                foreach (var item in items)
                {
                    if (item is NDToggleItem t && t.UseIntParameter)
                    {
                        string key = AvatarParameterPolicy.NormalizeParameterName(t.ParameterName, "Wardrobe_Select");
                        if (!intGroupMembers.TryGetValue(key, out var set))
                        {
                            set = new HashSet<int>();
                            intGroupMembers[key] = set;
                        }
                        set.Add(t.ParameterValue);
                    }
                }

                // Second pass: accumulate parameter budget & conflict analysis
                foreach (var item in items)
                {
                    if (item == null || item is NDSubMenu) continue;

                    string rawName;
                    if (item is NDToggleItem toggleForName && toggleForName.UseIntParameter)
                        rawName = AvatarParameterPolicy.NormalizeParameterName(toggleForName.ParameterName, "Wardrobe_Select");
                    else
                        rawName = string.IsNullOrEmpty(item.ParameterName) ? item.MenuName : item.ParameterName;

                    if (string.IsNullOrEmpty(rawName)) continue;

                    if (AvatarParameterPolicy.IsExcludedFromBudget(rawName))
                    {
                        excludedSdkCount++;
                        continue;
                    }

                    var mb = item as MonoBehaviour;
                    var go = mb != null ? mb.gameObject : null;
                    string path = go != null ? GetHierarchyPath(go) : descriptor.gameObject.name;

                    VRCExpressionParameters.ValueType valTypeEnum = VRCExpressionParameters.ValueType.Bool;
                    string defVal = "-";
                    int groupOptionCount = 0;

                    if (item is NDToggleItem toggle)
                    {
                        valTypeEnum = toggle.UseIntParameter ? VRCExpressionParameters.ValueType.Int : VRCExpressionParameters.ValueType.Bool;
                        if (toggle.UseIntParameter)
                        {
                            groupOptionCount = intGroupMembers.TryGetValue(rawName, out var vals) ? vals.Count : 1;
                            defVal = toggle.DefaultValue ? toggle.ParameterValue.ToString(CultureInfo.InvariantCulture) : "0";
                        }
                        else
                        {
                            defVal = toggle.DefaultValue ? "True" : "False";
                        }
                    }
                    else if (item is NDRadialPuppet puppet)
                    {
                        valTypeEnum = VRCExpressionParameters.ValueType.Float;
                        defVal = puppet.DefaultValue.ToString("0.##", CultureInfo.InvariantCulture);
                    }
                    else if (item is NDToggleGroup group)
                    {
                        valTypeEnum = VRCExpressionParameters.ValueType.Int;
                        groupOptionCount = group.options != null ? group.options.Count : 0;
                        defVal = group.DefaultIndex.ToString(CultureInfo.InvariantCulture);
                    }

                    int cost = AvatarParameterPolicy.GetBitCost(valTypeEnum, item.Synced);

                    if (!parameterMap.TryGetValue(rawName, out var existing))
                    {
                        var info = new ParameterDetailInfo
                        {
                            Name = rawName,
                            ValueType = valTypeEnum.ToString(),
                            BitCost = cost,
                            IsSynced = item.Synced,
                            IsSaved = item.Saved,
                            DefaultValue = defVal,
                            Category = "ND Menu Item",
                            SourcePath = path,
                            SourceGameObject = go,
                            SourceComponent = mb,
                            IntGroupOptionCount = groupOptionCount,
                            BitsSavedByIntPacking = valTypeEnum == VRCExpressionParameters.ValueType.Int
                                ? AvatarParameterPolicy.CalculateIntPackingSavings(groupOptionCount)
                                : 0
                        };
                        ApplyOptimizationHint(info);
                        parameterMap[rawName] = info;
                    }
                    else
                    {
                        bool typeChanged = !string.Equals(existing.ValueType, valTypeEnum.ToString(), StringComparison.Ordinal);
                        if (typeChanged)
                        {
                            existing.HasTypeConflict = true;
                            existing.ValueType = VRCExpressionParameters.ValueType.Float.ToString();
                            typeConflictCount++;
                        }

                        if (item.Synced) existing.IsSynced = true;
                        if (item.Saved) existing.IsSaved = true;

                        var effectiveType = ParseValueType(existing.ValueType);
                        existing.BitCost = AvatarParameterPolicy.GetBitCost(effectiveType, existing.IsSynced);

                        if (groupOptionCount > existing.IntGroupOptionCount)
                        {
                            existing.IntGroupOptionCount = groupOptionCount;
                            existing.BitsSavedByIntPacking = effectiveType == VRCExpressionParameters.ValueType.Int
                                ? AvatarParameterPolicy.CalculateIntPackingSavings(groupOptionCount)
                                : 0;
                        }

                        if (existing.Category.Contains("Avatar Base") && !existing.Category.Contains("ND Menu"))
                            existing.Category += " + ND Menu";

                        if (item is NDToggleItem tDef && tDef.UseIntParameter && tDef.DefaultValue)
                            existing.DefaultValue = tDef.ParameterValue.ToString(CultureInfo.InvariantCulture);

                        ApplyOptimizationHint(existing);
                    }
                }
            }

            var paramList = new List<ParameterDetailInfo>(parameterMap.Values);

            int totalUsed = 0;
            int localOnlyCount = 0;
            int savedBits = 0;
            int totalBitsSavedByPacking = 0;

            foreach (var p in paramList)
            {
                if (p.IsSynced)
                {
                    totalUsed += p.BitCost;
                    if (p.IsSaved) savedBits += p.BitCost;
                }
                else
                {
                    localOnlyCount++;
                }

                totalBitsSavedByPacking += p.BitsSavedByIntPacking;
            }

            int maxBits = MaxBits;
            int addedBits = Mathf.Max(0, totalUsed - baseBits);
            float pct = Mathf.Clamp01((float)totalUsed / maxBits);
            bool exceeded = totalUsed > maxBits;

            Color color;
            string status;

            if (exceeded)
            {
                color = new Color(0.95f, 0.26f, 0.21f);
                status = $"{totalUsed} / {maxBits} bits (base {baseBits}b + added {addedBits}b, local {localOnlyCount}) - OVER by {totalUsed - maxBits} bits";
            }
            else if (totalUsed > maxBits - 56)
            {
                color = new Color(1.0f, 0.7f, 0.0f);
                status = $"{totalUsed} / {maxBits} bits (base {baseBits}b + added {addedBits}b, local {localOnlyCount}) - {maxBits - totalUsed} bits remaining (near limit)";
            }
            else
            {
                color = new Color(0.24f, 0.70f, 0.44f);
                status = $"{totalUsed} / {maxBits} bits (base {baseBits}b + added {addedBits}b, local {localOnlyCount}) - {maxBits - totalUsed} bits remaining";
            }

            if (totalBitsSavedByPacking > 0)
            {
                status += $" | Int-packing saved {totalBitsSavedByPacking}b";
            }

            return new BitBudgetResult
            {
                baseBits = baseBits,
                addedBits = addedBits,
                localOnlyCount = localOnlyCount,
                savedBits = savedBits,
                totalBitsSavedByPacking = totalBitsSavedByPacking,
                excludedSdkCount = excludedSdkCount,
                typeConflictCount = typeConflictCount,
                totalUsedBits = totalUsed,
                maxBits = maxBits,
                uniqueParamCount = paramList.Count,
                percentage = pct,
                isExceeded = exceeded,
                statusText = status,
                barColor = color,
                parameters = paramList
            };
        }

        private static void ApplyOptimizationHint(ParameterDetailInfo info)
        {
            if (info == null) return;
            info.IsOptimizable = false;
            info.OptimizationTip = "";

            if (info.HasTypeConflict)
            {
                info.IsOptimizable = true;
                info.OptimizationTip = "Type conflict detected; promoted to Float (8 bits). Align parameter types to avoid confusion.";
                return;
            }

            if (info.IsSynced && info.ValueType == "Int" && info.IntGroupOptionCount > 0)
            {
                if (info.IntGroupOptionCount == 1)
                {
                    info.IsOptimizable = true;
                    info.OptimizationTip = "Single-item Int parameter; switch to 1-bit Bool to save 7 bits.";
                }
                else if (info.IntGroupOptionCount <= 7)
                {
                    int savedIfBool = 8 - info.IntGroupOptionCount;
                    info.IsOptimizable = true;
                    info.OptimizationTip = $"Only {info.IntGroupOptionCount} mutually exclusive state(s): Bool uses {info.IntGroupOptionCount}b (saves {savedIfBool}b), though Int avoids race conditions.";
                }
                else if (info.IntGroupOptionCount > AvatarParameterPolicy.MaxIntOptionCount)
                {
                    info.IsOptimizable = true;
                    info.OptimizationTip = $"Exceeds 8-bit Int capacity ({AvatarParameterPolicy.MaxIntOptionCount} items). Split into multiple Int groups.";
                }
            }
        }

        private static VRCExpressionParameters.ValueType ParseValueType(string valueType)
        {
            if (string.Equals(valueType, "Bool", StringComparison.OrdinalIgnoreCase))
                return VRCExpressionParameters.ValueType.Bool;
            if (string.Equals(valueType, "Int", StringComparison.OrdinalIgnoreCase))
                return VRCExpressionParameters.ValueType.Int;
            return VRCExpressionParameters.ValueType.Float;
        }

        private static string GetHierarchyPath(GameObject go)
        {
            var parts = new List<string>();
            var curr = go.transform;
            while (curr != null)
            {
                parts.Insert(0, curr.name);
                curr = curr.parent;
            }
            return string.Join("/", parts);
        }
    }
}
