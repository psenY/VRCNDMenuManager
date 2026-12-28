using System.Collections.Generic;
using nadena.dev.ndmf;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Custom.NDMenuManager.Editor.Core
{
    /// <summary>
    /// NDMF IError implementation that renders clickable source object references inside the
    /// ErrorReport window without requiring external localization asset files.
    /// </summary>
    public sealed class NDMenuBuildError : IError
    {
        public ErrorSeverity Severity { get; }
        public string Title { get; }
        public string Details { get; }

        private readonly List<ObjectReference> _references = new List<ObjectReference>();

        public NDMenuBuildError(ErrorSeverity severity, string title, string details, Object source = null)
        {
            Severity = severity;
            Title = title ?? "ND Menu Manager";
            Details = details ?? "";

            if (source != null)
            {
                var objRef = ObjectRegistry.GetReference(source);
                if (objRef != null) _references.Add(objRef);
            }
        }

        public void AddReference(ObjectReference obj)
        {
            if (obj != null && !_references.Contains(obj))
                _references.Add(obj);
        }

        public string ToMessage()
        {
            return string.IsNullOrEmpty(Details)
                ? $"[NDMenuManager] {Title}"
                : $"[NDMenuManager] {Title}: {Details}";
        }

        public VisualElement CreateVisualElement(ErrorReport report)
        {
            var container = new VisualElement();
            container.style.paddingLeft = 8;
            container.style.paddingRight = 8;
            container.style.paddingTop = 6;
            container.style.paddingBottom = 6;

            var titleLabel = new Label($"[psenY7 ND Menu Manager] {Title}");
            titleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            titleLabel.style.whiteSpace = WhiteSpace.Normal;
            container.Add(titleLabel);

            if (!string.IsNullOrEmpty(Details))
            {
                var detailLabel = new Label(Details);
                detailLabel.style.whiteSpace = WhiteSpace.Normal;
                detailLabel.style.marginTop = 2;
                container.Add(detailLabel);
            }

            if (_references.Count > 0)
            {
                var refsRow = new VisualElement();
                refsRow.style.flexDirection = FlexDirection.Row;
                refsRow.style.flexWrap = Wrap.Wrap;
                refsRow.style.marginTop = 4;

                foreach (var objRef in _references)
                {
                    var captured = objRef.Object;
                    if (captured == null) continue;
                    var btn = new Button(() =>
                    {
                        EditorGUIUtility.PingObject(captured);
                        if (captured is GameObject go) Selection.activeGameObject = go;
                        else if (captured is Component c) Selection.activeGameObject = c.gameObject;
                    })
                    {
                        text = $"Select: {captured.name}"
                    };
                    refsRow.Add(btn);
                }

                container.Add(refsRow);
            }

            return container;
        }
    }

    /// <summary>
    /// Reports diagnostics through NDMF's ErrorReport when a build context is active, and falls
    /// back to Unity Debug logging when executed standalone (e.g. Manual Bake or unit tests).
    /// </summary>
    public static class NDMenuErrorReporter
    {
        public static void ReportInfo(string title, string details, Object source = null, bool useNdmfReport = true)
        {
            Report(ErrorSeverity.Information, title, details, source, useNdmfReport);
        }

        public static void ReportWarning(string title, string details, Object source = null, bool useNdmfReport = true)
        {
            Report(ErrorSeverity.NonFatal, title, details, source, useNdmfReport);
        }

        public static void ReportError(string title, string details, Object source = null, bool useNdmfReport = true)
        {
            Report(ErrorSeverity.Error, title, details, source, useNdmfReport);
        }

        private static void Report(ErrorSeverity severity, string title, string details, Object source, bool useNdmfReport)
        {
            if (useNdmfReport && ObjectRegistry.ActiveRegistry != null)
            {
                ErrorReport.ReportError(new NDMenuBuildError(severity, title, details, source));
                return;
            }

            string msg = string.IsNullOrEmpty(DetailsOrEmpty(details))
                ? $"[NDMenuManager] {title}"
                : $"[NDMenuManager] {title}: {details}";

            switch (severity)
            {
                case ErrorSeverity.Error:
                case ErrorSeverity.InternalError:
                    Debug.LogError(msg, source);
                    break;
                case ErrorSeverity.NonFatal:
                    Debug.LogWarning(msg, source);
                    break;
                default:
                    Debug.Log(msg, source);
                    break;
            }
        }

        private static string DetailsOrEmpty(string details) => details ?? "";
    }
}
