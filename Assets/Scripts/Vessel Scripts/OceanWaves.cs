using UnityEngine;

[RequireComponent(typeof(MeshFilter))]
public class OceanWaves : MonoBehaviour
{
    [System.Serializable]
    public class Wave
    {
        [Range(-180f, 180f)] public float direction = 0f;
        public float wavelength = 60f;
        public float amplitude = 0.5f;
        [Range(0f, 1f)] public float steepness = 0.5f;
    }

    [SerializeField]
    private Wave[] waves = new Wave[]
    {
        new Wave { direction = 15f, wavelength = 70f, amplitude = 0.55f, steepness = 0.5f },
        new Wave { direction = 65f, wavelength = 42f, amplitude = 0.3f, steepness = 0.45f },
        new Wave { direction = -40f, wavelength = 26f, amplitude = 0.15f, steepness = 0.4f },
        new Wave { direction = 100f, wavelength = 16f, amplitude = 0.07f, steepness = 0.3f }
    };

    [SerializeField] private float amplitudeScale = 1.3f;
    [SerializeField] private float speedMultiplier = 1f;
    [SerializeField] private Transform followTarget;
    [SerializeField, Range(0.05f, 0.49f)] private float edgeFadeStart = 0.35f;

    private MeshFilter filter;
    private Mesh mesh;
    private Vector3[] baseVertices;
    private Vector3[] vertices;
    private Vector3[] normals;
    private float[] weights;
    private int segments;

    private float[] k;
    private float[] omega;
    private float[] dirX;
    private float[] dirZ;
    private float[] amp;
    private float[] steep;

    private void OnEnable()
    {
        filter = GetComponent<MeshFilter>();
        Prepare();
    }

    private void OnValidate()
    {
        Prepare();
    }

    private void Prepare()
    {
        if (waves == null) return;

        int n = waves.Length;
        k = new float[n];
        omega = new float[n];
        dirX = new float[n];
        dirZ = new float[n];
        amp = new float[n];
        steep = new float[n];

        for (int i = 0; i < n; i++)
        {
            float wavelength = Mathf.Max(1f, waves[i].wavelength);
            k[i] = 2f * Mathf.PI / wavelength;
            omega[i] = Mathf.Sqrt(9.81f * k[i]);

            float rad = waves[i].direction * Mathf.Deg2Rad;
            dirX[i] = Mathf.Sin(rad);
            dirZ[i] = Mathf.Cos(rad);

            amp[i] = waves[i].amplitude * amplitudeScale;
            steep[i] = waves[i].steepness / (k[i] * Mathf.Max(0.0001f, amp[i]) * Mathf.Max(1, n));
        }
    }

    private void CacheMesh()
    {
        mesh = filter.sharedMesh;
        baseVertices = mesh.vertices;
        vertices = new Vector3[baseVertices.Length];
        normals = new Vector3[baseVertices.Length];
        weights = new float[baseVertices.Length];

        int side = Mathf.RoundToInt(Mathf.Sqrt(baseVertices.Length));
        segments = Mathf.Max(1, side - 1);

        for (int i = 0; i < baseVertices.Length; i++)
        {
            float m = Mathf.Max(Mathf.Abs(baseVertices[i].x), Mathf.Abs(baseVertices[i].z));
            float t = Mathf.Clamp01((m - edgeFadeStart) / (0.5f - edgeFadeStart));
            weights[i] = 1f - t * t * (3f - 2f * t);
        }

        mesh.MarkDynamic();

        Debug.Log("OceanWaves: displacing mesh '" + mesh.name + "' with " + baseVertices.Length + " vertices.", this);
        if (baseVertices.Length < 100)
            Debug.LogWarning("OceanWaves: this mesh has too few vertices to show waves. Add OceanGridMesh to this object.", this);
    }

    private void LateUpdate()
    {
        if (filter == null || filter.sharedMesh == null || k == null) return;
        if (filter.sharedMesh != mesh) CacheMesh();

        Follow();
        Displace();
    }

    private void Follow()
    {
        if (followTarget == null) return;

        float cell = transform.localScale.x / segments;
        Vector3 p = transform.position;
        p.x = Mathf.Round(followTarget.position.x / cell) * cell;
        p.z = Mathf.Round(followTarget.position.z / cell) * cell;
        transform.position = p;
    }

    private void Displace()
    {
        float t = Time.time * speedMultiplier;
        Vector3 origin = transform.position;
        Vector3 scale = transform.localScale;
        float invX = 1f / scale.x;
        float invY = 1f / Mathf.Max(0.0001f, scale.y);
        float invZ = 1f / scale.z;
        int waveCount = k.Length;

        for (int i = 0; i < baseVertices.Length; i++)
        {
            Vector3 b = baseVertices[i];
            float wx = origin.x + b.x * scale.x;
            float wz = origin.z + b.z * scale.z;

            float offX = 0f;
            float offY = 0f;
            float offZ = 0f;
            float slopeX = 0f;
            float slopeZ = 0f;
            float slopeY = 0f;

            for (int j = 0; j < waveCount; j++)
            {
                float phase = k[j] * (dirX[j] * wx + dirZ[j] * wz) - omega[j] * t;
                float s = Mathf.Sin(phase);
                float c = Mathf.Cos(phase);
                float qa = steep[j] * amp[j];
                float wa = k[j] * amp[j];

                offX += qa * dirX[j] * c;
                offZ += qa * dirZ[j] * c;
                offY += amp[j] * s;

                slopeX += dirX[j] * wa * c;
                slopeZ += dirZ[j] * wa * c;
                slopeY += steep[j] * wa * s;
            }

            float w = weights[i];
            vertices[i] = new Vector3(b.x + offX * w * invX, offY * w * invY, b.z + offZ * w * invZ);
            normals[i] = new Vector3(-slopeX * w, 1f - slopeY * w, -slopeZ * w).normalized;
        }

        mesh.vertices = vertices;
        mesh.normals = normals;
    }

    public float SampleHeight(Vector3 worldPosition)
    {
        if (k == null) Prepare();

        float t = Time.time * speedMultiplier;
        float h = 0f;

        for (int j = 0; j < k.Length; j++)
        {
            float phase = k[j] * (dirX[j] * worldPosition.x + dirZ[j] * worldPosition.z) - omega[j] * t;
            h += amp[j] * Mathf.Sin(phase);
        }

        return transform.position.y + h;
    }
}