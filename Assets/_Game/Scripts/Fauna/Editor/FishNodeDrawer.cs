using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace Submarine.Fauna.Editor
{
    /// <summary>
    /// Desplegable para elegir un nodo en las listas de una rama, con sus números debajo. El Inspector de Unity no lo trae.
    /// Los nodos nuevos salen solos.
    /// </summary>
    [CustomPropertyDrawer(typeof(FishCondition), true)]
    [CustomPropertyDrawer(typeof(FishAction), true)]
    sealed class FishNodeDrawer : PropertyDrawer
    {
        const float Indent = 15f;

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            // Todos los nodos van en listas. Los que están dentro de otra clase son de las pruebas.
            var types = TypeCache.GetTypesDerivedFrom(fieldInfo.FieldType.GetElementType())
                .Where(type => !type.IsAbstract && !type.IsNested)
                .OrderBy(type => type.Name)
                .ToList();

            var picker = new DropdownField(types.Select(type => type.Name).ToList(), -1);
            var numbers = new VisualElement { style = { marginLeft = Indent } };
            var root = new VisualElement();
            root.Add(picker);
            root.Add(numbers);

            picker.RegisterValueChangedCallback(change =>
            {
                property.managedReferenceValue = Activator.CreateInstance(types[picker.index]);
                property.serializedObject.ApplyModifiedProperties();
                Show(property, types, picker, numbers);
            });

            // Al deshacer o reordenar, en este puesto puede quedar otro nodo.
            var shown = property.managedReferenceFullTypename;
            root.TrackPropertyValue(property, current =>
            {
                if (current.managedReferenceFullTypename != shown)
                {
                    shown = current.managedReferenceFullTypename;
                    Show(current, types, picker, numbers);
                }
            });

            Show(property, types, picker, numbers);
            return root;
        }

        static void Show(SerializedProperty property, List<Type> types, DropdownField picker, VisualElement numbers)
        {
            var type = property.managedReferenceValue?.GetType();
            picker.SetValueWithoutNotify(type == null ? "Elegir nodo..." : type.Name);
            numbers.Clear();
            var field = property.Copy();
            var end = property.GetEndProperty();
            for (var hasNext = field.NextVisible(true); hasNext && !SerializedProperty.EqualContents(field, end); hasNext = field.NextVisible(false))
            {
                numbers.Add(new PropertyField(field.Copy()));
            }

            numbers.Bind(property.serializedObject);
        }
    }
}
