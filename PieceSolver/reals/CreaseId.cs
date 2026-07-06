using System;

namespace PieceSolver
{
    // Zero-cost handle identifying a Crease by its unordered piece pair {A,B}. Canonical A = min. Mirrors
    // PieceId; the key a Crease Real lives under in Doc.Creases.
    public readonly struct CreaseId : IEquatable<CreaseId>
    {
        public readonly int A, B;
        public CreaseId(int a, int b) { if (a <= b) { A = a; B = b; } else { A = b; B = a; } }
        public long Key => ((long)A << 32) | (uint)B;
        public bool Equals(CreaseId o) => A == o.A && B == o.B;
        public override bool Equals(object o) => o is CreaseId c && Equals(c);
        public override int GetHashCode() => (int)(Key ^ (Key >> 32));
        public static bool operator ==(CreaseId x, CreaseId y) => x.Equals(y);
        public static bool operator !=(CreaseId x, CreaseId y) => !x.Equals(y);
        public override string ToString() => A + "|" + B;
        public static string Name(int count) => $"{count} {(count == 1 ? "Crease" : "Creases")}";
    }
}
