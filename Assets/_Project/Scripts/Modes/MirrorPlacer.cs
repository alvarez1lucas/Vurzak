using UnityEngine;

namespace Game.Modes
{
    public enum MirrorAxis { X, Z }

    /// Duplica los hijos de este objeto reflejados en un eje, útil para diseño simétrico.
    public class MirrorPlacer : MonoBehaviour
    {
        [SerializeField] private Transform source; // el grupo de objetos ya ubicados de un lado
        [SerializeField] private MirrorAxis axis = MirrorAxis.X;
        [SerializeField] private float axisOffset = 0f; // dónde pasa el "espejo" relativo a este objeto

        private const string ContainerName = "Mirrored_Generated";

        [ContextMenu("Generate Mirror")]
        public void Generate()
        {
            if (source == null)
            {
                Debug.LogWarning("MirrorPlacer: falta asignar 'Source'.", this);
                return;
            }

            Clear();
            var container = new GameObject(ContainerName).transform;
            container.SetParent(transform, false);

            foreach (Transform child in source)
            {
                var copy = Instantiate(child.gameObject, container);
                Vector3 localPos = transform.InverseTransformPoint(child.position);

                localPos = axis == MirrorAxis.X
                    ? new Vector3(2f * axisOffset - localPos.x, localPos.y, localPos.z)
                    : new Vector3(localPos.x, localPos.y, 2f * axisOffset - localPos.z);

                copy.transform.position = transform.TransformPoint(localPos);

                Vector3 euler = child.eulerAngles;
                euler.y = axis == MirrorAxis.X ? -euler.y : 180f - euler.y;
                copy.transform.eulerAngles = euler;
            }
        }

        [ContextMenu("Clear Mirror")]
        public void Clear()
        {
            var existing = transform.Find(ContainerName);
            if (existing != null) DestroyImmediate(existing.gameObject);
        }
    }
}