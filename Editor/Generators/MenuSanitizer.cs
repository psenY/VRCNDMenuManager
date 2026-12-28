using System;
using System.Collections.Generic;
using VRC.SDK3.Avatars.ScriptableObjects;
using Custom.NDMenuManager.Editor.Core;

namespace Custom.NDMenuManager.Editor.Generators
{
    /// <summary>
    /// Repairs structurally invalid menu controls before the avatar is built:
    /// - Removes null control entries.
    /// - Fixes out-of-range ControlType enum values to Button.
    /// - Ensures parameter, subParameters, and labels are non-null (and clears null subParameters).
    /// - Clears subMenu references on non-SubMenu controls.
    /// - Optionally scrubs orphaned parameter/subParameter names absent from VRCExpressionParameters
    ///   (matching Modular Avatar's FixupExpressionsMenuPass; predefined VRChat SDK params are kept).
    /// </summary>
    public static class MenuSanitizer
    {
        public static int SanitizeAll(VRCExpressionsMenu root)
        {
            return SanitizeAll(root, null, false);
        }

        public static int SanitizeAll(
            VRCExpressionsMenu root,
            VRCExpressionParameters parameters,
            bool scrubOrphanedParameters)
        {
            if (root == null) return 0;

            HashSet<string> declared = null;
            if (scrubOrphanedParameters && parameters != null && parameters.parameters != null)
            {
                declared = new HashSet<string>(StringComparer.Ordinal);
                foreach (var p in parameters.parameters)
                {
                    if (p != null && !string.IsNullOrEmpty(p.name))
                        declared.Add(p.name);
                }
            }

            var visited = new HashSet<VRCExpressionsMenu>();
            var pending = new Queue<VRCExpressionsMenu>();
            pending.Enqueue(root);

            var repaired = 0;

            while (pending.Count > 0)
            {
                var menu = pending.Dequeue();
                if (menu == null || !visited.Add(menu)) continue;

                if (menu.controls == null)
                {
                    menu.controls = new List<VRCExpressionsMenu.Control>();
                    repaired++;
                    continue;
                }

                for (int i = menu.controls.Count - 1; i >= 0; i--)
                {
                    if (menu.controls[i] == null)
                    {
                        menu.controls.RemoveAt(i);
                        repaired++;
                    }
                }

                foreach (var control in menu.controls)
                {
                    repaired += Repair(control, declared);

                    if (control.type == VRCExpressionsMenu.Control.ControlType.SubMenu)
                    {
                        if (control.subMenu != null) pending.Enqueue(control.subMenu);
                    }
                    else if (control.subMenu != null)
                    {
                        control.subMenu = null;
                        repaired++;
                    }
                }
            }

            return repaired;
        }

        private static int Repair(VRCExpressionsMenu.Control control, HashSet<string> declared)
        {
            var repaired = 0;

            if (!Enum.IsDefined(typeof(VRCExpressionsMenu.Control.ControlType), control.type))
            {
                control.type = VRCExpressionsMenu.Control.ControlType.Button;
                repaired++;
            }

            if (control.parameter == null)
            {
                control.parameter = new VRCExpressionsMenu.Control.Parameter { name = "" };
                repaired++;
            }
            else if (declared != null &&
                     control.type != VRCExpressionsMenu.Control.ControlType.SubMenu &&
                     !string.IsNullOrEmpty(control.parameter.name) &&
                     !AvatarParameterPolicy.IsPredefinedSdkParameter(control.parameter.name) &&
                     !declared.Contains(control.parameter.name))
            {
                control.parameter.name = "";
                repaired++;
            }

            if (control.subParameters == null)
            {
                control.subParameters = Array.Empty<VRCExpressionsMenu.Control.Parameter>();
                repaired++;
            }
            else
            {
                for (int i = 0; i < control.subParameters.Length; i++)
                {
                    var sp = control.subParameters[i];
                    if (sp == null)
                    {
                        control.subParameters[i] = new VRCExpressionsMenu.Control.Parameter { name = "" };
                        repaired++;
                    }
                    else if (declared != null &&
                             !string.IsNullOrEmpty(sp.name) &&
                             !AvatarParameterPolicy.IsPredefinedSdkParameter(sp.name) &&
                             !declared.Contains(sp.name))
                    {
                        sp.name = "";
                        repaired++;
                    }
                }
            }

            if (control.labels == null)
            {
                control.labels = Array.Empty<VRCExpressionsMenu.Control.Label>();
                repaired++;
            }

            return repaired;
        }
    }
}
