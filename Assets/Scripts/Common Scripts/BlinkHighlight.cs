using System.Collections.Generic;
using UnityEngine;
public class BlinkHighlight : MonoBehaviour
{
    [SerializeField] private bool startBlinking = false;
    [SerializeField] private Color blinkColor = new Color(1f, 0.1f, 0.05f, 1f);
    [SerializeField] private float blinksPerSecond = 1.5f;
    [SerializeField, Range(0f, 1f)] private float tintStrength = 0.75f;
    [SerializeField] private float emissionIntensity = 3f;
    [SerializeField] private Renderer[] renderers;

    private const float MinTint = 1f;
    private const float MinEmission = 12f;

    public bool IsBlinking => blinking;

    private struct Slot
    {
        public Renderer renderer;
        public int index;
        public string colorProperty;
        public Color baseColor;
        public bool hasEmission;
    }

    private readonly List<Slot> slots = new List<Slot>();
    private MaterialPropertyBlock block;
    private bool collected;
    private bool blinking;

    void Awake()
    {
        EnsureCollected();
        if (startBlinking) SetBlinking(true);
    }

    void OnDisable()
    {
        ClearBlock();
    }

    public void SetBlinking(bool on)
    {
        EnsureCollected();
        if (blinking == on) return;

        blinking = on;
        if (!on) ClearBlock();
    }

    void Update()
    {
        if (!blinking) return;

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * blinksPerSecond * Mathf.PI * 2f);
        pulse = Mathf.SmoothStep(0f, 1f, pulse);
        float tint = Mathf.Max(tintStrength, MinTint);
        float emission = Mathf.Max(emissionIntensity, MinEmission);

        for (int i = 0; i < slots.Count; i++)
        {
            Slot s = slots[i];
            if (s.renderer == null) continue;

            s.renderer.GetPropertyBlock(block, s.index);

            if (!string.IsNullOrEmpty(s.colorProperty))
                block.SetColor(s.colorProperty, Color.Lerp(s.baseColor, blinkColor, pulse * tint));

            if (s.hasEmission)
                block.SetColor("_EmissionColor", blinkColor * (pulse * emission));

            s.renderer.SetPropertyBlock(block, s.index);
        }
    }

    private void EnsureCollected()
    {
        if (collected) return;
        collected = true;

        block = new MaterialPropertyBlock();

        Renderer[] source = (renderers != null && renderers.Length > 0)
            ? renderers
            : GetComponentsInChildren<Renderer>(true);

        foreach (Renderer r in source)
        {
            if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;

            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                if (m == null) continue;

                Slot s = new Slot { renderer = r, index = i };

                if (m.HasProperty("_BaseColor"))
                {
                    s.colorProperty = "_BaseColor";
                    s.baseColor = m.GetColor("_BaseColor");
                }
                else if (m.HasProperty("_Color"))
                {
                    s.colorProperty = "_Color";
                    s.baseColor = m.GetColor("_Color");
                }

                s.hasEmission = m.HasProperty("_EmissionColor");
                slots.Add(s);
            }
        }
    }

    private void ClearBlock()
    {
        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].renderer != null)
                slots[i].renderer.SetPropertyBlock(null, slots[i].index);
        }
    }
}