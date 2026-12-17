using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BetterSupermarketTogether;

// Only the host's currently bound worker can request a lower work surface.
// Do not touch the employee prefab, carried tray, NavMesh, recipe or saved furniture.
internal static class CompanionTrayHeight
{
    private static Worktop _active;
    private static NPC_Info _delivering;
    private static ManufacturingProduction _deliveredTo;
    private static float _until;
    private static Mesh _source, _lowered;
    private static bool _unsupported;

    internal static void Delivered(NPC_Info employee, ManufacturingProduction table)
    {
        if (BetterSupermarketPlugin.Instance?.Companion?.BoundEmployee != employee) return;
        _delivering = employee;
        _deliveredTo = table;
        _until = Time.time + 1.5f; // Native unloading wait after the collector has been removed.
    }

    internal static void Reassigned(ManufacturingProduction table)
    {
        if (_deliveredTo == table) EndDelivery();
        if (_active?.Table == table) Restore();
    }

    private static void EndDelivery()
    {
        _deliveredTo = null;
        _delivering = null;
        _until = 0;
    }

    internal static void Tick(NPC_Info bound, ManufacturingProduction assigned)
    {
        if (_unsupported) return;
        try
        {
            if (!BetterSupermarketPlugin.EnablePlugin || bound == null || !bound.isEmployee ||
                bound.employeeDismissed || NPC_Manager.Instance == null || NPC_Manager.Instance.employeesOnRiot)
            {
                EndDelivery();
                Restore();
                return;
            }
            if (assigned != null || _delivering != bound || Time.time >= _until) EndDelivery();
            var table = assigned != null ? assigned : _deliveredTo;
            if (table == null || !table.isServer || !table.isActiveAndEnabled)
            {
                Restore();
                return;
            }
            bool same = _active != null && _active.Table == table;
            var stand = same ? _active.Stand : table.transform.Find("Standspot");
            if (stand == null || !CompanionTrayPolicy.Eligible(BetterSupermarketPlugin.EnablePlugin,
                bound == BetterSupermarketPlugin.Instance?.Companion?.BoundEmployee,
                bound.taskPriority == 7 && bound.thiefProductsNumber == 0,
                assigned == table && table.assignedToEmployee, _delivering == bound && _deliveredTo == table,
                (stand.position-bound.transform.position).sqrMagnitude, same))
            {
                Restore();
                return;
            }
            if (same) return;
            Restore();
            _active = new Worktop(table,stand);
            _active.Apply(true);
        }
        catch (Exception e)
        {
            Restore();
            _unsupported = true;
            BetterSupermarketPlugin.Log.LogWarning("Companion tray kept at native height: " + e.Message);
        }
    }

    private static void Restore()
    {
        var previous = _active;
        _active = null;
        if (previous != null) previous.Apply(false);
    }

    internal static void Reset()
    {
        Restore();
        EndDelivery();
        if (_lowered != null) Object.Destroy(_lowered);
        _source = _lowered = null;
        _unsupported = false;
    }

    private sealed class Worktop
    {
        internal readonly ManufacturingProduction Table;
        internal readonly Transform Stand;
        private readonly MeshFilter _filter;
        private readonly Mesh _original;
        private readonly BoxCollider _counter;
        private readonly Vector3 _center, _size;
        private readonly Transform[] _parts;
        private readonly Vector3[] _positions;

