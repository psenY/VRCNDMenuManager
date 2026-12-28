using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using Custom.NDMenuManager.Editor.UI.Panels;

namespace Custom.NDMenuManager.Editor.UI
{
    public class NDParameterInspectorWindow : EditorWindow
    {
        private VRCAvatarDescriptor currentAvatar;
        private ObjectField avatarField;
        private BudgetDiagnosticsPanel panel;

        public static void Open() => Open(null);

        public static void Open(VRCAvatarDescriptor avatar)
        {
            var win = GetWindow<NDParameterInspectorWindow>("Parameter Budget & Diagnostics", true);
            win.minSize = new Vector2(880, 600);
            win.Show();
            if (avatar != null) win.SetAvatar(avatar);
        }

        public void SetAvatar(VRCAvatarDescriptor avatar)
        {
            currentAvatar = avatar;
            if (avatarField != null)
                avatarField.SetValueWithoutNotify(currentAvatar != null ? currentAvatar.gameObject : null);
            RefreshData();
        }

        private void OnEnable()
        {
            if (currentAvatar == null)
                currentAvatar = FindObjectOfType<VRCAvatarDescriptor>();
        }

        private void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.backgroundColor = new Color(0.08f, 0.09f, 0.13f);
            root.style.paddingLeft = 16;
            root.style.paddingRight = 16;
            root.style.paddingTop = 14;
            root.style.paddingBottom = 14;

            var topBar = new VisualElement
            {
                style =
                {
                    flexDirection = FlexDirection.Row,
                    justifyContent = Justify.SpaceBetween,
                    alignItems = Align.Center,
                    marginBottom = 14
                }
            };

            topBar.Add(new Label("Expression Parameters Budget & Diagnostics")
            {
                style = { fontSize = 16, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.96f, 0.98f) }
            });

            var topActions = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            avatarField = new ObjectField("Target Avatar:")
            {
                objectType = typeof(GameObject),
                value = currentAvatar != null ? currentAvatar.gameObject : null,
                style = { width = 240 }
            };
            avatarField.RegisterValueChangedCallback(evt =>
            {
                var go = evt.newValue as GameObject;
                currentAvatar = go != null ? go.GetComponent<VRCAvatarDescriptor>() : null;
                RefreshData();
            });

            var refreshBtn = new Button(RefreshData) { text = "Refresh", style = { height = 24, marginLeft = 8 } };
            topActions.Add(avatarField);
            topActions.Add(refreshBtn);
            topBar.Add(topActions);
            root.Add(topBar);

            var panelRoot = new VisualElement { style = { flexGrow = 1 } };
            root.Add(panelRoot);
            panel = new BudgetDiagnosticsPanel(panelRoot, showStandaloneButton: false);

            RefreshData();
        }

        public void RefreshData()
        {
            if (currentAvatar == null)
                currentAvatar = FindObjectOfType<VRCAvatarDescriptor>();
            panel?.Render(currentAvatar);
        }
    }
}
