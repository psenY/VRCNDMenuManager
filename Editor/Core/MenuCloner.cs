using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using Object = UnityEngine.Object;

namespace Custom.NDMenuManager.Editor.Core
{
    /// <summary>
    /// Cycle-safe deep cloner for VRCExpressionsMenu trees.
    /// Ensures non-destructive builds never mutate nested project VRCExpressionsMenu .asset files.
    /// </summary>
    public static class MenuCloner
    {
        public static VRCExpressionsMenu DeepClone(
            VRCExpressionsMenu root,
            Action<VRCExpressionsMenu, VRCExpressionsMenu> onCloned = null)
        {
            if (root == null) return null;
            var map = new Dictionary<VRCExpressionsMenu, VRCExpressionsMenu>();
            return CloneRecursive(root, map, onCloned);
        }

        private static VRCExpressionsMenu CloneRecursive(
            VRCExpressionsMenu source,
            Dictionary<VRCExpressionsMenu, VRCExpressionsMenu> map,
            Action<VRCExpressionsMenu, VRCExpressionsMenu> onCloned)
        {
            if (source == null) return null;
            if (map.TryGetValue(source, out var existing))
                return existing;

            var clone = Object.Instantiate(source);
            clone.name = source.name;
            map[source] = clone;
            onCloned?.Invoke(source, clone);

            if (clone.controls == null)
            {
                clone.controls = new List<VRCExpressionsMenu.Control>();
                return clone;
            }

            var newControls = new List<VRCExpressionsMenu.Control>(clone.controls.Count);
            for (int i = 0; i < clone.controls.Count; i++)
            {
                var srcCtrl = clone.controls[i];
                if (srcCtrl == null)
                {
                    newControls.Add(null);
                    continue;
                }

                var clonedCtrl = CloneControl(srcCtrl);
                if (clonedCtrl.type == VRCExpressionsMenu.Control.ControlType.SubMenu && clonedCtrl.subMenu != null)
                {
                    clonedCtrl.subMenu = CloneRecursive(clonedCtrl.subMenu, map, onCloned);
                }

                newControls.Add(clonedCtrl);
            }

            clone.controls = newControls;
            return clone;
        }

        public static VRCExpressionsMenu.Control CloneControl(VRCExpressionsMenu.Control src)
        {
            if (src == null) return null;

            var paramClone = src.parameter != null
                ? new VRCExpressionsMenu.Control.Parameter { name = src.parameter.name }
                : new VRCExpressionsMenu.Control.Parameter { name = "" };

            VRCExpressionsMenu.Control.Parameter[] subParamsClone;
            if (src.subParameters != null)
            {
                subParamsClone = new VRCExpressionsMenu.Control.Parameter[src.subParameters.Length];
                for (int i = 0; i < src.subParameters.Length; i++)
                {
                    var sp = src.subParameters[i];
                    subParamsClone[i] = sp != null
                        ? new VRCExpressionsMenu.Control.Parameter { name = sp.name }
                        : new VRCExpressionsMenu.Control.Parameter { name = "" };
                }
            }
            else
            {
                subParamsClone = Array.Empty<VRCExpressionsMenu.Control.Parameter>();
            }

            VRCExpressionsMenu.Control.Label[] labelsClone;
            if (src.labels != null)
            {
                labelsClone = new VRCExpressionsMenu.Control.Label[src.labels.Length];
                for (int i = 0; i < src.labels.Length; i++)
                {
                    labelsClone[i] = new VRCExpressionsMenu.Control.Label
                    {
                        name = src.labels[i].name,
                        icon = src.labels[i].icon
                    };
                }
            }
            else
            {
                labelsClone = Array.Empty<VRCExpressionsMenu.Control.Label>();
            }

            return new VRCExpressionsMenu.Control
            {
                name = src.name,
                icon = src.icon,
                type = src.type,
                parameter = paramClone,
                value = src.value,
                style = src.style,
                subMenu = src.subMenu,
                subParameters = subParamsClone,
                labels = labelsClone
            };
        }
    }
}
