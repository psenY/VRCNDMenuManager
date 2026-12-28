using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Custom.NDMenuManager.Runtime;

namespace Custom.NDMenuManager.Editor.UI
{
    /// <summary>
    /// Shared drawer helper for BlendShape target structs (read-only safe: never mutates
    /// SerializedProperty during CreatePropertyGUI construction).
    /// </summary>
    internal abstract class BlendShapeTargetDrawerBase : PropertyDrawer
    {
        protected abstract string FirstValueField { get; }
        protected abstract string SecondValueField { get; }
        protected abstract string FirstValueLabel { get; }
        protected abstract string SecondValueLabel { get; }
        protected abstract string FirstValueImguiLabel { get; }
        protected abstract string SecondValueImguiLabel { get; }

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var container = new VisualElement();
            container.style.marginBottom = 6;
            container.style.paddingLeft = 6;
            container.style.paddingRight = 6;
            container.style.paddingTop = 6;
            container.style.paddingBottom = 6;
            container.style.backgroundColor = new StyleColor(new Color(0.12f, 0.13f, 0.18f, 0.6f));
            container.style.borderTopLeftRadius = 6;
            container.style.borderTopRightRadius = 6;
            container.style.borderBottomLeftRadius = 6;
            container.style.borderBottomRightRadius = 6;

            var smrProp = property.FindPropertyRelative("skinnedMeshRenderer");
            var nameProp = property.FindPropertyRelative("blendShapeName");
            var firstProp = property.FindPropertyRelative(FirstValueField);
            var secondProp = property.FindPropertyRelative(SecondValueField);

            var smrField = new PropertyField(smrProp, "Renderer (Mesh)");
            container.Add(smrField);

            var dropdownContainer = new VisualElement();
            dropdownContainer.style.marginTop = 3;
            dropdownContainer.style.marginBottom = 3;
            container.Add(dropdownContainer);

            void UpdateDropdown()
            {
                dropdownContainer.Clear();
                var smr = smrProp.objectReferenceValue as SkinnedMeshRenderer;
                if (smr != null && smr.sharedMesh != null && smr.sharedMesh.blendShapeCount > 0)
                {
                    var mesh = smr.sharedMesh;
                    var shapeNames = new List<string>(mesh.blendShapeCount);
                    for (int i = 0; i < mesh.blendShapeCount; i++)
                        shapeNames.Add(mesh.GetBlendShapeName(i));

                    string currentName = nameProp.stringValue;
                    int initialIndex = shapeNames.IndexOf(currentName);
                    if (initialIndex < 0) initialIndex = 0;

                    var dropdown = new PopupField<string>("BlendShape", shapeNames, initialIndex);
                    dropdown.RegisterValueChangedCallback(evt =>
                    {
                        nameProp.serializedObject.Update();
                        nameProp.stringValue = evt.newValue;
                        nameProp.serializedObject.ApplyModifiedProperties();
                    });
                    dropdownContainer.Add(dropdown);
                }
                else
                {
                    dropdownContainer.Add(new PropertyField(nameProp, "BlendShape Name (assign mesh)"));
                }
            }

            UpdateDropdown();

            smrField.RegisterValueChangeCallback(_ =>
            {
                UpdateDropdown();
            });

            var firstSlider = new Slider(FirstValueLabel, 0f, 100f) { style = { marginTop = 2 } };
            firstSlider.BindProperty(firstProp);
            container.Add(firstSlider);

            var secondSlider = new Slider(SecondValueLabel, 0f, 100f) { style = { marginTop = 2 } };
            secondSlider.BindProperty(secondProp);
            container.Add(secondSlider);

            return container;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            var smrProp = property.FindPropertyRelative("skinnedMeshRenderer");
            var nameProp = property.FindPropertyRelative("blendShapeName");
            var firstProp = property.FindPropertyRelative(FirstValueField);
            var secondProp = property.FindPropertyRelative(SecondValueField);

            float lineHeight = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            var r = new Rect(position.x, position.y, position.width, lineHeight);

            EditorGUI.PropertyField(r, smrProp, new GUIContent("Renderer (Mesh)"));
            r.y += lineHeight + spacing;

            var smr = smrProp.objectReferenceValue as SkinnedMeshRenderer;
            if (smr != null && smr.sharedMesh != null && smr.sharedMesh.blendShapeCount > 0)
            {
                var mesh = smr.sharedMesh;
                var names = new string[mesh.blendShapeCount];
                for (int i = 0; i < mesh.blendShapeCount; i++)
                    names[i] = mesh.GetBlendShapeName(i);

                int idx = Array.IndexOf(names, nameProp.stringValue);
                if (idx < 0) idx = 0;

                int newIdx = EditorGUI.Popup(r, "BlendShape", idx, names);
                if (newIdx >= 0 && newIdx < names.Length && newIdx != idx)
                    nameProp.stringValue = names[newIdx];
            }
            else
            {
                EditorGUI.PropertyField(r, nameProp, new GUIContent("BlendShape Name"));
            }

            r.y += lineHeight + spacing;
            EditorGUI.Slider(r, firstProp, 0f, 100f, new GUIContent(FirstValueImguiLabel));
            r.y += lineHeight + spacing;
            EditorGUI.Slider(r, secondProp, 0f, 100f, new GUIContent(SecondValueImguiLabel));

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            return (EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing) * 4 + 4f;
        }
    }

    [CustomPropertyDrawer(typeof(BlendShapeToggleTarget))]
    public class BlendShapeToggleTargetDrawer : BlendShapeTargetDrawerBase
    {
        protected override string FirstValueField => "valueWhenOff";
        protected override string SecondValueField => "valueWhenOn";
        protected override string FirstValueLabel => "Value When Off (0~100)";
        protected override string SecondValueLabel => "Value When On (0~100)";
        protected override string FirstValueImguiLabel => "Off Value";
        protected override string SecondValueImguiLabel => "On Value";
    }

    [CustomPropertyDrawer(typeof(BlendShapePuppetTarget))]
    public class BlendShapePuppetTargetDrawer : BlendShapeTargetDrawerBase
    {
        protected override string FirstValueField => "minValue";
        protected override string SecondValueField => "maxValue";
        protected override string FirstValueLabel => "0% Slider Value";
        protected override string SecondValueLabel => "100% Slider Value";
        protected override string FirstValueImguiLabel => "Min Value";
        protected override string SecondValueImguiLabel => "Max Value";
    }
}
