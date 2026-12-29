using UnityEngine;
using System.Collections.Generic;

// Only the short central ring on the supplied bowstring follows the drawing hand.
public sealed class BowString : MonoBehaviour
{
    Mesh mesh;
    Transform frame;
    Vector3[] original, moving;
    readonly List<int> ring = new List<int>();
    Vector3 center;
    Quaternion alignment;
    public float Pull { get; private set; }

    public void Prepare()
    {
        var filter = GetComponentInChildren<MeshFilter>();
        frame = filter.transform;
        mesh = filter.mesh;
        mesh.MarkDynamic();
        original = mesh.vertices;
        moving = (Vector3[])original.Clone();

        // Work in the grip's coordinate system, independent of the FBX unit scale and pivot.
        var local = transform.worldToLocalMatrix * frame.localToWorldMatrix;
        var bounds = new Bounds(local.MultiplyPoint3x4(original[0]), Vector3.zero);
        foreach (var vertex in original) bounds.Encapsulate(local.MultiplyPoint3x4(vertex));
        Vector3 grip = Vector3.zero;
        int count = 0;
        foreach (var vertex in original)
        {
            var point = local.MultiplyPoint3x4(vertex);
            if (Mathf.Abs(point.y - bounds.center.y) < .055f)
            {
                grip += point;
                count++;
            }
        }
        if (count == 0) return;
        grip /= count;
        for (int i = 0; i < original.Length; i++)
        {
            var point = local.MultiplyPoint3x4(original[i]);
            if (Mathf.Abs(point.y - bounds.center.y) > .025f ||
                Vector3.Distance(point, grip) < .19f) continue;
            center += point;
            ring.Add(i);
        }
        if (ring.Count == 0) return;
        center /= ring.Count;
        alignment = Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(grip - center, Vector3.up)));
    }

    public void Draw(Quaternion facing, float amount)
    {
        if (ring.Count == 0) return;
        transform.rotation = facing * alignment;
        Pull = Mathf.Clamp01(amount) * .32f;
        var offset = frame.InverseTransformVector(facing * Vector3.back * Pull);
        foreach (int index in ring) moving[index] = original[index] + offset;
        mesh.vertices = moving;
        mesh.RecalculateBounds();
    }

    public Vector3 Nock => transform.TransformPoint(center);
    void OnDestroy() { if (mesh) Destroy(mesh); }
}
