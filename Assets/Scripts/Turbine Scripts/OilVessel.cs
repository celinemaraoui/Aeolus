using UnityEngine;

// Holds an oil level (0..1) and shows it with a liquid mesh that rises from the bottom.
// Author the liquid mesh as a plain upright cylinder in its FULL state, sitting just inside the rim.
// With "Tapered Bucket" on, the script reshapes it into a cone-shaped liquid that follows a bucket
// that is narrower at the bottom, so it never pokes out through the walls.
public class OilVessel : MonoBehaviour
{
    [SerializeField] private Transform liquidVisual;
    [SerializeField, Range(0f, 1f)] private float startLevel = 0f;

    [Header("Bucket shape")]
    [SerializeField] private bool taperedBucket = true;
    [Tooltip("Bottom width / top width of the inside of the bucket. 1 = straight sides.")]
    [SerializeField, Range(0.3f, 1f)] private float bottomToTopRatio = 0.75f;

    public float Level { get; private set; }
    public bool IsFull => Level >= 0.999f;
    public bool IsEmpty => Level <= 0.001f;

    private const int Segments = 32;

    private bool cached;

    // plain mode
    private Vector3 fullScale;
    private Vector3 fullLocalPos;
    private float meshMinY = -0.5f;

    // tapered mode
    private bool tapered;
    private Mesh mesh;
    private Vector3[] verts;
    private float topRadius;
    private float bottomRadius;
    private float fullHeight;

    void Awake()
    {
        if (liquidVisual == null)
            Debug.LogWarning("OilVessel: Liquid Visual is not assigned on " + name + ", so no liquid will be shown.", this);

        CacheFullState();
        SetLevel(startLevel);
    }

    private void CacheFullState()
    {
        if (cached || liquidVisual == null) return;

        fullScale = liquidVisual.localScale;
        fullLocalPos = liquidVisual.localPosition;

        MeshFilter mf = liquidVisual.GetComponent<MeshFilter>();
        Bounds b = new Bounds(Vector3.zero, Vector3.one);
        bool hasMesh = mf != null && mf.sharedMesh != null;
        if (hasMesh)
        {
            b = mf.sharedMesh.bounds;
            meshMinY = b.min.y;
        }

        if (taperedBucket && hasMesh)
        {
            topRadius = b.extents.x * Mathf.Abs(fullScale.x);
            fullHeight = b.size.y * Mathf.Abs(fullScale.y);
            bottomRadius = topRadius * bottomToTopRatio;

            float bottomY = fullLocalPos.y + b.min.y * fullScale.y;
            float cx = fullLocalPos.x + b.center.x * fullScale.x;
            float cz = fullLocalPos.z + b.center.z * fullScale.z;

            liquidVisual.localScale = Vector3.one;
            liquidVisual.localPosition = new Vector3(cx, bottomY, cz);

            BuildMesh(mf);
            tapered = true;
        }

        cached = true;
    }

    private void BuildMesh(MeshFilter mf)
    {
        mesh = new Mesh { name = "OilLiquid" };
        mesh.MarkDynamic();

        int n = Segments;
        verts = new Vector3[2 * n + 2];
        Vector2[] uvs = new Vector2[verts.Length];
        int[] tris = new int[(n * 2 + n * 2) * 3];

        for (int i = 0; i < n; i++)
        {
            float u = (float)i / n;
            uvs[i] = new Vector2(u, 0f);
            uvs[n + i] = new Vector2(u, 1f);
        }
        uvs[2 * n] = new Vector2(0.5f, 0.5f);
        uvs[2 * n + 1] = new Vector2(0.5f, 0.5f);

        int t = 0;
        for (int i = 0; i < n; i++)
        {
            int i1 = (i + 1) % n;
            int b0 = i, b1 = i1, t0 = n + i, t1 = n + i1;

            // side (two triangles)
            tris[t++] = b0; tris[t++] = t0; tris[t++] = b1;
            tris[t++] = b1; tris[t++] = t0; tris[t++] = t1;

            // bottom cap, top cap
            tris[t++] = 2 * n; tris[t++] = b0; tris[t++] = b1;
            tris[t++] = 2 * n + 1; tris[t++] = t1; tris[t++] = t0;
        }

        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mf.mesh = mesh;
    }

    private void UpdateMesh()
    {
        int n = Segments;
        float h = fullHeight * Level;
        float rTop = Mathf.Lerp(bottomRadius, topRadius, Level);

        for (int i = 0; i < n; i++)
        {
            float a = (Mathf.PI * 2f * i) / n;
            float c = Mathf.Cos(a);
            float s = Mathf.Sin(a);

            verts[i] = new Vector3(c * bottomRadius, 0f, s * bottomRadius);
            verts[n + i] = new Vector3(c * rTop, h, s * rTop);
        }
        verts[2 * n] = Vector3.zero;
        verts[2 * n + 1] = new Vector3(0f, h, 0f);

        mesh.vertices = verts;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }

    public void SetLevel(float value)
    {
        CacheFullState();
        Level = Mathf.Clamp01(value);
        Apply();
    }

    public void Add(float amount) { SetLevel(Level + amount); }
    public void Remove(float amount) { SetLevel(Level - amount); }

    private void Apply()
    {
        if (liquidVisual == null || !cached) return;

        bool visible = Level > 0.001f;
        liquidVisual.gameObject.SetActive(visible);
        if (!visible) return;

        if (tapered)
        {
            UpdateMesh();
            return;
        }

        // Plain cylinder mode: keep the bottom fixed while the height grows (all in local space)
        Vector3 scale = fullScale;
        scale.y = fullScale.y * Level;
        liquidVisual.localScale = scale;

        Vector3 pos = fullLocalPos;
        pos.y += meshMinY * fullScale.y * (1f - Level);
        liquidVisual.localPosition = pos;
    }
}