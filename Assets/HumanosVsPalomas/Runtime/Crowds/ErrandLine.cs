using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    enum Errand { Paper, Post, Bench, Window, Stroll, Leave }

    /// <summary>A ticket is issued on arrival at the back, never from across the square.</summary>
    sealed class ErrandLine
    {
        const float Gap = 1.24f;
        readonly List<Walker> customers = new(4);
        readonly int capacity;

        public readonly Errand Kind;
        public readonly Vector3 Front, Face, Side;
        public int Count => customers.Count;
        public float Length => Gap * capacity + .36f;
        public Vector3 Entrance => Front - Face * Length;
        public Vector3 Seat => Front + Face * .73f;
        public Walker At(int place) => customers[place];
        public int Index(Walker walker) => customers.IndexOf(walker);

        public ErrandLine(Errand kind, Transform marker, int capacity)
        {
            Kind = kind;
            Front = marker.position;
            Face = marker.forward;
            Side = marker.right;
            this.capacity = capacity;
        }

        public Vector3 Slot(int place)
        {
            // Close the distance to the counter and the slot when reaching out.
            if (place == 0)
                return Front + Face * (Kind == Errand.Paper ? .41f : Kind == Errand.Post ? .30f : 0);
            float offset = Kind == Errand.Bench ? -.58f : (place % 2 == 0 ? .11f : -.09f);
            return Front - Face * (Gap * place) + Side * offset;
        }

        public Vector3 Exit(int side) => Front + Side * (side * 1.64f) - Face * .24f;

        public bool HasRoom(bool inAHurry) => inAHurry ? Count == 0 : Count < capacity;

        public bool Join(Walker walker, bool inAHurry)
        {
            if (!HasRoom(inAHurry))
                return false;
            // Two arrivals can reach opposite edges of the entrance on the same frame.
            // Admit the second only once the tail is physically ahead, so they cannot swap.
            if (Count > 0 && Vector3.Dot(customers[Count - 1].Position - walker.Position, Face) < .85f)
                return false;
            customers.Add(walker);
            return true;
        }

        public void Release(Walker walker) => customers.Remove(walker);

        public void Clear() => customers.Clear();
    }
}
