using System;
using System.Collections.Generic;
using Brassfall.Core;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>Hands and gun in front of the camera, and the zoom. Normally your own; after you die, those of the friend whose eyes you look through.</summary>
    public sealed class FirstPerson : MonoBehaviour
    {
        public Shooter Shooter; public Camera Camera; readonly List<ViewModel> guns = new(); Fighter who; SoldierRig body; Func<Throwable, Transform> grenades; string missing;
        /// <summary>Hides hands and gun, for example while you fall.</summary>
        public bool Hidden { get => hidden; set { hidden = value; Refresh(); } }
        bool hidden; Shooter own, hooked; ViewModel leaving;
        public ViewModel Current { get; private set; }
        public bool Scoped => Current != null && !hidden && Current.Scoped;

        void Awake() => own = Shooter;
        void Start() { if (hooked == null) Through(null); }

        /// <summary>Looks out of this fighter's eyes, with that fighter's hands and gun. Null is the player at this computer.</summary>
        public void Through(Fighter f, SoldierRig rig = null, Func<Throwable, Transform> throwables = null)
        {
            leaving = null; Current = null; who = f; body = rig; grenades = throwables;
            if (own == null) own = Shooter; if (hooked != null) { hooked.Changed -= Refresh; hooked.Fired -= Fired; }
            hooked = Shooter = f != null ? f.Shooter : own; hooked.Changed += Refresh; hooked.Fired += Fired; foreach (var g in guns) Hand(g); Refresh();
        }
        void Hand(ViewModel g) { g.Follow(hooked, who); g.Owner = body; g.Grenades = grenades; }
        /// <summary>This gun in these hands. The first time it has to be loaded, and until then the hands stay down.</summary>
        ViewModel Held(string id)
        {
            foreach (var g in guns) if (g.WeaponId == id) return g; var made = GunStore.Get(id, false); if (made == null) { missing = id; return null; }
            var v = Instantiate(made, transform).GetComponent<ViewModel>(); v.name = id; v.Player = own.GetComponent<LocalPlayer>(); v.Effects = own.Effects; Hand(v); guns.Add(v); return v;
        }
        void OnDestroy() { if (hooked != null) { hooked.Changed -= Refresh; hooked.Fired -= Fired; } }
        void Fired() { if (Current != null && !hidden) Current.Fire(); }

        void Refresh()
        {
            // The old gun goes down first, then the new one comes up.
            string id = Shooter.Info.Id; if (leaving != null && (leaving.WeaponId == id || Shooter.Swap01 < 0.62f)) { leaving.Leaving = false; leaving = null; } if (leaving == null && Current != null && Current.WeaponId != id && Shooter.Swap01 > 0.62f && !hidden) { leaving = Current; leaving.Leaving = true; } missing = null; if (leaving != null) { GunStore.Want(id, false); id = leaving.WeaponId; } Current = null; if (GunRig.Of(id) != null) Held(id);
            foreach (var g in guns) { bool on = !hidden && g.WeaponId == id; if (g.gameObject.activeSelf != on) g.gameObject.SetActive(on); if (g.WeaponId == id) Current = g; }
        }
        void LateUpdate()
        {
            if (leaving != null && Shooter.Swap01 < 0.62f || missing != null && GunStore.Get(missing, false) != null) Refresh();
            float zoom = hidden ? 1f : Mathf.Lerp(1f, Shooter.Info.Zoom, Mathf.SmoothStep(0f, 1f, Shooter.Aim01)), half = Mathf.Tan(GameOptions.FieldOfView * 0.5f * Mathf.Deg2Rad) / zoom;
            Camera.fieldOfView = 2f * Mathf.Atan(half) * Mathf.Rad2Deg;
        }
    }
}
