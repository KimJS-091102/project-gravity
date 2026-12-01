using System;
using UnityEngine.InputSystem;

namespace FlipRoom
{
    /// <summary>
    /// Input actions for the prototype, defined in code so they work no matter
    /// which actions asset is assigned as the project-wide one.
    /// </summary>
    public sealed class FlipInput : IDisposable
    {
        public readonly InputAction Move;
        public readonly InputAction LookMouse;
        public readonly InputAction LookStick;
        public readonly InputAction Jump;
        public readonly InputAction Flip;
        public readonly InputAction Restart;
        public readonly InputAction ReleaseCursor;
        public readonly InputAction Next;
        public readonly InputAction Grab;

        public FlipInput()
        {
            Move = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            Move.AddBinding("<Gamepad>/leftStick");

            LookMouse = new InputAction("LookMouse", InputActionType.Value, "<Mouse>/delta", expectedControlType: "Vector2");
            LookStick = new InputAction("LookStick", InputActionType.Value, "<Gamepad>/rightStick", expectedControlType: "Vector2");

            Jump = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            Jump.AddBinding("<Gamepad>/buttonSouth");

            Flip = new InputAction("Flip", InputActionType.Button, "<Mouse>/rightButton");
            Flip.AddBinding("<Gamepad>/rightTrigger");

            Restart = new InputAction("Restart", InputActionType.Button, "<Keyboard>/r");
            Restart.AddBinding("<Gamepad>/buttonNorth");

            ReleaseCursor = new InputAction("ReleaseCursor", InputActionType.Button, "<Keyboard>/escape");

            Next = new InputAction("Next", InputActionType.Button, "<Keyboard>/enter");
            Next.AddBinding("<Keyboard>/numpadEnter");
            Next.AddBinding("<Keyboard>/n");
            Next.AddBinding("<Gamepad>/start");

            Grab = new InputAction("Grab", InputActionType.Button, "<Keyboard>/e");
            Grab.AddBinding("<Gamepad>/buttonWest");
        }

        private InputAction[] All => new[] { Move, LookMouse, LookStick, Jump, Flip, Restart, ReleaseCursor, Next, Grab };

        public void Enable()
        {
            foreach (var action in All) action.Enable();
        }

        public void Dispose()
        {
            foreach (var action in All) action.Dispose();
        }
    }
}
