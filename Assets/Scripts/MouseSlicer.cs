using System.Collections.Generic;
using UnityEngine;

public class MouseSlicer : MonoBehaviour
{
    [SerializeField] Camera cam;
    [SerializeField] LineRenderer line;
    [SerializeField] LayerMask sliceableLayers = ~0;
    [SerializeField] float separateForce = 2f;

    Vector2 startPos;
    bool dragging;

    void Awake()
    {
        if (!cam) cam = Camera.main;
        line.positionCount = 2;
        line.useWorldSpace = true;
        line.enabled = false;
    }

    void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            startPos = Input.mousePosition;
            dragging = true;
            line.enabled = true;
        }

        if (dragging)
        {
            line.SetPosition(0, ScreenToWorld(startPos));
            line.SetPosition(1, ScreenToWorld(Input.mousePosition));
        }

        if (Input.GetMouseButtonUp(0) && dragging)
        {
            dragging = false;
            line.enabled = false;
            TrySlice(startPos, Input.mousePosition);
        }
    }

    Vector3 ScreenToWorld(Vector2 screen) =>
        cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, cam.nearClipPlane + 0.1f));

    void TrySlice(Vector2 start, Vector2 end)
    {
        if ((end - start).sqrMagnitude < 25f) return; // drag terlalu pendek

        // 3 titik dunia yang membentuk bidang potong
        Ray r1 = cam.ScreenPointToRay(start);
        Ray r2 = cam.ScreenPointToRay(end);
        Vector3 a = r1.GetPoint(1f);
        Vector3 b = r2.GetPoint(1f);
        Vector3 c = r1.GetPoint(2f);

        // Cari objek yang dilewati garis
        var targets = new HashSet<GameObject>();
        const int samples = 24;
        for (int i = 0; i <= samples; i++)
        {
            Vector2 p = Vector2.Lerp(start, end, i / (float)samples);
            if (Physics.Raycast(cam.ScreenPointToRay(p), out var hit, 200f, sliceableLayers))
                targets.Add(hit.collider.gameObject);
        }

        foreach (var t in targets)
            SliceObject(t, a, b, c);
    }

    void SliceObject(GameObject target, Vector3 a, Vector3 b, Vector3 c)
    {
        if (!target.TryGetComponent(out MeshFilter mf)) return;

        Transform tr = target.transform;

        // Ubah 3 titik ke local space -> bidang lokal (aman untuk rotasi & scale)
        var localPlane = new Plane(
            tr.InverseTransformPoint(a),
            tr.InverseTransformPoint(b),
            tr.InverseTransformPoint(c));

        if (!MeshSlicer.Slice(mf.sharedMesh, localPlane, out Mesh upper, out Mesh lower))
            return;

        Vector3 worldNormal = new Plane(a, b, c).normal;

        // Potongan 1 = objek asli, potongan 2 = klon
        GameObject other = Instantiate(target, tr.position, tr.rotation, tr.parent);
        other.transform.localScale = tr.localScale;

        SetupPiece(target, upper, worldNormal);
        SetupPiece(other, lower, -worldNormal);
    }

    void SetupPiece(GameObject go, Mesh mesh, Vector3 pushDir)
    {
        go.GetComponent<MeshFilter>().sharedMesh = mesh;

        foreach (var col in go.GetComponents<Collider>())
            Destroy(col);

        var mc = go.AddComponent<MeshCollider>();
        mc.convex = true; // wajib convex agar bisa dipakai dengan Rigidbody
        mc.sharedMesh = mesh;

        if (!go.TryGetComponent(out Rigidbody rb))
            rb = go.AddComponent<Rigidbody>();

        rb.AddForce(pushDir * separateForce, ForceMode.Impulse);
    }
}