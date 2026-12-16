using UnityEngine;

namespace Game.Gameplay
{
    /// Marca si este personaje está actualmente en medio de un salto (leap).
    /// PitVoid lo consulta para no matarlo mientras cruza el aire.
    public class LeapState : MonoBehaviour
    {
        public bool IsLeaping { get; set; }
    }
}