using UnityEngine;

namespace Game.Gameplay
{
    /// Gira este objeto sobre su propio eje Y a velocidad constante.
    /// Usalo en el pivote de un láser, o en cualquier cosa que deba rotar sola.
    public class RotateAroundPivot : MonoBehaviour
    {
        [SerializeField] private float degreesPerSecond = 90f;

        private void Update()
        {
            transform.Rotate(Vector3.up, degreesPerSecond * Time.deltaTime, Space.World);
        }
    }
}