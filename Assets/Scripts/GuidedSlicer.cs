using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class GuidedSlicer : MonoBehaviour
{
    [Serializable]
    public class Guide
    {
        public Transform a; // ujung garis penanda
        public Transform b; // ujung garis penanda satunya
    }

    [Header("Referensi")]
    [SerializeField] Camera cam;
    [SerializeField] GameObject tofu;
    [SerializeField] LineRenderer guideLine; // garis penanda dari dev
    [SerializeField] LineRenderer dragLine;  // garis mengikuti mouse

    [Header("Urutan potongan (dari atas ke bawah)")]
    [SerializeField] List<Guide> guides = new();

    [Header("Toleransi (tidak perlu presisi)")]
    [SerializeField] float tolerancePixels = 60f;
    [SerializeField] float maxAngle = 25f;
    [SerializeField, Range(0.1f, 1f)] float minCoverage = 0.5f;

    [Header("Hasil potongan")]
    [SerializeField] float gap = 0.01f;

    public UnityEvent onFinished;

    readonly List<GameObject> pieces = new();
    int current;
    Vector2 startPos;
    bool dragging;

    void Awake()
    {
        if (!cam) cam = Camera.main;

        dragLine.positionCount = 2;
        dragLine.useWorldSpace = true;
        dragLine.enabled = false;

        guideLine.positionCount = 2;
        guideLine.useWorldSpace = true;
    }

    void Start()
    {
        pieces.Add(tofu);
        Freeze(tofu);
        ShowCurrentGuide();
    }

    void Update()
    {
        if (current >= guides.Count) return;

        if (Input.GetMouseButtonDown(0))
        {
            startPos = Input.mousePosition;
            dragging = true;
            dragLine.enabled = true;
        }

        if (dragging)
        {
            dragLine.SetPosition(0, ScreenToWorld(startPos));
            dragLine.SetPosition(1, ScreenToWorld(Input.mousePosition));
        }

        if (Input.GetMouseButtonUp(0) && dragging)
        {
            dragging = false;
            dragLine.enabled = false;
            TryCut(startPos, Input.mousePosition);
        }
    }

    // ---------- Alur utama ----------

    void TryCut(Vector2 dragStart, Vector2 dragEnd)
    {
        Guide guide = guides[current];

        if (!IsDragNearGuide(dragStart, dragEnd, guide))
            return; // drag salah, penanda tetap

        Cut(guide);
        current++;

        if (current >= guides.Count) Finish();
        else ShowCurrentGuide();
    }

    // Cek apakah drag mouse "cukup mirip" dengan garis penanda (di ruang layar)
    bool IsDragNearGuide(Vector2 dragStart, Vector2 dragEnd, Guide g)
    {
        Vector2 ga = cam.WorldToScreenPoint(g.a.position);
        Vector2 gb = cam.WorldToScreenPoint(g.b.position);

        Vector2 guideVec = gb - ga;
        Vector2 dragVec = dragEnd - dragStart;

        // 1. Cukup panjang
        if (dragVec.magnitude < guideVec.magnitude * minCoverage) return false;

        // 2. Arah sejajar (Abs = boleh drag dari kedua arah)
        Vector2 guideDir = guideVec.normalized;
        float alignment = Mathf.Abs(Vector2.Dot(dragVec.normalized, guideDir));
        if (alignment < Mathf.Cos(maxAngle * Mathf.Deg2Rad)) return false;

        // 3. Awal dan akhir drag dekat dengan garis
        return DistanceToLine(dragStart, ga, guideDir) <= tolerancePixels
            && DistanceToLine(dragEnd, ga, guideDir) <= tolerancePixels;
    }

    static float DistanceToLine(Vector2 p, Vector2 linePoint, Vector2 lineDir)
    {
        Vector2 v = p - linePoint;
        return Mathf.Abs(v.x * lineDir.y - v.y * lineDir.x); // cross product 2D
    }

    // ---------- Proses potong ----------

    void Cut(Guide g)
    {
        Vector3 a = g.a.position;
        Vector3 b = g.b.position;
        Vector3 c = a + Vector3.up; // titik ketiga -> bidang vertikal

        Vector3 normal = new Plane(a, b, c).normal;

        // Coba potong semua keping; yang tidak dilewati bidang otomatis dilewati
        var created = new List<GameObject>();
        foreach (var piece in pieces)
        {
            GameObject other = SlicePiece(piece, a, b, c, normal);
            if (other) created.Add(other);
        }
        pieces.AddRange(created);
    }

    GameObject SlicePiece(GameObject target, Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
    {
        MeshFilter mf = target.GetComponent<MeshFilter>();
        Transform tr = target.transform;

        // Bidang diubah ke local space agar aman untuk rotasi dan scale
        var localPlane = new Plane(
            tr.InverseTransformPoint(a),
            tr.InverseTransformPoint(b),
            tr.InverseTransformPoint(c));

        if (!MeshSlicer.Slice(mf.sharedMesh, localPlane, out Mesh upper, out Mesh lower))
            return null; // bidang tidak memotong keping ini

        GameObject other = Instantiate(target, tr.position, tr.rotation, tr.parent);
        other.transform.localScale = tr.localScale;

        SetupPiece(target, upper, normal);
        SetupPiece(other, lower, -normal);
        return other;
    }

    void SetupPiece(GameObject go, Mesh mesh, Vector3 offsetDir)
    {
        go.GetComponent<MeshFilter>().sharedMesh = mesh;

        foreach (var col in go.GetComponents<Collider>())
            Destroy(col);

        var mc = go.AddComponent<MeshCollider>();
        mc.convex = true;
        mc.sharedMesh = mesh;

        if (!go.TryGetComponent(out Rigidbody rb))
            rb = go.AddComponent<Rigidbody>();
        rb.mass *= 0.5f;

        Freeze(go);
        go.transform.position += offsetDir.normalized * gap; // celah kecil agar tidak tumpang tindih
    }

    // ---------- Pembantu ----------

    void ShowCurrentGuide()
    {
        Guide g = guides[current];
        guideLine.SetPosition(0, g.a.position);
        guideLine.SetPosition(1, g.b.position);
        guideLine.enabled = true;
    }

    void Finish()
    {
        guideLine.enabled = false;

        // Lepas semua keping, biarkan jatuh oleh gravitasi
        foreach (var piece in pieces)
            if (piece.TryGetComponent(out Rigidbody rb))
                rb.isKinematic = false;

        onFinished?.Invoke();
    }

    static void Freeze(GameObject go)
    {
        if (go.TryGetComponent(out Rigidbody rb))
            rb.isKinematic = true;
    }

    Vector3 ScreenToWorld(Vector2 screen) =>
        cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, cam.nearClipPlane + 0.1f));
}