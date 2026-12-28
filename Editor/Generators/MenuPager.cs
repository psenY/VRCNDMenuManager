using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace Custom.NDMenuManager.Editor.Generators
{
    /// <summary>
    /// Final-pass menu pagination.
    /// - For 9..bucketThreshold controls (default 64): iteratively chains 7 controls + "Next Page"
    ///   submenu (matching Modular Avatar & VRCFury).
    /// - For &gt;bucketThreshold controls when autoBucket is enabled: partitions controls into balanced
    ///   "Page 1", "Page 2", ... submenus (recursively bucketed if needed) so navigation depth stays
    ///   shallow instead of creating a deep linked chain.
    /// - Cycle-safe via visited set so cyclic SubMenu graphs never loop infinitely.
    /// </summary>
    public static class MenuPager
    {
        public const string DefaultNextPageText = "Next Page";
        public const string DefaultPagePrefix = "Page ";
        public const int DefaultBucketThreshold = 64;

        private const int MaxReasonableControls = 1000;
        private const int FallbackControlsPerPage = 8;
        private const int MinControlsPerPage = 2;

        public static int ControlsPerPage
        {
            get
            {
                var n = VRCExpressionsMenu.MAX_CONTROLS;
                if (n > MaxReasonableControls || n < MinControlsPerPage) n = FallbackControlsPerPage;
                return n;
            }
        }

        public static int SplitAll(
            VRCExpressionsMenu root,
            string nextPageText = DefaultNextPageText,
            Texture2D nextPageIcon = null,
            bool autoBucketLargeMenus = true,
            int bucketThreshold = DefaultBucketThreshold,
            Action<VRCExpressionsMenu> onMenuCreated = null)
        {
            if (root == null) return 0;

            var perPage = ControlsPerPage;
            var effectiveThreshold = Math.Max(perPage + 1, bucketThreshold);
            var visited = new HashSet<VRCExpressionsMenu>();
            var pending = new Queue<VRCExpressionsMenu>();
            pending.Enqueue(root);

            var created = 0;

            while (pending.Count > 0)
            {
                var menu = pending.Dequeue();
                if (menu == null || !visited.Add(menu)) continue;

                var builtPages = new List<VRCExpressionsMenu> { menu };

                if (menu.controls != null && menu.controls.Count > perPage)
                {
                    if (autoBucketLargeMenus && menu.controls.Count > effectiveThreshold)
                    {
                        created += BucketMenu(menu, perPage, builtPages, onMenuCreated);
                    }
                    else
                    {
                        created += ChainSplitMenu(menu, perPage, nextPageText, nextPageIcon, builtPages, onMenuCreated);
                    }
                }

                for (int i = 0; i < builtPages.Count; i++)
                {
                    visited.Add(builtPages[i]);
                }

                for (int i = 0; i < builtPages.Count; i++)
                {
                    var built = builtPages[i];
                    if (built.controls == null) continue;
                    foreach (var control in built.controls)
                    {
                        if (control == null || control.subMenu == null) continue;
                        if (control.type != VRCExpressionsMenu.Control.ControlType.SubMenu) continue;
                        if (!visited.Contains(control.subMenu))
                            pending.Enqueue(control.subMenu);
                    }
                }
            }

            return created;
        }

        private static int ChainSplitMenu(
            VRCExpressionsMenu menu,
            int perPage,
            string nextPageText,
            Texture2D nextPageIcon,
            List<VRCExpressionsMenu> builtPages,
            Action<VRCExpressionsMenu> onMenuCreated)
        {
            int created = 0;
            var page = menu;
            var pageNum = 2;

            while (page.controls != null && page.controls.Count > perPage)
            {
                var nextPage = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
                nextPage.name = $"{menu.name} (Page {pageNum++})";
                nextPage.controls = new List<VRCExpressionsMenu.Control>();
                onMenuCreated?.Invoke(nextPage);

                var moveCount = page.controls.Count - (perPage - 1);
                nextPage.controls.AddRange(page.controls.GetRange(perPage - 1, moveCount));
                page.controls.RemoveRange(perPage - 1, moveCount);

                page.controls.Add(MakeSubMenuControl(
                    string.IsNullOrEmpty(nextPageText) ? DefaultNextPageText : nextPageText,
                    nextPageIcon,
                    nextPage));

                created++;
                builtPages.Add(nextPage);
                page = nextPage;
            }

            return created;
        }

        private static int BucketMenu(
            VRCExpressionsMenu menu,
            int perPage,
            List<VRCExpressionsMenu> builtPages,
            Action<VRCExpressionsMenu> onMenuCreated,
            int level = 0)
        {
            var allControls = new List<VRCExpressionsMenu.Control>(menu.controls);
            menu.controls.Clear();

            var prefix = level == 0 ? DefaultPagePrefix : "Group ";
            var buckets = new List<VRCExpressionsMenu.Control>();
            int created = 0;
            int pageIndex = 1;

            for (int offset = 0; offset < allControls.Count; offset += perPage)
            {
                int count = Math.Min(perPage, allControls.Count - offset);
                string label = $"{prefix}{pageIndex}";
                var pageMenu = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
                pageMenu.name = $"{menu.name} ({label})";
                pageMenu.controls = allControls.GetRange(offset, count);
                onMenuCreated?.Invoke(pageMenu);
                builtPages.Add(pageMenu);
                created++;

                buckets.Add(MakeSubMenuControl(label, null, pageMenu));
                pageIndex++;
            }

            menu.controls.AddRange(buckets);

            // If there are still > perPage buckets (e.g. >64 controls -> 9+ buckets), group buckets
            // recursively into a shallow tree labeled "Group 1", "Group 2", ...
            if (menu.controls.Count > perPage)
            {
                created += BucketMenu(menu, perPage, builtPages, onMenuCreated, level + 1);
            }

            return created;
        }

        private static VRCExpressionsMenu.Control MakeSubMenuControl(string text, Texture2D icon, VRCExpressionsMenu subMenu)
        {
            return new VRCExpressionsMenu.Control
            {
                name = text,
                icon = icon,
                type = VRCExpressionsMenu.Control.ControlType.SubMenu,
                subMenu = subMenu,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = "" },
                subParameters = Array.Empty<VRCExpressionsMenu.Control.Parameter>(),
                labels = Array.Empty<VRCExpressionsMenu.Control.Label>()
            };
        }
    }
}
