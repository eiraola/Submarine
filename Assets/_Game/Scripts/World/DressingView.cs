using UnityEngine;
using UnityEngine.Rendering;

namespace Submarine.World
{
    /// <summary>Una pieza del vestido dibujada en este equipo. Se reutiliza con cualquier modelo.</summary>
    public sealed class DressingView : MonoBehaviour
    {
        MeshFilter filter;
        MeshRenderer view;

        public static DressingView Create(Material material, Transform parent)
        {
            var piece = new GameObject("DressingView").AddComponent<DressingView>();
            piece.transform.SetParent(parent, false);
            piece.filter = piece.gameObject.AddComponent<MeshFilter>();
            piece.view = piece.gameObject.AddComponent<MeshRenderer>();
            piece.view.sharedMaterial = material;
            piece.view.shadowCastingMode = ShadowCastingMode.Off;
            piece.view.lightProbeUsage = LightProbeUsage.Off;
            piece.view.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return piece;
        }

        public void Show(Mesh mesh, DressingPiece piece)
        {
            transform.SetPositionAndRotation(piece.Position, piece.Rotation);
            transform.localScale = Vector3.one * piece.Scale;
            filter.sharedMesh = mesh;
            view.enabled = true;
        }

        // Solo se deja de dibujar: cuesta menos que apagar el objeto.
        public void Hide() => view.enabled = false;
    }
}
