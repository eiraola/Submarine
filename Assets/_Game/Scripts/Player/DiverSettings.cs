using System.Collections.Generic;
using UnityEngine;

namespace Submarine.Player
{
    /// <summary>Valores editables de quien sale del submarino. Solo lectura durante la partida.</summary>
    [CreateAssetMenu(menuName = "Submarine/Diver Settings", fileName = "DiverSettings")]
    public sealed class DiverSettings : ScriptableObject
    {
        [Header("Traje: un valor por nivel, desde el inicial")]
        [Tooltip("Espacios del inventario.")]
        [SerializeField] int[] suitSlots = { 6, 7, 8, 9, 10 };

        [Tooltip("Peso máximo.")]
        [SerializeField] int[] suitWeights = { 50, 60, 70, 80, 90 };

        [Tooltip("Segundos con la reserva llena.")]
        [SerializeField] float[] suitOxygenTimes = { 300f, 330f, 360f, 390f, 420f };

        [Tooltip("m/s, en cualquier dirección.")]
        [SerializeField] float[] suitSwimSpeeds = { 2.5f, 2.7f, 2.9f, 3.1f, 3.3f };

        [Tooltip("Segundos de oxígeno que quita un golpe de tiburón. A los demás animales se les aplica la misma proporción.")]
        [SerializeField] float[] suitHitLosses = { 60f, 54f, 48f, 42f, 36f };

        [Tooltip("Segundos entre dos disparos.")]
        [SerializeField] float[] suitHarpoonWaits = { 8f, 7f, 6f, 5f, 4f };

        [Tooltip("m/s.")]
        [SerializeField] float[] suitHarpoonSpeeds = { 15f, 20f, 25f, 30f, 35f };

        [Tooltip("Lo que cuesta pasar al nivel 2, al 3, al 4 y al 5, en cualquier línea.")]
        [SerializeField] int[] suitPrices = { 50, 75, 100, 125 };

        [Header("Nado")]
        [Tooltip("m/s², al arrancar y al parar.")]
        [SerializeField, Min(0f)] float swimAcceleration = 5f;

        [Header("Comida")]
        [Tooltip("Por cuánto multiplica la velocidad de nado su plato.")]
        [SerializeField, Min(1f)] float foodSwimFactor = 1.3f;

        [Tooltip("Por cuánto multiplica lo que quita un golpe su plato, después de la armadura.")]
        [SerializeField, Range(0f, 1f)] float foodHitFactor = 0.5f;

        [Header("Puerta y escalera")]
        [Tooltip("Metros. Distancia máxima desde los ojos para usarlas.")]
        [SerializeField, Min(0f)] float passageRange = 3f;

        [Tooltip("Segundos sin poder recibir golpes al salir de una base: el fundido tapa parte del aviso del tiburón.")]
        [SerializeField, Min(0f)] float baseExitProtection = 2f;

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

        /// <summary>Las tablas del traje: la posición 0 es el nivel 1.</summary>
        public IReadOnlyList<int> SuitSlots => suitSlots;
        public IReadOnlyList<int> SuitWeights => suitWeights;
        public IReadOnlyList<float> SuitOxygenTimes => suitOxygenTimes;
        public IReadOnlyList<float> SuitSwimSpeeds => suitSwimSpeeds;
        public IReadOnlyList<float> SuitHitLosses => suitHitLosses;
        public IReadOnlyList<float> SuitHarpoonWaits => suitHarpoonWaits;
        public IReadOnlyList<float> SuitHarpoonSpeeds => suitHarpoonSpeeds;

        /// <summary>La posición 0 es el paso al nivel 2.</summary>
        public IReadOnlyList<int> SuitPrices => suitPrices;
        public float SwimAcceleration => swimAcceleration;
        public float FoodSwimFactor => foodSwimFactor;
        public float FoodHitFactor => foodHitFactor;
        public float PassageRange => passageRange;
        public float BaseExitProtection => baseExitProtection;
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
