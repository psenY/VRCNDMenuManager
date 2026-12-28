using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace Custom.NDMenuManager.Editor.Core
{
    /// <summary>
    /// Bakes ND Menu components into standalone project assets under Assets/ND_Generated_&lt;Avatar&gt;/
    /// by reusing MenuBuildCore so baked output matches NDMF non-destructive builds identically.
    /// Original scene descriptor assets are restored untouched after baking.
    /// </summary>
    public static class AssetBaker
    {
        public static string BakeToFolder(VRCAvatarDescriptor avatar)
        {
            if (avatar == null) return null;

            string safeAvatar = MenuPersistence.SanitizeFileName(avatar.gameObject.name, "Avatar");
            string outputFolder = AssetDatabase.GenerateUniqueAssetPath($"Assets/ND_Generated_{safeAvatar}");
            string folderName = System.IO.Path.GetFileName(outputFolder);
            AssetDatabase.CreateFolder("Assets", folderName);

            // Preserve original descriptor references so Manual Bake does not unexpectedly overwrite them
            var origMenu = avatar.expressionsMenu;
            var origParams = avatar.expressionParameters;
            var origLayers = avatar.baseAnimationLayers != null
                ? (VRCAvatarDescriptor.CustomAnimLayer[])avatar.baseAnimationLayers.Clone()
                : null;

            var subObjects = new List<Object>();
            MenuBuildSummary summary;

            try
            {
                summary = MenuBuildCore.Execute(avatar, new MenuBuildOptions
                {
                    StripSourceComponents = false,
                    UseNdmfErrorReport = false,
                    ScrubOrphanedParameters = false,
                    PromoteConflictingParameters = true,
                    OnAssetCreated = obj =>
                    {
                        if (obj != null && !AssetDatabase.Contains(obj))
                            subObjects.Add(obj);
                    }
                });

                if (summary.ComponentCount == 0)
                    return outputFolder;

                // 1. Expression Parameters
                if (summary.ExpressionParameters != null)
                {
                    string epPath = AssetDatabase.GenerateUniqueAssetPath($"{outputFolder}/{safeAvatar}_Parameters.asset");
                    AssetDatabase.CreateAsset(summary.ExpressionParameters, epPath);
                }

                // 2. FX Controller + embedded sub-assets (state machines, states, blend trees)
                if (summary.FxController != null)
                {
                    string fxPath = AssetDatabase.GenerateUniqueAssetPath($"{outputFolder}/{safeAvatar}_FX.controller");
                    AssetDatabase.CreateAsset(summary.FxController, fxPath);

                    foreach (var obj in subObjects)
                    {
                        if (obj == null || AssetDatabase.Contains(obj)) continue;
                        if (obj is AnimatorStateMachine || obj is AnimatorState || obj is BlendTree || obj is StateMachineBehaviour)
                        {
                            AssetDatabase.AddObjectToAsset(obj, summary.FxController);
                        }
                    }
                }

                // 3. Animation Clips (unique sanitized filenames)
                var usedNames = new HashSet<string>();
                for (int i = 0; i < summary.CreatedClips.Count; i++)
                {
                    var clip = summary.CreatedClips[i];
                    if (clip == null || AssetDatabase.Contains(clip)) continue;
                    string safeClip = MenuPersistence.SanitizeFileName(clip.name, $"Clip_{i}");
                    string clipPath = $"{outputFolder}/{safeClip}.anim";
                    if (usedNames.Contains(clipPath))
                        clipPath = AssetDatabase.GenerateUniqueAssetPath(clipPath);
                    usedNames.Add(clipPath);
                    AssetDatabase.CreateAsset(clip, clipPath);
                }

                // 4. Root & Sub-Menus (unique sanitized filenames)
                if (summary.RootMenu != null && !AssetDatabase.Contains(summary.RootMenu))
                {
                    string rootPath = AssetDatabase.GenerateUniqueAssetPath($"{outputFolder}/{safeAvatar}_RootMenu.asset");
                    AssetDatabase.CreateAsset(summary.RootMenu, rootPath);
                }

                for (int i = 0; i < summary.CreatedMenus.Count; i++)
                {
                    var menu = summary.CreatedMenus[i];
                    if (menu == null || AssetDatabase.Contains(menu)) continue;
                    string safeMenu = MenuPersistence.SanitizeFileName(menu.name, $"Menu_{i}");
                    string menuPath = AssetDatabase.GenerateUniqueAssetPath($"{outputFolder}/{safeMenu}.asset");
                    AssetDatabase.CreateAsset(menu, menuPath);
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                return outputFolder;
            }
            finally
            {
                avatar.expressionsMenu = origMenu;
                avatar.expressionParameters = origParams;
                if (origLayers != null) avatar.baseAnimationLayers = origLayers;
            }
        }
    }
}
