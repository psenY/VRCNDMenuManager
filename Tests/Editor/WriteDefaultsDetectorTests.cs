using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;
using Custom.NDMenuManager.Editor.Core;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Tests.Editor
{
    public class WriteDefaultsDetectorTests
    {
        private AnimatorController _controller;

        [SetUp]
        public void SetUp()
        {
            _controller = new AnimatorController { name = "TestFX" };
        }

        [TearDown]
        public void TearDown()
        {
            if (_controller != null) Object.DestroyImmediate(_controller);
        }

        private AnimatorControllerLayer AddLayer(string name, AnimatorLayerBlendingMode mode = AnimatorLayerBlendingMode.Override)
        {
            var sm = new AnimatorStateMachine { name = name };
            var layer = new AnimatorControllerLayer { name = name, blendingMode = mode, defaultWeight = 1f, stateMachine = sm };
            _controller.AddLayer(layer);
            return layer;
        }

        [Test]
        public void Analyze_AllOffStates_ResolvesOff()
        {
            var layer = AddLayer("Outfits");
            var s1 = layer.stateMachine.AddState("A");
            s1.writeDefaultValues = false;
            var s2 = layer.stateMachine.AddState("B");
            s2.writeDefaultValues = false;

            var res = WriteDefaultsDetector.Analyze(_controller, WriteDefaultsMode.Auto);
            Assert.IsFalse(res.resolvedWriteDefaults);
            Assert.IsFalse(res.hasMixedStates);
            Assert.AreEqual(2, res.offStateCount);
        }

        [Test]
        public void Analyze_AllOnStates_ResolvesOn()
        {
            var layer = AddLayer("Outfits");
            var s1 = layer.stateMachine.AddState("A");
            s1.writeDefaultValues = true;
            var s2 = layer.stateMachine.AddState("B");
            s2.writeDefaultValues = true;

            var res = WriteDefaultsDetector.Analyze(_controller, WriteDefaultsMode.Auto);
            Assert.IsTrue(res.resolvedWriteDefaults);
            Assert.IsFalse(res.hasMixedStates);
            Assert.AreEqual(2, res.onStateCount);
        }

        [Test]
        public void Analyze_ExemptsAdditiveAndSingleStateDirectBlendTreeLayers()
        {
            var normal = AddLayer("Normal");
            var n1 = normal.stateMachine.AddState("Off");
            n1.writeDefaultValues = false;

            var additive = AddLayer("Additive", AnimatorLayerBlendingMode.Additive);
            var a1 = additive.stateMachine.AddState("AddOn");
            a1.writeDefaultValues = true;

            var directLayer = AddLayer("DirectBT");
            var dState = directLayer.stateMachine.AddState("Direct");
            dState.writeDefaultValues = true;
            var bt = new BlendTree { blendType = BlendTreeType.Direct };
            dState.motion = bt;
            directLayer.stateMachine.defaultState = dState;

            var res = WriteDefaultsDetector.Analyze(_controller, WriteDefaultsMode.Auto);
            Assert.IsFalse(res.resolvedWriteDefaults);
            Assert.IsFalse(res.hasMixedStates);
            Assert.AreEqual(2, res.exemptLayerCount);
            Assert.AreEqual(1, res.offStateCount);
            Assert.AreEqual(0, res.onStateCount);

            Object.DestroyImmediate(bt);
        }

        [Test]
        public void Analyze_MixedStates_FlagsMixedAndRespectsForceOverrides()
        {
            var layer = AddLayer("Mixed");
            var s1 = layer.stateMachine.AddState("On1");
            s1.writeDefaultValues = true;
            var s2 = layer.stateMachine.AddState("Off1");
            s2.writeDefaultValues = false;
            var s3 = layer.stateMachine.AddState("Off2");
            s3.writeDefaultValues = false;

            var autoRes = WriteDefaultsDetector.Analyze(_controller, WriteDefaultsMode.Auto);
            Assert.IsTrue(autoRes.hasMixedStates);
            Assert.IsFalse(autoRes.resolvedWriteDefaults);

            var forceOn = WriteDefaultsDetector.Analyze(_controller, WriteDefaultsMode.ForceOn);
            Assert.IsTrue(forceOn.resolvedWriteDefaults);

            var forceOff = WriteDefaultsDetector.Analyze(_controller, WriteDefaultsMode.ForceOff);
            Assert.IsFalse(forceOff.resolvedWriteDefaults);
        }
    }
}
