using UnityEngine;

namespace Submarine.Piloting
{
    /// <summary>
    /// El sitio de una estación: vacío hasta que se compra. Lo enciende <see cref="Vessel"/>, en el casco y en la copia de la cabina.
    /// </summary>
    // Sin Awake ni suscripciones: la copia de la cabina tiene que seguir siendo inerte.
    public sealed class StationView : MonoBehaviour
    {
        [SerializeField] Station station;

        [Tooltip("Lo que se ve antes de comprarla.")]
        [SerializeField] GameObject emptySpot;

        [Tooltip("Apagado en la escena.")]
        [SerializeField] GameObject model;

        [Tooltip("A lo que se apunta para usarla.")]
        [SerializeField] Transform aimPoint;

        public Station Station => station;
        public Vector3 AimPosition => aimPoint.position;

        public void Show(bool isBought)
        {
            emptySpot.SetActive(!isBought);
            model.SetActive(isBought);
        }
    }
}
