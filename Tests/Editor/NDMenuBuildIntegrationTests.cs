using System.Collections.Generic;
using System.Linq;
using nadena.dev.ndmf;
using NUnit.Framework;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Tests.Editor
{
    public class NDMenuBuildIntegrationTests
    {
        private readonly List<Object> _toDestroy = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _toDestroy.Count - 1; i >= 0; i--)
                if (_toDestroy[i] != null) Object.DestroyImmediate(_toDestroy[i]);
            _toDestroy.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            _toDestroy.Add(obj);
            return obj;
        }

        [Test]
        public void ProcessAvatar_FullBuild_ClonesSubMenusNonDestructively_MatchesWD_AndStripsComponents()
        {
            var avatarGo = Track(new GameObject("NDMF_TestAvatar"));
            var desc = avatarGo.AddComponent<VRCAvatarDescriptor>();

            // Original FX controller authored with Write Defaults ON
            var origFx = Track(new AnimatorController { name = "OrigFX" });
            var sm = new AnimatorStateMachine { name = "Base" };
            var baseState = sm.AddState("Idle");
            baseState.writeDefaultValues = true;
            origFx.AddLayer(new AnimatorControllerLayer { name = "Base", defaultWeight = 1f, stateMachine = sm });

            desc.baseAnimationLayers = new[]
            {
                new VRCAvatarDescriptor.CustomAnimLayer
                {
                    type = VRCAvatarDescriptor.AnimLayerType.FX,
                    animatorController = origFx,
                    isDefault = false,
                    isEnabled = true
                }
            };

            // Original root menu + nested sub-menu (must NOT be mutated by NDMF build!)
            var origSub = Track(ScriptableObject.CreateInstance<VRCExpressionsMenu>());
            origSub.name = "ExistingSub";
            origSub.controls = new List<VRCExpressionsMenu.Control>
            {
                new VRCExpressionsMenu.Control
                {
                    name = "OriginalItem",
                    type = VRCExpressionsMenu.Control.ControlType.Toggle,
                    parameter = new VRCExpressionsMenu.Control.Parameter { name = "OrigParam" },
                    subParameters = new VRCExpressionsMenu.Control.Parameter[0],
                    labels = new VRCExpressionsMenu.Control.Label[0]
                }
            };

            var origRoot = Track(ScriptableObject.CreateInstance<VRCExpressionsMenu>());
            origRoot.name = "OrigRoot";
            origRoot.controls = new List<VRCExpressionsMenu.Control>
            {
                new VRCExpressionsMenu.Control
                {
                    name = "SharedFolder",
                    type = VRCExpressionsMenu.Control.ControlType.SubMenu,
                    subMenu = origSub,
                    parameter = new VRCExpressionsMenu.Control.Parameter { name = "" },
                    subParameters = new VRCExpressionsMenu.Control.Parameter[0],
                    labels = new VRCExpressionsMenu.Control.Label[0]
                }
            };
            desc.expressionsMenu = origRoot;

            var origParams = Track(ScriptableObject.CreateInstance<VRCExpressionParameters>());
            origParams.parameters = new[]
            {
                new VRCExpressionParameters.Parameter { name = "OrigParam", valueType = VRCExpressionParameters.ValueType.Bool, networkSynced = true }
            };
            desc.expressionParameters = origParams;

            // Author ND Menu components under avatar (duplicate folder merging + toggle + local toggle + group with AllowAllOff)
            var rootCfg = avatarGo.AddComponent<NDMenuRoot>();
            rootCfg.writeDefaultsMode = WriteDefaultsMode.Auto;

            var folderGo = new GameObject("FolderA");
            folderGo.transform.SetParent(avatarGo.transform);
            var folder = folderGo.AddComponent<NDSubMenu>();
            folder.MenuName = "sharedfolder"; // should merge with Existing "SharedFolder"!

            var hatGo = new GameObject("Hat");
            hatGo.transform.SetParent(folderGo.transform);
            var hatToggle = hatGo.AddComponent<NDToggleItem>();
            hatToggle.MenuName = "Hat";
            hatToggle.ParameterName = "ND Hat"; // spaces must normalize identically across params, FX & menu
            hatToggle.Synced = true;
            hatToggle.Saved = true;
            hatToggle.objectTargets.Add(new GameObjectToggleTarget { targetObject = hatGo, activeWhenOn = true });

            var localGo = new GameObject("LocalThing");
            localGo.transform.SetParent(folderGo.transform);
            var localToggle = localGo.AddComponent<NDToggleItem>();
            localToggle.MenuName = "LocalThing";
            localToggle.ParameterName = "ND_Local";
            localToggle.Synced = false;
            localToggle.objectTargets.Add(new GameObjectToggleTarget { targetObject = localGo, activeWhenOn = true });

            var groupGo = new GameObject("Outfits");
            groupGo.transform.SetParent(avatarGo.transform);
            var group = groupGo.AddComponent<NDToggleGroup>();
            group.MenuName = "Outfits";
            group.ParameterName = "ND_Outfit";
            group.AllowAllOff = true;
            group.DefaultIndex = 1;
            var outfitA = new GameObject("OutfitA");
            outfitA.transform.SetParent(groupGo.transform);
            var outfitB = new GameObject("OutfitB");
            outfitB.transform.SetParent(groupGo.transform);
            group.options.Add(new ToggleGroupOption { optionName = "A", objectTargets = new List<GameObjectToggleTarget> { new GameObjectToggleTarget { targetObject = outfitA, activeWhenOn = true } } });
            group.options.Add(new ToggleGroupOption { optionName = "B", objectTargets = new List<GameObjectToggleTarget> { new GameObjectToggleTarget { targetObject = outfitB, activeWhenOn = true } } });

            // Run REAL NDMF AvatarProcessor.ManualProcessAvatar (clones & runs full pipeline)
            var clone = Track(AvatarProcessor.ManualProcessAvatar(avatarGo));
            Assert.IsNotNull(clone);

            var builtDesc = clone.GetComponent<VRCAvatarDescriptor>();
            Assert.IsNotNull(builtDesc);

            // 1. Original project assets untouched!
            Assert.AreEqual(1, origRoot.controls.Count, "Original root menu must not be mutated.");
            Assert.AreEqual(1, origSub.controls.Count, "Original nested sub-menu must not be mutated (deep clone required).");
            Assert.AreEqual(1, origParams.parameters.Length, "Original expression parameters must not be mutated.");
            Assert.AreEqual(1, origFx.layers.Length, "Original FX controller must not be mutated.");

            // 2. Authoring components stripped from built avatar
            Assert.AreEqual(0, clone.GetComponentsInChildren<NDMenuRoot>(true).Length);
            Assert.AreEqual(0, clone.GetComponentsInChildren<NDToggleItem>(true).Length);
            Assert.AreEqual(0, clone.GetComponentsInChildren<NDToggleGroup>(true).Length);
            Assert.AreEqual(0, clone.GetComponentsInChildren<NDSubMenu>(true).Length);

            // 3. Duplicate folder merged (1 SharedFolder containing OriginalItem + Hat + LocalThing)
            var mergedFolder = builtDesc.expressionsMenu.controls.FirstOrDefault(c => c.name == "SharedFolder");
            Assert.IsNotNull(mergedFolder);
            Assert.AreEqual(3, mergedFolder.subMenu.controls.Count);

            // 4. Local-only parameter has networkSynced = false
            var builtLocal = builtDesc.expressionParameters.FindParameter("ND_Local");
            Assert.IsNotNull(builtLocal);
            Assert.IsFalse(builtLocal.networkSynced);

            // 5. ToggleGroup AllowAllOff includes "Off" (value 0) + A (1) + B (2)
            var groupCtrl = builtDesc.expressionsMenu.controls.FirstOrDefault(c => c.name == "Outfits");
            Assert.IsNotNull(groupCtrl);
            Assert.AreEqual(3, groupCtrl.subMenu.controls.Count);
            Assert.AreEqual("Off", groupCtrl.subMenu.controls[0].name);
            Assert.AreEqual(0f, groupCtrl.subMenu.controls[0].value);

            // 6. Auto-detected Write Defaults ON applied to generated FX layers & normalized param matches everywhere
            Assert.IsNotNull(builtDesc.expressionParameters.FindParameter("ND_Hat"));
            Assert.IsTrue(mergedFolder.subMenu.controls.Any(c => c.name == "Hat" && c.parameter.name == "ND_Hat"));
            var builtFx = builtDesc.baseAnimationLayers.First(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX).animatorController as AnimatorController;
            Assert.IsNotNull(builtFx);
            Assert.IsTrue(builtFx.parameters.Any(p => p.name == "ND_Hat"));
            var hatLayer = builtFx.layers.FirstOrDefault(l => l.name == "ND_Hat");
            Assert.IsNotNull(hatLayer);
            Assert.IsTrue(hatLayer.stateMachine.states.All(s => s.state.writeDefaultValues),
                "Generated states should inherit auto-detected WD ON from existing FX controller.");
        }
    }
}
