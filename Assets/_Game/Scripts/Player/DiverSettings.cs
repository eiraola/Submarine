using UnityEngine;

namespace Submarine.Player
{
    /// <summary>Valores editables de quien sale del submarino. Solo lectura durante la partida.</summary>
    [CreateAssetMenu(menuName = "Submarine/Diver Settings", fileName = "DiverSettings")]
    public sealed class DiverSettings : ScriptableObject
    {
        [Header("Nado")]
        [Tooltip("m/s, en cualquier dirección.")]
        [SerializeField, Min(0f)] float swimSpeed = 2.5f;

        [Tooltip("m/s², al arrancar y al parar.")]
        [SerializeField, Min(0f)] float swimAcceleration = 5f;

        [Header("Puerta y escalera")]
        [Tooltip("Metros. Distancia máxima desde los ojos para usarlas.")]
        [SerializeField, Min(0f)] float passageRange = 3f;

        [Tooltip("Segundos sin poder recibir golpes al salir de una base: el fundido tapa parte del aviso del tiburón.")]
        [SerializeField, Min(0f)] float baseExitProtection = 2f;

        [Header("Oxígeno")]
        [Tooltip("Segundos con la reserva llena.")]
        [SerializeField, Min(1f)] float oxygenTime = 300f;

        [Header("Partida")]
        [Tooltip("Segundos hasta volver al muelle si se muere sin inmersión en curso.")]
        [SerializeField, Min(0f)] float respawnDelay = 3f;

        [Tooltip("Segundos que se espera a los vivos desconectados cuando no queda nadie más.")]
        [SerializeField, Min(0f)] float absenceTime = 60f;

        [Tooltip("Segundos de pantalla negra al morir.")]
        [SerializeField, Min(0f)] float deathScreenTime = 2f;

        [Tooltip("Segundos desde que el submarino se destruye hasta la pantalla de fin de la partida.")]
        [SerializeField, Min(0.1f)] float destructionTime = 2f;

        [Header("Rescate")]
        [Tooltip("Parte del peso máximo que ocupa un cuerpo a la espalda.")]
        [SerializeField, Range(0f, 1f)] float bodyWeightShare = 0.75f;

        [Tooltip("Segundos desde la muerte hasta que el cuerpo desaparece si no llega a bordo.")]
        [SerializeField, Min(1f)] float bodyTime = 600f;

        [Tooltip("Segundos de desfibrilador para reanimar.")]
        [SerializeField, Min(0.1f)] float reviveTime = 3f;

        [Header("Portales")]
        [Tooltip("m/s con los que empuja a un nadador, sumados a los del nado.")]
        [SerializeField, Min(0f)] float portalPushSpeed = 6f;

        [Tooltip("Metros desde el borde hasta los que empuja a quien lo toca.")]
        [SerializeField, Min(1f)] float portalPushDistance = 3f;

        [Tooltip("Segundos de pantalla violeta al cruzar, con los mandos bloqueados.")]
        [SerializeField, Min(0f)] float crossTime = 2f;

        public float SwimSpeed => swimSpeed;
        public float SwimAcceleration => swimAcceleration;
        public float PassageRange => passageRange;
        public float BaseExitProtection => baseExitProtection;
        public float OxygenTime => oxygenTime;
        public float RespawnDelay => respawnDelay;
        public float AbsenceTime => absenceTime;
        public float DeathScreenTime => deathScreenTime;
        public float DestructionTime => destructionTime;
        public float BodyTime => bodyTime;
        public float ReviveTime => reviveTime;
        public float PortalPushSpeed => portalPushSpeed;
        public float PortalPushDistance => portalPushDistance;
        public float CrossTime => crossTime;

        /// <summary>Hacia arriba.</summary>
        public int BodyWeightOf(int maxWeight) => Mathf.CeilToInt(maxWeight * bodyWeightShare);
    }
}