        internal Worktop(ManufacturingProduction table, Transform stand)
        {
            Table = table;
            Stand = stand;
            Transform root = table.transform;
            _filter = root.Find("Mesh")?.GetComponent<MeshFilter>();
            var pivot = table.positionPivotOBJ?.transform;
            var trigger = root.Find("TrayProductsTrigger");
            var panel = root.Find("Interactable_Camera");
            var canvas = root.Find("Canvas");
            if (_filter == null || _filter.sharedMesh == null || pivot == null || pivot.parent != root ||
                pivot.name != "TraySpawnspot" || Mathf.Abs(pivot.localPosition.y - CompanionTrayPolicy.Pivot) > .002f ||
                trigger == null || panel == null || canvas == null || Mathf.Abs(root.lossyScale.y-1)>.005f)
                throw new InvalidOperationException("Unexpected production table layout");
            _original = _filter.sharedMesh;
            foreach (var box in table.GetComponents<BoxCollider>())
            {
                if (box.isTrigger || Mathf.Abs(box.size.x - 2.1362f) > .005f ||
                    Mathf.Abs(box.center.y + box.size.y*.5f - 1.2429f) > .005f) continue;
                _counter = box;
                break;
            }
            if (_counter == null) throw new InvalidOperationException("Unknown counter collider");
            _center = _counter.center;
            _size = _counter.size;
            _parts = new[] { pivot, trigger, panel, canvas };
            _positions = Array.ConvertAll(_parts,p => p.localPosition);
            if (_source != _original || _lowered == null)
            {
                var mesh = LoweredSurface(_original);
                if (_lowered != null) Object.Destroy(_lowered);
                _source = _original;
                _lowered = mesh;
            }
        }

        internal void Apply(bool lower)
        {
            if (_filter != null && (lower || _filter.sharedMesh == _lowered))
                _filter.sharedMesh = lower ? _lowered : _original;
            var delta = lower ? Vector3.down * CompanionTrayPolicy.Drop : Vector3.zero;
            for (int i=0;i<_parts.Length;i++)
                if (_parts[i] != null) _parts[i].localPosition = _positions[i]+delta;
            if (_counter == null) return;
            _counter.center = _center + delta*.5f;
            _counter.size = _size + delta; // Keep the floor fixed.
        }
    }

    // The shipped machine has no readable CPU vertices. Build a private mesh once
    // from its runtime buffers. Never edit the mesh shared by all other machines.
    private static Mesh LoweredSurface(Mesh source)
    {
        const VertexAttribute position = VertexAttribute.Position;
        if (source.name != "MF_ProductionMachine" || source.vertexCount != 3369 ||
            source.subMeshCount != 1 || source.vertexBufferCount != 1 ||
            source.GetVertexAttributeFormat(position) != VertexAttributeFormat.Float32 ||
            source.GetVertexAttributeDimension(position) != 3 || source.indexFormat != IndexFormat.UInt16)
            throw new InvalidOperationException("Unrecognized machine mesh");
        int stride = source.GetVertexBufferStride(0);
        int offset = source.GetVertexAttributeOffset(position);
        var sub = source.GetSubMesh(0);
        if (stride%4 != 0 || offset%4 != 0 || sub.indexStart != 0 || sub.indexCount != 8250)
            throw new InvalidOperationException("Unexpected production vertex layout");
        var vertices = new float[source.vertexCount*(stride/4)];
        var indices = new ushort[sub.indexCount];
        using (var vb = source.GetVertexBuffer(0)) vb.GetData(vertices);
        if (!CompanionTrayPolicy.Lower(vertices,stride/4,offset/4))
            throw new InvalidOperationException("Tray surface not found");
        using (var ib = source.GetIndexBuffer()) ib.GetData(indices);
        if (Array.TrueForAll(indices,i => i == 0) || Array.Exists(indices,i => i >= source.vertexCount))
            throw new InvalidOperationException("Invalid machine indices");
        var result = new Mesh { name = "Companion worktop 90 cm" };
        try
        {
            result.SetVertexBufferParams(source.vertexCount,source.GetVertexAttributes());
            if (result.GetVertexBufferStride(0) != stride) throw new InvalidOperationException("Vertex stride changed");
            result.SetVertexBufferData(vertices,0,0,vertices.Length);
            result.SetIndexBufferParams(indices.Length,source.indexFormat);
            result.SetIndexBufferData(indices,0,0,indices.Length);
            result.subMeshCount = 1;
            result.SetSubMesh(0,sub);
            result.bounds = source.bounds;
            return result;
        }
        catch { Object.Destroy(result); throw; }
    }
}
