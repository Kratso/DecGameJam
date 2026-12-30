using System.Collections.Generic;
using UnityEngine;

namespace HumanosVsPalomas
{
    enum Errand { Paper, Post, Bench, Window, Stroll, Leave, Rack }

    /// <summary>A ticket is issued on arrival at the back, never from across the square.</summary>
    sealed class ErrandLine
    {
        const float Gap = 1.24f;
        readonly List<Walker> customers = new(4);
        readonly int capacity;
        uint issued;

        public readonly Errand Kind;
        public Errands Destination => Kind switch
        {
            Errand.Paper => Errands.Paper,
            Errand.Post => Errands.Post,
            Errand.Bench => Errands.Bench,
            Errand.Window => Errands.Window,
            _ => Errands.None
        };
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

        /// <summary>Metres to the lane, from the counter to where the neighbours join.</summary>
        public float Distance(Vector3 point, bool includeTail = false)
        {
            // A walker that just reached the entrance can still have a customer join behind it.
            var back = Entrance - Slot(0) - (includeTail ? Face * Gap : Vector3.zero);
            float t = Mathf.Clamp01(Vector3.Dot(point - Slot(0), back) / back.sqrMagnitude);
            return Vector3.Distance(point, Slot(0) + back * t);
        }

        /// <summary>
        /// Where the next customer joins. A neighbour has its place from the moment it reaches the entrance, so
        /// this can be well behind the free slot. Standing in that gap would stop the neighbour on its way up.
        /// </summary>
        public Vector3 Tail
        {
            get
            {
                var place = Slot(Count);
                if (Count == 0)
                    return place;
                float late = Gap - Vector3.Dot(customers[Count - 1].Position - place, Face);
                return late > 0 ? place - Face * late : place;
            }
        }

        /// <summary>Whether the last customer is physically ahead of this point.</summary>
        public bool Behind(Vector3 point) =>
            Count == 0 || Vector3.Dot(customers[Count - 1].Position - point, Face) >= .85f;

        public bool HasRoom(bool inAHurry) => inAHurry ? Count == 0 : Count < capacity;

        public bool Join(Walker walker, bool inAHurry)
        {
            if (walker.Ticket != 0 || !HasRoom(inAHurry))
                return false;
            // Two arrivals can reach opposite edges of the entrance on the same frame.
            // Admit the second only once the tail is physically ahead, so they cannot swap.
            if (!Behind(walker.Position))
                return false;
            // Only the host and the holder need this number. Removing another customer
            // changes a place in line but never changes the holder's ticket.
            if (++issued == 0) ++issued;
            walker.Ticket = issued;
            customers.Add(walker);
            return true;
        }

        public void Release(Walker walker)
        {
            if (customers.Remove(walker))
                walker.Ticket = 0;
        }

        public void Clear()
        {
            foreach (var walker in customers)
                walker.Ticket = 0;
            customers.Clear();
            issued = 0;
        }
    }
}
