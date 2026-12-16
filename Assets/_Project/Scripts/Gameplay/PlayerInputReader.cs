using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Gameplay
{
    public class PlayerInputReader : MonoBehaviour
    {
        [SerializeField] private LayerMask groundMask = ~0; // configurar en el Inspector: capa "Ground"

        private InputAction moveAction;
        private InputAction[] abilityActions;
        private Camera cam;
        private Vector3 lastMoveDirection = Vector3.forward;

        public Vector3 Move { get; private set; }

        private void Awake() => EnsureInit();

        private void EnsureInit()
        {
            if (moveAction != null && abilityActions != null) return;

            moveAction = new InputAction("Move", InputActionType.Value);
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            moveAction.AddBinding("<Gamepad>/leftStick");

            abilityActions = new InputAction[3];
            abilityActions[0] = MakeButton("Ability0", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
            abilityActions[1] = MakeButton("Ability1", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
            abilityActions[2] = MakeButton("Ability2", "<Keyboard>/space", "<Gamepad>/buttonSouth");
        }

        private static InputAction MakeButton(string name, string bindingA, string bindingB)
        {
            var action = new InputAction(name, InputActionType.Button);
            action.AddBinding(bindingA);
            action.AddBinding(bindingB);
            return action;
        }

        private void OnEnable()
        {
            EnsureInit();
            moveAction.Enable();
            foreach (var a in abilityActions) a.Enable();
        }

        private void OnDisable()
        {
            if (moveAction != null) moveAction.Disable();
            if (abilityActions == null) return;
            foreach (var a in abilityActions) a.Disable();
        }

        private void Update()
        {
            EnsureInit();
            Vector2 raw = moveAction.ReadValue<Vector2>();
            // El input Y (W/S) mapea al eje Z del mundo (adelante/atrás en el piso).
            Move = Vector3.ClampMagnitude(new Vector3(raw.x, 0f, raw.y), 1f);
            if (Move.sqrMagnitude > 0.01f) lastMoveDirection = Move.normalized;
        }

        public bool IsPressed(int slot)
        {
            EnsureInit();
            return slot >= 0 && slot < abilityActions.Length && abilityActions[slot].IsPressed();
        }

        /// Dirección hacia el punto del piso bajo el mouse. Sin impacto, usa la última dirección de movimiento.
        public Vector3 GetAimDirection(Vector3 origin)
        {
            if (cam == null) cam = Camera.main;
            if (cam != null && Mouse.current != null)
            {
                Ray ray = cam.ScreenPointToRay(Mouse.current.position.ReadValue());
                if (Physics.Raycast(ray, out RaycastHit hit, 100f, groundMask))
                {
                    Vector3 dir = hit.point - origin;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.0001f) return dir.normalized;
                }
            }
            return lastMoveDirection;
        }
    }
}