using nadena.dev.ndmf;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using Custom.NDMenuManager.Editor.Core;
using Custom.NDMenuManager.Editor.Generators;

namespace Custom.NDMenuManager.Editor.NDMF
{
    public static class NDMenuReportPass
    {
        public static void Execute(BuildContext context)
        {
            if (context == null || context.AvatarRootObject == null) return;

            var descriptor = context.AvatarRootObject.GetComponent<VRCAvatarDescriptor>();
            if (descriptor == null || descriptor.expressionsMenu == null) return;

            Debug.Log(MenuReporter.BuildReport(descriptor.expressionsMenu, descriptor.expressionParameters));

            var issues = MenuValidator.Validate(descriptor.expressionsMenu, descriptor.expressionParameters);
            foreach (var issue in issues)
            {
                if (issue.Severity == MenuIssueSeverity.Error)
                    NDMenuErrorReporter.ReportError("Menu validation error", issue.Message, descriptor, true);
                else if (issue.Severity == MenuIssueSeverity.Warning)
                    NDMenuErrorReporter.ReportWarning("Menu validation warning", issue.Message, descriptor, true);
                else
                    NDMenuErrorReporter.ReportInfo("Menu validation info", issue.Message, descriptor, true);
            }
        }
    }
}
