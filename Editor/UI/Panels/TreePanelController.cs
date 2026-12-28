using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using VRC.SDK3.Avatars.Components;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Editor.UI.Panels
{
    /// <summary>
    /// Manages the menu hierarchy TreeView with cycle-safe traversal and accurate component
    /// discovery (checks all INDMenuItem components rather than only the first MonoBehaviour).
    /// </summary>
    public sealed class TreePanelController
    {
        private readonly TreeView _treeView;
        private readonly VisualElement _emptyContainer;
        private readonly Label _itemCountLabel;
        private readonly Func<VRCAvatarDescriptor> _getAvatar;
        private readonly Action<MonoBehaviour> _onItemSelected;
        private readonly Action _onReordered;

        private readonly List<MonoBehaviour> _allComponents = new List<MonoBehaviour>();

        public TreePanelController(
            VisualElement root,
            Func<VRCAvatarDescriptor> getAvatar,
            Action<MonoBehaviour> onItemSelected,
            Action onReordered)
        {
            _treeView = root.Q<TreeView>("menuItemTree");
            _emptyContainer = root.Q<VisualElement>("leftEmptyContainer");
            _itemCountLabel = root.Q<Label>("itemCountLabel");
            _getAvatar = getAvatar;
            _onItemSelected = onItemSelected;
            _onReordered = onReordered;

            Configure();
        }

        private void Configure()
        {
            if (_treeView == null) return;
            _treeView.fixedItemHeight = 44f;

            _treeView.makeItem = () =>
            {
                var row = new VisualElement();
                row.AddToClassList("tree-row");

                var iconBox = new VisualElement();
                iconBox.AddToClassList("row-icon-container");
                var iconElem = new Image { name = "rowIcon" };
                iconElem.AddToClassList("row-icon-img");
                iconBox.Add(iconElem);

                var badge = new Label { name = "rowBadge" };
                badge.AddToClassList("tree-badge");

                var textGroup = new VisualElement();
                textGroup.AddToClassList("row-text-group");
                var title = new Label { name = "rowTitle" };
                title.AddToClassList("row-title");
                var subtitle = new Label { name = "rowSubtitle" };
                subtitle.AddToClassList("row-subtitle");
                textGroup.Add(title);
                textGroup.Add(subtitle);

                row.Add(iconBox);
                row.Add(badge);
                row.Add(textGroup);

                TreeDragDropController.AttachRowHandlers(row, _treeView, _onReordered);
                return row;
            };

            _treeView.bindItem = (element, index) =>
            {
                var item = _treeView.GetItemDataForIndex<MenuItemNode>(index);
                if (item == null) return;

                element.userData = item;

                var title = element.Q<Label>("rowTitle");
                var subtitle = element.Q<Label>("rowSubtitle");
                var badge = element.Q<Label>("rowBadge");
                var iconElem = element.Q<Image>("rowIcon");

                if (title != null) title.text = item.name;
                if (subtitle != null) subtitle.text = string.IsNullOrEmpty(item.paramName) ? $"[{item.itemType}]" : item.paramName;
                if (iconElem != null) iconElem.image = item.icon != null ? item.icon : EditorGUIUtility.IconContent("GameObject Icon").image;

                if (badge != null)
                {
                    badge.RemoveFromClassList("badge-toggle");
                    badge.RemoveFromClassList("badge-group");
                    badge.RemoveFromClassList("badge-radial");
                    badge.RemoveFromClassList("badge-folder");

                    switch (item.itemType)
                    {
                        case MenuItemType.Toggle:
                            badge.text = $"Toggle {item.bitCost}b";
                            badge.AddToClassList("badge-toggle");
                            break;
                        case MenuItemType.ToggleGroup:
                            badge.text = $"Group {item.bitCost}b";
                            badge.AddToClassList("badge-group");
                            break;
                        case MenuItemType.RadialPuppet:
                            badge.text = $"Radial {item.bitCost}b";
                            badge.AddToClassList("badge-radial");
                            break;
                        case MenuItemType.SubMenu:
                            badge.text = "Folder";
                            badge.AddToClassList("badge-folder");
                            break;
                    }
                }
            };

            _treeView.itemsChosen += items =>
            {
                foreach (var obj in items)
                {
                    if (!(obj is MenuItemNode node)) continue;
                    if (_treeView.IsExpanded(node.id)) _treeView.CollapseItem(node.id, false);
                    else _treeView.ExpandItem(node.id, false);
                }
            };

            _treeView.selectedIndicesChanged += indices =>
            {
                foreach (var idx in indices)
                {
                    var selected = _treeView.GetItemDataForIndex<MenuItemNode>(idx);
                    if (selected != null && selected.component != null)
                    {
                        Selection.activeGameObject = selected.component.gameObject;
                        _onItemSelected?.Invoke(selected.component);
                        return;
                    }
                }
                _onItemSelected?.Invoke(null);
            };

            TreeDragDropController.AttachRootDropHandlers(
                _treeView,
                () => _getAvatar() != null ? _getAvatar().transform : null,
                _onReordered);
        }

        public List<MonoBehaviour> ScanAndRebuild(VRCAvatarDescriptor avatar)
        {
            _allComponents.Clear();
            if (avatar != null)
            {
                _allComponents.AddRange(avatar.GetComponentsInChildren<NDToggleItem>(true));
                _allComponents.AddRange(avatar.GetComponentsInChildren<NDToggleGroup>(true));
                _allComponents.AddRange(avatar.GetComponentsInChildren<NDRadialPuppet>(true));
                _allComponents.AddRange(avatar.GetComponentsInChildren<NDSubMenu>(true));
            }

            if (_treeView == null) return _allComponents;

            if (avatar == null || _allComponents.Count == 0)
            {
                _treeView.style.display = DisplayStyle.None;
                if (_emptyContainer != null) _emptyContainer.style.display = DisplayStyle.Flex;
                if (_itemCountLabel != null) _itemCountLabel.text = "0 items";
                return _allComponents;
            }

            if (_emptyContainer != null) _emptyContainer.style.display = DisplayStyle.None;
            _treeView.style.display = DisplayStyle.Flex;

            var componentSet = new HashSet<MonoBehaviour>(_allComponents);
            var visited = new HashSet<MonoBehaviour>();
            var rootNodes = new List<TreeViewItemData<MenuItemNode>>();
            int visibleCount = 0;

            foreach (var comp in _allComponents)
            {
                if (comp == null || visited.Contains(comp)) continue;
                var parentComp = comp.transform.parent != null
                    ? comp.transform.parent.GetComponentInParent<INDMenuItem>() as MonoBehaviour
                    : null;

                if (parentComp == null || !componentSet.Contains(parentComp))
                {
                    var node = BuildNodeRecursive(comp, componentSet, visited, ref visibleCount);
                    if (node.id != -1) rootNodes.Add(node);
                }
            }

            if (_itemCountLabel != null) _itemCountLabel.text = $"{visibleCount} items";

            _treeView.SetRootItems(rootNodes);
            _treeView.Rebuild();
            ExpandAll();
            return _allComponents;
        }

        public void RefreshLabelsOnly()
        {
            _treeView?.RefreshItems();
        }

        public void ExpandAll()
        {
            if (_treeView == null) return;
            try
            {
                _treeView.ExpandAll();
            }
            catch
            {
                foreach (var comp in _allComponents)
                    if (comp != null) _treeView.ExpandItem(comp.GetInstanceID(), true);
            }
        }

        public void CollapseAll()
        {
            if (_treeView == null) return;
            try
            {
                _treeView.CollapseAll();
            }
            catch
            {
                foreach (var comp in _allComponents)
                    if (comp != null) _treeView.CollapseItem(comp.GetInstanceID(), true);
            }
        }

        private static TreeViewItemData<MenuItemNode> BuildNodeRecursive(
            MonoBehaviour comp,
            HashSet<MonoBehaviour> componentSet,
            HashSet<MonoBehaviour> visited,
            ref int count)
        {
            if (comp == null || !visited.Add(comp))
                return new TreeViewItemData<MenuItemNode>(-1, null);

            var menuItem = comp as INDMenuItem;
            string displayName = menuItem != null && !string.IsNullOrEmpty(menuItem.MenuName)
                ? menuItem.MenuName
                : comp.gameObject.name;
            string paramName = menuItem != null ? menuItem.ParameterName : "";

            var childNodes = new List<TreeViewItemData<MenuItemNode>>();
            foreach (Transform child in comp.transform)
            {
                var childItems = child.GetComponents<INDMenuItem>();
                for (int i = 0; i < childItems.Length; i++)
                {
                    if (childItems[i] is MonoBehaviour mb && componentSet.Contains(mb))
                    {
                        var childNode = BuildNodeRecursive(mb, componentSet, visited, ref count);
                        if (childNode.id != -1) childNodes.Add(childNode);
                    }
                }
            }

            count++;
            var data = new MenuItemNode
            {
                id = comp.GetInstanceID(),
                component = comp,
                name = displayName,
                paramName = paramName,
                itemType = menuItem != null ? menuItem.ItemType : MenuItemType.Toggle,
                bitCost = menuItem != null ? menuItem.GetBitCost() : 0,
                icon = menuItem != null ? menuItem.Icon : null
            };

            return new TreeViewItemData<MenuItemNode>(data.id, data, childNodes);
        }
    }
}
