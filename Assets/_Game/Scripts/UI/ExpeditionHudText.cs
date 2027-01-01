using System.Text;
using Submarine.Loot;
using Submarine.Player;
using UnityEngine;

namespace Submarine.UI
{
    public enum OxygenLevel
    {
        Normal,
        Low,
        Critical
    }

    /// <summary>Textos y redondeos de la expedición, según Docs/UI.md.</summary>
    public static class ExpeditionHudText
    {
        // Evita que 80,00001 se lea como 81.
        const float RoundingTolerance = 0.001f;

        // Oxígeno

        /// <param name="low">Segundos del primer aviso.</param>
        /// <param name="critical">Segundos del segundo.</param>
        public static OxygenLevel Level(float seconds, float low, float critical)
        {
            return seconds <= critical ? OxygenLevel.Critical
                : seconds <= low ? OxygenLevel.Low
                : OxygenLevel.Normal;
        }

        /// <summary>Hacia arriba: mientras quede algo no se lee 0.</summary>
        public static int RoundUp(float value) => Mathf.Max(0, Mathf.CeilToInt(value - RoundingTolerance));

        public static string Oxygen(OxygenLevel level, int percent)
        {
            switch (level)
            {
                case OxygenLevel.Low: return $"Oxígeno bajo: {percent} %";
                case OxygenLevel.Critical: return $"Oxígeno crítico: {percent} %";
                default: return $"Oxígeno: {percent} %";
            }
        }

        public static string OxygenWarning(OxygenLevel level, int seconds)
        {
            return level == OxygenLevel.Critical
                ? $"¡Sin apenas oxígeno! {seconds} s"
                : $"Oxígeno bajo: {seconds} s. Vuelve o usa una bombona.";
        }

        // Presión

        public static string LimitNear(float limit) => $"Límite del casco: {limit:0} m";

        public static string Pressure(int seconds) => $"¡Presión! Golpe en {seconds} s";

        /// <param name="loss">Redondeada como la vida del casco.</param>
        public static string PressureHit(int loss) => $"La presión rompe el casco: {loss} de vida";

        // Objetos

        /// <summary>«Rueda dentada ×10», o solo el nombre si hay uno.</summary>
        public static string Item(string name, int count) => count > 1 ? $"{name} ×{count}" : name;

        /// <param name="number">Del 1 al 10, que se usa con la tecla 0.</param>
        /// <param name="item">Vacío si no hay nada.</param>
        public static string Slot(int number, string item)
        {
            return $"{number % 10} · {(string.IsNullOrEmpty(item) ? "Vacío" : item)}";
        }

        /// <param name="slots">Los que tiene.</param>
        public static string SlotKeys(int slots) => slots == 10 ? "Teclas 1 a 9 y 0: usar" : $"Teclas 1 a {slots}: usar";

        public static string Weight(int weight, int maxWeight) => $"Peso: {weight} de {maxWeight}";

        public static string PickUp(string item, bool isHolding)
        {
            return isHolding ? $"Recogiendo {item}" : $"Mantén E: recoger {item}";
        }

