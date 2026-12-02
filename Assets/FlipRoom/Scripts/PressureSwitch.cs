using System;
using System.Collections.Generic;
using UnityEngine;

namespace FlipRoom
{
    /// <summary>
    /// A floor plate that is pressed while the player or a box (not one being carried) rests
    /// on it. Works on any surface: the trigger sits on the plate's local up side. The pad
    /// glows green while pressed.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class PressureSwitch : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private Renderer pad;
        [SerializeField, Tooltip("Stays pressed for good once pressed.")]
        private bool latch;
        [SerializeField, Tooltip("Only boxes press it (laser emitters), not the player.")]
        private bool boxesOnly;
        [SerializeField] private Color offColor = new Color(0.12f, 0.3f, 0.2f);
        [SerializeField] private Color onColor = new Color(0.2f, 0.95f, 0.45f);
        [SerializeField] private Color offEmission = Color.black;
        [SerializeField] private Color onEmission = new Color(0.3f, 1.4f, 0.7f);

        public bool Latches => latch;

        public bool IsPressed { get; private set; }

        /// <summary>Raised with the new state when the switch is pressed or released.</summary>
        public event Action<bool> Changed;

        private readonly HashSet<Rigidbody> bodies = new HashSet<Rigidbody>();
        private MaterialPropertyBlock block;

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void Start()
        {
            ApplyVisual();
        }

        private void OnTriggerEnter(Collider other)
        {
            var body = other.attachedRigidbody;
            if (body == null) return;
            bool isBox = body.GetComponent<GravityBody>() != null;
            bool isPlayer = body.GetComponent<PlayerController>() != null;
            if (!isBox && (boxesOnly || !isPlayer)) return;
            bodies.Add(body);
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.attachedRigidbody != null) bodies.Remove(other.attachedRigidbody);
        }

        private void FixedUpdate()
        {
            if (latch && IsPressed) return;

            bool pressed = false;
            bodies.RemoveWhere(b => b == null);
            foreach (var body in bodies)
            {
                var box = body.GetComponent<Grabbable>();
                if (box != null && box.IsHeld) continue; // a box floating in your hands does not count
                pressed = true;
                break;
            }

            if (pressed == IsPressed) return;
            IsPressed = pressed;
            ApplyVisual();
            Changed?.Invoke(pressed);
        }

        private void ApplyVisual()
        {
            if (pad == null) return;
            block ??= new MaterialPropertyBlock();
            pad.GetPropertyBlock(block);
            block.SetColor(BaseColorId, IsPressed ? onColor : offColor);
            block.SetColor(EmissionColorId, IsPressed ? onEmission : offEmission);
            pad.SetPropertyBlock(block);
        }
    }
}
