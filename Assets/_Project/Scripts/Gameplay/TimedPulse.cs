using System;
using UnityEngine;

namespace Game.Gameplay
{
    /// Ciclo repetido: Off -> Telegraph (aviso) -> On -> Off...
    /// Usalo para que una trampa avise antes de activarse (parpadeo) y después dañe.
    public class TimedPulse : MonoBehaviour
    {
        [SerializeField] private float offDuration = 1.5f;
        [SerializeField] private float telegraphDuration = 0.5f;
        [SerializeField] private float onDuration = 1f;
        [SerializeField] private float startDelay = 0f;

        [Header("Visual (opcional)")]
        [SerializeField] private Renderer visualRenderer;
        [SerializeField] private Color offColor = Color.gray;
        [SerializeField] private Color telegraphColor = Color.yellow;
        [SerializeField] private Color onColor = Color.red;

        public event Action<bool> StateChanged; // true = On, false = Off

        private HazardDamageZone hazard;
        private float phaseEnd;
        private enum Phase { Off, Telegraph, On }
        private Phase phase = Phase.Off;

        private void Awake()
        {
            hazard = GetComponent<HazardDamageZone>();
            if (hazard != null) hazard.IsActive = false;
            phaseEnd = Time.time + startDelay + offDuration;
            ApplyVisual(offColor);
        }

        private void Update()
        {
            if (Time.time < phaseEnd) return;

            switch (phase)
            {
                case Phase.Off:
                    phase = Phase.Telegraph;
                    phaseEnd = Time.time + telegraphDuration;
                    ApplyVisual(telegraphColor);
                    break;

                case Phase.Telegraph:
                    phase = Phase.On;
                    phaseEnd = Time.time + onDuration;
                    if (hazard != null) hazard.IsActive = true;
                    ApplyVisual(onColor);
                    StateChanged?.Invoke(true);
                    break;

                case Phase.On:
                    phase = Phase.Off;
                    phaseEnd = Time.time + offDuration;
                    if (hazard != null) hazard.IsActive = false;
                    ApplyVisual(offColor);
                    StateChanged?.Invoke(false);
                    break;
            }
        }

        private void ApplyVisual(Color color)
        {
            if (visualRenderer != null) visualRenderer.material.color = color;
        }
    }
}