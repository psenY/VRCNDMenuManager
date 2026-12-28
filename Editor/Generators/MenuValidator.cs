using System;
using System.Collections.Generic;
using System.Text;
using VRC.SDK3.Avatars.ScriptableObjects;
using Custom.NDMenuManager.Editor.Core;

namespace Custom.NDMenuManager.Editor.Generators
{
    public enum MenuIssueSeverity
    {
        Info,
        Warning,
        Error
    }

    public sealed class MenuValidationIssue
    {
        public MenuIssueSeverity Severity { get; }
        public string Message { get; }

        public MenuValidationIssue(MenuIssueSeverity severity, string message)
        {
            Severity = severity;
            Message = message;
        }
    }

    /// <summary>
    /// Read-only validator reporting menu issues that would otherwise only surface in VRChat:
    /// undeclared parameters, duplicate control names, unnamed sub-menus, cyclic menu references,
    /// excessive nesting depth (&gt;4 / &gt;8), and folders exceeding 64 controls.
    /// </summary>
    public static class MenuValidator
    {
        private const int RecommendedMaxDepth = 4;
        private const int HardMaxDepth = 8;
        private const int RecommendedMaxControlsInFolder = 64;
        private const string Tag = "[NDMenuManager] ";

        public static List<MenuValidationIssue> Validate(VRCExpressionsMenu root, VRCExpressionParameters parameters)
        {
            var issues = new List<MenuValidationIssue>();
            if (root == null) return issues;

            var declared = DeclaredNames(parameters);
            var missing = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            var visitedOnStack = new HashSet<VRCExpressionsMenu>();
            var visitedGlobal = new HashSet<VRCExpressionsMenu>();
            var totalControls = 0;

            Walk(root, "", 0, visitedOnStack, visitedGlobal, declared, missing, issues, ref totalControls);

            if (totalControls > RecommendedMaxControlsInFolder)
            {
                issues.Add(new MenuValidationIssue(
                    MenuIssueSeverity.Warning,
                    $"menu tree contains {totalControls} total controls (>{RecommendedMaxControlsInFolder}); consider organizing into fewer top-level folders or enabling bucketed paging"));
            }

            foreach (var pair in missing)
            {
                var where = pair.Value;
                var sample = where.Count <= 3
                    ? string.Join(", ", where.ToArray())
                    : string.Join(", ", where.GetRange(0, 3).ToArray()) + ", ...";

                issues.Add(new MenuValidationIssue(
                    MenuIssueSeverity.Warning,
                    $"parameter '{pair.Key}' is used by {where.Count} control(s) but is not declared in Expression Parameters, so they do nothing in game ({sample})"));
            }

            return issues;
        }

        public static string BuildFindings(
            VRCExpressionsMenu root,
            VRCExpressionParameters parameters,
            int maxFindings = 20)
        {
            var issues = Validate(root, parameters);
            if (issues.Count == 0) return "";

            var limit = issues.Count > maxFindings ? maxFindings : issues.Count;
            var sb = new StringBuilder();
            sb.Append(Tag).Append(issues.Count).AppendLine(" menu finding(s):");
            for (var i = 0; i < limit; i++)
                sb.Append(Tag).Append("  - ").AppendLine(issues[i].Message);
            if (issues.Count > limit)
                sb.Append(Tag).Append("  ... ").Append(issues.Count - limit).AppendLine(" more");

            return sb.ToString().TrimEnd();
        }

