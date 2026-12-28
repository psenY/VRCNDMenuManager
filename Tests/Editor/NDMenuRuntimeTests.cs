using System;
using NUnit.Framework;
using UnityEngine;
using VRC.SDKBase;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Tests.Editor
{
    public class NDMenuRuntimeTests
    {
        private GameObject _go;

        [SetUp]
        public void SetUp()
        {
            _go = new GameObject("TestAvatar");
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) UnityEngine.Object.DestroyImmediate(_go);
        }

        [TestCase(typeof(NDMenuRoot))]
        [TestCase(typeof(NDToggleItem))]
        [TestCase(typeof(NDToggleGroup))]
        [TestCase(typeof(NDRadialPuppet))]
        [TestCase(typeof(NDSubMenu))]
        public void RuntimeComponent_ImplementsIEditorOnly(Type componentType)
        {
            Assert.IsTrue(typeof(IEditorOnly).IsAssignableFrom(componentType),
                $"{componentType.Name} must implement VRC.SDKBase.IEditorOnly.");
        }

        [Test]
        public void IndMenuItem_ExtendsIEditorOnly()
        {
            Assert.IsTrue(typeof(IEditorOnly).IsAssignableFrom(typeof(INDMenuItem)));
        }

        [Test]
        public void NDToggleItem_BitCost_RespectsSyncedAndIntMode()
        {
            var toggle = _go.AddComponent<NDToggleItem>();
            toggle.Synced = true;
            toggle.UseIntParameter = false;
            Assert.AreEqual(1, toggle.GetBitCost());

            toggle.UseIntParameter = true;
            Assert.AreEqual(8, toggle.GetBitCost());

            toggle.Synced = false;
            Assert.AreEqual(0, toggle.GetBitCost());
        }

        [Test]
        public void NDToggleGroup_And_RadialPuppet_BitCost_RespectSynced()
        {
            var group = _go.AddComponent<NDToggleGroup>();
            group.Synced = true;
            Assert.AreEqual(8, group.GetBitCost());
            group.Synced = false;
            Assert.AreEqual(0, group.GetBitCost());

            var radial = _go.AddComponent<NDRadialPuppet>();
            radial.Synced = true;
            Assert.AreEqual(8, radial.GetBitCost());
            radial.Synced = false;
            Assert.AreEqual(0, radial.GetBitCost());

            var sub = _go.AddComponent<NDSubMenu>();
            Assert.AreEqual(0, sub.GetBitCost());
        }

        [Test]
        public void NDMenuRoot_Defaults_AreBackwardCompatible()
        {
            var root = _go.AddComponent<NDMenuRoot>();
            Assert.IsFalse(root.overrideOriginalMenu);
            Assert.IsTrue(root.autoSplitLargeMenus);
            Assert.AreEqual(WriteDefaultsMode.Auto, root.writeDefaultsMode);
            Assert.IsTrue(root.autoBucketLargeMenus);
            Assert.AreEqual(64, root.bucketThreshold);
        }
    }
}
