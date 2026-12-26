using System;
using UnityEngine;
#if GAMECORE_INPUT
using GameCore.Inputs;
using UnityEngine.InputSystem;
#endif

namespace GameCore.Demo.SurvivorIO
{
    /// <summary>
    /// Movement and pause: keyboard and any gamepad through com.gamecore.input, or only the keyboard without that package.
    /// </summary>
    public sealed class SurvivorInput : IDisposable
    {
#if GAMECORE_INPUT
        private readonly IInputService _input;
        private readonly InputAction _pause = new("Pause", InputActionType.Button);
        private readonly InputAction _escape = new("Escape", InputActionType.Button, "<Keyboard>/escape");
        private InputAction _move;

        public SurvivorInput(IInputService input)
        {
            _input = input;
            _pause.AddBinding("<Keyboard>/p");
            _pause.AddBinding("<Gamepad>/start");
            _pause.Enable();
            _escape.Enable();
        }

        public Vector2 Move => (_move ??= _input.Actions.FindAction("Player/Move", throwIfNotFound: true)).ReadValue<Vector2>();

        // The context is still UI in the frame in which Escape closed a popup, so the same press does not open the shop again.
        public bool OpenPausePressed =>
            _input.ActiveContext == InputContext.Gameplay && (_pause.WasPressedThisFrame() || _escape.WasPressedThisFrame());

        /// <summary>Without Escape and B / Circle: GameCore Input already goes back for those.</summary>
        public bool ClosePausePressed => _pause.WasPressedThisFrame();

        public void Dispose()
        {
            _pause.Dispose();
            _escape.Dispose();
        }
#else
        public Vector2 Move => new(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
        public bool OpenPausePressed => Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P);
        public bool ClosePausePressed => OpenPausePressed;
        public void Dispose() { }
#endif
    }
}
