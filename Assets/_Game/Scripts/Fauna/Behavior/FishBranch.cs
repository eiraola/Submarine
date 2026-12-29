using System;
using System.Collections.Generic;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Una cosa que sabe hacer una especie: cuándo empieza y qué hace, paso a paso.</summary>
    [Serializable]
    public sealed class FishBranch
    {
        [SerializeField] string name;

        [Tooltip("Las ramas de más arriba pueden cortarla. Si no, sigue hasta terminar.")]
        [SerializeField] bool isInterruptible = true;

        [Tooltip("Corta también las que no se pueden interrumpir, salvo en una acción que no lo admita.")]
        [SerializeField] bool isUrgent;

        [Tooltip("Se tienen que cumplir todas. Sin ninguna, siempre puede empezar.")]
        [SerializeReference] FishCondition[] conditions = { };

        [Tooltip("Una detrás de otra.")]
        [SerializeReference] FishAction[] actions = { };

        public FishBranch(string name, bool isInterruptible, FishCondition[] conditions, FishAction[] actions, bool isUrgent = false)
        {
            this.name = name;
            this.isInterruptible = isInterruptible;
            this.conditions = conditions;
            this.actions = actions;
            this.isUrgent = isUrgent;
        }

        public string Name => name;
        public bool IsInterruptible => isInterruptible;
        public bool IsUrgent => isUrgent;
        public IReadOnlyList<FishCondition> Conditions => conditions;
        public IReadOnlyList<FishAction> Actions => actions;

        public void ResetConditions()
        {
            foreach (var condition in conditions)
            {
                condition.Reset();
            }
        }

        public bool CanStart(FishContext fish)
        {
            foreach (var condition in conditions)
            {
                if (!condition.IsMet(fish))
                {
                    return false;
                }
            }

            return true;
        }

#if UNITY_EDITOR
        /// <summary>
        /// Al añadir o duplicar en una lista, el Inspector repite el mismo nodo en vez de copiarlo, y cambiar uno cambiaría los dos.
        /// </summary>
        /// <param name="seen">Los nodos de las ramas anteriores.</param>
        public void SeparateNodes(HashSet<object> seen)
        {
            Separate(conditions, seen);
            Separate(actions, seen);
        }

        static void Separate<T>(T[] nodes, HashSet<object> seen) where T : class
        {
            for (var i = 0; i < nodes.Length; i++)
            {
                if (nodes[i] != null && !seen.Add(nodes[i]))
                {
                    var copy = (T)Activator.CreateInstance(nodes[i].GetType());
                    UnityEditor.EditorJsonUtility.FromJsonOverwrite(UnityEditor.EditorJsonUtility.ToJson(nodes[i]), copy);
                    nodes[i] = copy;
                    seen.Add(copy);
                }
            }
        }
#endif
    }
}
