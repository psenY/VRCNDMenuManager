using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Custom.NDMenuManager.Editor.Core;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Editor.UI.Panels
{
    /// <summary>
    /// Attaches drag-and-drop reparenting/reordering callbacks once per pooled TreeView row.
    /// Guards against dropping an item onto itself or any of its own descendants.
    /// </summary>
    public static class TreeDragDropController
    {
        private const string DragKey = "NDMenuManager_DragNode";

        public static void AttachRowHandlers(VisualElement row, TreeView treeView, System.Action onReordered)
        {
            void ClearDropClasses()
            {
                row.RemoveFromClassList("drop-target-above");
                row.RemoveFromClassList("drop-target-below");
                row.RemoveFromClassList("drop-target-inside");
            }

            Vector2 pointerDownPos = Vector2.zero;
            bool isPointerDown = false;

            row.RegisterCallback<MouseDownEvent>(evt =>
            {
                if (evt.button != 0) return;
                isPointerDown = true;
                pointerDownPos = evt.mousePosition;
            });

            row.RegisterCallback<MouseUpEvent>(_ =>
            {
                isPointerDown = false;
                row.RemoveFromClassList("is-dragging");
                treeView?.RemoveFromClassList("dragging-in-progress");
            });

            row.RegisterCallback<MouseMoveEvent>(evt =>
            {
                if (!isPointerDown || evt.pressedButtons != 1) return;
                if (!(row.userData is MenuItemNode node) || node.component == null) return;
                if ((evt.mousePosition - pointerDownPos).sqrMagnitude <= 16f) return;

                isPointerDown = false;
                row.AddToClassList("is-dragging");
                treeView?.AddToClassList("dragging-in-progress");

                DragAndDrop.PrepareStartDrag();
                DragAndDrop.SetGenericData(DragKey, node);
                DragAndDrop.objectReferences = new Object[] { node.component.gameObject };
                DragAndDrop.StartDrag(node.name);
                evt.StopPropagation();
            });

            row.RegisterCallback<DragUpdatedEvent>(evt =>
            {
                var dragNode = DragAndDrop.GetGenericData(DragKey) as MenuItemNode;
                var targetNode = row.userData as MenuItemNode;
                if (!CanDrop(dragNode, targetNode))
                {
                    DragAndDrop.visualMode = DragAndDropVisualMode.Rejected;
                    ClearDropClasses();
                    return;
                }

                DragAndDrop.visualMode = DragAndDropVisualMode.Move;
                ClearDropClasses();

                float rowH = row.layout.height > 0 ? row.layout.height : 40f;
                float localY = evt.localMousePosition.y;

                if (targetNode.component is NDSubMenu)
                {
                    if (localY < rowH * 0.25f) row.AddToClassList("drop-target-above");
                    else if (localY > rowH * 0.75f) row.AddToClassList("drop-target-below");
                    else row.AddToClassList("drop-target-inside");
                }
                else
                {
                    if (localY < rowH * 0.5f) row.AddToClassList("drop-target-above");
                    else row.AddToClassList("drop-target-below");
                }
                evt.StopPropagation();
            });

            row.RegisterCallback<DragLeaveEvent>(_ => ClearDropClasses());
            row.RegisterCallback<DragExitedEvent>(_ =>
            {
                ClearDropClasses();
                row.RemoveFromClassList("is-dragging");
                treeView?.RemoveFromClassList("dragging-in-progress");
            });

            row.RegisterCallback<DragPerformEvent>(evt =>
            {
                bool isAbove = row.ClassListContains("drop-target-above");
                bool isInside = row.ClassListContains("drop-target-inside");
                ClearDropClasses();
                row.RemoveFromClassList("is-dragging");
                treeView?.RemoveFromClassList("dragging-in-progress");

                var dragNode = DragAndDrop.GetGenericData(DragKey) as MenuItemNode;
                var targetNode = row.userData as MenuItemNode;
                if (!CanDrop(dragNode, targetNode)) return;

                DragAndDrop.AcceptDrag();
                Transform src = dragNode.component.transform;
                Transform dst = targetNode.component.transform;

                if (isInside && targetNode.component is NDSubMenu)
                {
                    MenuPersistence.ReparentWithUndo(src, dst, dst.childCount, "Move Menu Item into Folder");
                }
                else if (isAbove)
                {
                    MenuPersistence.ReparentWithUndo(src, dst.parent, dst.GetSiblingIndex(), "Insert Menu Item Above");
                }
                else
                {
                    MenuPersistence.ReparentWithUndo(src, dst.parent, dst.GetSiblingIndex() + 1, "Insert Menu Item Below");
                }

                onReordered?.Invoke();
                evt.StopPropagation();
            });
        }

        public static void AttachRootDropHandlers(TreeView treeView, System.Func<Transform> getAvatarRoot, System.Action onReordered)
        {
            if (treeView == null) return;

            treeView.RegisterCallback<DragUpdatedEvent>(_ =>
            {
                if (DragAndDrop.GetGenericData(DragKey) is MenuItemNode n && n.component != null)
                    DragAndDrop.visualMode = DragAndDropVisualMode.Move;
            });

            treeView.RegisterCallback<DragPerformEvent>(_ =>
            {
                var root = getAvatarRoot?.Invoke();
                if (root == null) return;
                if (!(DragAndDrop.GetGenericData(DragKey) is MenuItemNode n) || n.component == null) return;

                DragAndDrop.AcceptDrag();
                MenuPersistence.ReparentWithUndo(n.component.transform, root, root.childCount, "Move Menu Item to Root");
                onReordered?.Invoke();
            });
        }

        private static bool CanDrop(MenuItemNode dragNode, MenuItemNode targetNode)
        {
            if (dragNode == null || dragNode.component == null || targetNode == null || targetNode.component == null)
                return false;
            if (dragNode.component == targetNode.component)
                return false;
            if (targetNode.component.transform.IsChildOf(dragNode.component.transform))
                return false;
            return true;
        }
    }
}