        /// <summary>«Se te han caído: 8 ruedas, 1 bombona grande».</summary>
        public static string CargoDropped(Inventory dropped)
        {
            // Los números son los índices de LootSettings.Items.
            var list = new StringBuilder();
            var total = AppendCount(list, dropped.CountOf(LootSettings.Treasure), "tesoro", "tesoros")
                + AppendCount(list, dropped.CountOf(LootSettings.Cog), "rueda", "ruedas")
                + AppendCount(list, dropped.CountOf(3), "bombona grande", "bombonas grandes")
                + AppendCount(list, dropped.CountOf(2), "bombona mediana", "bombonas medianas")
                + AppendCount(list, dropped.CountOf(1), "bombona pequeña", "bombonas pequeñas")
                + AppendCount(list, dropped.CountOf(LootSettings.Tuna), "atún", "atunes")
                + AppendCount(list, dropped.CountOf(LootSettings.Seaweed), "alga", "algas")
                + AppendCount(list, dropped.CountOf(LootSettings.Shell), "concha", "conchas")
                + AppendCount(list, dropped.CountOf(8), "cebo de 30 s", "cebos de 30 s")
                + AppendCount(list, dropped.CountOf(9), "cebo de 75 s", "cebos de 75 s")
                + AppendCount(list, dropped.CountOf(10), "cebo de 3 min", "cebos de 3 min")
                + AppendCount(list, dropped.CountOf(11), "plato de resistencia", "platos de resistencia")
                + AppendCount(list, dropped.CountOf(12), "plato de nado de 30 s", "platos de nado de 30 s")
                + AppendCount(list, dropped.CountOf(13), "plato de nado de 90 s", "platos de nado de 90 s")
                + AppendCount(list, dropped.CountOf(14), "válvula", "válvulas")
                + AppendCount(list, dropped.CountOf(15), "manómetro", "manómetros")
                + AppendCount(list, dropped.CountOf(16), "sextante", "sextantes")
                + AppendCount(list, dropped.CountOf(17), "brújula de latón", "brújulas de latón")
                + AppendCount(list, dropped.CountOf(18), "cámara submarina", "cámaras submarinas")
                + AppendCount(list, dropped.CountOf(19), "cofre", "cofres")
                + AppendCount(list, dropped.CountOf(20), "escafandra antigua", "escafandras antiguas")
                + AppendCount(list, dropped.CountOf(21), "caja negra", "cajas negras")
                + AppendCount(list, dropped.CountOf(22), "núcleo de energía", "núcleos de energía")
                + AppendCount(list, dropped.CountOf(23), "criatura luminosa", "criaturas luminosas")
                + AppendCount(list, dropped.CountOf(24), "ídolo de piedra", "ídolos de piedra")
                + AppendCount(list, dropped.CountOf(25), "máscara ritual", "máscaras rituales")
                + AppendCount(list, dropped.CountOf(26), "tablilla grabada", "tablillas grabadas")
                + AppendCount(list, dropped.CountOf(27), "corazón del foso", "corazones del foso");
            return $"{(total == 1 ? "Se te ha caído" : "Se te han caído")}: {list}";
        }

        static int AppendCount(StringBuilder list, int count, string one, string many)
        {
            if (count > 0)
            {
                list.Append(list.Length == 0 ? string.Empty : ", ").Append(count).Append(' ').Append(count == 1 ? one : many);
            }

            return count;
        }

        // Cuerpos

        /// <param name="willDrop">No le cabe todo con el cuerpo encima.</param>
        public static string CarryBody(string name, bool willDrop, bool isHolding)
        {
            return isHolding ? $"Recogiendo a {name}"
                : willDrop ? $"Mantén E: llevar a {name}. Se te caerá parte de la carga"
                : $"Mantén E: llevar a {name}";
        }

        public static string AlreadyCarrying(string name) => $"Ya llevas a {name}";

        public static string PutDownBody(string name, bool isHolding)
        {
            return isHolding ? $"Dejando a {name}" : $"Mantén E: dejar a {name}";
        }

        public static string BodyWeight(string name, int weight) => $"Llevas a {name}: {weight}";

        public static string Revive(string name, bool isHolding)
        {
            return isHolding ? $"Reanimando a {name}" : $"Mantén E: reanimar a {name}";
        }

        /// <summary>Lo primero de su línea. Lo sigue <see cref="RescueTime"/> o <see cref="Aboard"/>.</summary>
        public static string RescueName(string name, bool isRescued) => isRescued ? $"{name}:" : name;

