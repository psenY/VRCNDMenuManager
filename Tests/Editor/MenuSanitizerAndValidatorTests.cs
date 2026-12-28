using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using Custom.NDMenuManager.Editor.Generators;

namespace Custom.NDMenuManager.Tests.Editor
{
    public class MenuSanitizerAndValidatorTests
    {
        private readonly List<Object> _created = new List<Object>();

        private T Track<T>(T obj) where T : Object
        {
            _created.Add(obj);
            return obj;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _created.Count - 1; i >= 0; i--)
                if (_created[i] != null) Object.DestroyImmediate(_created[i]);
            _created.Clear();
        }

        [Test]
        public void SanitizeAll_FixesInvalidEnum_NullEntries_AndStraySubMenu()
        {
            var root = Track(ScriptableObject.CreateInstance<VRCExpressionsMenu>());
            var orphanSub = Track(ScriptableObject.CreateInstance<VRCExpressionsMenu>());
            root.controls = new List<VRCExpressionsMenu.Control>
            {
                null,
                new VRCExpressionsMenu.Control
                {
                    name = "Broken",
                    type = (VRCExpressionsMenu.Control.ControlType)999,
                    parameter = null,
                    subParameters = null,
                    labels = null,
                    subMenu = orphanSub
                }
            };

            int repaired = MenuSanitizer.SanitizeAll(root);
            Assert.GreaterOrEqual(repaired, 5);
            Assert.AreEqual(1, root.controls.Count);
            Assert.AreEqual(VRCExpressionsMenu.Control.ControlType.Button, root.controls[0].type);
            Assert.IsNotNull(root.controls[0].parameter);
            Assert.IsNotNull(root.controls[0].subParameters);
            Assert.IsNotNull(root.controls[0].labels);
            Assert.IsNull(root.controls[0].subMenu);
        }

        [Test]
        public void SanitizeAll_ScrubsOrphanedParams_KeepsDeclaredAndSdkParams()
        {
            var root = Track(ScriptableObject.CreateInstance<VRCExpressionsMenu>());
            var expParams = Track(ScriptableObject.CreateInstance<VRCExpressionParameters>());
            expParams.parameters = new[]
            {
                new VRCExpressionParameters.Parameter { name = "ValidParam", valueType = VRCExpressionParameters.ValueType.Bool }
            };

            root.controls = new List<VRCExpressionsMenu.Control>
            {
                new VRCExpressionsMenu.Control
                {
                    name = "Orphan",
                    type = VRCExpressionsMenu.Control.ControlType.Toggle,
                    parameter = new VRCExpressionsMenu.Control.Parameter { name = "MissingParam" },
                    subParameters = new[] { new VRCExpressionsMenu.Control.Parameter { name = "MissingSub" } },
                    labels = new VRCExpressionsMenu.Control.Label[0]
                },
                new VRCExpressionsMenu.Control
                {
                    name = "SdkParam",
                    type = VRCExpressionsMenu.Control.ControlType.Toggle,
                    parameter = new VRCExpressionsMenu.Control.Parameter { name = "IsLocal" },
                    subParameters = new VRCExpressionsMenu.Control.Parameter[0],
                    labels = new VRCExpressionsMenu.Control.Label[0]
                },
                new VRCExpressionsMenu.Control
                {
                    name = "PbParam",
                    type = VRCExpressionsMenu.Control.ControlType.Toggle,
                    parameter = new VRCExpressionsMenu.Control.Parameter { name = "Hair_IsGrabbed" },
                    subParameters = new VRCExpressionsMenu.Control.Parameter[0],
                    labels = new VRCExpressionsMenu.Control.Label[0]
                },
                new VRCExpressionsMenu.Control
                {
                    name = "Good",
                    type = VRCExpressionsMenu.Control.ControlType.Toggle,
                    parameter = new VRCExpressionsMenu.Control.Parameter { name = "ValidParam" },
                    subParameters = new VRCExpressionsMenu.Control.Parameter[0],
                    labels = new VRCExpressionsMenu.Control.Label[0]
                }
            };

            MenuSanitizer.SanitizeAll(root, expParams, scrubOrphanedParameters: true);
            Assert.AreEqual("", root.controls[0].parameter.name);
            Assert.AreEqual("", root.controls[0].subParameters[0].name);
            Assert.AreEqual("IsLocal", root.controls[1].parameter.name);
            Assert.AreEqual("Hair_IsGrabbed", root.controls[2].parameter.name);
            Assert.AreEqual("ValidParam", root.controls[3].parameter.name);
        }

        [Test]
        public void Validator_ReportsCycle_Duplicates_AndMissingParameters()
        {
            var root = Track(ScriptableObject.CreateInstance<VRCExpressionsMenu>());
            root.name = "Root";
            var expParams = Track(ScriptableObject.CreateInstance<VRCExpressionParameters>());
            expParams.parameters = new VRCExpressionParameters.Parameter[0];

            root.controls = new List<VRCExpressionsMenu.Control>
            {
                new VRCExpressionsMenu.Control { name = "Dup", type = VRCExpressionsMenu.Control.ControlType.Toggle, parameter = new VRCExpressionsMenu.Control.Parameter { name = "Ghost" } },
                new VRCExpressionsMenu.Control { name = "Dup", type = VRCExpressionsMenu.Control.ControlType.Toggle, parameter = new VRCExpressionsMenu.Control.Parameter { name = "Ghost" } },
                new VRCExpressionsMenu.Control { name = "Loop", type = VRCExpressionsMenu.Control.ControlType.SubMenu, subMenu = root }
            };

            var findings = MenuValidator.BuildFindings(root, expParams);
            Assert.That(findings, Does.Contain("cyclic"));
            Assert.That(findings, Does.Contain("Ghost"));
            Assert.That(findings, Does.Contain("Dup"));
        }
    }
}
