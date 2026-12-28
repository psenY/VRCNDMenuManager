using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Custom.NDMenuManager.Editor.Core;
using Custom.NDMenuManager.Editor.Generators;

namespace Custom.NDMenuManager.Editor.UI
{
    /// <summary>
    /// Isolated 3D item preview window with guaranteed Texture2D disposal and a safe
    /// timestamp-driven blink helper that restores activeSelf on cancel, close, or playmode change.
    /// </summary>
    public class NDItemPreviewWindow : EditorWindow
    {
        private GameObject currentTarget;
        private Texture2D previewTexture;
        private Image previewImage;
        private Label nameLabel;
        private Label pathLabel;
        private Label typeLabel;
        private Label meshInfoLabel;
        private Label materialInfoLabel;
        private Label statusBadge;

        private BlinkState activeBlink;

        private sealed class BlinkState
        {
            public GameObject target;
            public bool originalActive;
            public double nextToggleTime;
            public int remainingToggles;
        }

        public static void Open()
        {
            var win = GetWindow<NDItemPreviewWindow>("Item Preview", true);
            win.minSize = new Vector2(380, 480);
            win.Show();
        }

        public static void ShowPreview(GameObject target)
        {
            if (target == null) return;

            var win = GetWindow<NDItemPreviewWindow>("Item Preview", true);
            win.minSize = new Vector2(380, 480);
            win.Show();
            win.SetTarget(target);

            EditorGUIUtility.PingObject(target);
            Selection.activeGameObject = target;
        }

        public void SetTarget(GameObject target)
        {
            StopBlink(true);
            ReleasePreviewTexture();

            currentTarget = target;
            if (currentTarget == null)
            {
                UpdateUI();
                return;
            }

            titleContent = new GUIContent($"Preview: {currentTarget.name}", EditorGUIUtility.IconContent("d_ViewToolOrbit").image);
            previewTexture = ThumbnailGenerator.CaptureGameObjectThumbnail(currentTarget, 256);
            UpdateUI();
        }

        private void OnEnable()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload += OnBeforeAssemblyReload;
        }

