using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Custom.NDMenuManager.Editor.Core
{
    /// <summary>
    /// Undo/Dirty/Prefab-safe mutation helpers for Editor UI and authoring tools.
    /// </summary>
    public static class MenuPersistence
    {
        public static void RecordAndModify<T>(T target, string undoName, Action<T> mutate) where T : Object
        {
            if (target == null || mutate == null) return;
            Undo.RecordObject(target, undoName);
            mutate(target);
            EditorUtility.SetDirty(target);
            if (target is Component comp)
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(comp);
            }
            else if (target is GameObject go)
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(go);
            }
        }

        public static GameObject CreateChildGameObject(Transform parent, string name, string undoName)
        {
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, undoName);
            if (parent != null)
            {
                Undo.SetTransformParent(go.transform, parent, undoName);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
            }
            return go;
        }

        public static T AddComponentWithUndo<T>(GameObject target, string undoName) where T : Component
        {
            if (target == null) return null;
            var comp = Undo.AddComponent<T>(target);
            EditorUtility.SetDirty(target);
            PrefabUtility.RecordPrefabInstancePropertyModifications(comp);
            return comp;
        }

        public static void ReparentWithUndo(Transform child, Transform newParent, int siblingIndex, string undoName)
        {
            if (child == null || newParent == null) return;
            Undo.SetTransformParent(child, newParent, undoName);
            if (siblingIndex >= 0)
            {
                child.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, newParent.childCount - 1));
            }
            EditorUtility.SetDirty(child.gameObject);
            EditorUtility.SetDirty(newParent.gameObject);
        }

        public static string SanitizeFileName(string name, string fallback = "Item")
        {
            if (string.IsNullOrWhiteSpace(name)) return fallback;

            var invalid = System.IO.Path.GetInvalidFileNameChars();
            var chars = name.Trim().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                char c = chars[i];
                if (c == ' ' || c == '/' || c == '\\' || c == ':' || c == '.' ||
                    Array.IndexOf(invalid, c) >= 0)
                {
                    chars[i] = '_';
                }
            }

            var result = new string(chars).Trim('_');
            while (result.Contains("__")) result = result.Replace("__", "_");
            return string.IsNullOrEmpty(result) ? fallback : result;
        }
    }
}
