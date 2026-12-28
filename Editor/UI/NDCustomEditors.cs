using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Editor.UI
{
    [CustomPropertyDrawer(typeof(GameObjectToggleTarget))]
    public class GameObjectToggleTargetDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var container = new VisualElement();
            container.style.flexDirection = FlexDirection.Row;
            container.style.alignItems = Align.Center;
            container.style.marginBottom = 5;
            container.style.paddingLeft = 6;
            container.style.paddingRight = 6;
            container.style.paddingTop = 4;
            container.style.paddingBottom = 4;
            container.style.backgroundColor = new StyleColor(new Color(0.12f, 0.13f, 0.18f, 0.65f));
            container.style.borderTopLeftRadius = 4;
            container.style.borderTopRightRadius = 4;
            container.style.borderBottomLeftRadius = 4;
            container.style.borderBottomRightRadius = 4;

            var objField = new PropertyField(property.FindPropertyRelative("targetObject"), "Target Object");
            objField.style.flexGrow = 1;
            container.Add(objField);

            var activeToggle = new PropertyField(property.FindPropertyRelative("activeWhenOn"), "Active When On");
            activeToggle.style.marginLeft = 10;
            container.Add(activeToggle);

            return container;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            float lineHeight = EditorGUIUtility.singleLineHeight;
            var objProp = property.FindPropertyRelative("targetObject");
            var activeProp = property.FindPropertyRelative("activeWhenOn");

            float halfWidth = (position.width - 20) * 0.65f;
            float toggleWidth = (position.width - 20) * 0.35f;

            EditorGUI.PropertyField(new Rect(position.x, position.y, halfWidth, lineHeight), objProp, GUIContent.none);
            EditorGUI.PropertyField(new Rect(position.x + halfWidth + 10, position.y, toggleWidth, lineHeight), activeProp, new GUIContent("Active"));
            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
        }
    }

    [CustomEditor(typeof(NDMenuRoot))]
    public class NDMenuRootEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            var modeCard = NDToggleItemEditor.CreateSectionCard("Menu Build Settings");
            modeCard.Add(new PropertyField(serializedObject.FindProperty("overrideOriginalMenu"), "Override Original Menu"));
            modeCard.Add(new PropertyField(serializedObject.FindProperty("rootMenuPrefix"), "Root Menu Prefix"));
            modeCard.Add(new PropertyField(serializedObject.FindProperty("writeDefaultsMode"), "Write Defaults Mode"));
            modeCard.Add(new PropertyField(serializedObject.FindProperty("autoSplitLargeMenus"), "Auto-Split Large Menus (>8)"));
            modeCard.Add(new PropertyField(serializedObject.FindProperty("autoBucketLargeMenus"), "Bucket Very Large Menus (>64)"));
            modeCard.Add(new PropertyField(serializedObject.FindProperty("bucketThreshold"), "Bucket Threshold"));
            root.Add(modeCard);

            var itemsCard = NDToggleItemEditor.CreateSectionCard("Root Items (Optional)");
            itemsCard.Add(new PropertyField(serializedObject.FindProperty("rootItems"), "Explicit Root Items"));
            root.Add(itemsCard);
            return root;
        }
    }

    [CustomEditor(typeof(NDToggleItem))]
    public class NDToggleItemEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement { style = { paddingLeft = 4, paddingRight = 4, paddingTop = 4 } };

            var displayCard = CreateSectionCard("Menu Display");
            displayCard.Add(new PropertyField(serializedObject.FindProperty("menuName"), "Menu Name"));
            displayCard.Add(new PropertyField(serializedObject.FindProperty("icon"), "Icon"));
            displayCard.Add(new PropertyField(serializedObject.FindProperty("orderIndex"), "Order Index"));
            root.Add(displayCard);

            var paramCard = CreateSectionCard("Parameter Settings");
            paramCard.Add(new PropertyField(serializedObject.FindProperty("parameterName"), "Parameter Name"));
            paramCard.Add(new PropertyField(serializedObject.FindProperty("defaultValue"), "Default On"));
            paramCard.Add(new PropertyField(serializedObject.FindProperty("saved"), "Saved"));
            paramCard.Add(new PropertyField(serializedObject.FindProperty("synced"), "Network Synced"));
            root.Add(paramCard);

            var intCard = CreateSectionCard("Exclusive Int Packing");
            var useIntProp = serializedObject.FindProperty("useIntParameter");
            var intToggle = new PropertyField(useIntProp, "Use Shared Int Parameter");
            intCard.Add(intToggle);

            var valField = new PropertyField(serializedObject.FindProperty("parameterValue"), "Slot Value (1..255)");
            var allowAllOffField = new PropertyField(serializedObject.FindProperty("allowAllOff"), "Allow All Off");
            intCard.Add(valField);
            intCard.Add(allowAllOffField);

            void UpdateVisibility()
            {
                bool isInt = useIntProp.boolValue;
                valField.style.display = isInt ? DisplayStyle.Flex : DisplayStyle.None;
                allowAllOffField.style.display = isInt ? DisplayStyle.Flex : DisplayStyle.None;
            }
            UpdateVisibility();
            intToggle.RegisterValueChangeCallback(_ => UpdateVisibility());
            root.Add(intCard);

            var targetsCard = CreateSectionCard("Targets");
            targetsCard.Add(new PropertyField(serializedObject.FindProperty("objectTargets"), "GameObjects"));
            targetsCard.Add(new PropertyField(serializedObject.FindProperty("blendShapeTargets"), "BlendShapes"));
            targetsCard.Add(new PropertyField(serializedObject.FindProperty("materialTargets"), "Material Properties"));
            root.Add(targetsCard);

            return root;
        }

        public static VisualElement CreateSectionCard(string title)
        {
            var card = new VisualElement();
            card.style.marginBottom = 10;
            card.style.paddingLeft = 10;
            card.style.paddingRight = 10;
            card.style.paddingTop = 8;
            card.style.paddingBottom = 8;
            card.style.backgroundColor = new StyleColor(new Color(0.16f, 0.18f, 0.25f, 0.85f));
            card.style.borderTopLeftRadius = 6;
            card.style.borderTopRightRadius = 6;
            card.style.borderBottomLeftRadius = 6;
            card.style.borderBottomRightRadius = 6;
            card.style.borderLeftWidth = 1;
            card.style.borderRightWidth = 1;
            card.style.borderTopWidth = 1;
            card.style.borderBottomWidth = 1;
            var borderColor = new StyleColor(new Color(0.25f, 0.28f, 0.4f, 0.5f));
            card.style.borderLeftColor = borderColor;
            card.style.borderRightColor = borderColor;
            card.style.borderTopColor = borderColor;
            card.style.borderBottomColor = borderColor;

            var header = new Label(title);
            header.style.fontSize = 13;
            header.style.unityFontStyleAndWeight = FontStyle.Bold;
            header.style.color = new StyleColor(new Color(0.9f, 0.92f, 1f));
            header.style.marginBottom = 6;
            card.Add(header);
            return card;
        }
    }

    [CustomEditor(typeof(NDToggleGroup))]
    public class NDToggleGroupEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement { style = { paddingLeft = 4, paddingRight = 4, paddingTop = 4 } };

            var displayCard = NDToggleItemEditor.CreateSectionCard("Toggle Group Display");
            displayCard.Add(new PropertyField(serializedObject.FindProperty("menuName"), "Menu Name"));
            displayCard.Add(new PropertyField(serializedObject.FindProperty("icon"), "Icon"));
            displayCard.Add(new PropertyField(serializedObject.FindProperty("orderIndex"), "Order Index"));
            root.Add(displayCard);

            var paramCard = NDToggleItemEditor.CreateSectionCard("Parameter Settings");
            paramCard.Add(new PropertyField(serializedObject.FindProperty("parameterName"), "Parameter Name"));
            paramCard.Add(new PropertyField(serializedObject.FindProperty("defaultIndex"), "Default Index"));
            paramCard.Add(new PropertyField(serializedObject.FindProperty("allowAllOff"), "Allow All Off (0 = Off)"));
            paramCard.Add(new PropertyField(serializedObject.FindProperty("saved"), "Saved"));
            paramCard.Add(new PropertyField(serializedObject.FindProperty("synced"), "Network Synced"));
            root.Add(paramCard);

            var optionsCard = NDToggleItemEditor.CreateSectionCard("Options");
            optionsCard.Add(new PropertyField(serializedObject.FindProperty("options"), "Group Options"));
            root.Add(optionsCard);

            return root;
        }
    }

    [CustomEditor(typeof(NDRadialPuppet))]
    public class NDRadialPuppetEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement { style = { paddingLeft = 4, paddingRight = 4, paddingTop = 4 } };

            var displayCard = NDToggleItemEditor.CreateSectionCard("Menu Display");
            displayCard.Add(new PropertyField(serializedObject.FindProperty("menuName"), "Menu Name"));
            displayCard.Add(new PropertyField(serializedObject.FindProperty("icon"), "Icon"));
            displayCard.Add(new PropertyField(serializedObject.FindProperty("orderIndex"), "Order Index"));
            root.Add(displayCard);

            var paramCard = NDToggleItemEditor.CreateSectionCard("Parameter Settings");
            paramCard.Add(new PropertyField(serializedObject.FindProperty("parameterName"), "Parameter Name"));
            paramCard.Add(new PropertyField(serializedObject.FindProperty("defaultValue"), "Default Value (0..1)"));
            paramCard.Add(new PropertyField(serializedObject.FindProperty("saved"), "Saved"));
            paramCard.Add(new PropertyField(serializedObject.FindProperty("synced"), "Network Synced"));
            root.Add(paramCard);

            var targetsCard = NDToggleItemEditor.CreateSectionCard("Puppet Targets");
            targetsCard.Add(new PropertyField(serializedObject.FindProperty("blendShapeTargets"), "BlendShapes"));
            targetsCard.Add(new PropertyField(serializedObject.FindProperty("materialTargets"), "Material Properties"));
            root.Add(targetsCard);

            return root;
        }
    }

    [CustomEditor(typeof(NDSubMenu))]
    public class NDSubMenuEditor : UnityEditor.Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement { style = { paddingLeft = 4, paddingRight = 4, paddingTop = 4 } };

            var displayCard = NDToggleItemEditor.CreateSectionCard("SubMenu Folder");
            displayCard.Add(new PropertyField(serializedObject.FindProperty("menuName"), "Folder Name / Path"));
            displayCard.Add(new PropertyField(serializedObject.FindProperty("icon"), "Icon"));
            displayCard.Add(new PropertyField(serializedObject.FindProperty("orderIndex"), "Order Index"));
            displayCard.Add(new PropertyField(serializedObject.FindProperty("explicitMenuItems"), "Explicit Child Items"));
            root.Add(displayCard);

            return root;
        }
    }
}