        /// <summary>«7:32».</summary>
        public static string RescueTime(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

        public const string Aboard = "a bordo";

        // Baúl y mensajes

        public static string Trunk(int cogs, int capacity) => $"Baúl: {cogs} de {capacity}";

        public static string Deposit(int cogs, int capacity, bool isHolding)
        {
            return $"{(isHolding ? "Guardando botín" : "Mantén E: guardar botín")} · {Trunk(cogs, capacity)}";
        }

        /// <param name="treasureCogs">Las ruedas en que se convierte un tesoro.</param>
        public static string Notice(ActionNotice notice, int weight, int maxWeight, int treasureCogs)
        {
            switch (notice)
            {
                case ActionNotice.NoSlots: return "No te quedan espacios";
                case ActionNotice.TooHeavy: return $"Pesa demasiado: llevas {weight} de {maxWeight}";
                case ActionNotice.AlreadyTaken: return "Ya lo han recogido";
                case ActionNotice.OxygenFull: return "Oxígeno lleno";
                case ActionNotice.TrunkFull: return "Baúl lleno";
                case ActionNotice.TreasureNeedsRoom: return $"El tesoro necesita {treasureCogs} de espacio en el baúl";
                case ActionNotice.TreasureStored: return $"Tesoro guardado: +{treasureCogs} ruedas";
                case ActionNotice.OnlyCargo: return "Aquí solo se guarda botín";
                case ActionNotice.ExitBlocked: return "Salida bloqueada";
                case ActionNotice.SuitsClosed: return SuitText.Closed;
                case ActionNotice.EatInWater: return "Úsala en el agua";
                case ActionNotice.LongerEffect: return "Ya tienes un efecto más largo";
                case ActionNotice.BaitInWater: return "Úsalo en el agua";
                case ActionNotice.NoRoomForTuna: return "No te cabe un atún";
                default: return string.Empty;
            }
        }

        // Muerte y espera

        public static string Death(bool wasKilledByShark)
        {
            return wasKilledByShark ? "Un tiburón te ha dejado sin oxígeno" : "Te has quedado sin oxígeno";
        }

        public static string Watching(string name) => $"Mirando a {name}";

        public static string WatchingHint(LifeState life, bool isDiveActive)
        {
            if (life == LifeState.Waiting)
            {
                return "Entrarás cuando el submarino llegue al muelle";
            }

            return isDiveActive
                ? "Volverás cuando el submarino llegue al muelle"
                : "Volverás al muelle en unos segundos";
        }

        /// <summary>Su cuerpo está fuera.</summary>
        /// <param name="carrier">Quien lo lleva, o vacío.</param>
        public static string RescueHint(string carrier, int seconds)
        {
            return string.IsNullOrEmpty(carrier)
                ? $"Tiempo para rescatarte: {RescueTime(seconds)}"
                : $"Te lleva {carrier} · {RescueTime(seconds)}";
        }

        public const string RescuedHint = "Estás a bordo";

        public static string Awaiting(string names, int seconds) => $"Esperando a {names}: {seconds} s";

        /// <param name="names">Uno, o varios unidos por <see cref="MatchRules.JoinNames"/>.</param>
        public static string AwaitingHint(string names)
        {
            return names.Contains(" y ")
                ? "Si nadie vuelve, la partida termina"
                : "Si no vuelve, la partida termina";
        }

        // Fin

        public static string LastDeath(string name, float depth)
        {
            return $"Último en morir: {name}, a {DiveHudText.RoundDepth(depth)} m de profundidad";
        }

        public const string VesselDestroyed = "El submarino ha sido destruido";

        /// <param name="pilot">Vacío si no pilotaba nadie.</param>
        public static string Destroyed(string pilot, float depth)
        {
            var meters = DiveHudText.RoundDepth(depth);
            var place = meters == 0 ? "en la superficie" : $"a {meters} m";
            return $"{VesselDestroyed} {place}. {(pilot.Length == 0 ? "No pilotaba nadie" : $"Pilotaba {pilot}")}";
        }

        public static string FinalCogs(int cogs) => $"Ruedas en el baúl: {cogs}";
    }
}
