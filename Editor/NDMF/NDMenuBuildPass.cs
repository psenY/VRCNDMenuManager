using nadena.dev.ndmf;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;
using Custom.NDMenuManager.Editor.Core;

namespace Custom.NDMenuManager.Editor.NDMF
{
    public static class NDMenuBuildPass
    {
        public static void Execute(BuildContext context)
        {
            if (context == null || context.AvatarRootObject == null) return;

            var descriptor = context.AvatarRootObject.GetComponent<VRCAvatarDescriptor>();
            if (descriptor == null) return;

            MenuBuildCore.Execute(descriptor, new MenuBuildOptions
            {
                StripSourceComponents = true,
                UseNdmfErrorReport = true,
                ScrubOrphanedParameters = false,
                PromoteConflictingParameters = true,
                OnObjectReplaced = (oldObj, newObj) =>
                {
                    if (oldObj == null || newObj == null) return;
                    var oldRef = ObjectRegistry.GetReference(oldObj);
                    if (oldRef != null)
                        ObjectRegistry.TryRegisterReplacedObject(oldRef, newObj);
                },
                OnAssetCreated = asset =>
                {
                    if (asset == null || EditorUtility.IsPersistent(asset)) return;
                    // Save top-level generated assets via NDMF IAssetSaver; AnimatorStateMachine,
                    // AnimatorState, and BlendTree stay embedded inside their AnimatorController.
                    if (asset is VRCExpressionsMenu ||
                        asset is VRCExpressionParameters ||
                        asset is AnimationClip ||
                        asset is AnimatorController)
                    {
                        context.AssetSaver?.SaveAsset(asset);
                    }
                }
            });
        }
    }
}
