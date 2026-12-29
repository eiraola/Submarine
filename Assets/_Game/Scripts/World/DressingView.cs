using UnityEngine;
using UnityEngine.Rendering;

namespace Submarine.World
{
    /// <summary>Una pieza del vestido dibujada en este equipo. Se reutiliza con cualquier modelo.</summary>
    public sealed class DressingView : MonoBehaviour
    {
        MeshFilter filter;
        MeshRenderer view;

        // La esfera que la contiene, en el mundo: descarta las lejanas sin leer la malla ni el Transform.
        Vector3 center;
        float radius;
        bool isHidden;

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
            center = piece.Position + piece.Rotation * mesh.bounds.center * piece.Scale;
            radius = mesh.bounds.extents.magnitude * piece.Scale;
            Unhide();
            view.enabled = true;
        }

        /// <summary>No se dibuja si toca la caja, para que no asome por las salas del submarino.</summary>
        /// <param name="box">En el espacio del casco.</param>
        public void HideIfTouches(Bounds box, Matrix4x4 worldToHull)
        {
            if (box.SqrDistance(worldToHull.MultiplyPoint3x4(center)) > radius * radius)
            {
                Unhide();
                return;
            }

            var local = filter.sharedMesh.bounds;
            var toHull = worldToHull * transform.localToWorldMatrix;
            var size = Vector3.zero;
            for (var axis = 0; axis < 3; axis++)
            {
                Vector3 side = toHull.GetColumn(axis) * local.size[axis];
                size += new Vector3(Mathf.Abs(side.x), Mathf.Abs(side.y), Mathf.Abs(side.z));
            }

            SetHidden(new Bounds(toHull.MultiplyPoint3x4(local.center), size).Intersects(box));
        }

        public void Unhide() => SetHidden(false);

        // En cada fotograma y con cientos de piezas: solo se escribe si cambia.
        void SetHidden(bool hide)
        {
            if (isHidden != hide)
            {
                isHidden = hide;
                view.forceRenderingOff = hide;
            }
        }

        // Solo se deja de dibujar: cuesta menos que apagar el objeto.
        public void Hide() => view.enabled = false;
    }
}
