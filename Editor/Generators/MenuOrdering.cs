using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace Custom.NDMenuManager.Editor.Generators
{
    /// <summary>
    /// Instance-scoped menu ordering context so concurrent or aborted builds never leak
    /// stale control references across runs.
    /// </summary>
    public sealed class MenuOrderContext : IDisposable
    {
        private readonly Dictionary<VRCExpressionsMenu.Control, MenuOrdering.Key> _keys =
            new Dictionary<VRCExpressionsMenu.Control, MenuOrdering.Key>();

        public void Clear() => _keys.Clear();

        public void Note(VRCExpressionsMenu.Control control, Component source, int orderIndex)
        {
            if (control == null) return;
            _keys[control] = new MenuOrdering.Key(orderIndex, source != null ? MenuOrdering.PathOf(source.transform) : MenuOrdering.EmptyPath);
        }

        public void Apply(VRCExpressionsMenu root)
        {
            if (root == null) return;

            var visited = new HashSet<VRCExpressionsMenu>();
            var pending = new Queue<VRCExpressionsMenu>();
            pending.Enqueue(root);

            while (pending.Count > 0)
            {
                var menu = pending.Dequeue();
                if (menu == null || !visited.Add(menu)) continue;

                MenuOrdering.SortControls(menu.controls, _keys);

                if (menu.controls == null) continue;
                foreach (var control in menu.controls)
                {
                    if (control == null || control.subMenu == null) continue;
                    if (control.type != VRCExpressionsMenu.Control.ControlType.SubMenu) continue;
                    pending.Enqueue(control.subMenu);
                }
            }
        }

        public void Dispose()
        {
            _keys.Clear();
        }
    }

    public static class MenuOrdering
    {
        public struct Key
        {
            public int Order;
            public int[] Path;

            public Key(int order, int[] path)
            {
                Order = order;
                Path = path ?? EmptyPath;
            }
        }

        internal static readonly int[] EmptyPath = new int[0];
        private static readonly MenuOrderContext DefaultContext = new MenuOrderContext();

        public static void Begin()
        {
            DefaultContext.Clear();
        }

        public static void End()
        {
            DefaultContext.Clear();
        }

        public static void Note(VRCExpressionsMenu.Control control, Component source, int orderIndex)
        {
            DefaultContext.Note(control, source, orderIndex);
        }

        public static void Apply(VRCExpressionsMenu root)
        {
            try
            {
                DefaultContext.Apply(root);
            }
            finally
            {
                DefaultContext.Clear();
            }
        }

        public static void SortControls(
            List<VRCExpressionsMenu.Control> controls,
            IDictionary<VRCExpressionsMenu.Control, Key> keys)
        {
            if (controls == null || controls.Count < 2) return;

            var order = new List<int>(controls.Count);
            for (var i = 0; i < controls.Count; i++) order.Add(i);

            order.Sort((a, b) =>
            {
                var compared = Compare(KeyOf(keys, controls[a]), KeyOf(keys, controls[b]));
                return compared != 0 ? compared : a.CompareTo(b);
            });

            var sorted = new List<VRCExpressionsMenu.Control>(controls.Count);
            foreach (var index in order) sorted.Add(controls[index]);
            for (var i = 0; i < sorted.Count; i++) controls[i] = sorted[i];
        }

        public static Key KeyOf(IDictionary<VRCExpressionsMenu.Control, Key> keys, VRCExpressionsMenu.Control control)
        {
            if (keys != null && control != null && keys.TryGetValue(control, out var key)) return key;
            return new Key(0, EmptyPath);
        }

        public static int Compare(Key a, Key b)
        {
            if (a.Order != b.Order) return a.Order < b.Order ? -1 : 1;
            return ComparePaths(a.Path, b.Path);
        }

        public static int ComparePaths(int[] a, int[] b)
        {
            var aEmpty = a == null || a.Length == 0;
            var bEmpty = b == null || b.Length == 0;
            if (aEmpty) return bEmpty ? 0 : -1;
            if (bEmpty) return 1;

            var shared = a.Length < b.Length ? a.Length : b.Length;
            for (var i = 0; i < shared; i++)
            {
                if (a[i] != b[i]) return a[i] < b[i] ? -1 : 1;
            }

            if (a.Length == b.Length) return 0;
            return a.Length < b.Length ? -1 : 1;
        }

        public static int[] PathOf(Transform transform)
        {
            if (transform == null) return EmptyPath;

            var indices = new List<int>();
            var cursor = transform;
            while (cursor != null)
            {
                indices.Add(cursor.GetSiblingIndex());
                cursor = cursor.parent;
            }

            indices.Reverse();
            return indices.ToArray();
        }
    }
}
