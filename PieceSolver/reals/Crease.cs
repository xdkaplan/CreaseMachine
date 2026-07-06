using System;
using System.Collections.Generic;

namespace PieceSolver
{
    // An authored Crease: one authoring seam (interior edge run between two pieces), keyed by {A,B}. Phase 1
    // owns identity + the edge set + render lines (NO Closed/Weight — Phase 2). Lines GROWS from Edges + the
    // injected vertex-position lookup. Active=false = PARKED — kept addressable so a returning pair rehydrates
    // the SAME object (Phase 2 rehydrates its authored weight). Reconcile lives in Crease.Reconcile (Task 5).
    // See docs/specs/CREASE-REAL.md.
    sealed class Crease : Real
    {
        public readonly CreaseId Id;
        public HashSet<long> Edges { get; private set; } = new HashSet<long>();
        public bool Active = true;
        public readonly Transient<RenderData> Lines;
        readonly Func<int, (float x, float y, float z)> _pos;

        public Crease(CreaseId id, Func<int, (float x, float y, float z)> vertexPos)
        { Id = id; _pos = vertexPos; Lines = new Transient<RenderData>(GrowLines); AddDownstream(Lines); }

        public override string Name => "Crease " + Id;
        public override Transient<RenderData> Geometry => Lines;
        public void SetEdges(HashSet<long> edges) { Edges = edges ?? new HashSet<long>(); Invalidate(); }

        RenderData GrowLines()
        {
            var pts = new List<float>(Edges.Count * 6);
            foreach (long key in Edges)
            {
                int a = (int)(key >> 32), b = (int)(key & 0xFFFFFFFFL);
                var pa = _pos(a); var pb = _pos(b);
                pts.Add(pa.x); pts.Add(pa.y); pts.Add(pa.z); pts.Add(pb.x); pts.Add(pb.y); pts.Add(pb.z);
            }
            return new RenderData { Kind = RenderKind.Lines, Segments = pts.ToArray() };
        }
    }
}
