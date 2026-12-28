using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using Custom.NDMenuManager.Editor.Core;
using Custom.NDMenuManager.Editor.UI.Panels;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Editor.UI
{
    /// <summary>
    /// Lightweight shell window coordinating the Wizard, Hierarchy Manager, and Budget Diagnostics
    /// panels. Heavy logic lives in Editor/Core and Editor/UI/Panels.
    /// </summary>
    public class MenuManagerWindow : EditorWindow
    {
        public enum ViewMode { Wizard, Manager, ParamInspector }

        private VRCAvatarDescriptor _currentAvatar;
        private List<MonoBehaviour> _allComponents = new List<MonoBehaviour>();
        private MonoBehaviour _selectedComponent;

        private ObjectField _avatarField;
        private Button _viewWizardBtn;
        private Button _viewManagerBtn;
        private Button _viewParamInspectorBtn;
        private VisualElement _wizardViewContainer;
        private TwoPaneSplitView _managerViewContainer;
        private VisualElement _paramInspectorViewContainer;
        private VisualElement _progressFill;
        private Label _budgetStatusLabel;

        private WizardPanelController _wizardPanel;
        private TreePanelController _treePanel;
        private InspectorPanelController _inspectorPanel;
        private BudgetDiagnosticsPanel _budgetPanel;

        [MenuItem("Tools/psenY7 ND Menu Manager", priority = 100)]
        public static MenuManagerWindow OpenWindow()
        {
            var window = GetWindow<MenuManagerWindow>();
            window.titleContent = new GUIContent("psenY7 ND Menu Manager", EditorGUIUtility.IconContent("d_CustomTool").image);
            window.minSize = new Vector2(1050, 680);

            if (window.position.width < 1200 || window.position.height < 750)
            {
                var pos = window.position;
                pos.width = 1320;
                pos.height = 840;
                window.position = pos;
            }

            window.Show();
            return window;
        }

        public static void OpenWizardView()
        {
            var window = OpenWindow();
            window.SwitchView(ViewMode.Wizard);
        }

        [MenuItem("GameObject/ND Menu/Add Toggle", false, 10)]
        private static void AddToggleContext(MenuCommand cmd)
        {
            if (!(cmd.context is GameObject go)) return;
            var toggle = MenuPersistence.AddComponentWithUndo<NDToggleItem>(go, "Add ND Toggle Item");
            toggle.MenuName = go.name;
            toggle.ParameterName = "Toggle_" + go.name.Replace(" ", "_");
            toggle.objectTargets.Add(new GameObjectToggleTarget { targetObject = go, activeWhenOn = true });
            EditorUtility.SetDirty(toggle);
            Selection.activeGameObject = go;
        }

        [MenuItem("GameObject/ND Menu/Add Toggle Group", false, 11)]
        private static void AddGroupContext(MenuCommand cmd)
        {
            if (!(cmd.context is GameObject go)) return;
            var group = MenuPersistence.AddComponentWithUndo<NDToggleGroup>(go, "Add ND Toggle Group");
            group.MenuName = go.name;
            EditorUtility.SetDirty(group);
            Selection.activeGameObject = go;
        }

        [MenuItem("GameObject/ND Menu/Add Radial Puppet", false, 12)]
        private static void AddRadialContext(MenuCommand cmd)
        {
            if (!(cmd.context is GameObject go)) return;
            var radial = MenuPersistence.AddComponentWithUndo<NDRadialPuppet>(go, "Add ND Radial Puppet");
            radial.MenuName = go.name;
            EditorUtility.SetDirty(radial);
            Selection.activeGameObject = go;
        }

        [MenuItem("GameObject/ND Menu/Add SubMenu Folder", false, 13)]
        private static void AddSubMenuContext(MenuCommand cmd)
        {
            if (!(cmd.context is GameObject go)) return;
            var sub = MenuPersistence.AddComponentWithUndo<NDSubMenu>(go, "Add ND SubMenu");
            sub.MenuName = go.name;
            EditorUtility.SetDirty(sub);
            Selection.activeGameObject = go;
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed += OnSceneChanged;
            EditorApplication.hierarchyChanged += OnSceneChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnSceneChanged;
            EditorApplication.hierarchyChanged -= OnSceneChanged;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
        }

        private void OnPlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode || state == PlayModeStateChange.EnteredPlayMode)
            {
                _currentAvatar = null;
                AutoDetectAvatar();
                RefreshAll(refreshWizardList: false);
            }
        }

        private void OnSceneChanged()
        {
            if (_currentAvatar == null || _currentAvatar.gameObject == null) AutoDetectAvatar();
            RefreshAll(refreshWizardList: false);
        }

        public void CreateGUI()
        {
            var visualTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                "Packages/pseny7.vrc.nd-menu-manager/Editor/UI/MenuManagerWindow.uxml");
            if (visualTree == null)
            {
                var guids = AssetDatabase.FindAssets("MenuManagerWindow t:VisualTreeAsset");
                if (guids.Length > 0)
                    visualTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }

            if (visualTree == null)
            {
                rootVisualElement.Add(new Label("ND Menu Manager (UXML not found)"));
                return;
            }
            visualTree.CloneTree(rootVisualElement);

            var styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(
                "Packages/pseny7.vrc.nd-menu-manager/Editor/UI/MenuManagerWindow.uss");
            if (styleSheet == null)
            {
                var guids = AssetDatabase.FindAssets("MenuManagerWindow t:StyleSheet");
                if (guids.Length > 0)
                    styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }
            if (styleSheet != null && !rootVisualElement.styleSheets.Contains(styleSheet))
                rootVisualElement.styleSheets.Add(styleSheet);

            _avatarField = rootVisualElement.Q<ObjectField>("avatarSelector");
            _viewWizardBtn = rootVisualElement.Q<Button>("viewWizardBtn");
            _viewManagerBtn = rootVisualElement.Q<Button>("viewManagerBtn");
            _viewParamInspectorBtn = rootVisualElement.Q<Button>("viewParamInspectorBtn");
            _wizardViewContainer = rootVisualElement.Q<VisualElement>("wizardViewContainer");
            _managerViewContainer = rootVisualElement.Q<TwoPaneSplitView>("managerViewContainer");
            _paramInspectorViewContainer = rootVisualElement.Q<VisualElement>("paramInspectorViewContainer");
            _progressFill = rootVisualElement.Q<VisualElement>("progressFill");
            _budgetStatusLabel = rootVisualElement.Q<Label>("budgetStatusLabel");

            _viewWizardBtn?.RegisterCallback<ClickEvent>(_ => SwitchView(ViewMode.Wizard));
            _viewManagerBtn?.RegisterCallback<ClickEvent>(_ => SwitchView(ViewMode.Manager));
            _viewParamInspectorBtn?.RegisterCallback<ClickEvent>(_ => SwitchView(ViewMode.ParamInspector));
            rootVisualElement.Q<VisualElement>("footerBudgetArea")?.RegisterCallback<ClickEvent>(_ => SwitchView(ViewMode.ParamInspector));

            BindHeaderActions();

            _inspectorPanel = new InspectorPanelController(
                rootVisualElement,
                () => _currentAvatar,
                RecalculateBudget,
                () => _treePanel?.RefreshLabelsOnly(),
                () => RefreshAll(refreshWizardList: false));

            _treePanel = new TreePanelController(
                rootVisualElement,
                () => _currentAvatar,
                comp =>
                {
                    _selectedComponent = comp;
                    if (comp != null) _inspectorPanel.Show(comp);
                    else _inspectorPanel.Hide();
                },
                () => RefreshAll(refreshWizardList: false));

            _wizardPanel = new WizardPanelController(
                rootVisualElement,
                () => _currentAvatar,
                SetAvatar,
                () =>
                {
                    RefreshAll(refreshWizardList: true);
                    SwitchView(ViewMode.Manager);
                });

            if (_paramInspectorViewContainer != null)
                _budgetPanel = new BudgetDiagnosticsPanel(_paramInspectorViewContainer, showStandaloneButton: true);

            BindTreeToolbarButtons();

            AutoDetectAvatar();
            RefreshAll(refreshWizardList: true);
        }

        private void BindHeaderActions()
        {
            if (_avatarField != null)
            {
                _avatarField.objectType = typeof(GameObject);
                _avatarField.RegisterValueChangedCallback(evt =>
                {
                    if (evt.newValue is GameObject go && go != null)
                    {
                        _currentAvatar = go.GetComponent<VRCAvatarDescriptor>() ??
                                         go.GetComponentInParent<VRCAvatarDescriptor>() ??
                                         go.GetComponentInChildren<VRCAvatarDescriptor>();
                    }
                    else
                    {
                        _currentAvatar = null;
                    }
                    RefreshAll(refreshWizardList: true);
                });
            }

            rootVisualElement.Q<Button>("refreshBtn")?.RegisterCallback<ClickEvent>(_ =>
            {
                AutoDetectAvatar();
                RefreshAll(refreshWizardList: true);
            });
            rootVisualElement.Q<Button>("playModeBtn")?.RegisterCallback<ClickEvent>(_ =>
                EditorApplication.isPlaying = !EditorApplication.isPlaying);
            rootVisualElement.Q<Button>("manualBakeBtn")?.RegisterCallback<ClickEvent>(_ => ManualBake());
        }

        private void BindTreeToolbarButtons()
        {
            rootVisualElement.Q<Button>("expandAllBtn")?.RegisterCallback<ClickEvent>(_ => _treePanel?.ExpandAll());
            rootVisualElement.Q<Button>("collapseAllBtn")?.RegisterCallback<ClickEvent>(_ => _treePanel?.CollapseAll());

            rootVisualElement.Q<Button>("addToggleBtn")?.RegisterCallback<ClickEvent>(_ => AddComponentToSelection<NDToggleItem>());
            rootVisualElement.Q<Button>("addGroupBtn")?.RegisterCallback<ClickEvent>(_ => AddComponentToSelection<NDToggleGroup>());
            rootVisualElement.Q<Button>("addRadialBtn")?.RegisterCallback<ClickEvent>(_ => AddComponentToSelection<NDRadialPuppet>());
            rootVisualElement.Q<Button>("addSubMenuBtn")?.RegisterCallback<ClickEvent>(_ => AddComponentToSelection<NDSubMenu>());

            rootVisualElement.Q<Button>("quickAddToggleBtn")?.RegisterCallback<ClickEvent>(_ => AddComponentToSelection<NDToggleItem>());
            rootVisualElement.Q<Button>("quickAddGroupBtn")?.RegisterCallback<ClickEvent>(_ => AddComponentToSelection<NDToggleGroup>());
            rootVisualElement.Q<Button>("quickAddRadialBtn")?.RegisterCallback<ClickEvent>(_ => AddComponentToSelection<NDRadialPuppet>());
            rootVisualElement.Q<Button>("quickAddSubMenuBtn")?.RegisterCallback<ClickEvent>(_ => AddComponentToSelection<NDSubMenu>());
        }

        private void SetAvatar(VRCAvatarDescriptor avatar)
        {
            _currentAvatar = avatar;
            _avatarField?.SetValueWithoutNotify(avatar != null ? avatar.gameObject : null);
        }

        public void SwitchView(ViewMode mode)
        {
            if (_wizardViewContainer == null || _managerViewContainer == null || _paramInspectorViewContainer == null)
                return;

            _wizardViewContainer.style.display = mode == ViewMode.Wizard ? DisplayStyle.Flex : DisplayStyle.None;
            _managerViewContainer.style.display = mode == ViewMode.Manager ? DisplayStyle.Flex : DisplayStyle.None;
            _paramInspectorViewContainer.style.display = mode == ViewMode.ParamInspector ? DisplayStyle.Flex : DisplayStyle.None;

            _viewWizardBtn?.EnableInClassList("view-switch-active", mode == ViewMode.Wizard);
            _viewManagerBtn?.EnableInClassList("view-switch-active", mode == ViewMode.Manager);
            _viewParamInspectorBtn?.EnableInClassList("view-switch-active", mode == ViewMode.ParamInspector);

            if (mode == ViewMode.Manager) _treePanel?.ExpandAll();
            if (mode == ViewMode.ParamInspector) _budgetPanel?.Render(_currentAvatar);
        }

        public void RefreshAll(bool refreshWizardList = false)
        {
            if (_currentAvatar == null || _currentAvatar.gameObject == null) AutoDetectAvatar();

            _allComponents = _treePanel != null
                ? _treePanel.ScanAndRebuild(_currentAvatar)
                : new List<MonoBehaviour>();

            RecalculateBudget();
            if (refreshWizardList) _wizardPanel?.RefreshList();
            else _wizardPanel?.UpdatePreview();

            if (_paramInspectorViewContainer != null && _paramInspectorViewContainer.style.display == DisplayStyle.Flex)
                _budgetPanel?.Render(_currentAvatar);

            if (_selectedComponent != null && _allComponents.Contains(_selectedComponent))
                _inspectorPanel?.Show(_selectedComponent);
            else
                _inspectorPanel?.Hide();
        }

        private void AutoDetectAvatar()
        {
            if (_avatarField != null && _avatarField.value is GameObject fieldGo && fieldGo != null)
            {
                var desc = fieldGo.GetComponent<VRCAvatarDescriptor>() ??
                           fieldGo.GetComponentInParent<VRCAvatarDescriptor>() ??
                           fieldGo.GetComponentInChildren<VRCAvatarDescriptor>();
                if (desc != null)
                {
                    _currentAvatar = desc;
                    return;
                }
            }

            if (Selection.activeGameObject != null)
            {
                var desc = Selection.activeGameObject.GetComponentInParent<VRCAvatarDescriptor>() ??
                           Selection.activeGameObject.GetComponentInChildren<VRCAvatarDescriptor>();
                if (desc != null)
                {
                    SetAvatar(desc);
                    return;
                }
            }

            SetAvatar(FindObjectOfType<VRCAvatarDescriptor>());
        }

        private void RecalculateBudget()
        {
            var result = BitBudgetCalculator.Calculate(_currentAvatar);
            if (_budgetStatusLabel != null) _budgetStatusLabel.text = result.statusText;
            if (_progressFill != null)
            {
                _progressFill.style.width = Length.Percent(result.percentage * 100f);
                _progressFill.style.backgroundColor = result.barColor;
            }
        }

        private void AddComponentToSelection<T>() where T : MonoBehaviour, INDMenuItem
        {
            var target = Selection.activeGameObject;
            if (target == null)
            {
                if (_currentAvatar == null)
                {
                    EditorUtility.DisplayDialog("ND Menu Manager", "Select a GameObject or assign a target Avatar first.", "OK");
                    return;
                }
                target = MenuPersistence.CreateChildGameObject(_currentAvatar.transform, typeof(T).Name, "Create Menu GameObject");
            }

            var comp = MenuPersistence.AddComponentWithUndo<T>(target, "Add Menu Component");
            comp.MenuName = target.name;
            if (comp is NDToggleItem toggle)
            {
                toggle.ParameterName = "Toggle_" + target.name.Replace(" ", "_");
                toggle.objectTargets.Add(new GameObjectToggleTarget { targetObject = target, activeWhenOn = true });
            }
            EditorUtility.SetDirty(comp);

            _selectedComponent = comp;
            RefreshAll(refreshWizardList: false);
            _inspectorPanel?.Show(comp);
        }

        private void ManualBake()
        {
            if (_currentAvatar == null)
            {
                EditorUtility.DisplayDialog("ND Menu Manager", "Select a target Avatar first.", "OK");
                return;
            }

            string folder = AssetBaker.BakeToFolder(_currentAvatar);
            EditorUtility.DisplayDialog(
                "Bake Complete",
                $"Baked FX Controller, Expressions Menu, Expression Parameters, and Animation Clips to:\n{folder}\n\nYour original descriptor assets were left untouched.",
                "OK");
        }
    }
}
