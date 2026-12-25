using System;
using GHPC.Weapons;
using GHPC.Weaponry;
using GHPC.Equipment;
using GHPC.Utility;
using HarmonyLib;
using UnityEngine;

namespace Kare.Trio
{
    internal static class ScreenRound
    {
        internal static void Fired(AmmoType round, LiveRound shot)
        {
            if (round != null && round.Name == "3D3 Smoke" && shot)
                shot.Destroyed += Screen;
        }
        static void Screen(LiveRound shot, Vector3 point)
        {
            shot.Destroyed -= Screen;
            if (!shot.Shooter || !ObjectPoolManager.Instance)
                return;
            var m = shot.Shooter.GetComponentInChildren<VehicleSmokeManager>(true);
            if (!m || !m.PoolObject)
                return;
            var obj = ObjectPoolManager.Instance.Get(m.PoolObject);
            if (!obj)
                return;
            try
            {
                var grenade = obj.GetComponent<Grenade>();
                obj.transform.position = point;
                if (grenade.RigidBody)
                    grenade.RigidBody.position = point;
                AccessTools.Method(typeof(Grenade), "Explode").Invoke(grenade, null);
            }
            finally { ObjectPoolManager.Instance.Release(m.PoolObject, obj); }
        }
    }
}
