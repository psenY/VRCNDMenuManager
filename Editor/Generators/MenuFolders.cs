using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace Custom.NDMenuManager.Editor.Generators
{
    /// <summary>
    /// Creates or reuses sub-menu folders with normalized name and multi-segment path matching.
    /// Duplicate folders under the same parent (e.g. "Outfits/Hair", "outfits//hair/", "Outfits\\Hair")
    /// merge into a single VRCExpressionsMenu node using first-seen display casing.
    /// </summary>
    public static class MenuFolders
    {
        private static readonly Regex RichText = new Regex("<.*?>", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.Compiled);

        public static string Normalize(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";

            var text = RichText.Replace(name, " ");
            text = text.Replace("\\n", " ").Replace("\n", " ").Replace("\r", " ");
            text = text.ToLowerInvariant();
            return Spaces.Replace(text, " ").Trim();
        }

        /// <summary>
        /// Splits a folder path like "Outfits\\Hair//Casual/" into trimmed non-empty segments.
        /// </summary>
        public static string[] SplitPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return Array.Empty<string>();

            // Strip rich-text tags before splitting on '/' so closing tags like </b> or </color>
            // never split a single folder name into multiple path segments.
            var withoutTags = RichText.Replace(path, "");
            var unified = withoutTags.Replace('\\', '/');
            var raw = unified.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            var segments = new List<string>(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                var seg = raw[i].Trim();
                if (seg.Length > 0) segments.Add(seg);
            }
            return segments.ToArray();
        }

        public static VRCExpressionsMenu Find(VRCExpressionsMenu parentMenu, string name)
        {
            if (parentMenu == null || parentMenu.controls == null) return null;

            var wanted = Normalize(name);
            if (wanted.Length == 0) return null;

            foreach (var control in parentMenu.controls)
            {
                if (control == null || control.subMenu == null) continue;
                if (control.type != VRCExpressionsMenu.Control.ControlType.SubMenu) continue;
                if (Normalize(control.name) == wanted) return control.subMenu;
            }

            return null;
        }

        public static VRCExpressionsMenu GetOrCreate(
            VRCExpressionsMenu parentMenu,
            string name,
            Texture2D icon,
            int orderIndex,
            Component source,
            out bool reused,
            MenuOrderContext orderContext = null,
            Action<VRCExpressionsMenu> onMenuCreated = null)
        {
            reused = false;
            if (parentMenu == null) return null;

            var existing = Find(parentMenu, name);
            if (existing != null)
            {
                reused = true;
                return existing;
            }

            if (parentMenu.controls == null)
            {
                parentMenu.controls = new List<VRCExpressionsMenu.Control>();
            }

            var displayName = string.IsNullOrEmpty(name) ? "" : name.Trim();
            var subMenu = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
            subMenu.name = "SubMenu_" + displayName;
            subMenu.controls = new List<VRCExpressionsMenu.Control>();
            onMenuCreated?.Invoke(subMenu);

            var control = new VRCExpressionsMenu.Control
            {
                name = displayName,
                icon = icon,
                type = VRCExpressionsMenu.Control.ControlType.SubMenu,
                subMenu = subMenu,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = "" },
                subParameters = Array.Empty<VRCExpressionsMenu.Control.Parameter>(),
                labels = Array.Empty<VRCExpressionsMenu.Control.Label>()
            };

            parentMenu.controls.Add(control);
            if (orderContext != null) orderContext.Note(control, source, orderIndex);
            else MenuOrdering.Note(control, source, orderIndex);

            return subMenu;
        }

        /// <summary>
        /// Walks or creates a multi-segment slash/backslash folder path, merging duplicates
        /// case-insensitively at every segment while preserving first-seen display casing.
        /// </summary>
        public static VRCExpressionsMenu GetOrCreatePath(
            VRCExpressionsMenu rootMenu,
            string folderPath,
            Texture2D leafIcon,
            int orderIndex,
            Component source,
            out int reusedCount,
            MenuOrderContext orderContext = null,
            Action<VRCExpressionsMenu> onMenuCreated = null)
        {
            reusedCount = 0;
            if (rootMenu == null) return null;

            var segments = SplitPath(folderPath);
            if (segments.Length == 0) return rootMenu;

            var current = rootMenu;
            for (int i = 0; i < segments.Length; i++)
            {
                bool isLeaf = (i == segments.Length - 1);
                var icon = isLeaf ? leafIcon : null;
                var segOrder = isLeaf ? orderIndex : 0;
                current = GetOrCreate(current, segments[i], icon, segOrder, source, out bool reused, orderContext, onMenuCreated);
                if (reused) reusedCount++;
            }

            return current;
        }
    }
}
