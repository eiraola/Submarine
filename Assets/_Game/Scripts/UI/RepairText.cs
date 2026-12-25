using System.Collections.Generic;
using System.Text;
using Submarine.Piloting;
using Submarine.Player;

namespace Submarine.UI
{
    /// <summary>Textos del casco y de sus averías, y de las herramientas, según Docs/UI.md.</summary>
    public static class RepairText
    {
        // El signo menos, no el guion.
        const char Minus = '−';

        public static string Hull(int life, int maxLife, bool isCritical)
        {
            return $"{(isCritical ? "Casco crítico" : "Casco")} {life}/{maxLife}";
        }

        /// <summary>«−18».</summary>
        public static string Lost(int life) => $"{Minus}{life}";

        /// <summary>«Averías: −6 −2 = −8».</summary>
        /// <param name="losses">Unidades de energía que quita cada avería abierta.</param>
        /// <param name="maxEnergy">La que hay sin averías.</param>
        /// <param name="minEnergy">La que queda siempre.</param>
        public static string Faults(IReadOnlyList<int> losses, int maxEnergy, int minEnergy)
        {
            if (losses.Count == 0)
            {
                return "Sin averías";
            }

            if (losses.Count == 1)
            {
                return $"Avería: {Minus}{losses[0]}";
            }

            var text = new StringBuilder("Averías:");
            var total = 0;
            foreach (var loss in losses)
            {
                total += loss;
                text.Append(' ').Append(Minus).Append(loss);
            }

            text.Append(" = ").Append(Minus).Append(total);
            if (maxEnergy - total < minEnergy)
            {
                text.Append(" · Siempre quedan ").Append(minEnergy);
            }

            return text.ToString();
        }

        /// <summary>Aviso de una avería nueva: se cuenta por su primer paso.</summary>
        /// <param name="energy">Unidades que quita.</param>
        public static string FaultOpened(int level, int energy)
        {
            return $"{Name(Fault.Create(level).Step)} en máquinas: {Minus}{energy} de energía";
        }

        // «Fuga» y no «brecha»: brecha ya es la zona del fondo que marca el radar.
        static string Name(FaultStep step)
        {
            switch (step)
            {
                case FaultStep.Fire: return "Incendio";
                case FaultStep.Dent: return "Abolladura";
                default: return "Fuga de agua";
            }
        }

        // Herramientas

        public static string TakeTool(Tool tool) => $"E: coger el {Name(tool)}";

        public static string SwapTool(Tool held, Tool target) => $"E: cambiar el {Name(held)} por el {Name(target)}";

        public static string ReturnTool(Tool tool) => $"E: dejar el {Name(tool)}";

        public static string ToolTaken(string holderName) => $"Lo tiene {holderName}";

        public static string InHand(Tool tool) => $"En la mano: {Name(tool)}";

        public static string ToolTimedOut(Tool tool) => $"El {Name(tool)} ha vuelto a su sitio";

        // Reparación

        /// <summary>Lo que se lee al apuntar a una avería.</summary>
        /// <param name="held">La herramienta en la mano. Null si ninguna.</param>
        /// <param name="isUsing">La reparación avanza con ella.</param>
        /// <param name="blows">Martillazos dados.</param>
        /// <param name="maxBlows">Los que hacen falta.</param>
        public static string Repair(Fault fault, Tool? held, bool isUsing, int blows, int maxBlows)
        {
            var step = fault.Level - (FaultStep.Leak - fault.Step);
            return $"{RepairAction(fault.Step, held, isUsing, blows, maxBlows)} · Paso {step} de {fault.Level}";
        }

        static string RepairAction(FaultStep step, Tool? held, bool isUsing, int blows, int maxBlows)
        {
            var isRightTool = held == Repairs.ToolFor(step);
            switch (step)
            {
                case FaultStep.Fire:
                    return !isRightTool ? "Primero apaga el fuego: extintor"
                        : isUsing ? "Apagando el fuego" : "Mantén clic izquierdo: apagar";
                case FaultStep.Dent:
                    return !isRightTool ? "Primero endereza la abolladura: martillo"
                        : $"Clic izquierdo: golpear · {blows} de {maxBlows} golpes";
                default:
                    return !isRightTool ? "Suelda la fuga: soldador"
                        : isUsing ? "Soldando la fuga" : "Mantén clic izquierdo: soldar";
            }
        }

        static string Name(Tool tool)
        {
            switch (tool)
            {
                case Tool.Extinguisher: return "extintor";
                case Tool.Hammer: return "martillo";
                default: return "soldador";
            }
        }
    }
}
