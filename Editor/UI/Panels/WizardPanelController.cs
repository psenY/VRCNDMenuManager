using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using Custom.NDMenuManager.Editor.Core;
using Custom.NDMenuManager.Editor.Generators;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Editor.UI.Panels
{
    public sealed class WizardPanelController
    {
        private readonly Func<VRCAvatarDescriptor> _getAvatar;
        private readonly Action<VRCAvatarDescriptor> _setAvatar;
        private readonly Action _onGenerationCompleted;

        private readonly List<WizardItem> _wizardItems = new List<WizardItem>();
        private WizardMode _mode = WizardMode.Exclusive;

        private Button _tabExclusive;
        private Button _tabProps;
        private TextField _folderNameField;
        private VisualElement _dropArea;
        private VisualElement _droppedItemsList;
        private Toggle _autoMutualExclusive;
        private Toggle _preventNudityToggle;
        private Toggle _autoThumbnailToggle;
        private VisualElement _outfitOptionsCard;
        private Label _estBudgetBadge;
        private VisualElement _treePreviewContainer;
        private Button _generateBtn;

        public WizardPanelController(
            VisualElement root,
            Func<VRCAvatarDescriptor> getAvatar,
            Action<VRCAvatarDescriptor> setAvatar,
            Action onGenerationCompleted)
        {
            _getAvatar = getAvatar;
            _setAvatar = setAvatar;
            _onGenerationCompleted = onGenerationCompleted;
            Bind(root);
        }

        private void Bind(VisualElement root)
        {
            _tabExclusive = root.Q<Button>("wzTabExclusive");
            _tabProps = root.Q<Button>("wzTabProps");
            _folderNameField = root.Q<TextField>("wzFolderNameField");
            _dropArea = root.Q<VisualElement>("wzDropArea");
            _droppedItemsList = root.Q<VisualElement>("wzDroppedItemsList");
            _autoMutualExclusive = root.Q<Toggle>("wzAutoMutualExclusive");
            _preventNudityToggle = root.Q<Toggle>("wzPreventNudityToggle");
            _autoThumbnailToggle = root.Q<Toggle>("wzAutoThumbnailToggle");
            _outfitOptionsCard = root.Q<VisualElement>("wzOutfitOptionsCard");
            _estBudgetBadge = root.Q<Label>("wzEstBudgetBadge");
            _treePreviewContainer = root.Q<VisualElement>("wzTreePreviewContainer");
            _generateBtn = root.Q<Button>("wzGenerateBtn");

            _tabExclusive?.RegisterCallback<ClickEvent>(_ => SetMode(WizardMode.Exclusive));
            _tabProps?.RegisterCallback<ClickEvent>(_ => SetMode(WizardMode.Props));

            root.Q<Button>("wzPresetWardrobe")?.RegisterCallback<ClickEvent>(_ => ApplyPreset("Wardrobe", WizardMode.Exclusive));
            root.Q<Button>("wzPresetHair")?.RegisterCallback<ClickEvent>(_ => ApplyPreset("Hair", WizardMode.Exclusive));
            root.Q<Button>("wzPresetBody")?.RegisterCallback<ClickEvent>(_ => ApplyPreset("Body", WizardMode.Exclusive));
            root.Q<Button>("wzPresetProps")?.RegisterCallback<ClickEvent>(_ => ApplyPreset("Props", WizardMode.Props));

            _folderNameField?.RegisterValueChangedCallback(_ => UpdatePreview());
            _autoMutualExclusive?.RegisterValueChangedCallback(_ => UpdatePreview());

            root.Q<Button>("wzClearItemsBtn")?.RegisterCallback<ClickEvent>(_ =>
            {
                _wizardItems.Clear();
                RefreshList();
            });

            root.Q<Button>("wzGenAllSubTogglesGlobalBtn")?.RegisterCallback<ClickEvent>(_ =>
            {
                foreach (var item in _wizardItems)
                {
                    if (item == null || item.gameObject == null) continue;
                    PopulateAllSubToggles(item);
                }
                RefreshList();
            });

            _generateBtn?.RegisterCallback<ClickEvent>(_ => ExecuteGeneration());
            SetupDropArea();
        }

        private void ApplyPreset(string folder, WizardMode mode)
        {
            if (_folderNameField != null) _folderNameField.value = folder;
            SetMode(mode);
            UpdatePreview();
        }

        public void SetMode(WizardMode mode)
        {
            _mode = mode;
            _tabExclusive?.EnableInClassList("tab-active", mode == WizardMode.Exclusive);
            _tabProps?.EnableInClassList("tab-active", mode == WizardMode.Props);

            if (_outfitOptionsCard != null)
                _outfitOptionsCard.style.display = mode == WizardMode.Exclusive ? DisplayStyle.Flex : DisplayStyle.None;

            UpdatePreview();
        }

        public void RefreshList()
        {
            if (_droppedItemsList == null) return;
            _droppedItemsList.Clear();

            _wizardItems.RemoveAll(w => w == null || w.gameObject == null);

            for (int i = 0; i < _wizardItems.Count; i++)
            {
                int index = i;
                var item = _wizardItems[i];
                _droppedItemsList.Add(BuildItemCard(item, index));
            }

            UpdatePreview();
        }

        private void SetupDropArea()
        {
            if (_dropArea == null) return;

            _dropArea.RegisterCallback<DragUpdatedEvent>(_ =>
            {
                if (DragAndDrop.objectReferences.Length > 0)
                    DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            });

            _dropArea.RegisterCallback<DragPerformEvent>(_ =>
            {
                DragAndDrop.AcceptDrag();

                var droppedGos = new List<GameObject>();
                foreach (var obj in DragAndDrop.objectReferences)
                {
                    if (!(obj is GameObject go)) continue;
                    if (_getAvatar() == null)
                    {
                        var desc = go.GetComponentInParent<VRCAvatarDescriptor>() ??
                                   go.GetComponentInChildren<VRCAvatarDescriptor>();
                        if (desc != null) _setAvatar(desc);
                    }
                    if (!droppedGos.Contains(go)) droppedGos.Add(go);
                }

                if (droppedGos.Count == 1)
                {
                    var single = droppedGos[0];
                    if (!WizardHelpers.IsValidSubMeshItem(single.transform) && single.transform.childCount > 1)
                    {
                        droppedGos.Clear();
                        foreach (Transform child in single.transform)
                            droppedGos.Add(child.gameObject);
                    }
                }

                foreach (var go in droppedGos)
                {
                    bool hasParentInDrag = droppedGos.Exists(other => other != go && go.transform.IsChildOf(other.transform));
                    bool hasParentInList = _wizardItems.Exists(w => w.gameObject != null && w.gameObject != go && go.transform.IsChildOf(w.gameObject.transform));
                    if (!hasParentInDrag && !hasParentInList)
                        AddItem(go);
                }

                RefreshList();
            });
        }

        private void AddItem(GameObject go)
        {
            if (go == null || _wizardItems.Exists(x => x.gameObject == go)) return;
            var item = new WizardItem { gameObject = go, displayName = go.name, isExpanded = true };
            item.mainTargets.Add(go);
            _wizardItems.Add(item);
        }

        private static void PopulateAllSubToggles(WizardItem item)
        {
            var allMeshes = WizardHelpers.GetMeshGameObjects(item.gameObject);
            var subMeshes = allMeshes.Where(m => m != item.gameObject).ToList();
            var targetList = subMeshes.Count > 0 ? subMeshes : allMeshes;
            foreach (var meshGo in targetList)
            {
                if (item.subToggles.Exists(st => st.targets.Contains(meshGo))) continue;
                var newSt = new WizardSubToggle { toggleName = meshGo.name, defaultValue = meshGo.activeSelf };
                newSt.targets.Add(meshGo);
                item.subToggles.Add(newSt);
            }
        }

        private VisualElement BuildItemCard(WizardItem item, int index)
        {
            var card = new VisualElement();
            card.AddToClassList("wz-item-card");

            var header = new VisualElement();
            header.AddToClassList("wz-item-card-header");

            var foldBtn = new Button(() => { item.isExpanded = !item.isExpanded; RefreshList(); })
            {
                text = item.isExpanded ? "▼" : "▶"
            };
            foldBtn.AddToClassList("wz-foldout-btn");

            var badge = new Label(index == 0 ? "#1 (Default)" : $"#{index + 1}");
            badge.AddToClassList("item-index-badge");
            if (index == 0) badge.AddToClassList("item-index-default");

            var upBtn = new Button(() =>
            {
                if (index <= 0) return;
                (_wizardItems[index], _wizardItems[index - 1]) = (_wizardItems[index - 1], _wizardItems[index]);
                RefreshList();
            }) { text = "▲" };
            upBtn.AddToClassList("item-order-btn");
            upBtn.SetEnabled(index > 0);

            var downBtn = new Button(() =>
            {
                if (index >= _wizardItems.Count - 1) return;
                (_wizardItems[index], _wizardItems[index + 1]) = (_wizardItems[index + 1], _wizardItems[index]);
                RefreshList();
            }) { text = "▼" };
            downBtn.AddToClassList("item-order-btn");
            downBtn.SetEnabled(index < _wizardItems.Count - 1);

            var nameInput = new TextField { value = item.displayName };
            nameInput.AddToClassList("wz-item-name-field");
            nameInput.RegisterValueChangedCallback(evt =>
            {
                item.displayName = string.IsNullOrEmpty(evt.newValue) ? item.gameObject.name : evt.newValue;
                UpdatePreview();
            });

            int mainCount = item.mainTargets.Count > 0 ? item.mainTargets.Count : 1;
            var summary = new Label($"Main {mainCount} | Sub {item.subToggles.Count}");
            summary.AddToClassList("wz-summary-badge");

            var addSubBtn = new Button(() =>
            {
                item.subToggles.Add(new WizardSubToggle { toggleName = $"Part {item.subToggles.Count + 1}", defaultValue = true });
                item.isExpanded = true;
                RefreshList();
            }) { text = "+ Sub" };
            addSubBtn.AddToClassList("btn-add-subtoggle");
            addSubBtn.style.marginRight = 4;

            var genSubsBtn = new Button(() => { PopulateAllSubToggles(item); item.isExpanded = true; RefreshList(); })
            {
                text = "Auto Subs"
            };
            genSubsBtn.AddToClassList("btn-gen-all-subtoggles");
            genSubsBtn.style.marginRight = 4;

            var delBtn = new Button(() => { _wizardItems.RemoveAt(index); RefreshList(); }) { text = "x" };
            delBtn.AddToClassList("item-del-btn");

            header.Add(foldBtn);
            header.Add(badge);
            header.Add(upBtn);
            header.Add(downBtn);
            header.Add(nameInput);
            header.Add(summary);
            header.Add(addSubBtn);
            header.Add(genSubsBtn);
            header.Add(delBtn);
            card.Add(header);

            if (item.isExpanded)
                card.Add(BuildItemBody(item));

            return card;
        }

        private VisualElement BuildItemBody(WizardItem item)
        {
            var body = new VisualElement();
            body.AddToClassList("wz-item-body");

            var allMeshes = WizardHelpers.GetMeshGameObjects(item.gameObject);
            var subMeshes = allMeshes.Where(m => m != item.gameObject).ToList();
            var available = subMeshes.Count > 0 ? subMeshes : allMeshes;

            var mainTitle = new Label("Main Targets:");
            mainTitle.AddToClassList("wz-subpart-group-title");
            body.Add(mainTitle);

            var mainWrap = new VisualElement();
            mainWrap.AddToClassList("wz-chips-wrap");
            foreach (var go in item.mainTargets.ToArray())
            {
                if (go == null) continue;
                mainWrap.Add(CreatePartChip(go, "part-chip-main", () => { item.mainTargets.Remove(go); RefreshList(); }));
            }
            body.Add(mainWrap);

            for (int s = 0; s < item.subToggles.Count; s++)
            {
                int subIndex = s;
                var st = item.subToggles[s];
                var box = new VisualElement();
                box.AddToClassList("wz-subtoggle-box");

                var subHeader = new VisualElement();
                subHeader.AddToClassList("wz-subtoggle-header");

                var nameField = new TextField { value = st.toggleName };
                nameField.AddToClassList("wz-subtoggle-name");
                nameField.RegisterValueChangedCallback(evt => { st.toggleName = evt.newValue; UpdatePreview(); });

                var defToggle = new Toggle("Default On") { value = st.defaultValue };
                defToggle.AddToClassList("wz-subtoggle-default");
                defToggle.RegisterValueChangedCallback(evt => st.defaultValue = evt.newValue);

                var addPartBtn = new Button(() =>
                {
                    var menu = new GenericMenu();
                    foreach (var m in available)
                    {
                        var captured = m;
                        bool inList = st.targets.Contains(captured);
                        menu.AddItem(new GUIContent(captured.name), inList, () =>
                        {
                            if (inList) st.targets.Remove(captured);
                            else st.targets.Add(captured);
                            RefreshList();
                        });
                    }
                    menu.ShowAsContext();
                }) { text = "+ Parts" };
                addPartBtn.AddToClassList("preset-btn");
                addPartBtn.style.marginRight = 6;

                var delSubBtn = new Button(() => { item.subToggles.RemoveAt(subIndex); RefreshList(); }) { text = "x" };
                delSubBtn.AddToClassList("item-del-btn");

                subHeader.Add(nameField);
                subHeader.Add(defToggle);
                subHeader.Add(addPartBtn);
                subHeader.Add(delSubBtn);
                box.Add(subHeader);

                var chips = new VisualElement();
                chips.AddToClassList("wz-chips-wrap");
                foreach (var go in st.targets.ToArray())
                {
                    if (go == null) continue;
                    chips.Add(CreatePartChip(go, "part-chip-sub", () => { st.targets.Remove(go); RefreshList(); }));
                }
                box.Add(chips);
                body.Add(box);
            }

            if (subMeshes.Count > 0)
            {
                var quickHeader = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginTop = 6, marginBottom = 4 } };
                quickHeader.Add(new Label($"Sub-Parts ({subMeshes.Count}):") { style = { fontSize = 11.5f, color = new Color(0.75f, 0.8f, 0.9f) } });

                if (item.selectedSubMeshes.Count > 0)
                {
                    var groupBtn = new Button(() =>
                    {
                        var sel = new List<GameObject>(item.selectedSubMeshes);
                        var newSt = new WizardSubToggle
                        {
                            toggleName = WizardHelpers.GuessCommonClusterName(sel),
                            defaultValue = sel.Any(g => g != null && g.activeSelf)
                        };
                        newSt.targets.AddRange(sel);
                        item.subToggles.Add(newSt);
                        item.selectedSubMeshes.Clear();
                        RefreshList();
                    }) { text = $"Merge {item.selectedSubMeshes.Count} Selected" };
                    groupBtn.AddToClassList("btn-gen-all-subtoggles");
                    quickHeader.Add(groupBtn);
                }

                body.Add(quickHeader);

                var quickWrap = new VisualElement();
                quickWrap.AddToClassList("wz-chips-wrap");
                foreach (var m in subMeshes)
                {
                    var captured = m;
                    bool isChecked = item.selectedSubMeshes.Contains(captured);
                    var partBox = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, marginRight = 4, marginBottom = 4 } };
                    partBox.AddToClassList("preset-btn");

                    var cb = new Toggle { value = isChecked, style = { marginRight = 4 } };
                    cb.RegisterValueChangedCallback(evt =>
                    {
                        if (evt.newValue) item.selectedSubMeshes.Add(captured);
                        else item.selectedSubMeshes.Remove(captured);
                        RefreshList();
                    });
                    partBox.Add(cb);

                    var lbl = new Label(captured.name) { style = { fontSize = 11f, marginRight = 4 } };
                    lbl.RegisterCallback<ClickEvent>(evt =>
                    {
                        EditorGUIUtility.PingObject(captured);
                        Selection.activeGameObject = captured;
                        if (evt.clickCount >= 2) NDItemPreviewWindow.ShowPreview(captured);
                    });
                    partBox.Add(lbl);

                    var addSingle = new Label("+") { tooltip = "Create single sub-toggle" };
                    addSingle.AddToClassList("part-chip-add");
                    addSingle.RegisterCallback<ClickEvent>(_ =>
                    {
                        var newSt = new WizardSubToggle { toggleName = captured.name, defaultValue = captured.activeSelf };
                        newSt.targets.Add(captured);
                        item.subToggles.Add(newSt);
                        RefreshList();
                    });
                    partBox.Add(addSingle);

                    quickWrap.Add(partBox);
                }
                body.Add(quickWrap);
            }

            return body;
        }

        private static VisualElement CreatePartChip(GameObject targetGo, string chipClass, Action onRemove)
        {
            var chip = new VisualElement();
            chip.AddToClassList("part-chip");
            chip.AddToClassList(chipClass);

            var label = new Label(targetGo != null ? targetGo.name : "Missing");
            label.AddToClassList("part-chip-text");
            label.RegisterCallback<ClickEvent>(evt =>
            {
                if (targetGo == null) return;
                EditorGUIUtility.PingObject(targetGo);
                Selection.activeGameObject = targetGo;
                if (evt.clickCount >= 2) NDItemPreviewWindow.ShowPreview(targetGo);
            });

            var prevBtn = new Label("3D");
            prevBtn.AddToClassList("part-chip-preview");
            prevBtn.RegisterCallback<ClickEvent>(_ => { if (targetGo != null) NDItemPreviewWindow.ShowPreview(targetGo); });

            var delBtn = new Label("x");
            delBtn.AddToClassList("part-chip-del");
            delBtn.RegisterCallback<ClickEvent>(_ => onRemove?.Invoke());

            chip.Add(label);
            chip.Add(prevBtn);
            chip.Add(delBtn);
            return chip;
        }

        public void UpdatePreview()
        {
            if (_treePreviewContainer == null) return;
            _treePreviewContainer.Clear();

            var avatar = _getAvatar();
            if (_wizardItems.Count == 0)
            {
                _treePreviewContainer.Add(new Label("Drop clothing, hair, or prop GameObjects above to preview the generated menu.")
                {
                    style = { paddingTop = 40, unityTextAlign = TextAnchor.MiddleCenter, color = new Color(0.5f, 0.55f, 0.65f) }
                });
                if (_estBudgetBadge != null) _estBudgetBadge.text = $"0 / {BitBudgetCalculator.MaxBits} bits";
                return;
            }

            string folderName = string.IsNullOrEmpty(_folderNameField?.value) ? "Menu" : _folderNameField.value;
            bool isExclusive = _mode == WizardMode.Exclusive;
            var existingRoot = WizardHelpers.FindExistingMenuRoot(avatar, folderName);
            int startIndex = 1;
            int estBits = 0;

            if (existingRoot != null)
            {
                if (isExclusive)
                {
                    var (nextIdx, existCount, _, existingNames) = WizardHelpers.AnalyzeExistingExclusiveGroup(existingRoot, folderName);
                    startIndex = nextIdx;
                    _treePreviewContainer.Add(MakePreviewRow(0, "d_Folder Icon", $"{folderName} (Append)", "badge-folder", $"{existCount} existing"));
                    foreach (var n in existingNames)
                    {
                        var r = MakePreviewRow(1, "d_Folder Icon", $"{n} [keep]", "badge-slot", "existing");
                        r.style.opacity = 0.65f;
                        _treePreviewContainer.Add(r);
                    }
                }
                else
                {
                    _treePreviewContainer.Add(MakePreviewRow(0, "d_Folder Icon", $"{folderName} (Append Props)", "badge-folder", "existing"));
                }

                if (_generateBtn != null)
                    _generateBtn.text = $"Smart Append {_wizardItems.Count} Item(s) to '{folderName}'";
            }
            else
            {
                _treePreviewContainer.Add(MakePreviewRow(0, "d_Folder Icon", $"{folderName} (New)", "badge-folder", "new"));
                if (isExclusive && (_autoMutualExclusive == null || _autoMutualExclusive.value)) estBits += 8;
                if (_generateBtn != null)
                    _generateBtn.text = $"Generate '{folderName}' Menu Structure";
            }

            for (int i = 0; i < _wizardItems.Count; i++)
            {
                var item = _wizardItems[i];
                if (item == null || item.gameObject == null) continue;
                string name = string.IsNullOrEmpty(item.displayName) ? item.gameObject.name : item.displayName;

                if (isExclusive)
                {
                    _treePreviewContainer.Add(MakePreviewRow(1, "d_Folder Icon", name, "badge-folder", $"slot #{startIndex + i}"));
                    _treePreviewContainer.Add(MakePreviewRow(2, "d_FilterSelectedOnly", $"Equip {name}", "badge-slot", $"Int #{startIndex + i}"));
                    if (_autoMutualExclusive != null && !_autoMutualExclusive.value) estBits += 1;

                    foreach (var sub in item.subToggles)
                    {
                        if (sub == null || string.IsNullOrEmpty(sub.toggleName)) continue;
                        _treePreviewContainer.Add(MakePreviewRow(2, "d_Toggle Icon", sub.toggleName, "badge-toggle", $"{sub.targets.Count} target(s) | 1b"));
                        estBits += 1;
                    }
                }
                else
                {
                    int targetCount = item.mainTargets.Count + item.subToggles.Sum(s => s.targets.Count);
                    _treePreviewContainer.Add(MakePreviewRow(1, "d_Toggle Icon", name, "badge-toggle", $"{targetCount} target(s) | 1b"));
                    estBits += 1;
                }
            }

            if (_estBudgetBadge != null)
            {
                int max = BitBudgetCalculator.MaxBits;
                _estBudgetBadge.text = $"+{estBits} / {max} bits";
                _estBudgetBadge.style.color = estBits > max ? new Color(0.95f, 0.3f, 0.3f) : new Color(0.3f, 0.85f, 0.5f);
            }
        }

        private static VisualElement MakePreviewRow(int indent, string iconName, string text, string badgeClass, string badgeText)
        {
            var row = new VisualElement();
            row.AddToClassList("prospective-node-row");
            row.style.paddingLeft = indent * 18 + 6;
            row.Add(new Image { image = EditorGUIUtility.IconContent(iconName).image, style = { width = 16, height = 16, marginRight = 6 } });
            row.Add(new Label(text) { style = { flexGrow = 1 } });
            if (!string.IsNullOrEmpty(badgeText))
            {
                var badge = new Label(badgeText);
                badge.AddToClassList("prospective-badge");
                badge.AddToClassList(badgeClass);
                row.Add(badge);
            }
            return row;
        }

        private void ExecuteGeneration()
        {
            var avatar = _getAvatar();
            if (avatar == null)
            {
                EditorUtility.DisplayDialog("ND Menu Manager", "Select a target Avatar first.", "OK");
                return;
            }
            if (_wizardItems.Count == 0)
            {
                EditorUtility.DisplayDialog("ND Menu Manager", "Add at least one GameObject first.", "OK");
                return;
            }

            string folderName = string.IsNullOrEmpty(_folderNameField?.value) ? "Menu" : _folderNameField.value;
            var existingRoot = WizardHelpers.FindExistingMenuRoot(avatar, folderName);

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("ND Menu Wizard Generate");

            try
            {
                if (existingRoot != null)
                {
                    int choice = EditorUtility.DisplayDialogComplex(
                        "Existing Menu Detected",
                        $"'{folderName}' already exists on this avatar.\n\nChoose Smart Append to preserve existing outfits and sub-toggles, or Overwrite to recreate it.",
                        "Smart Append",
                        "Overwrite",
                        "Cancel");

                    if (choice == 2) return;
                    if (choice == 0)
                    {
                        if (_mode == WizardMode.Exclusive)
                            WriteExclusiveStructure(avatar, existingRoot, folderName, isAppend: true);
                        else
                            WritePropsStructure(avatar, existingRoot, folderName);
                        _onGenerationCompleted?.Invoke();
                        return;
                    }

                    Undo.DestroyObjectImmediate(existingRoot);
                }

                var rootGo = MenuPersistence.CreateChildGameObject(avatar.transform, folderName, "Create Menu Root");
                var rootSub = MenuPersistence.AddComponentWithUndo<NDSubMenu>(rootGo, "Add Root SubMenu");
                rootSub.MenuName = folderName;

                if (_mode == WizardMode.Exclusive)
                    WriteExclusiveStructure(avatar, rootGo, folderName, isAppend: false);
                else
                    WritePropsStructure(avatar, rootGo, folderName);

                _onGenerationCompleted?.Invoke();
            }
            finally
            {
                Undo.CollapseUndoOperations(undoGroup);
            }
        }

        private void WriteExclusiveStructure(VRCAvatarDescriptor avatar, GameObject rootGo, string rootFolderName, bool isAppend)
        {
            bool mutualExclusive = _autoMutualExclusive == null || _autoMutualExclusive.value;
            bool preventNudity = _preventNudityToggle == null || _preventNudityToggle.value;
            bool genThumbnails = _autoThumbnailToggle == null || _autoThumbnailToggle.value;
            string avatarName = avatar.gameObject.name;

            var (startIndex, _, sharedParamName, _) = isAppend
                ? WizardHelpers.AnalyzeExistingExclusiveGroup(rootGo, rootFolderName)
                : (1, 0, $"{rootFolderName}_Select".Replace(" ", "_"), new List<string>());

            var existingMainTargets = new List<GameObject>();
            if (isAppend && mutualExclusive)
            {
                foreach (var et in rootGo.GetComponentsInChildren<NDToggleItem>(true))
                {
                    if (et == null || !et.UseIntParameter) continue;
                    foreach (var t in et.objectTargets)
                    {
                        if (t != null && t.targetObject != null && t.activeWhenOn && !existingMainTargets.Contains(t.targetObject))
                            existingMainTargets.Add(t.targetObject);
                    }
                }
            }

            int nextValue = startIndex;
            for (int i = 0; i < _wizardItems.Count; i++)
            {
                var item = _wizardItems[i];
                if (item == null || item.gameObject == null) continue;
                var targetGo = item.gameObject;
                string itemName = string.IsNullOrEmpty(item.displayName) ? targetGo.name : item.displayName;

                Texture2D itemIcon = genThumbnails
                    ? CaptureAndSave(targetGo, avatarName, itemName)
                    : null;

                var existingSub = isAppend ? WizardHelpers.FindExistingItemSubMenu(rootGo, itemName) : null;
                GameObject itemSubGo;
                NDToggleItem existingMain = null;

                if (existingSub != null)
                {
                    itemSubGo = existingSub.gameObject;
                    existingMain = WizardHelpers.FindExistingMainToggle(itemSubGo);
                }
                else
                {
                    itemSubGo = MenuPersistence.CreateChildGameObject(rootGo.transform, itemName, "Create Item SubMenu");
                    var sub = MenuPersistence.AddComponentWithUndo<NDSubMenu>(itemSubGo, "Add Item SubMenu");
                    sub.MenuName = itemName;
                    sub.Icon = itemIcon;
                }

                if (existingMain == null)
                {
                    var mainGo = MenuPersistence.CreateChildGameObject(itemSubGo.transform, $"Equip_{itemName}", "Create Main Toggle");
                    var mainToggle = MenuPersistence.AddComponentWithUndo<NDToggleItem>(mainGo, "Add Main Toggle");
                    mainToggle.MenuName = $"Equip {itemName}";
                    mainToggle.Icon = itemIcon;
                    mainToggle.UseIntParameter = mutualExclusive;
                    mainToggle.ParameterName = mutualExclusive ? sharedParamName : $"Toggle_{rootFolderName}_{itemName}".Replace(" ", "_");
                    mainToggle.ParameterValue = nextValue++;
                    mainToggle.DefaultValue = !isAppend && i == 0;
                    mainToggle.AllowAllOff = !preventNudity;

                    var primaryList = item.mainTargets.Count > 0 ? item.mainTargets : new List<GameObject> { targetGo };
                    foreach (var m in primaryList)
                    {
                        if (m != null)
                            mainToggle.objectTargets.Add(new GameObjectToggleTarget { targetObject = m, activeWhenOn = true });
                    }

                    if (mutualExclusive)
                    {
                        foreach (var existGo in existingMainTargets)
                        {
                            if (existGo != null && !primaryList.Contains(existGo) &&
                                !mainToggle.objectTargets.Any(t => t.targetObject == existGo))
                                mainToggle.objectTargets.Add(new GameObjectToggleTarget { targetObject = existGo, activeWhenOn = false });
                        }

                        for (int j = 0; j < _wizardItems.Count; j++)
                        {
                            if (i == j) continue;
                            var other = _wizardItems[j];
                            if (other == null || other.gameObject == null) continue;
                            var otherList = other.mainTargets.Count > 0 ? other.mainTargets : new List<GameObject> { other.gameObject };
                            foreach (var otherGo in otherList)
                            {
                                if (otherGo != null && !primaryList.Contains(otherGo) &&
                                    !mainToggle.objectTargets.Any(t => t.targetObject == otherGo))
                                    mainToggle.objectTargets.Add(new GameObjectToggleTarget { targetObject = otherGo, activeWhenOn = false });
                            }
                        }
                    }
                    EditorUtility.SetDirty(mainToggle);
                }

                foreach (var st in item.subToggles)
                {
                    if (st == null || string.IsNullOrEmpty(st.toggleName) || st.targets.Count == 0) continue;
                    if (isAppend && WizardHelpers.FindExistingSubToggle(itemSubGo, st.toggleName) != null) continue;

                    Texture2D subIcon = (genThumbnails && st.targets[0] != null)
                        ? CaptureAndSave(st.targets[0], avatarName, $"{itemName}_{st.toggleName}")
                        : null;

                    var subGo = MenuPersistence.CreateChildGameObject(itemSubGo.transform, st.toggleName, "Create Sub Toggle");
                    var subToggle = MenuPersistence.AddComponentWithUndo<NDToggleItem>(subGo, "Add Sub Toggle");
                    subToggle.MenuName = st.toggleName;
                    subToggle.Icon = subIcon;
                    subToggle.ParameterName = $"Toggle_{itemName}_{st.toggleName}".Replace(" ", "_");
                    subToggle.DefaultValue = st.defaultValue;

                    foreach (var t in st.targets)
                    {
                        if (t != null)
                            subToggle.objectTargets.Add(new GameObjectToggleTarget { targetObject = t, activeWhenOn = true });
                    }
                    EditorUtility.SetDirty(subToggle);
                }
            }
        }

        private void WritePropsStructure(VRCAvatarDescriptor avatar, GameObject rootGo, string folderName)
        {
            bool genThumbnails = _autoThumbnailToggle == null || _autoThumbnailToggle.value;
            string avatarName = avatar.gameObject.name;

            foreach (var item in _wizardItems)
            {
                if (item == null || item.gameObject == null) continue;
                var prop = item.gameObject;
                string propName = string.IsNullOrEmpty(item.displayName) ? prop.name : item.displayName;

                var allTargets = new List<GameObject>(item.mainTargets);
                if (!allTargets.Contains(prop)) allTargets.Add(prop);
                foreach (var st in item.subToggles)
                    foreach (var t in st.targets)
                        if (t != null && !allTargets.Contains(t)) allTargets.Add(t);

                var existing = WizardHelpers.FindExistingSubToggle(rootGo, propName);
                if (existing != null)
                {
                    MenuPersistence.RecordAndModify(existing, "Merge Prop Targets", t =>
                    {
                        foreach (var go in allTargets)
                            if (go != null && !t.objectTargets.Any(x => x.targetObject == go))
                                t.objectTargets.Add(new GameObjectToggleTarget { targetObject = go, activeWhenOn = true });
                    });
                    continue;
                }

                Texture2D icon = genThumbnails ? CaptureAndSave(prop, avatarName, $"Prop_{propName}") : null;
                var toggleGo = MenuPersistence.CreateChildGameObject(rootGo.transform, propName, "Create Prop Toggle");
                var toggle = MenuPersistence.AddComponentWithUndo<NDToggleItem>(toggleGo, "Add Prop Toggle");
                toggle.MenuName = propName;
                toggle.Icon = icon;
                toggle.ParameterName = $"Toggle_{propName}".Replace(" ", "_");
                toggle.DefaultValue = prop.activeSelf;

                foreach (var go in allTargets)
                {
                    if (go != null)
                        toggle.objectTargets.Add(new GameObjectToggleTarget { targetObject = go, activeWhenOn = true });
                }
                EditorUtility.SetDirty(toggle);
            }
        }

        private static Texture2D CaptureAndSave(GameObject target, string avatarName, string itemName)
        {
            var raw = ThumbnailGenerator.CaptureGameObjectThumbnail(target);
            if (raw == null) return null;
            return ThumbnailGenerator.SaveThumbnailAsset(raw, avatarName, itemName, destroySourceTexture: true);
        }
    }
}
