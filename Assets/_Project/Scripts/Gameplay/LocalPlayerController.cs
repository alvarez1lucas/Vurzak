using System;
using UnityEngine;

namespace Game.Gameplay
{
    /// Lee el input del jugador de esta máquina y lo pasa al movimiento y a las habilidades.
    /// En red solo está prendido en el personaje propio (NetworkPlayer lo apaga en los ajenos).
    [RequireComponent(typeof(PlayerInputReader), typeof(CharacterMover3D), typeof(AbilityController))]
    public class LocalPlayerController : MonoBehaviour
    {
        private PlayerInputReader input;
        private CharacterMover3D mover;
        private AbilityController abilities;

        /// En red: por dónde pasa el uso de una habilidad (predicción local + pedido al servidor).
        /// Sin asignar, se usa directo (un solo jugador sin red).
        public Func<int, Vector3, bool> AbilityRouter;

        private void Awake()
        {
            input = GetComponent<PlayerInputReader>();
            mover = GetComponent<CharacterMover3D>();
            abilities = GetComponent<AbilityController>();
        }

        private void Update()
        {
            mover.SetMoveInput(input.Move);

            Vector3 aim = input.GetAimDirection(transform.position);

            for (int slot = 0; slot < abilities.SlotCount; slot++)
            {
                if (!input.IsPressed(slot)) continue;
                if (AbilityRouter != null) AbilityRouter(slot, aim);
                else abilities.TryUse(slot, aim);
            }

            // Si no te movés pero apuntás con el mouse, igual girás para encarar el apuntado.
            if (input.Move.sqrMagnitude < 0.01f) mover.FaceDirection(aim);
        }

        private void OnDisable()
        {
            if (mover != null) mover.SetMoveInput(Vector3.zero); // que no siga caminando solo al morir
        }
    }
}
