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

        [Tooltip("Segundos entre dos grupos, y para volver a intentarlo si no hay sitio.")]
        [SerializeField, Min(0f)] float shoalInterval = 1f;

        [Tooltip("Tope de grupos en total.")]
        [SerializeField, Min(0)] int maxShoals = 40;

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
            new FaunaLayer(0f, 109f, 94f, 105f, 10f, 500f, new[]
            {
                new Vector2(10f, 4f), new Vector2(100f, 10f), new Vector2(300f, 10f), new Vector2(520f, 6f)
            }, new[]
            {
                new SharkTier(0f, 0, 0f), new SharkTier(100f, 1, 90f), new SharkTier(300f, 1, 60f), new SharkTier(420f, 2, 45f)
            }),
            new FaunaLayer(520f, 65f, 55f, 62f, 520f, 700f, new[] { new Vector2(520f, 4f), new Vector2(700f, 2f) }, new[]
            {
                new SharkTier(520f, 1, 60f), new SharkTier(580f, 2, 45f), new SharkTier(640f, 3, 30f)
            })
        };

        public float FleeAnimationSpeed => fleeAnimationSpeed;
        public float WarningAnimationSpeed => warningAnimationSpeed;
        public float SpawnClearance => spawnClearance;
        public float ShoalInterval => shoalInterval;
        public int MaxShoals => maxShoals;
        public int MaxSharks => maxSharks;
        public float HitMargin => hitMargin;
        public float DrawDepth => drawDepth;
        public float DrawDistance => drawDistance;
        public float DrawMargin => drawMargin;
        public float TurnTime => turnTime;

        /// <summary>La capa a la que pertenece un jugador a esta profundidad, en metros.</summary>
        public FaunaLayer LayerAt(float depth)
        {
            var index = layers.Length - 1;
            while (index > 0 && depth < layers[index].StartDepth)
            {
                index--;
            }

            return layers[index];
        }
    }
}
