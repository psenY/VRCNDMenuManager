using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using Custom.NDMenuManager.Editor.Core;
using Custom.NDMenuManager.Editor.Generators;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Editor.UI.Panels
{
    /// <summary>
    /// Renders the right-hand Inspector panel for the selected ND menu component with full
    /// Undo/Dirty/Prefab safety, zero thumbnail Texture2D leaks, and lightweight label refresh.
    /// </summary>
    public sealed class InspectorPanelController
    {
        private readonly VisualElement _emptyState;
        private readonly VisualElement _container;
        private readonly Func<VRCAvatarDescriptor> _getAvatar;
        private readonly Action _onBudgetChanged;
        private readonly Action _onLabelsChanged;
        private readonly Action _onStructureChanged;

        public InspectorPanelController(
            VisualElement root,
            Func<VRCAvatarDescriptor> getAvatar,
            Action onBudgetChanged,
            Action onLabelsChanged,
            Action onStructureChanged)
        {
            _emptyState = root.Q<VisualElement>("emptyStateContainer");
            _container = root.Q<VisualElement>("inspectorContainer");
            _getAvatar = getAvatar;
            _onBudgetChanged = onBudgetChanged;
            _onLabelsChanged = onLabelsChanged;
            _onStructureChanged = onStructureChanged;
        }

        public void Hide()
        {
            if (_emptyState != null) _emptyState.style.display = DisplayStyle.Flex;
            if (_container != null)
            {
                _container.style.display = DisplayStyle.None;
                _container.Clear();
            }
        }

        public void Show(MonoBehaviour item)
        {
            if (_emptyState == null || _container == null || item == null)
            {
                Hide();
                return;
            }

            _emptyState.style.display = DisplayStyle.None;
            _container.style.display = DisplayStyle.Flex;
            _container.Clear();

            var serializedObject = new SerializedObject(item);
            var menuItem = item as INDMenuItem;

            _container.Add(BuildHeroCard(item, menuItem, serializedObject));
            _container.Add(BuildParameterCard(item));

            if (item is NDToggleItem toggleItem)
            {
                _container.Add(BuildTargetsCard(serializedObject, toggleItem.objectTargets.Count, toggleItem.blendShapeTargets.Count, toggleItem.materialTargets.Count, true));
                _container.Add(BuildScenePreviewCard(toggleItem));
            }
            else if (item is NDRadialPuppet radialItem)
            {
                _container.Add(BuildTargetsCard(serializedObject, 0, radialItem.blendShapeTargets.Count, radialItem.materialTargets.Count, false));
            }
            else if (item is NDToggleGroup)
            {
                var optionsCard = new VisualElement();
                optionsCard.AddToClassList("inspector-card");
                var optionsProp = serializedObject.FindProperty("options");
                if (optionsProp != null)
                {
                    var field = new PropertyField(optionsProp, "Toggle Group Options");
                    field.Bind(serializedObject);
                    optionsCard.Add(field);
                }
                _container.Add(optionsCard);
            }
        }

        private VisualElement BuildHeroCard(MonoBehaviour item, INDMenuItem menuItem, SerializedObject serializedObject)
        {
            var hero = new VisualElement();
            hero.AddToClassList("hero-banner-card");

            var thumbBox = new VisualElement();
            thumbBox.AddToClassList("hero-thumb-box");
            var thumbImg = new Image
            {
                image = menuItem?.Icon != null ? menuItem.Icon : EditorGUIUtility.IconContent("GameObject Icon").image
            };
            thumbImg.AddToClassList("hero-thumb-img");
            thumbBox.Add(thumbImg);
            hero.Add(thumbBox);

            var info = new VisualElement();
            info.AddToClassList("hero-info-group");

            var breadcrumb = new Label(BuildBreadcrumbPath(item));
            breadcrumb.AddToClassList("hero-breadcrumb");
            info.Add(breadcrumb);

            var titleField = new TextField { value = menuItem != null ? menuItem.MenuName : item.gameObject.name };
            titleField.AddToClassList("hero-title-input");
            titleField.RegisterValueChangedCallback(evt =>
            {
                if (menuItem == null) return;
                MenuPersistence.RecordAndModify(item, "Rename ND Menu Item", _ => menuItem.MenuName = evt.newValue);
                _onLabelsChanged?.Invoke();
            });
            info.Add(titleField);

            var metaRow = new VisualElement();
            metaRow.AddToClassList("hero-meta-row");
            var typeBadge = new Label($"Type: {menuItem?.ItemType}");
            typeBadge.AddToClassList("badge-pill");
            var bitBadge = new Label($"Cost: {menuItem?.GetBitCost()} bits");
            bitBadge.AddToClassList("badge-pill");
            metaRow.Add(typeBadge);
            metaRow.Add(bitBadge);
            info.Add(metaRow);
            hero.Add(info);

            var actions = new VisualElement();
            actions.AddToClassList("hero-actions-group");

            var captureBtn = new Button(() =>
            {
                var avatar = _getAvatar();
                if (avatar == null)
                {
                    EditorUtility.DisplayDialog("ND Menu Manager", "Select a target Avatar first.", "OK");
                    return;
                }

                var raw = ThumbnailGenerator.CaptureGameObjectThumbnail(item.gameObject);
                if (raw == null)
                {
                    EditorUtility.DisplayDialog("ND Menu Manager", "No valid MeshRenderer / SkinnedMeshRenderer found on this object.", "OK");
                    return;
                }

                var icon = ThumbnailGenerator.SaveThumbnailAsset(raw, avatar.gameObject.name, item.gameObject.name, destroySourceTexture: true);
                if (menuItem != null && icon != null)
                {
                    MenuPersistence.RecordAndModify(item, "Assign 3D Icon", _ => menuItem.Icon = icon);
                }

                serializedObject.Update();
                Show(item);
                _onLabelsChanged?.Invoke();
            }) { text = "Capture 3D Icon" };
            captureBtn.AddToClassList("hero-btn");
            captureBtn.AddToClassList("hero-btn-purple");
            actions.Add(captureBtn);

            var pingBtn = new Button(() =>
            {
                EditorGUIUtility.PingObject(item.gameObject);
                Selection.activeGameObject = item.gameObject;
            }) { text = "Ping" };
            pingBtn.AddToClassList("hero-btn");
            pingBtn.AddToClassList("hero-btn-dark");
            actions.Add(pingBtn);

            var deleteBtn = new Button(() =>
            {
                if (EditorUtility.DisplayDialog("Remove Component", $"Remove {item.GetType().Name} from '{item.gameObject.name}'?", "Remove", "Cancel"))
                {
                    Undo.DestroyObjectImmediate(item);
                    Hide();
                    _onStructureChanged?.Invoke();
                }
            }) { text = "Remove" };
            deleteBtn.AddToClassList("hero-btn");
            deleteBtn.AddToClassList("hero-btn-danger");
            actions.Add(deleteBtn);

            hero.Add(actions);
            return hero;
        }

        private VisualElement BuildParameterCard(MonoBehaviour item)
        {
            var card = new VisualElement();
            card.AddToClassList("inspector-card");

            var header = new VisualElement();
            header.AddToClassList("card-heading-row");
            var title = new Label("Menu & Parameter Settings");
            title.AddToClassList("card-heading");
            header.Add(title);
            card.Add(header);

            if (item is NDToggleItem toggle)
            {
                AddTextField(card, "Parameter:", toggle.ParameterName, v =>
                {
                    MenuPersistence.RecordAndModify(toggle, "Edit Parameter Name", t => t.ParameterName = v);
                    _onBudgetChanged?.Invoke();
                    _onLabelsChanged?.Invoke();
                });
                AddIntField(card, "Order Index:", toggle.OrderIndex, v =>
                    MenuPersistence.RecordAndModify(toggle, "Edit Order Index", t => t.OrderIndex = v));
                AddToggle(card, "Default On", toggle.DefaultValue, v =>
                    MenuPersistence.RecordAndModify(toggle, "Edit Default Value", t => t.DefaultValue = v));
                AddToggle(card, "Saved", toggle.Saved, v =>
                    MenuPersistence.RecordAndModify(toggle, "Edit Saved", t => t.Saved = v));
                AddToggle(card, "Network Synced", toggle.Synced, v =>
                {
                    MenuPersistence.RecordAndModify(toggle, "Edit Synced", t => t.Synced = v);
                    _onBudgetChanged?.Invoke();
                    _onLabelsChanged?.Invoke();
                });
                AddToggle(card, "Use Shared Int Parameter", toggle.UseIntParameter, v =>
                {
                    MenuPersistence.RecordAndModify(toggle, "Toggle Int Mode", t => t.UseIntParameter = v);
                    _onBudgetChanged?.Invoke();
                    Show(toggle);
                });

                if (toggle.UseIntParameter)
                {
                    AddIntField(card, "Slot Value (1..255):", toggle.ParameterValue, v =>
                        MenuPersistence.RecordAndModify(toggle, "Edit Slot Value", t => t.ParameterValue = Mathf.Clamp(v, 0, 255)));
                    AddToggle(card, "Allow All Off", toggle.AllowAllOff, v =>
                        MenuPersistence.RecordAndModify(toggle, "Edit Allow All Off", t => t.AllowAllOff = v));
                }
            }
            else if (item is NDToggleGroup group)
            {
                AddTextField(card, "Parameter:", group.ParameterName, v =>
                {
                    MenuPersistence.RecordAndModify(group, "Edit Parameter Name", g => g.ParameterName = v);
                    _onBudgetChanged?.Invoke();
                    _onLabelsChanged?.Invoke();
                });
                AddIntField(card, "Order Index:", group.OrderIndex, v =>
                    MenuPersistence.RecordAndModify(group, "Edit Order Index", g => g.OrderIndex = v));
                AddIntField(card, "Default Index:", group.DefaultIndex, v =>
                    MenuPersistence.RecordAndModify(group, "Edit Default Index", g => g.DefaultIndex = v));
                AddToggle(card, "Allow All Off (0 = Off)", group.AllowAllOff, v =>
                    MenuPersistence.RecordAndModify(group, "Edit Allow All Off", g => g.AllowAllOff = v));
                AddToggle(card, "Saved", group.Saved, v =>
                    MenuPersistence.RecordAndModify(group, "Edit Saved", g => g.Saved = v));
                AddToggle(card, "Network Synced", group.Synced, v =>
                {
                    MenuPersistence.RecordAndModify(group, "Edit Synced", g => g.Synced = v);
                    _onBudgetChanged?.Invoke();
                    _onLabelsChanged?.Invoke();
                });
            }
            else if (item is NDRadialPuppet radial)
            {
                AddTextField(card, "Parameter:", radial.ParameterName, v =>
                {
                    MenuPersistence.RecordAndModify(radial, "Edit Parameter Name", r => r.ParameterName = v);
                    _onBudgetChanged?.Invoke();
                    _onLabelsChanged?.Invoke();
                });
                AddIntField(card, "Order Index:", radial.OrderIndex, v =>
                    MenuPersistence.RecordAndModify(radial, "Edit Order Index", r => r.OrderIndex = v));
                var slider = new Slider("Default Value (0..1):", 0f, 1f) { value = radial.DefaultValue };
                slider.AddToClassList("form-field");
                slider.RegisterValueChangedCallback(evt =>
                    MenuPersistence.RecordAndModify(radial, "Edit Default Value", r => r.DefaultValue = evt.newValue));
                card.Add(slider);
                AddToggle(card, "Saved", radial.Saved, v =>
                    MenuPersistence.RecordAndModify(radial, "Edit Saved", r => r.Saved = v));
                AddToggle(card, "Network Synced", radial.Synced, v =>
                {
                    MenuPersistence.RecordAndModify(radial, "Edit Synced", r => r.Synced = v);
                    _onBudgetChanged?.Invoke();
                    _onLabelsChanged?.Invoke();
                });
            }
            else if (item is NDSubMenu subMenu)
            {
                AddIntField(card, "Order Index:", subMenu.OrderIndex, v =>
                    MenuPersistence.RecordAndModify(subMenu, "Edit Order Index", s => s.OrderIndex = v));
                card.Add(new Label("Supports slash-separated paths (e.g. 'Outfits/Casual') with automatic duplicate merging.")
                {
                    style = { fontSize = 11.5f, color = new Color(0.65f, 0.72f, 0.85f), whiteSpace = WhiteSpace.Normal }
                });
            }

            return card;
        }

        private static VisualElement BuildTargetsCard(SerializedObject serializedObject, int objCount, int bsCount, int matCount, bool includeObjects)
        {
            var card = new VisualElement();
            card.AddToClassList("inspector-card");

            var header = new VisualElement();
            header.AddToClassList("card-heading-row");
            header.Add(new Label($"Targets ({objCount} objects, {bsCount} blendshapes, {matCount} materials)") { style = { unityFontStyleAndWeight = FontStyle.Bold } });
            card.Add(header);

            if (includeObjects)
            {
                var objProp = serializedObject.FindProperty("objectTargets");
                if (objProp != null)
                {
                    var f = new PropertyField(objProp, "GameObjects");
                    f.Bind(serializedObject);
                    card.Add(f);
                }
            }

            var bsProp = serializedObject.FindProperty("blendShapeTargets");
            if (bsProp != null)
            {
                var f = new PropertyField(bsProp, "BlendShapes") { style = { marginTop = includeObjects ? 10 : 0 } };
                f.Bind(serializedObject);
                card.Add(f);
            }

            var matProp = serializedObject.FindProperty("materialTargets");
            if (matProp != null)
            {
                var f = new PropertyField(matProp, "Material Properties") { style = { marginTop = 10 } };
                f.Bind(serializedObject);
                card.Add(f);
            }

            return card;
        }

        private static VisualElement BuildScenePreviewCard(NDToggleItem toggle)
        {
            var card = new VisualElement();
            card.AddToClassList("preview-card");

            var info = new VisualElement();
            var title = new Label("Scene Preview");
            title.AddToClassList("preview-title");
            var desc = new Label("Toggle objects, BlendShapes, and MaterialPropertyBlocks in Scene View (Undo-safe).");
            desc.AddToClassList("preview-desc");
            info.Add(title);
            info.Add(desc);
            card.Add(info);

            var btn = new Button();
            btn.AddToClassList("btn");

            void UpdateLabel()
            {
                var primary = toggle.objectTargets.Find(x => x != null && x.activeWhenOn && x.targetObject != null)?.targetObject;
                bool isOn = primary != null && primary.activeSelf;
                btn.text = isOn ? "Preview OFF" : "Preview ON";
                btn.EnableInClassList("btn-dark", isOn);
                btn.EnableInClassList("btn-green", !isOn);
            }

            btn.clicked += () =>
            {
                var primary = toggle.objectTargets.Find(x => x != null && x.activeWhenOn && x.targetObject != null)?.targetObject;
                bool targetState = !(primary != null && primary.activeSelf);

                Undo.IncrementCurrentGroup();
                Undo.SetCurrentGroupName("ND Menu Scene Preview");

                foreach (var target in toggle.objectTargets)
                {
                    if (target == null || target.targetObject == null) continue;
                    MenuPersistence.RecordAndModify(target.targetObject, "Toggle Active State",
                        go => go.SetActive(targetState ? target.activeWhenOn : !target.activeWhenOn));
                }

                foreach (var bs in toggle.blendShapeTargets)
                {
                    if (bs == null || bs.skinnedMeshRenderer == null || bs.skinnedMeshRenderer.sharedMesh == null) continue;
                    int idx = bs.skinnedMeshRenderer.sharedMesh.GetBlendShapeIndex(bs.blendShapeName);
                    if (idx >= 0)
                        MenuPersistence.RecordAndModify(bs.skinnedMeshRenderer, "Toggle BlendShape",
                            smr => smr.SetBlendShapeWeight(idx, targetState ? bs.valueWhenOn : bs.valueWhenOff));
                }

                foreach (var mat in toggle.materialTargets)
                {
                    if (mat == null || mat.renderer == null || string.IsNullOrEmpty(mat.propertyName)) continue;
                    var block = new MaterialPropertyBlock();
                    mat.renderer.GetPropertyBlock(block, mat.materialIndex);
                    block.SetFloat(mat.propertyName, targetState ? mat.valueWhenOn : mat.valueWhenOff);
                    mat.renderer.SetPropertyBlock(block, mat.materialIndex);
                    EditorUtility.SetDirty(mat.renderer);
                }

                UpdateLabel();
            };

            UpdateLabel();
            card.Add(btn);
            return card;
        }

        private string BuildBreadcrumbPath(MonoBehaviour item)
        {
            if (item == null) return "";
            var avatar = _getAvatar();
            var parts = new List<string>();
            var curr = item.transform;
            while (curr != null && (avatar == null || curr != avatar.transform))
            {
                var comp = curr.GetComponent<INDMenuItem>();
                parts.Insert(0, comp != null && !string.IsNullOrEmpty(comp.MenuName) ? comp.MenuName : curr.name);
                curr = curr.parent;
            }
            return string.Join(" > ", parts);
        }

        private static void AddTextField(VisualElement parent, string label, string value, Action<string> onChanged)
        {
            var f = new TextField(label) { value = value ?? "" };
            f.AddToClassList("form-field");
            f.RegisterValueChangedCallback(evt => onChanged?.Invoke(evt.newValue));
            parent.Add(f);
        }

        private static void AddIntField(VisualElement parent, string label, int value, Action<int> onChanged)
        {
            var f = new IntegerField(label) { value = value };
            f.AddToClassList("form-field");
            f.RegisterValueChangedCallback(evt => onChanged?.Invoke(evt.newValue));
            parent.Add(f);
        }

        private static void AddToggle(VisualElement parent, string label, bool value, Action<bool> onChanged)
        {
            var t = new Toggle(label) { value = value };
            t.AddToClassList("form-toggle");
            t.RegisterValueChangedCallback(evt => onChanged?.Invoke(evt.newValue));
            parent.Add(t);
        }
    }
}
