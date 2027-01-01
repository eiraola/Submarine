using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

namespace Submarine.Player
{
    /// <summary>Aspecto retro, solo en este equipo. Empieza encendido; F10 apaga y enciende el filtro de pantalla y su mar.</summary>
    public sealed class RetroLook : MonoBehaviour
    {
        [Tooltip("El de PC_Renderer. Está apagado en el recurso: fuera de la partida no se ve.")]
        [SerializeField] ScriptableRendererFeature filter;
        [SerializeField] Renderer sea;
        [SerializeField] Material retroSea;
        [SerializeField] bool startsOn = true;

        Material normalSea;
        bool isOn;

        void Awake() => normalSea = sea.sharedMaterial;

        void OnEnable() => Show(startsOn);

        void OnDisable() => Show(false);

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.f10Key.wasPressedThisFrame)
            {
                Show(!isOn);
            }
        }

        void Show(bool on)
        {
            isOn = on;
            filter.SetActive(on);

            // Al descargar la escena puede haberse destruido antes.
            if (sea != null)
            {
                sea.sharedMaterial = on ? retroSea : normalSea;
            }
        }
    }
}
