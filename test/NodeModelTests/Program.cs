using System;
using PieceSolver;

namespace NodeModelTests
{
    // A test-local Real (CreaseOverlay is slated for deletion, so don't lean on it).
    sealed class FakeReal : Real
    {
        public override string Name => "Fake";
    }

    static class Program
    {
        static void Assert(bool cond, string msg)
        {
            if (!cond) throw new Exception("FAIL: " + msg);
        }

        static int Main()
        {
            try
            {
                GrownGrowsOnReadCachesRegrows();
                SupplyCascadesDownstream();
                RealInvalidateCascades();
                IdempotentShortCircuitAndDiamondTerminates();
                CreaseIdCanonicalAndEquates();
                CreaseLinesGrowFromEdges();
                CreaseReconcileViaDocParksRehydrates();

                Console.WriteLine("ALL PASS");
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
                return 1;
            }
        }

        // Grown grows-on-read + caches + regrows after Rot.
        static void GrownGrowsOnReadCachesRegrows()
        {
            var grows = 0;
            var t = new Transient<int>(() => { grows++; return 7; });

            Assert(t.Value == 7 && grows == 1, "grown grows once on first read -> 7");
            Assert(t.Value == 7 && grows == 1, "grown caches: second read does not regrow");

            t.Rot();
            Assert(t.Value == 7 && grows == 2, "grown regrows after Rot");
        }

        // Supply cascades a rot downstream; the supplier itself ends fresh.
        static void SupplyCascadesDownstream()
        {
            var up = new Transient<int>();             // SUPPLIED
            var down = new Transient<int>(() => 0);     // GROWN
            up.AddDownstream(down);

            _ = down.Value;                              // down now fresh
            Assert(down.IsFresh, "precondition: down is fresh after read");

            up.Supply(5);
            Assert(down.IsStale, "Supply rotted the downstream");
            Assert(up.IsFresh, "Supply left the supplier fresh");
        }

        // Real.Invalidate flows a rot to its downstreams.
        static void RealInvalidateCascades()
        {
            var r = new FakeReal();
            var d = new Transient<int>(() => 0);
            r.AddDownstream(d);

            _ = d.Value;                                // d now fresh
            Assert(d.IsFresh, "precondition: d is fresh after read");

            r.Invalidate();
            Assert(d.IsStale, "Real.Invalidate rotted the downstream");
        }

        // Idempotent short-circuit + a DAG diamond terminates (no re-flood / infinite loop).
        //   root(Real) -> A, root -> B, A -> D, B -> D
        static void IdempotentShortCircuitAndDiamondTerminates()
        {
            var root = new FakeReal();
            var a = new Transient<int>(() => 1);
            var b = new Transient<int>(() => 2);
            var d = new Transient<int>(() => 3);

            root.AddDownstream(a);
            root.AddDownstream(b);
            a.AddDownstream(d);
            b.AddDownstream(d);

            // Freshen the whole sub-DAG by reading.
            _ = a.Value; _ = b.Value; _ = d.Value;
            Assert(a.IsFresh && b.IsFresh && d.IsFresh, "precondition: diamond all fresh");

            root.Invalidate();                          // floods A, B, and D (twice via the diamond)
            Assert(a.IsStale && b.IsStale, "diamond: A and B rotted");
            Assert(d.IsStale, "diamond: D rotted (reached via both arms, terminates)");

            // Re-rotting an already-stale node is a harmless no-op.
            d.Rot();
            Assert(d.IsStale, "Rot on an already-stale node is a no-op");
        }

        static void CreaseIdCanonicalAndEquates()
        {
            var x = new CreaseId(5, 2); var y = new CreaseId(2, 5);
            Assert(x.A == 2 && x.B == 5, "canonical A=min");
            Assert(x == y && x.GetHashCode() == y.GetHashCode(), "order-independent equality+hash");
            Assert(new CreaseId(2, 5) != new CreaseId(2, 6), "distinct pairs differ");
            Assert(CreaseId.Name(1) == "1 Crease" && CreaseId.Name(3) == "3 Creases", "plural name");
        }

        static void CreaseLinesGrowFromEdges()
        {
            (float, float, float) Pos(int i) => (i, 0f, 0f);
            var c = new Crease(new CreaseId(0, 1), Pos);
            c.SetEdges(new System.Collections.Generic.HashSet<long> { ((long)2 << 32) | (uint)3 });
            var rd = c.Lines.Value;
            Assert(rd.Segments.Length == 6 && rd.Segments[0] == 2f && rd.Segments[3] == 3f, "one edge -> endpoints x=2,3");
            c.SetEdges(new System.Collections.Generic.HashSet<long>());
            Assert(c.Lines.Value.Segments.Length == 0, "cleared -> empty after regrow");
        }

        static void CreaseReconcileViaDocParksRehydrates()
        {
            var M = new Plankton.PlanktonMesh();
            for (int x = 0; x <= 2; x++) for (int y = 0; y <= 1; y++) M.Vertices.Add(x, y, 0);   // 3x2 grid
            int V(int x, int y) => x * 2 + y;
            M.Faces.AddFace(V(0, 0), V(1, 0), V(1, 1), V(0, 1));   // face 0 (left)
            M.Faces.AddFace(V(1, 0), V(2, 0), V(2, 1), V(1, 1));   // face 1 (right)
            var pat = new Pattern(M, null);
            var doc = new Doc(); doc.Rebind(pat);

            pat.PieceMap = new int[] { 0, 1 }; Crease.Reconcile(doc);
            Assert(doc.Creases.ContainsKey(new CreaseId(0, 1)) && doc.Creases[new CreaseId(0, 1)].Active, "seam {0,1} minted, active");
            var c01 = doc.Creases[new CreaseId(0, 1)];
            int edges0 = c01.Edges.Count; c01.Lines.Value.ToString();   // grow Lines so the SetEquals guard is observable

            pat.PieceMap = new int[] { 0, 0 }; Crease.Reconcile(doc);   // merged -> no seam
            Assert(!doc.Creases[new CreaseId(0, 1)].Active && ReferenceEquals(doc.Creases[new CreaseId(0, 1)], c01), "parked, SAME object");

            pat.PieceMap = new int[] { 0, 1 }; Crease.Reconcile(doc);   // back
            Assert(doc.Creases[new CreaseId(0, 1)].Active && ReferenceEquals(doc.Creases[new CreaseId(0, 1)], c01), "rehydrated SAME object");

            Crease.Reconcile(doc);   // no partition change
            Assert(c01.Lines.Peek(out _), "SetEquals guard: unchanged seam did NOT re-grow its Lines");
        }
    }
}
