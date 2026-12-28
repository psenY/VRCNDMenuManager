using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using Custom.NDMenuManager.Editor.Generators;

namespace Custom.NDMenuManager.Tests.Editor
{
    public class MenuPagingAndFoldersTests
    {
        private readonly List<Object> _created = new List<Object>();

        private VRCExpressionsMenu Track(VRCExpressionsMenu menu)
        {
            if (menu != null && !_created.Contains(menu)) _created.Add(menu);
            return menu;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _created.Count - 1; i >= 0; i--)
                if (_created[i] != null) Object.DestroyImmediate(_created[i]);
            _created.Clear();
        }

        private VRCExpressionsMenu CreateMenuWithControls(string name, int count)
        {
            var menu = Track(ScriptableObject.CreateInstance<VRCExpressionsMenu>());
            menu.name = name;
            menu.controls = new List<VRCExpressionsMenu.Control>();
            for (int i = 0; i < count; i++)
            {
                menu.controls.Add(new VRCExpressionsMenu.Control
                {
                    name = $"Item_{i + 1}",
                    type = VRCExpressionsMenu.Control.ControlType.Toggle,
                    parameter = new VRCExpressionsMenu.Control.Parameter { name = $"P_{i + 1}" },
                    subParameters = new VRCExpressionsMenu.Control.Parameter[0],
                    labels = new VRCExpressionsMenu.Control.Label[0]
                });
            }
            return menu;
        }

        private static int CountLeafItems(VRCExpressionsMenu root)
        {
            int count = 0;
            var visited = new HashSet<VRCExpressionsMenu>();
            var stack = new Stack<VRCExpressionsMenu>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var m = stack.Pop();
                if (m == null || !visited.Add(m) || m.controls == null) continue;
                foreach (var c in m.controls)
                {
                    if (c == null) continue;
                    if (c.type == VRCExpressionsMenu.Control.ControlType.SubMenu) stack.Push(c.subMenu);
                    else count++;
                }
            }
            return count;
        }

        private static void AssertAllPagesWithinLimit(VRCExpressionsMenu root)
        {
            var visited = new HashSet<VRCExpressionsMenu>();
            var stack = new Stack<VRCExpressionsMenu>();
            stack.Push(root);
            while (stack.Count > 0)
            {
                var m = stack.Pop();
                if (m == null || !visited.Add(m) || m.controls == null) continue;
                Assert.LessOrEqual(m.controls.Count, MenuPager.ControlsPerPage, $"Menu '{m.name}' exceeded MAX_CONTROLS.");
                foreach (var c in m.controls)
                    if (c != null && c.type == VRCExpressionsMenu.Control.ControlType.SubMenu) stack.Push(c.subMenu);
            }
        }

        [Test]
        public void SplitAll_EightControls_DoesNotSplit()
        {
            var root = CreateMenuWithControls("Root8", 8);
            int created = MenuPager.SplitAll(root, onMenuCreated: m => Track(m));
            Assert.AreEqual(0, created);
            Assert.AreEqual(8, root.controls.Count);
        }

        [Test]
        public void SplitAll_TwentyFiveControls_ChainsIteratively()
        {
            var root = CreateMenuWithControls("Root25", 25);
            int created = MenuPager.SplitAll(root, onMenuCreated: m => Track(m));
            Assert.AreEqual(3, created); // 7 + 7 + 7 + 4 = 25
            AssertAllPagesWithinLimit(root);
            Assert.AreEqual(25, CountLeafItems(root));
        }

        [Test]
        public void SplitAll_OverSixtyFourControls_UsesShallowBucketedPaging()
        {
            var root = CreateMenuWithControls("Root70", 70);
            int created = MenuPager.SplitAll(root, autoBucketLargeMenus: true, bucketThreshold: 64, onMenuCreated: m => Track(m));
            Assert.Greater(created, 0);
            AssertAllPagesWithinLimit(root);
            Assert.AreEqual(70, CountLeafItems(root));
            Assert.AreEqual("Group 1", root.controls[0].name);
            Assert.AreEqual("Page 1", root.controls[0].subMenu.controls[0].name);
        }

        [Test]
        public void SplitAll_CyclicMenus_TerminatesSafely()
        {
            var a = CreateMenuWithControls("A", 10);
            var b = CreateMenuWithControls("B", 10);
            a.controls.Add(new VRCExpressionsMenu.Control { name = "ToB", type = VRCExpressionsMenu.Control.ControlType.SubMenu, subMenu = b });
            b.controls.Add(new VRCExpressionsMenu.Control { name = "ToA", type = VRCExpressionsMenu.Control.ControlType.SubMenu, subMenu = a });

            int created = MenuPager.SplitAll(a, onMenuCreated: m => Track(m));
            Assert.Greater(created, 0);
            AssertAllPagesWithinLimit(a);
        }

        [Test]
        public void MenuFolders_GetOrCreatePath_MergesDuplicateAndNormalizedPaths()
        {
            var root = CreateMenuWithControls("Root", 0);
            var m1 = MenuFolders.GetOrCreatePath(root, "Outfits/Hair", null, 0, null, out int r1, onMenuCreated: m => Track(m));
            var m2 = MenuFolders.GetOrCreatePath(root, "outfits\\<b>HAIR</b>//", null, 0, null, out int r2, onMenuCreated: m => Track(m));

            Assert.AreEqual(0, r1);
            Assert.AreEqual(2, r2);
            Assert.AreSame(m1, m2);
            Assert.AreEqual(1, root.controls.Count);
            Assert.AreEqual("Outfits", root.controls[0].name);
            Assert.AreEqual("Hair", root.controls[0].subMenu.controls[0].name);
        }
    }
}
