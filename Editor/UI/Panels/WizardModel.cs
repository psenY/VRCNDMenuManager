using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Editor.UI.Panels
{
    public enum WizardMode
    {
        Exclusive,
        Props
    }

    public sealed class WizardSubToggle
    {
        public string toggleName = "Accessory";
        public List<GameObject> targets = new List<GameObject>();
        public bool defaultValue = true;
    }

    public sealed class WizardItem
    {
        public GameObject gameObject;
        public string displayName;
        public List<GameObject> mainTargets = new List<GameObject>();
        public List<WizardSubToggle> subToggles = new List<WizardSubToggle>();
        public HashSet<GameObject> selectedSubMeshes = new HashSet<GameObject>();
        public bool isExpanded = true;
    }

    public sealed class MenuItemNode
    {
        public int id;
        public MonoBehaviour component;
        public string name;
        public string paramName;
        public MenuItemType itemType;
        public int bitCost;
        public Texture2D icon;
    }

    public static class WizardHelpers
    {
        private static readonly Regex SideOrDigitSuffix = new Regex(@"[_\-\s]*(L|R|left|right|\d+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        public static List<GameObject> GetMeshGameObjects(GameObject root)
        {
            var list = new List<GameObject>();
            if (root == null) return list;

            var allTrans = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < allTrans.Length; i++)
            {
                var t = allTrans[i];
                if (IsValidSubMeshItem(t) && !list.Contains(t.gameObject))
                    list.Add(t.gameObject);
            }
            if (list.Count == 0) list.Add(root);
            return list;
        }

        public static bool IsValidSubMeshItem(Transform child)
        {
            if (child == null) return false;

            if (child.TryGetComponent<SkinnedMeshRenderer>(out var smr))
                return smr.sharedMesh != null && smr.sharedMesh.vertexCount > 0;

            if (child.TryGetComponent<MeshRenderer>(out _) && child.TryGetComponent<MeshFilter>(out var mf))
                return mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0;

            var smrs = child.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < smrs.Length; i++)
            {
                if (smrs[i] != null && smrs[i].sharedMesh != null && smrs[i].sharedMesh.vertexCount > 0)
                    return true;
            }

            var mfs = child.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < mfs.Length; i++)
            {
                if (mfs[i] != null && mfs[i].sharedMesh != null && mfs[i].sharedMesh.vertexCount > 0 &&
                    mfs[i].GetComponent<MeshRenderer>() != null)
                    return true;
            }

            return false;
        }

        public static string GuessCommonClusterName(List<GameObject> objs)
        {
            if (objs == null || objs.Count == 0) return "Accessory";
            if (objs.Count == 1) return objs[0] != null ? objs[0].name : "Accessory";

            string prefix = objs[0].name;
            for (int i = 1; i < objs.Count; i++)
            {
                string name = objs[i].name;
                int len = 0;
                while (len < prefix.Length && len < name.Length &&
                       char.ToLowerInvariant(prefix[len]) == char.ToLowerInvariant(name[len]))
                {
                    len++;
                }
                prefix = prefix.Substring(0, len);
            }

            prefix = prefix.TrimEnd('_', '-', ' ', '.');
            if (string.IsNullOrEmpty(prefix) || prefix.Length < 2)
                return SideOrDigitSuffix.Replace(objs[0].name, "").Trim();
            return prefix;
        }

        public static GameObject FindExistingMenuRoot(VRCAvatarDescriptor avatar, string folderName)
        {
            if (avatar == null || string.IsNullOrEmpty(folderName)) return null;
            var subMenus = avatar.GetComponentsInChildren<NDSubMenu>(true);
            foreach (var sm in subMenus)
            {
                if (sm == null) continue;
                if (string.Equals(sm.MenuName, folderName, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(sm.gameObject.name, folderName, StringComparison.OrdinalIgnoreCase))
                {
                    return sm.gameObject;
                }
            }
            return null;
        }

        public static (int nextIndex, int existingCount, string sharedParamName, List<string> existingItemNames)
            AnalyzeExistingExclusiveGroup(GameObject rootGo, string folderName)
        {
            string defaultParamName = $"{folderName}_Select".Replace(" ", "_");
            var existingNames = new List<string>();
            if (rootGo == null) return (1, 0, defaultParamName, existingNames);

            var toggles = rootGo.GetComponentsInChildren<NDToggleItem>(true);
            int maxVal = 0;
            int count = 0;
            string paramName = defaultParamName;

            foreach (var t in toggles)
            {
                if (t == null || !t.UseIntParameter) continue;
                count++;
                if (!string.IsNullOrEmpty(t.ParameterName)) paramName = t.ParameterName;
                if (t.ParameterValue > maxVal) maxVal = t.ParameterValue;
            }

            for (int i = 0; i < rootGo.transform.childCount; i++)
            {
                var child = rootGo.transform.GetChild(i);
                if (child.GetComponent<NDSubMenu>() != null)
                    existingNames.Add(child.name);
            }

            int finalCount = Mathf.Max(count, existingNames.Count);
            int nextIdx = Mathf.Max(maxVal + 1, finalCount + 1);
            return (nextIdx, finalCount, paramName, existingNames);
        }

        public static NDSubMenu FindExistingItemSubMenu(GameObject rootGo, string displayName)
        {
            if (rootGo == null || string.IsNullOrEmpty(displayName)) return null;
            foreach (var sub in rootGo.GetComponentsInChildren<NDSubMenu>(true))
            {
                if (sub == null || sub.gameObject == rootGo) continue;
                var n = string.IsNullOrEmpty(sub.MenuName) ? sub.gameObject.name : sub.MenuName;
                if (string.Equals(n, displayName, StringComparison.OrdinalIgnoreCase)) return sub;
            }
            return null;
        }

        public static NDToggleItem FindExistingMainToggle(GameObject subGo)
        {
            if (subGo == null) return null;
            foreach (var t in subGo.GetComponentsInChildren<NDToggleItem>(true))
                if (t != null && t.UseIntParameter) return t;
            return null;
        }

        public static NDToggleItem FindExistingSubToggle(GameObject subGo, string displayName, bool includeInt = false)
        {
            if (subGo == null || string.IsNullOrEmpty(displayName)) return null;
            foreach (var t in subGo.GetComponentsInChildren<NDToggleItem>(true))
            {
                if (t == null || (!includeInt && t.UseIntParameter)) continue;
                if (string.Equals(t.MenuName, displayName, StringComparison.OrdinalIgnoreCase)) return t;
            }
            return null;
        }
    }
}
