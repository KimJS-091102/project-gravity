using UnityEngine;

namespace FlipRoom
{
    /// <summary>
    /// Marks a surface the player can aim at to make it the new floor.
    /// Surfaces without this component (the dark grey ones) cannot be targeted.
    /// </summary>
    public class FlipSurface : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private bool flippable = true;
        [SerializeField] private Color highlightColor = new Color(0.55f, 0.8f, 1f);

        private Renderer surfaceRenderer;
        private MaterialPropertyBlock block;

        public bool Flippable => flippable;

        private void Awake()
        {
            surfaceRenderer = GetComponent<Renderer>();
        }

        public void SetHighlighted(bool on)
        {
            if (surfaceRenderer == null) return;
            if (!on)
            {
                surfaceRenderer.SetPropertyBlock(null);
                return;
            }
            block ??= new MaterialPropertyBlock();
            surfaceRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColor, highlightColor);
            surfaceRenderer.SetPropertyBlock(block);
        }
    }
}
