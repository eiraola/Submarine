using System;
using Submarine.Piloting;
using Object = UnityEngine.Object;

namespace Submarine.Fauna
{
    /// <summary>
    /// Decide por un pez o un grupo con las ramas de su especie: elige la primera que puede empezar y hace sus acciones en orden.
    /// Solo en el anfitrión. Se reutiliza: <see cref="Reset"/> antes de cada pez.
    /// </summary>
    public sealed class FishBrain : IDisposable
    {
        const double DecisionInterval = 0.1;
        const int NoBranch = -1;

        // Una copia por pez: los nodos guardan estado y el asset no puede cambiar.
        readonly FishBehavior behavior;
        readonly FishContext context;

        int branchIndex = NoBranch;
        int actionIndex;
        double nextDecisionTime;

        public FishBrain(FishBehavior species, FaunaWorld world)
        {
            behavior = Object.Instantiate(species);
            context = new FishContext(behavior, world);
        }

        /// <summary>Empieza con otro pez, como recién creado. Las acciones ya se inician solas en su <see cref="FishAction.Begin"/>.</summary>
        /// <param name="layer">La capa en la que vive.</param>
        public void Reset(FishEntry entry, FaunaLayer layer)
        {
            context.Reset(entry, layer);
            branchIndex = NoBranch;
            nextDecisionTime = 0d;
            for (var i = 0; i < behavior.Branches.Count; i++)
            {
                behavior.Branches[i].ResetConditions();
            }
        }

        /// <summary>El tramo que hay que publicar.</summary>
        public FishEntry Entry => context.Entry;

        /// <summary>El jugador al que persigue. <see cref="Seat.Nobody"/> si ninguno.</summary>
        public ulong Target => context.Target;

        /// <summary>La rama en curso. Null entre una y la siguiente.</summary>
        public FishBranch Branch => branchIndex == NoBranch ? null : behavior.Branches[branchIndex];

        /// <summary>El nodo en curso. Null entre una rama y la siguiente.</summary>
        public FishAction Action => Branch?.Actions[actionIndex];

        /// <summary>Quita del grupo a uno. Hay que publicar la fila: <see cref="Decide"/> no lo cuenta como un cambio suyo.</summary>
        public void Remove(int fish) => context.Remove(fish);

        /// <summary>Lo asusta ese jugador. Solo hace algo si su especie tiene una rama para eso.</summary>
        public void Startle(ulong threat) => context.StartledBy = threat;

        /// <summary>Cada fotograma. Solo piensa cada 0,1 s o en cuanto acaba un tramo, también si se lo corta el casco.</summary>
        /// <returns>Cierto si hay un tramo nuevo.</returns>
        public bool Decide()
        {
            var before = context.Entry;
            var isDue = context.Now >= nextDecisionTime || context.LegEnded;

            // Al embestir, en cada fotograma: entre dos decisiones se metería casi un metro.
            if ((isDue || before.State == FishState.Charge) && context.IsTouchedByHull())
            {
                context.CutLeg();
                isDue = true;
            }

            if (!isDue)
            {
                return false;
            }

            nextDecisionTime = context.Now + DecisionInterval;
            context.BeginDecision();
            ChooseBranch();
            context.HasJustRested = false;
            Act();
            return !context.Entry.Equals(before);
        }

        void ChooseBranch()
        {
            var needsUrgent = Branch != null && !Branch.IsInterruptible;
            if (needsUrgent && !Action.CanBeCut)
            {
                return;
            }

            // Con una en curso, solo las que tiene por encima.
            var end = Branch == null ? behavior.Branches.Count : branchIndex;
            var target = context.Target;
            var threat = context.Threat;
            for (var i = 0; i < end; i++)
            {
                if (needsUrgent && !behavior.Branches[i].IsUrgent)
                {
                    continue;
                }

                // Al cortar una rama solo queda lo que pongan las condiciones de la nueva.
                context.Target = Seat.Nobody;
                context.Threat = Seat.Nobody;
                if (behavior.Branches[i].CanStart(context))
                {
                    branchIndex = i;
                    BeginAction(0);
                    return;
                }
            }

            // Ninguna empieza: la que sigue conserva lo suyo.
            context.Target = target;
            context.Threat = threat;
        }

        void Act()
        {
            while (Branch != null)
            {
                var status = Action.Tick(context);
                if (status == FishStatus.Running)
                {
                    return;
                }

                if (status == FishStatus.Done && actionIndex + 1 < Branch.Actions.Count)
                {
                    BeginAction(actionIndex + 1);
                }
                else
                {
                    // Elige otra en la decisión siguiente. Así una rama que falla siempre no la bloquea.
                    branchIndex = NoBranch;
                    context.EndBranch(status == FishStatus.Done);
                }
            }
        }

        void BeginAction(int index)
        {
            actionIndex = index;
            Action.Begin(context);
        }

        // No es un asset y nadie más la usa: se puede destruir al momento.
        public void Dispose() => Object.DestroyImmediate(behavior);
    }
}
