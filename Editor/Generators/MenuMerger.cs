using System;
using System.Collections.Generic;
using UnityEngine;
using VRC.SDK3.Avatars.ScriptableObjects;
using Custom.NDMenuManager.Editor.Core;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Editor.Generators
{
    public static class MenuMerger
    {
        public static void AddToggleControl(
            VRCExpressionsMenu menu,
            NDToggleItem toggle,
            bool insertAtTop = false,
            MenuOrderContext orderContext = null)
        {
            if (menu == null || toggle == null) return;
            string paramName = toggle.UseIntParameter
                ? AvatarParameterPolicy.NormalizeParameterName(toggle.ParameterName, "Wardrobe_Select")
                : AvatarParameterPolicy.NormalizeParameterName(
                    string.IsNullOrEmpty(toggle.ParameterName) ? toggle.MenuName : toggle.ParameterName, "Toggle");

            var control = new VRCExpressionsMenu.Control
            {
                name = toggle.MenuName,
                icon = toggle.Icon,
                type = VRCExpressionsMenu.Control.ControlType.Toggle,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = paramName },
                value = toggle.UseIntParameter ? toggle.ParameterValue : 1f,
                subParameters = Array.Empty<VRCExpressionsMenu.Control.Parameter>(),
                labels = Array.Empty<VRCExpressionsMenu.Control.Label>()
            };

            NoteOrder(control, toggle, toggle.OrderIndex, orderContext);

            if (insertAtTop || toggle.UseIntParameter)
                InsertControlAtTopOfMenu(menu, control);
            else
                AddControlToMenu(menu, control);
        }

        public static void AddRadialPuppetControl(
            VRCExpressionsMenu menu,
            NDRadialPuppet puppet,
            MenuOrderContext orderContext = null)
        {
            if (menu == null || puppet == null) return;
            string paramName = AvatarParameterPolicy.NormalizeParameterName(
                string.IsNullOrEmpty(puppet.ParameterName) ? puppet.MenuName : puppet.ParameterName, "Radial");

            var control = new VRCExpressionsMenu.Control
            {
                name = puppet.MenuName,
                icon = puppet.Icon,
                type = VRCExpressionsMenu.Control.ControlType.RadialPuppet,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = "" },
                subParameters = new[]
                {
                    new VRCExpressionsMenu.Control.Parameter { name = paramName }
                },
                labels = Array.Empty<VRCExpressionsMenu.Control.Label>()
            };

            NoteOrder(control, puppet, puppet.OrderIndex, orderContext);
            AddControlToMenu(menu, control);
        }

        public static void AddToggleGroupControl(
            VRCExpressionsMenu parentMenu,
            NDToggleGroup group,
            MenuOrderContext orderContext = null,
            Action<VRCExpressionsMenu> onMenuCreated = null)
        {
            if (parentMenu == null || group == null) return;
            string paramName = AvatarParameterPolicy.NormalizeParameterName(
                string.IsNullOrEmpty(group.ParameterName) ? group.MenuName : group.ParameterName, "Group");

            var groupSubMenu = ScriptableObject.CreateInstance<VRCExpressionsMenu>();
            groupSubMenu.name = $"SubMenu_{group.MenuName}";
            groupSubMenu.controls = new List<VRCExpressionsMenu.Control>();
            onMenuCreated?.Invoke(groupSubMenu);

            if (group.AllowAllOff)
            {
                AddControlToMenu(groupSubMenu, new VRCExpressionsMenu.Control
                {
                    name = "Off",
                    icon = null,
                    type = VRCExpressionsMenu.Control.ControlType.Toggle,
                    parameter = new VRCExpressionsMenu.Control.Parameter { name = paramName },
                    value = 0f,
                    subParameters = Array.Empty<VRCExpressionsMenu.Control.Parameter>(),
                    labels = Array.Empty<VRCExpressionsMenu.Control.Label>()
                });
            }

            int maxOptions = group.options != null ? Mathf.Min(group.options.Count, AvatarParameterPolicy.MaxIntOptionCount) : 0;
            for (int i = 0; i < maxOptions; i++)
            {
                var opt = group.options[i];
                if (opt == null) continue;
                int val = group.AllowAllOff ? i + 1 : i;
                var optControl = new VRCExpressionsMenu.Control
                {
                    name = string.IsNullOrEmpty(opt.optionName) ? $"Option {i + 1}" : opt.optionName,
                    icon = opt.icon,
                    type = VRCExpressionsMenu.Control.ControlType.Toggle,
                    parameter = new VRCExpressionsMenu.Control.Parameter { name = paramName },
                    value = val,
                    subParameters = Array.Empty<VRCExpressionsMenu.Control.Parameter>(),
                    labels = Array.Empty<VRCExpressionsMenu.Control.Label>()
                };
                AddControlToMenu(groupSubMenu, optControl);
            }

            var subMenuControl = new VRCExpressionsMenu.Control
            {
                name = group.MenuName,
                icon = group.Icon,
                type = VRCExpressionsMenu.Control.ControlType.SubMenu,
                subMenu = groupSubMenu,
                parameter = new VRCExpressionsMenu.Control.Parameter { name = "" },
                subParameters = Array.Empty<VRCExpressionsMenu.Control.Parameter>(),
                labels = Array.Empty<VRCExpressionsMenu.Control.Label>()
            };

            NoteOrder(subMenuControl, group, group.OrderIndex, orderContext);
            AddControlToMenu(parentMenu, subMenuControl);
        }

        private static void NoteOrder(VRCExpressionsMenu.Control control, Component source, int orderIndex, MenuOrderContext orderContext)
        {
            if (orderContext != null) orderContext.Note(control, source, orderIndex);
            else MenuOrdering.Note(control, source, orderIndex);
        }

        private static void InsertControlAtTopOfMenu(VRCExpressionsMenu menu, VRCExpressionsMenu.Control control)
        {
            if (menu.controls == null)
                menu.controls = new List<VRCExpressionsMenu.Control>();

            menu.controls.Insert(0, control);
        }

        private static void AddControlToMenu(VRCExpressionsMenu menu, VRCExpressionsMenu.Control control)
        {
            if (menu.controls == null)
                menu.controls = new List<VRCExpressionsMenu.Control>();

            menu.controls.Add(control);
        }
    }
}
