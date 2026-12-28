using NUnit.Framework;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using Custom.NDMenuManager.Editor.Core;

namespace Custom.NDMenuManager.Tests.Editor
{
    public class AvatarParameterPolicyTests
    {
        [TestCase(VRCExpressionParameters.ValueType.Bool, true, 1)]
        [TestCase(VRCExpressionParameters.ValueType.Int, true, 8)]
        [TestCase(VRCExpressionParameters.ValueType.Float, true, 8)]
        [TestCase(VRCExpressionParameters.ValueType.Bool, false, 0)]
        [TestCase(VRCExpressionParameters.ValueType.Int, false, 0)]
        [TestCase(VRCExpressionParameters.ValueType.Float, false, 0)]
        public void GetBitCost_ReturnsExactVRChatCosts(VRCExpressionParameters.ValueType type, bool synced, int expected)
        {
            Assert.AreEqual(expected, AvatarParameterPolicy.GetBitCost(type, synced));
        }

        [TestCase("IsLocal", true)]
        [TestCase("Viseme", true)]
        [TestCase("GestureLeft", true)]
        [TestCase("VelocityMagnitude", true)]
        [TestCase("EyeHeightAsMeters", true)]
        [TestCase("Hair_IsGrabbed", true)]
        [TestCase("Skirt_Angle", true)]
        [TestCase("Tail_Stretch", true)]
        [TestCase("Ribbon_IsPosed", true)]
        [TestCase("Cheek_Squish", true)]
        [TestCase("MyCustomOutfit", false)]
        [TestCase("", false)]
        public void IsExcludedFromBudget_MatchesSdkAndPhysBoneSuffixes(string name, bool expected)
        {
            Assert.AreEqual(expected, AvatarParameterPolicy.IsExcludedFromBudget(name));
        }

        [Test]
        public void ResolveConflictType_PromotesMismatchedTypesToFloat()
        {
            Assert.AreEqual(VRCExpressionParameters.ValueType.Bool,
                AvatarParameterPolicy.ResolveConflictType(VRCExpressionParameters.ValueType.Bool, VRCExpressionParameters.ValueType.Bool));
            Assert.AreEqual(VRCExpressionParameters.ValueType.Float,
                AvatarParameterPolicy.ResolveConflictType(VRCExpressionParameters.ValueType.Bool, VRCExpressionParameters.ValueType.Int));
            Assert.AreEqual(VRCExpressionParameters.ValueType.Float,
                AvatarParameterPolicy.ResolveConflictType(VRCExpressionParameters.ValueType.Int, VRCExpressionParameters.ValueType.Float));
        }

        [TestCase(1, 0)]
        [TestCase(8, 0)]
        [TestCase(9, 1)]
        [TestCase(12, 4)]
        [TestCase(20, 12)]
        public void CalculateIntPackingSavings_IsAccurate(int count, int expectedSaved)
        {
            Assert.AreEqual(expectedSaved, AvatarParameterPolicy.CalculateIntPackingSavings(count));
        }

        [Test]
        public void SanitizeFileName_RemovesTraversalAndInvalidChars()
        {
            var sanitized = MenuPersistence.SanitizeFileName("../../bad:name*?.png");
            Assert.IsFalse(sanitized.Contains(".."));
            Assert.IsFalse(sanitized.Contains("/"));
            Assert.IsFalse(sanitized.Contains("\\"));
            Assert.IsFalse(sanitized.Contains(":"));
            Assert.IsFalse(sanitized.Contains("*"));
            Assert.IsFalse(sanitized.Contains("?"));
        }
    }
}