        private void OnDisable()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= OnBeforeAssemblyReload;
            StopBlink(true);
            ReleasePreviewTexture();
        }

        private void OnDestroy()
        {
            StopBlink(true);
            ReleasePreviewTexture();
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode)
                StopBlink(true);
        }

        private void OnBeforeAssemblyReload()
        {
            StopBlink(true);
            ReleasePreviewTexture();
        }

        private void ReleasePreviewTexture()
        {
            if (previewImage != null) previewImage.image = null;
            if (previewTexture != null)
            {
                DestroyImmediate(previewTexture);
                previewTexture = null;
            }
        }

        private void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.backgroundColor = new Color(0.08f, 0.09f, 0.13f);
            root.style.paddingLeft = 14;
            root.style.paddingRight = 14;
            root.style.paddingTop = 14;
            root.style.paddingBottom = 14;

            var headerRow = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    justifyContent = Justify.SpaceBetween,
                    alignItems = Align.Center,
                    marginBottom = 10
                }
            };

            nameLabel = new Label("No item selected")
            {
                style = { fontSize = 15, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.96f, 0.98f) }
            };

            statusBadge = new Label("Empty")
            {
                style =
                {
                    fontSize = 11,
                    paddingLeft = 8, paddingRight = 8, paddingTop = 2, paddingBottom = 2,
                    borderTopLeftRadius = 10, borderTopRightRadius = 10,
                    borderBottomLeftRadius = 10, borderBottomRightRadius = 10,
                    backgroundColor = new Color(0.15f, 0.17f, 0.25f),
                    color = new Color(0.6f, 0.7f, 0.8f)
                }
            };

            headerRow.Add(nameLabel);
            headerRow.Add(statusBadge);
            root.Add(headerRow);

            var previewCard = new VisualElement
            {
                style =
                {
                    height = 190,
                    backgroundColor = new Color(0.05f, 0.06f, 0.09f),
                    borderTopWidth = 1, borderBottomWidth = 1, borderLeftWidth = 1, borderRightWidth = 1,
                    borderTopColor = new Color(0.18f, 0.2f, 0.3f),
                    borderBottomColor = new Color(0.18f, 0.2f, 0.3f),
                    borderLeftColor = new Color(0.18f, 0.2f, 0.3f),
                    borderRightColor = new Color(0.18f, 0.2f, 0.3f),
                    borderTopLeftRadius = 8, borderTopRightRadius = 8,
                    borderBottomLeftRadius = 8, borderBottomRightRadius = 8,
                    justifyContent = Justify.Center, alignItems = Align.Center,
                    marginBottom = 12, overflow = Overflow.Hidden
                }
            };

            previewImage = new Image { scaleMode = ScaleMode.ScaleToFit, style = { width = 180, height = 180 } };
            previewCard.Add(previewImage);
            root.Add(previewCard);

            var infoBox = new VisualElement
            {
                style =
                {
                    backgroundColor = new Color(0.11f, 0.12f, 0.18f),
                    borderTopLeftRadius = 6, borderTopRightRadius = 6,
                    borderBottomLeftRadius = 6, borderBottomRightRadius = 6,
                    paddingLeft = 10, paddingRight = 10, paddingTop = 8, paddingBottom = 8,
                    marginBottom = 12
                }
            };

            pathLabel = CreateInfoRow(infoBox, "Path:", "-");
            typeLabel = CreateInfoRow(infoBox, "Type:", "-");
            meshInfoLabel = CreateInfoRow(infoBox, "Mesh:", "-");
            materialInfoLabel = CreateInfoRow(infoBox, "Materials:", "-");
            root.Add(infoBox);

            var actionRow1 = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 6 } };
            actionRow1.Add(MakeActionBtn("Ping in Hierarchy", new Color(0.2f, 0.25f, 0.4f), OnPingClicked, 6));
            actionRow1.Add(MakeActionBtn("Frame in Scene", new Color(0.15f, 0.35f, 0.7f), OnFocusClicked, 0));
            root.Add(actionRow1);

            var actionRow2 = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            actionRow2.Add(MakeActionBtn("Blink in Scene", new Color(0.18f, 0.2f, 0.3f), OnBlinkClicked, 6));
            actionRow2.Add(MakeActionBtn("Toggle Active", new Color(0.18f, 0.2f, 0.3f), OnToggleActiveClicked, 0));
            root.Add(actionRow2);

            UpdateUI();
        }

        private static Button MakeActionBtn(string text, Color bg, System.Action onClick, float marginRight)
        {
            var btn = new Button(onClick) { text = text };
            btn.style.flexGrow = 1;
            btn.style.height = 29;
            btn.style.backgroundColor = bg;
            btn.style.color = Color.white;
            btn.style.borderTopLeftRadius = 4;
            btn.style.borderTopRightRadius = 4;
            btn.style.borderBottomLeftRadius = 4;
            btn.style.borderBottomRightRadius = 4;
            btn.style.marginRight = marginRight;
            return btn;
        }

        private static Label CreateInfoRow(VisualElement parent, string title, string defaultValue)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 4 } };
            row.Add(new Label(title) { style = { width = 72, fontSize = 11.5f, color = new Color(0.55f, 0.6f, 0.75f) } });
            var valLbl = new Label(defaultValue) { style = { flexGrow = 1, fontSize = 11.5f, color = new Color(0.85f, 0.88f, 0.95f) } };
            row.Add(valLbl);
            parent.Add(row);
            return valLbl;
        }

        private void UpdateUI()
        {
            if (nameLabel == null) return;

            if (currentTarget == null)
            {
                nameLabel.text = "No item selected";
                if (statusBadge != null) statusBadge.text = "Empty";
                if (previewImage != null) previewImage.image = null;
                if (pathLabel != null) pathLabel.text = "-";
                if (typeLabel != null) typeLabel.text = "-";
                if (meshInfoLabel != null) meshInfoLabel.text = "-";
                if (materialInfoLabel != null) materialInfoLabel.text = "-";
                return;
            }

            nameLabel.text = currentTarget.name;

            bool isActive = currentTarget.activeSelf;
            if (statusBadge != null)
            {
                statusBadge.text = isActive ? "Active" : "Inactive";
                statusBadge.style.backgroundColor = isActive ? new Color(0.1f, 0.35f, 0.2f) : new Color(0.35f, 0.15f, 0.15f);
                statusBadge.style.color = isActive ? new Color(0.4f, 0.95f, 0.6f) : new Color(0.95f, 0.4f, 0.4f);
            }

            if (previewImage != null) previewImage.image = previewTexture;
            if (pathLabel != null) pathLabel.text = GetBreadcrumbPath(currentTarget);

            var rend = currentTarget.GetComponent<Renderer>();
            if (typeLabel != null)
            {
                if (rend is SkinnedMeshRenderer) typeLabel.text = "SkinnedMeshRenderer";
                else if (rend is MeshRenderer) typeLabel.text = "MeshRenderer";
                else typeLabel.text = "GameObject";
            }

            if (meshInfoLabel != null)
            {
                Mesh mesh = null;
                if (rend is SkinnedMeshRenderer smr) mesh = smr.sharedMesh;
                else if (currentTarget.TryGetComponent<MeshFilter>(out var mf)) mesh = mf.sharedMesh;

                meshInfoLabel.text = mesh != null
                    ? $"{mesh.vertexCount} vertices | {mesh.triangles.Length / 3} triangles"
                    : "No mesh";
            }

            if (materialInfoLabel != null)
            {
                if (rend != null && rend.sharedMaterials != null && rend.sharedMaterials.Length > 0)
                {
                    var mats = new List<string>();
                    foreach (var m in rend.sharedMaterials)
                        if (m != null) mats.Add(m.name);
                    materialInfoLabel.text = mats.Count > 0 ? string.Join(", ", mats) : "None";
                }
                else
                {
                    materialInfoLabel.text = "None";
                }
            }
        }

        private static string GetBreadcrumbPath(GameObject go)
        {
            var parts = new List<string>();
            var curr = go.transform;
            while (curr != null)
            {
                parts.Insert(0, curr.name);
                curr = curr.parent;
            }
            return string.Join(" / ", parts);
        }

        private void OnPingClicked()
        {
            if (currentTarget == null) return;
            EditorGUIUtility.PingObject(currentTarget);
            Selection.activeGameObject = currentTarget;
        }

        private void OnFocusClicked()
        {
            if (currentTarget == null) return;
            EditorGUIUtility.PingObject(currentTarget);
            Selection.activeGameObject = currentTarget;

            var rend = currentTarget.GetComponentInChildren<Renderer>(true);
            Bounds bounds = rend != null ? rend.bounds : new Bounds(currentTarget.transform.position, Vector3.one * 0.5f);
            SceneView.lastActiveSceneView?.Frame(bounds, false);
        }

        private void OnToggleActiveClicked()
        {
            if (currentTarget == null) return;
            StopBlink(true);
            MenuPersistence.RecordAndModify(currentTarget, "Toggle Active", go => go.SetActive(!go.activeSelf));
            UpdateUI();
        }

        private void OnBlinkClicked()
        {
            if (currentTarget == null) return;
            StopBlink(true);

            activeBlink = new BlinkState
            {
                target = currentTarget,
                originalActive = currentTarget.activeSelf,
                nextToggleTime = EditorApplication.timeSinceStartup,
                remainingToggles = 6
            };
            EditorApplication.update += UpdateBlink;
        }

        private void UpdateBlink()
        {
            if (activeBlink == null || activeBlink.target == null)
            {
                StopBlink(false);
                return;
            }

            double now = EditorApplication.timeSinceStartup;
            if (now < activeBlink.nextToggleTime) return;

            if (activeBlink.remainingToggles <= 0)
            {
                StopBlink(true);
                return;
            }

            activeBlink.target.SetActive(!activeBlink.target.activeSelf);
            activeBlink.remainingToggles--;
            activeBlink.nextToggleTime = now + 0.18;
            SceneView.RepaintAll();
        }

        private void StopBlink(bool restoreState)
        {
            EditorApplication.update -= UpdateBlink;
            if (restoreState && activeBlink != null && activeBlink.target != null)
            {
                if (activeBlink.target.activeSelf != activeBlink.originalActive)
                    activeBlink.target.SetActive(activeBlink.originalActive);
                SceneView.RepaintAll();
            }
            activeBlink = null;
        }
    }
}
