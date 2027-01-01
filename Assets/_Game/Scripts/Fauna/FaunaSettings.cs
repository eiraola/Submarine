using System.Collections.Generic;
using UnityEngine;

namespace Submarine.Fauna
{
    /// <summary>Valores editables de la fauna. Solo lectura durante la partida.</summary>
    [CreateAssetMenu(menuName = "Submarine/Fauna Settings", fileName = "FaunaSettings")]
    public sealed class FaunaSettings : ScriptableObject
    {
        [Header("Aparición")]
        [Tooltip("Metros libres alrededor del sitio, como mínimo.")]
        [SerializeField, Min(0f)] float spawnClearance = 3f;

        [Tooltip("Grupos de atunes que salen, como mucho, en cada repaso (dos por segundo).")]
        [SerializeField, Min(1)] int shoalsPerStep = 5;

        [Tooltip("Segundos para volver a buscar sitio a un tiburón si no lo había.")]
        [SerializeField, Min(0f)] float sharkRetryTime = 1f;

        [Tooltip("m/s. Con el submarino más rápido, los grupos de quien va a bordo aparecen por delante.")]
        [SerializeField, Min(0f)] float aheadSpeed = 2f;

        [Tooltip("Grados a cada lado de la velocidad en los que aparecen entonces.")]
        [SerializeField, Range(1f, 180f)] float aheadAngle = 40f;

        [Tooltip("Tope de grupos en total.")]
        [SerializeField, Min(0)] int maxShoals = 200;

        [Tooltip("Tope de tiburones en total.")]
        [SerializeField, Min(0)] int maxSharks = 8;

        [Header("Golpe")]
        [Tooltip("Metros que se perdonan al comprobar un golpe: el anfitrión conoce al jugador con retraso.")]
        [SerializeField, Min(0f)] float hitMargin = 3f;

        [Header("Dibujo")]
        [Tooltip("Velocidad de la animación al huir. 1, la del paseo.")]
        [SerializeField, Min(0f)] float fleeAnimationSpeed = 2.5f;

        [Tooltip("Velocidad de la animación al avisar.")]
        [SerializeField, Min(0f)] float warningAnimationSpeed = 3f;

        [Tooltip("Metros hacia delante de la cámara. Más allá no se dibujan: la niebla ya los tapa a 60.")]
        [SerializeField, Min(0f)] float drawDepth = 63f;

        [Tooltip("Metros a la cámara. Lo más lejos que se ve en una esquina de la pantalla.")]
        [SerializeField, Min(0f)] float drawDistance = 97f;

        [Tooltip("Metros de más que tiene que alejarse un grupo para guardar sus peces. Evita que entren y salgan sin parar.")]
        [SerializeField, Min(0f)] float drawMargin = 5f;

        [Tooltip("Segundos que tarda, más o menos, en encarar un tramo nuevo.")]
        [SerializeField, Min(0.01f)] float turnTime = 0.3f;

        [Header("Capas, de arriba abajo")]
        [SerializeField] FaunaLayer[] layers =
        {
            new FaunaLayer(109f, 94f, 105f, 10f, 500f, new[]
            {
                new Vector2(10f, 20f), new Vector2(100f, 50f), new Vector2(300f, 50f), new Vector2(520f, 30f)
            }, new[]
            {
                new SharkTier(0f, 0, 0f), new SharkTier(100f, 1, 90f), new SharkTier(300f, 1, 60f), new SharkTier(420f, 2, 45f)
            }),
            new FaunaLayer(65f, 55f, 62f, 500f, 1500f, new[] { new Vector2(500f, 20f), new Vector2(1500f, 10f) }, new[]
            {
                new SharkTier(500f, 1, 60f), new SharkTier(833f, 2, 45f), new SharkTier(1167f, 3, 30f)
            }),
            new FaunaLayer(65f, 55f, 62f, 1500f, 3500f, new[] { new Vector2(1500f, 10f) }, new[] { new SharkTier(1500f, 3, 30f) }),
            new FaunaLayer(65f, 55f, 62f, 3500f, 5500f, new[] { new Vector2(3500f, 10f) }, new[] { new SharkTier(3500f, 3, 30f) })
        };

        public float FleeAnimationSpeed => fleeAnimationSpeed;
        public float WarningAnimationSpeed => warningAnimationSpeed;
        public float SpawnClearance => spawnClearance;
        public int ShoalsPerStep => shoalsPerStep;
        public float SharkRetryTime => sharkRetryTime;
        public float AheadSpeed => aheadSpeed;
        public float AheadAngle => aheadAngle;
        public int MaxShoals => maxShoals;
        public int MaxSharks => maxSharks;
        public float HitMargin => hitMargin;
        public float DrawDepth => drawDepth;
        public float DrawDistance => drawDistance;
        public float DrawMargin => drawMargin;
        public float TurnTime => turnTime;

        /// <summary>Uno por fosa, en el orden del mapa. Los peces son siempre los de la cargada.</summary>
        public IReadOnlyList<FaunaLayer> Layers => layers;
    }
}
