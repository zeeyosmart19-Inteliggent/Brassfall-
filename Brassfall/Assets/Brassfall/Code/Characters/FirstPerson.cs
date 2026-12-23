using System;
using Brassfall.Core;
using Brassfall.Sim;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>Hands and gun in front of the camera, and the zoom. Normally your own; after you die, those of the friend whose eyes you look through.</summary>
    public sealed class FirstPerson : MonoBehaviour
    {
        public Shooter Shooter; public Camera Camera; public ViewModel[] Guns = Array.Empty<ViewModel>();
        /// <summary>Hides hands and gun, for example while you fall.</summary>
        public bool Hidden { get => hidden; set { hidden = value; Refresh(); } }
        bool hidden; Shooter own, hooked; ViewModel leaving;
        public ViewModel Current { get; private set; }
        public bool Scoped => Current != null && !hidden && Current.Scoped;

        void Awake() => own = Shooter;
        void Start() { if (hooked == null) Through(null); }

        /// <summary>Looks out of this fighter's eyes, with that fighter's hands and gun. Null is the player at this computer.</summary>
        public void Through(Fighter f, SoldierRig body = null, Func<Throwable, Transform> grenades = null)
        {
            leaving = null; Current = null;
            if (own == null) own = Shooter; if (hooked != null) { hooked.Changed -= Refresh; hooked.Fired -= Fired; }
            hooked = Shooter = f != null ? f.Shooter : own; hooked.Changed += Refresh; hooked.Fired += Fired; foreach (var g in Guns) { g.Follow(hooked, f); g.Owner = body; g.Grenades = grenades; } Refresh();
        }
        void OnDestroy() { if (hooked != null) { hooked.Changed -= Refresh; hooked.Fired -= Fired; } }
        void Fired() { if (Current != null && !hidden) Current.Fire(); }

        void Refresh()
        {
            // The old gun goes down first, then the new one comes up.
            string id = Shooter.Info.Id; if (leaving != null && (leaving.WeaponId == id || Shooter.Swap01 < 0.62f)) { leaving.Leaving = false; leaving = null; } if (leaving == null && Current != null && Current.WeaponId != id && Shooter.Swap01 > 0.62f && !hidden) { leaving = Current; leaving.Leaving = true; } if (leaving != null) id = leaving.WeaponId; Current = null;
            foreach (var g in Guns) { bool on = !hidden && g.WeaponId == id; if (g.gameObject.activeSelf != on) g.gameObject.SetActive(on); if (g.WeaponId == id) Current = g; }
        }
        void LateUpdate()
        {
            if (leaving != null && Shooter.Swap01 < 0.62f) Refresh();
            float zoom = hidden ? 1f : Mathf.Lerp(1f, Shooter.Info.Zoom, Mathf.SmoothStep(0f, 1f, Shooter.Aim01)), half = Mathf.Tan(GameOptions.FieldOfView * 0.5f * Mathf.Deg2Rad) / zoom;
            Camera.fieldOfView = 2f * Mathf.Atan(half) * Mathf.Rad2Deg;
        }
    }
}
