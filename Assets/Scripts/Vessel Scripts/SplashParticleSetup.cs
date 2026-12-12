using UnityEngine;

[RequireComponent(typeof(ParticleSystem))]
public class SplashParticleSetup : MonoBehaviour
{
    [SerializeField] private int particlesPerBurst = 40;
    [SerializeField] private float speed = 4f;
    [SerializeField] private Vector2 sizeRange = new Vector2(0.15f, 0.4f);
    [SerializeField] private float coneAngle = 30f;
    [SerializeField] private Material particleMaterial;

    private void Awake()
    {
        ParticleSystem ps = GetComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(sizeRange.x, sizeRange.y);
        main.startColor = new Color(1f, 1f, 1f, 0.85f);
        main.gravityModifier = 0.9f;
        main.maxParticles = 300;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new ParticleSystem.Burst[] { new ParticleSystem.Burst(0f, (short)particlesPerBurst) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = coneAngle;
        shape.radius = 0.3f;

        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0f, 1f) });
        fade.color = new ParticleSystem.MinMaxGradient(gradient);

        ParticleSystemRenderer psr = GetComponent<ParticleSystemRenderer>();
        if (psr != null && particleMaterial != null) psr.sharedMaterial = particleMaterial;
    }
}