        private static void Walk(
            VRCExpressionsMenu menu,
            string path,
            int depth,
            HashSet<VRCExpressionsMenu> onStack,
            HashSet<VRCExpressionsMenu> visitedGlobal,
            HashSet<string> declared,
            Dictionary<string, List<string>> missing,
            List<MenuValidationIssue> issues,
            ref int totalControls)
        {
            if (menu == null) return;

            var here = string.IsNullOrEmpty(path) ? "(top level)" : path;

            if (onStack.Contains(menu))
            {
                issues.Add(new MenuValidationIssue(
                    MenuIssueSeverity.Warning,
                    $"cyclic sub-menu reference detected at '{here}' -> '{menu.name}'"));
                return;
            }

            if (depth > HardMaxDepth)
            {
                issues.Add(new MenuValidationIssue(
                    MenuIssueSeverity.Warning,
                    $"menu '{here}' exceeds max traversal depth ({HardMaxDepth}); deeper entries were not validated"));
                return;
            }

            if (!visitedGlobal.Add(menu)) return;

            if (depth > RecommendedMaxDepth)
            {
                issues.Add(new MenuValidationIssue(
                    MenuIssueSeverity.Info,
                    $"menu '{here}' is nested {depth} levels deep (>{RecommendedMaxDepth})"));
            }

            onStack.Add(menu);
            try
            {
                if (menu.controls == null) return;

                totalControls += menu.controls.Count;

                if (menu.controls.Count > MenuPager.ControlsPerPage)
                {
                    issues.Add(new MenuValidationIssue(
                        MenuIssueSeverity.Warning,
                        $"menu '{here}' has {menu.controls.Count} controls (exceeds VRChat limit of {MenuPager.ControlsPerPage})"));
                }

                var counts = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var control in menu.controls)
                {
                    if (control == null) continue;
                    var name = string.IsNullOrEmpty(control.name) ? "(unnamed)" : control.name;
                    counts.TryGetValue(name, out var seen);
                    counts[name] = seen + 1;
                }

                foreach (var pair in counts)
                {
                    if (pair.Value > 1)
                    {
                        issues.Add(new MenuValidationIssue(
                            MenuIssueSeverity.Warning,
                            $"menu '{here}' has {pair.Value} controls named '{pair.Key}'; players cannot tell them apart"));
                    }
                }

                foreach (var control in menu.controls)
                {
                    if (control == null) continue;

                    if (control.type == VRCExpressionsMenu.Control.ControlType.SubMenu)
                    {
                        if (string.IsNullOrEmpty(control.name))
                        {
                            issues.Add(new MenuValidationIssue(
                                MenuIssueSeverity.Warning,
                                $"menu '{here}' has an unnamed sub-menu, which shows up as a blank entry"));
                        }

                        var childPath = string.IsNullOrEmpty(control.name) ? here : here + "/" + control.name;
                        Walk(control.subMenu, childPath, depth + 1, onStack, visitedGlobal, declared, missing, issues, ref totalControls);
                        continue;
                    }

                    NoteReferences(control, here, declared, missing);
                }
            }
            finally
            {
                onStack.Remove(menu);
            }
        }

        private static void NoteReferences(
            VRCExpressionsMenu.Control control,
            string menuPath,
            HashSet<string> declared,
            Dictionary<string, List<string>> missing)
        {
            if (declared == null) return;

            var names = new List<string>();
            if (control.parameter != null && !string.IsNullOrEmpty(control.parameter.name))
                names.Add(control.parameter.name);

            if (control.subParameters != null)
            {
                foreach (var parameter in control.subParameters)
                {
                    if (parameter != null && !string.IsNullOrEmpty(parameter.name))
                        names.Add(parameter.name);
                }
            }

            foreach (var name in names)
            {
                if (AvatarParameterPolicy.IsPredefinedSdkParameter(name) || declared.Contains(name)) continue;

                if (!missing.TryGetValue(name, out var where))
                {
                    where = new List<string>();
                    missing[name] = where;
                }

                var label = menuPath + "/" + (string.IsNullOrEmpty(control.name) ? "(unnamed)" : control.name);
                if (!where.Contains(label)) where.Add(label);
            }
        }

        private static HashSet<string> DeclaredNames(VRCExpressionParameters parameters)
        {
            if (parameters == null || parameters.parameters == null) return null;

            var declared = new HashSet<string>(StringComparer.Ordinal);
            foreach (var parameter in parameters.parameters)
            {
                if (parameter != null && !string.IsNullOrEmpty(parameter.name))
                    declared.Add(parameter.name);
            }

            return declared;
        }
    }
}
