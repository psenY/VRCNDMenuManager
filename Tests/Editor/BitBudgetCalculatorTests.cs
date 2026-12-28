using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Custom.NDMenuManager.Editor.UI;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Tests.Editor
{
    public class BitBudgetCalculatorTests
    {
        private GameObject _avatarGo;
        private VRCAvatarDescriptor _desc;
        private VRCExpressionParameters _expParams;

        [SetUp]
        public void SetUp()
        {
            _avatarGo = new GameObject("BudgetTestAvatar");
            _desc = _avatarGo.AddComponent<VRCAvatarDescriptor>();
            _expParams = ScriptableObject.CreateInstance<VRCExpressionParameters>();
            _expParams.parameters = new VRCExpressionParameters.Parameter[0];
            _desc.expressionParameters = _expParams;
        }

        [TearDown]
        public void TearDown()
        {
            if (_expParams != null) Object.DestroyImmediate(_expParams);
            if (_avatarGo != null) Object.DestroyImmediate(_avatarGo);
        }

        [Test]
        public void Calculate_ExcludesSdkAndPhysBoneParams_AndHandlesLocalOnly()
        {
            _expParams.parameters = new[]
            {
                new VRCExpressionParameters.Parameter { name = "IsLocal", valueType = VRCExpressionParameters.ValueType.Bool, networkSynced = true },
                new VRCExpressionParameters.Parameter { name = "Hair_IsGrabbed", valueType = VRCExpressionParameters.ValueType.Bool, networkSynced = true },
                new VRCExpressionParameters.Parameter { name = "BaseBool", valueType = VRCExpressionParameters.ValueType.Bool, networkSynced = true, saved = false },
                new VRCExpressionParameters.Parameter { name = "BaseLocal", valueType = VRCExpressionParameters.ValueType.Float, networkSynced = false }
            };

            var tGo = new GameObject("Hat");
            tGo.transform.SetParent(_avatarGo.transform);
            var toggle = tGo.AddComponent<NDToggleItem>();
            toggle.MenuName = "Hat";
            toggle.ParameterName = "Hat_Toggle";
            toggle.Synced = true;
            toggle.Saved = true;

            var localGo = new GameObject("LocalProp");
            localGo.transform.SetParent(_avatarGo.transform);
            var localToggle = localGo.AddComponent<NDToggleItem>();
            localToggle.MenuName = "LocalProp";
            localToggle.ParameterName = "Local_Prop";
            localToggle.Synced = false;

            var res = BitBudgetCalculator.Calculate(_desc);
            Assert.AreEqual(1, res.baseBits);
            Assert.AreEqual(1, res.addedBits);
            Assert.AreEqual(2, res.totalUsedBits);
            Assert.AreEqual(2, res.excludedSdkCount);
            Assert.AreEqual(2, res.localOnlyCount);
            Assert.AreEqual(1, res.savedBits);
        }

        [Test]
        public void Calculate_SharedIntGroup_TenItems_ReportsSavingsAndNoFalseOptimization()
        {
            for (int i = 1; i <= 10; i++)
            {
                var child = new GameObject($"Outfit_{i}");
                child.transform.SetParent(_avatarGo.transform);
                var t = child.AddComponent<NDToggleItem>();
                t.MenuName = $"Outfit {i}";
                t.ParameterName = "Wardrobe_Select";
                t.UseIntParameter = true;
                t.ParameterValue = i;
                t.Synced = true;
                t.DefaultValue = (i == 3);
            }

            var res = BitBudgetCalculator.Calculate(_desc);
            Assert.AreEqual(8, res.totalUsedBits);
            Assert.AreEqual(2, res.totalBitsSavedByPacking);
            Assert.AreEqual(1, res.parameters.Count);
            Assert.IsFalse(res.parameters[0].IsOptimizable);
            Assert.AreEqual("3", res.parameters[0].DefaultValue);
        }

        [Test]
        public void Calculate_TypeConflict_PromotesToFloatAndFlagsConflict()
        {
            _expParams.parameters = new[]
            {
                new VRCExpressionParameters.Parameter { name = "Shared", valueType = VRCExpressionParameters.ValueType.Bool, networkSynced = true }
            };

            var child = new GameObject("ConflictToggle");
            child.transform.SetParent(_avatarGo.transform);
            var t = child.AddComponent<NDToggleItem>();
            t.ParameterName = "Shared";
            t.UseIntParameter = true;
            t.ParameterValue = 1;
            t.Synced = true;

            var res = BitBudgetCalculator.Calculate(_desc);
            Assert.AreEqual(1, res.typeConflictCount);
            Assert.AreEqual(8, res.totalUsedBits);
            Assert.AreEqual("Float", res.parameters[0].ValueType);
        }

        [Test]
        public void Calculate_RadialPuppet_ReportsActualDefaultValue()
        {
            var child = new GameObject("Radial");
            child.transform.SetParent(_avatarGo.transform);
            var r = child.AddComponent<NDRadialPuppet>();
            r.ParameterName = "HueShift";
            r.DefaultValue = 0.75f;
            r.Synced = true;

            var res = BitBudgetCalculator.Calculate(_desc);
            Assert.AreEqual(8, res.totalUsedBits);
            Assert.AreEqual("0.75", res.parameters[0].DefaultValue);
        }
    }
}
