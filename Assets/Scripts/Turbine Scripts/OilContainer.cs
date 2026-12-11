using UnityEngine;
using UnityEngine.InputSystem;

// Step 11: the oil container (bidon). Oil comes out of the spout when it is tilted (or while you hold P in the
// simulator); it counts as filling the engine only when the spout is over the fill port.
// Put this on the held bidon (the one in the hand from the tool wheel, or a grabbable one).
public class OilContainer : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform spout;             // empty at the container's mouth, blue (+Z) axis pointing out of the mouth
    [SerializeField] private Transform fillPort;          // empty at the funnel / fill port
    [SerializeField] private ParticleSystem pourParticles; // child of the spout, Play On Awake off. If empty, a simple stream is used
    [SerializeField] private AudioSource pourAudio;        // optional looping pouring sound, Play On Awake off

    [Header("Stream look")]
    [SerializeField] private bool autoConfigureParticles = true;   // sets sensible particle values from code (speed, size, colour, rate...)
    [SerializeField] private Material particleMaterial;            // optional: the same material your drain particles use
    [SerializeField] private bool detachParticles = true;          // moves the particle system out of the (scaled) bidon so its size can never be shrunk

    [Header("Pouring")]
    [SerializeField] private float minDownAngle = 25f;        // degrees the mouth must point below horizontal
    [SerializeField] private float alignRadius = 0.1f;        // how close (sideways) the spout must be to the port
    [SerializeField] private float maxHeightAbovePort = 0.3f; // how high above the port it still counts
    [SerializeField] private float pourRate = 0.12f;          // engine level gained per second
    [SerializeField] private float funnelRadius = 0.06f;      // oil particles that fall into this radius below the Fill Port are absorbed (meters)

    [Header("Simulator test")]
    [SerializeField] private Key testPourKey = Key.P;         // hold P to pour without tilting the controller (None = off)

    private bool acceptingOil;
    public bool AcceptingOil
    {
        get => acceptingOil;
        set
        {
            if (acceptingOil == value) return;
            acceptingOil = value;
            Debug.Log("OilContainer: AcceptingOil = " + value + (value ? " (tilt it over the fill port, or hold P)" : ""), this);
        }
    }

    public bool IsPouringIntoPort { get; private set; }
    public float PourRate => pourRate;

    private bool warnedNotReady;
    private bool keyWasHeld;
    private GameObject fallbackStream;
    private float flowTimer;
    private bool diagLogged;
    private ParticleSystem.Particle[] particleBuffer;

    void Start()
    {
        if (spout == null) Debug.LogWarning("OilContainer: Spout is not assigned.", this);
        if (fillPort == null) Debug.LogWarning("OilContainer: Fill Port is not assigned, so pouring can never fill the engine.", this);
        if (pourParticles == null) Debug.LogWarning("OilContainer: Pour Particles is not assigned, a simple stream is used instead.", this);

        ConfigureParticles();
    }

    private void ConfigureParticles()
    {
        if (pourParticles == null) return;

        ParticleSystemRenderer psr = pourParticles.GetComponent<ParticleSystemRenderer>();
        if (psr != null)
        {
            psr.enabled = true;
            if (particleMaterial != null) psr.sharedMaterial = particleMaterial;
        }

        if (detachParticles)
        {
            // A scaled bidon model can shrink particles to invisible. Detach and keep a clean scale of 1.
            pourParticles.transform.SetParent(null, true);
            pourParticles.transform.localScale = Vector3.one;
        }

        if (!autoConfigureParticles) return;

        var main = pourParticles.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.startLifetime = 1f;
        main.startSpeed = 1.5f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.045f);
        main.startColor = new Color(0.45f, 0.25f, 0.05f, 1f);
        main.gravityModifier = 1f;
        main.maxParticles = 500;

        var emission = pourParticles.emission;
        emission.enabled = true;
        emission.rateOverTime = 120f;

        var shape = pourParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 3f;
        shape.radius = 0.005f;
    }

    void OnDisable()
    {
        if (fallbackStream != null) fallbackStream.SetActive(false);
        if (pourParticles != null && pourParticles.isPlaying)
            pourParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    void Update()
    {
        bool keyHeld = testPourKey != Key.None && Keyboard.current != null && Keyboard.current[testPourKey].isPressed;

        if (keyHeld && !keyWasHeld)
        {
            Debug.Log("OilContainer: " + testPourKey + " pressed. AcceptingOil=" + AcceptingOil
                + ", spout=" + (spout != null) + ", fillPort=" + (fillPort != null)
                + ", pourParticles=" + (pourParticles != null), this);
        }
        keyWasHeld = keyHeld;

        if (keyHeld && !AcceptingOil && !warnedNotReady)
        {
            warnedNotReady = true;
            Debug.Log("OilContainer: not accepting oil right now (the earlier repair steps are not finished yet, or the refill is already done). Press 9 to skip to the refill step.", this);
        }

        bool tilted = false;
        bool aligned = false;

        if (AcceptingOil)
        {
            if (spout != null)
            {
                float down = Vector3.Dot(spout.forward, Vector3.down);
                tilted = down >= Mathf.Sin(minDownAngle * Mathf.Deg2Rad);

                if (fillPort != null)
                {
                    Vector3 offset = spout.position - fillPort.position;
                    float sideways = new Vector2(offset.x, offset.z).magnitude;
                    aligned = sideways <= alignRadius && offset.y >= -0.02f && offset.y <= maxHeightAbovePort;
                }
            }

            if (keyHeld) tilted = true;
        }

        IsPouringIntoPort = tilted && aligned;

        // Oil comes out whenever it is tilted (it spills if not over the port)
        bool flowing = AcceptingOil && tilted;
        bool straightDown = keyHeld && AcceptingOil;

        if (pourParticles != null)
        {
            Transform pt = pourParticles.transform;

            if (detachParticles && spout != null)
            {
                pt.position = spout.position;
                pt.rotation = straightDown ? Quaternion.LookRotation(Vector3.down) : spout.rotation;
            }
            else if (straightDown) pt.rotation = Quaternion.LookRotation(Vector3.down);
            else pt.localRotation = Quaternion.identity;
        }

        SetParticles(flowing);
        SetAudio(flowing);
        UpdateFallbackStream(flowing, straightDown);
        LogPourDiagnostics(flowing);
    }

    // Oil that falls into the funnel disappears (instead of falling through it).
    // Oil that misses the funnel keeps falling, so a bad aim still spills.
    void LateUpdate()
    {
        if (pourParticles == null || fillPort == null || funnelRadius <= 0f) return;

        int max = Mathf.Max(1, pourParticles.main.maxParticles);
        if (particleBuffer == null || particleBuffer.Length < max)
            particleBuffer = new ParticleSystem.Particle[max];

        int count = pourParticles.GetParticles(particleBuffer, particleBuffer.Length);
        if (count == 0) return;

        Vector3 port = fillPort.position;
        bool changed = false;

        for (int i = 0; i < count; i++)
        {
            Vector3 d = particleBuffer[i].position - port;   // world space, because Simulation Space is World
            float sideways = new Vector2(d.x, d.z).magnitude;

            if (d.y <= 0f && sideways <= funnelRadius)
            {
                particleBuffer[i].remainingLifetime = 0f;
                changed = true;
            }
        }

        if (changed) pourParticles.SetParticles(particleBuffer, count);
    }

    // Prints once, half a second into each pour, so we can see why particles are or are not visible.
    private void LogPourDiagnostics(bool flowing)
    {
        if (!flowing)
        {
            flowTimer = 0f;
            diagLogged = false;
            return;
        }

        flowTimer += Time.deltaTime;
        if (diagLogged || flowTimer < 0.5f || pourParticles == null) return;
        diagLogged = true;

        ParticleSystemRenderer psr = pourParticles.GetComponent<ParticleSystemRenderer>();
        string material = psr != null && psr.sharedMaterial != null ? psr.sharedMaterial.name + " (" + psr.sharedMaterial.shader.name + ")" : "NONE";
        Debug.Log("OilContainer: pouring. particles playing=" + pourParticles.isPlaying
            + ", particleCount=" + pourParticles.particleCount
            + ", rate=" + pourParticles.emission.rateOverTime.constant
            + ", rendererEnabled=" + (psr != null && psr.enabled)
            + ", material=" + material
            + ", activeInHierarchy=" + pourParticles.gameObject.activeInHierarchy
            + ", scale=" + pourParticles.transform.lossyScale, this);
    }

    private void SetParticles(bool on)
    {
        if (pourParticles == null) return;

        if (on && !pourParticles.gameObject.activeSelf)
            pourParticles.gameObject.SetActive(true);

        if (on && !pourParticles.isPlaying)
            pourParticles.Play();
        else if (!on && pourParticles.isPlaying)
            pourParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
    }

    private void SetAudio(bool on)
    {
        if (pourAudio == null) return;

        if (on && !pourAudio.isPlaying) pourAudio.Play();
        else if (!on && pourAudio.isPlaying) pourAudio.Stop();
    }

    // Only used when no Pour Particles are assigned: a thin amber cylinder so you always see something pour.
    private void UpdateFallbackStream(bool on, bool straightDown)
    {
        if (pourParticles != null)
        {
            if (fallbackStream != null) fallbackStream.SetActive(false);
            return;
        }

        if (!on)
        {
            if (fallbackStream != null) fallbackStream.SetActive(false);
            return;
        }

        if (fallbackStream == null)
        {
            fallbackStream = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            fallbackStream.name = "OilContainer fallback stream";
            Collider c = fallbackStream.GetComponent<Collider>();
            if (c != null) Destroy(c);
            fallbackStream.GetComponent<Renderer>().material.color = new Color(0.45f, 0.25f, 0.05f);
        }

        Vector3 from = spout != null ? spout.position : transform.position;
        Vector3 dir = (straightDown || spout == null) ? Vector3.down : spout.forward;
        float length = 0.4f;
        if (IsPouringIntoPort && fillPort != null)
            length = Mathf.Max(0.05f, Vector3.Distance(from, fillPort.position));

        Transform t = fallbackStream.transform;
        t.position = from + dir * (length * 0.5f);
        t.up = dir;
        t.localScale = new Vector3(0.02f, length * 0.5f, 0.02f);   // default cylinder is 2 tall
        fallbackStream.SetActive(true);
    }
}