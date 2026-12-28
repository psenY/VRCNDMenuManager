using System.Collections.Generic;
using UnityEngine;
using VRC.SDKBase;

namespace Custom.NDMenuManager.Runtime
{
    [AddComponentMenu("ND Menu/ND Menu Root")]
    [DisallowMultipleComponent]
    public class NDMenuRoot : MonoBehaviour, IEditorOnly
    {
        [Header("Menu Mode")]
        [Tooltip("When enabled, replaces the avatar's original Expressions Menu with the ND Menu hierarchy; otherwise appends to it.")]
        public bool overrideOriginalMenu = false;

        [Header("Global Menu Settings")]
        public string rootMenuPrefix = "";
        public bool autoSplitLargeMenus = true;

        [Tooltip("Controls Write Defaults on generated FX layers. Auto matches the avatar's existing FX controller (excluding Additive and single-state Direct BlendTree layers).")]
        public WriteDefaultsMode writeDefaultsMode = WriteDefaultsMode.Auto;

        [Tooltip("When a single menu exceeds bucketThreshold controls (>64 recommended), group pages under 'Page 1', 'Page 2', ... submenus instead of a deep 'Next Page' chain.")]
        public bool autoBucketLargeMenus = true;

        [Tooltip("Threshold above which auto-paging switches to bucketed submenus.")]
        [Min(9)]
        public int bucketThreshold = 64;

        [Tooltip("Direct top-level menu items. If empty, all items under this GameObject hierarchy will be organized.")]
        public List<MonoBehaviour> rootItems = new List<MonoBehaviour>();
    }
}
