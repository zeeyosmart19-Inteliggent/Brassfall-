using System;
using Brassfall.Core;
using UnityEngine;

namespace Brassfall.Characters
{
    /// <summary>Shows the gun the player holds and sets the zoom. One view model per gun waits, switched off, under the camera.</summary>
    public sealed class FirstPerson : MonoBehaviour
    {
        public Shooter Shooter; public Camera Camera; public ViewModel[] Guns = Array.Empty<ViewModel>();
        /// <summary>Hides hands and gun, for example while dead or in the menu.</summary>
        public bool Hidden { get => hidden; set { hidden = value; Refresh(); } }
        bool hidden;
        public ViewModel Current { get; private set; }
        public bool Scoped => Current != null && !hidden && Current.Scoped;

        void Start() { Shooter.Changed += Refresh; Refresh(); }
        void Refresh()
        {
            Current = null; string id = Shooter.Info.Id;
            foreach (var g in Guns) { bool on = !hidden && g.WeaponId == id; if (g.gameObject.activeSelf != on) g.gameObject.SetActive(on); if (g.WeaponId == id) Current = g; }
        }
        void LateUpdate()
        {
            float zoom = hidden ? 1f : Mathf.Lerp(1f, Shooter.Info.Zoom, Mathf.SmoothStep(0f, 1f, Shooter.Aim01)), half = Mathf.Tan(GameOptions.FieldOfView * 0.5f * Mathf.Deg2Rad) / zoom;
            Camera.fieldOfView = 2f * Mathf.Atan(half) * Mathf.Rad2Deg;
        }
    }
}
