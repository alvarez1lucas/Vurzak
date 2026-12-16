using UnityEngine;

namespace Game.Gameplay
{
    [RequireComponent(typeof(PlayerInputReader), typeof(CharacterMover3D), typeof(AbilityController))]
    public class LocalPlayerController : MonoBehaviour
    {
        private PlayerInputReader input;
        private CharacterMover3D mover;
        private AbilityController abilities;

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

            bool usedAbility = false;
            for (int slot = 0; slot < abilities.SlotCount; slot++)
                if (input.IsPressed(slot)) usedAbility |= abilities.TryUse(slot, aim);

            // Si no te movés pero apuntás con el mouse, igual girás para encarar el apuntado.
            if (input.Move.sqrMagnitude < 0.01f) mover.FaceDirection(aim);
        }
    }
}