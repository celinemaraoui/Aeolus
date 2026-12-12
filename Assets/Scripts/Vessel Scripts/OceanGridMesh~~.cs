using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(MeshFilter))]
public class OceanGridMesh : MonoBehaviour
{
    [SerializeField, Range(8, 250)] private int segments = 128;

    private Mesh mesh;
    private int builtSegments = -1;

    private void OnEnable()
    {
        Build();
    }

    private void Update()
    {
        if (builtSegments != segments) Build();
    }

    private void OnDestroy()
    {
        DestroyMesh();
    }

    private void DestroyMesh()
    {
        if (mesh == null) return;

        if (Application.isPlaying) Destroy(mesh);
        else DestroyImmediate(mesh);
        mesh = null;
    }

    private void Build()
    {
        MeshFilter filter = GetComponent<MeshFilter>();
        DestroyMesh();

        int n = segments;
        int side = n + 1;

        Vector3[] vertices = new Vector3[side * side];
        Vector2[] uv = new Vector2[side * side];
        Vector3[] normals = new Vector3[side * side];
        Vector4[] tangents = new Vector4[side * side];

        for (int z = 0; z < side; z++)
        {
            for (int x = 0; x < side; x++)
            {
                int i = z * side + x;
                float u = x / (float)n;
                float v = z / (float)n;
                vertices[i] = new Vector3(u - 0.5f, 0f, v - 0.5f);
                uv[i] = new Vector2(u, v);
                normals[i] = Vector3.up;
                tangents[i] = new Vector4(1f, 0f, 0f, 1f);
            }
        }

        int[] triangles = new int[n * n * 6];
        int t = 0;
        for (int z = 0; z < n; z++)
        {
            for (int x = 0; x < n; x++)
            {
                int i0 = z * side + x;
                int i1 = i0 + 1;
                int i2 = i0 + side;
                int i3 = i2 + 1;

                triangles[t++] = i0; triangles[t++] = i2; triangles[t++] = i1;
                triangles[t++] = i1; triangles[t++] = i2; triangles[t++] = i3;
            }
        }

        mesh = new Mesh();
        mesh.name = "OceanGrid_" + n + "x" + n;
        mesh.hideFlags = HideFlags.HideAndDontSave;
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.normals = normals;
        mesh.tangents = tangents;
        mesh.triangles = triangles;
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(1f, 10f, 1f));

        filter.sharedMesh = mesh;
        builtSegments = n;
    }
}