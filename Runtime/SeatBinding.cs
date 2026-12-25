using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GHPC.Weapons;
using GHPC.Weaponry;
using UnityEngine;
using DC = GHPC.Equipment.DestructibleComponent;
using Rack = GHPC.Weapons.AmmoRack;

namespace Kare.Trio
{
    internal sealed partial class GameHitBinding
    {
        MainMagazine magazine;
        readonly List<Seat> seats = new List<Seat>();
        sealed class Seat
        {
            internal Rack rack;
            internal int index;
            internal Channel round;
            internal MeshRenderer body;
            AmmoStoredVisual current;
            bool initialized;
            internal Vector3 roundCenter;
            // In GHPC a cluster tests distance between the FlammableItems, not
            // just between their colliders. Keep the inert, masked model roots
            // in their own slots and put the live fire sources at OUR centers.
            static void Follow(Channel ch, Transform root, MeshRenderer art, Vector3 center)
            {
                var item = ch.target;
                if (!item || !root)
                    return;
                // A freshly restowed component sets its own collider in Start.
                // Restore this slot's collision reference once that has happened.
                if (item.ComponentCollision != ch.hit)
                    item.ComponentCollision = ch.hit;
                Vector3 delta = art.transform.TransformPoint(center) - item.transform.position;
                if (delta.sqrMagnitude > 1e-8f)
                    root.position += delta;
            }
            internal void Align()
            {
                if (!current)
                    return;
                Follow(round, current.transform, body, roundCenter);

            }
            internal void Bind()
            {
                if (!rack)
                    return;
                var slot = rack.VisualSlots[index];
                AmmoStoredVisual next = null;
                for (int i = 0; slot && i < slot.childCount; i++)
                {
                    var v = slot.GetChild(i).GetComponent<AmmoStoredVisual>();
                    if (v && !v.Hidden && v.AmmoType != null)
                    {
                        next = v;
                        break;
                    }
                }
                if (initialized && ReferenceEquals(current, next))
                    return;
                current = next;
                initialized = true;
                DC cartridge = null;
                if (next)
                {
                    var hits = next.GetComponentsInChildren<DC>(true);
                    cartridge = hits.FirstOrDefault(h => h.name.IndexOf("propellant", StringComparison.OrdinalIgnoreCase) >= 0) ?? hits.FirstOrDefault();
                    if (!cartridge)
                        throw new InvalidDataException("Missing live round in " + rack.name + " #" + index);
                }
                round.Connect(cartridge);
                body.gameObject.SetActive(next != null);
                Align();
            }
        }
        bool reviewing;
        void Review(LoadoutSnapshot pose)
        {
            // A saved review can come from an older rack layout. Missing
            // entries are empty, never index them using a different capacity.
            var rows = pose.AllVisibleRounds;
            int k = 0;
            for (int r = 0; r < magazine.Plan.Slots.Length; r++)
            {
                var row = r < rows.Length ? rows[r] : null;
                for (int i = 0; i < magazine.Plan.Slots[r].Length; i++)
                {
                    var s = seats[k++];
                    s.body.gameObject.SetActive(row != null && i < row.Length && row[i].AmmoVisualModel != null);
                }
            }
            reviewing = true;
        }
        void EndReview()
        {
            if (!reviewing || GHPC.AarController.InAar)
                return;
            foreach (var seat in seats)
                seat.body.gameObject.SetActive(seat.round.target != null);
            reviewing = false;
        }
        void BindSeats()
        {
            for (int r = 0; r < magazine.Plan.Slots.Length; r++)
            {
                var rack = magazine.Racks[r];
                var names = magazine.Plan.Slots[r];
                if (rack.VisualSlots.Count != names.Length)
                    throw new InvalidDataException(rack.name);
                for (int i = 0; i < names.Length; i++)
                {
                    var body = view.InteriorArt[names[i]];
                    var seat = new Seat
                    {
                        rack = rack,
                        index = i,
                        round = MeshZone(body, true),
                        roundCenter = body.sharedMesh.bounds.center,
                        body = body.GetComponent<MeshRenderer>()
                    };
                    seats.Add(seat);
                    seat.Bind();
                }
                rack.AmmoSetupChanged += StockChanged;
            }
            magazine.Review += Review;
        }
        void StockChanged()
        {
            // Update on the same inventory event as GHPC. This also covers
            // restow, ignition, empty loads and losing a selected round.
            foreach (var seat in seats)
                seat.Bind();
        }
        void ReleaseSeats()
        {
            if (magazine)
                magazine.Review -= Review;
            if (magazine && magazine.Racks != null)
                foreach (var rack in magazine.Racks)
                    if (rack)
                        rack.AmmoSetupChanged -= StockChanged;
            seats.Clear();
        }
    }
}
