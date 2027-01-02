using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Light given off by an effect that stays in the world (wall of fire, sacred circle, Salamander...).
    /// Read by TowerGameController.SpellGlows.cs; no Unity Light and no Update of its own.</summary>
    internal sealed class SpellGlow : MonoBehaviour
    {
        internal static readonly List<SpellGlow> Active = new();
        internal Color Color;
        internal float Power, Radius, Height, Flicker;

        internal static SpellGlow Attach(GameObject target, Color color, float power, float radius, float height = .35f, float flicker = 0f)
        {
            if (!target.TryGetComponent<SpellGlow>(out var glow)) glow = target.AddComponent<SpellGlow>();
            glow.Color = color;
            glow.Power = power;
            glow.Radius = radius;
            glow.Height = height;
            glow.Flicker = flicker;
            return glow;
        }

        internal Vector3 Centre => transform.position + Vector3.up * Height;

        internal float Level
        {
            get
            {
                if (Flicker <= 0f) return Power;
                float t = Time.time + transform.position.x * 1.7f + transform.position.z * 2.3f;
                return Power * (1f + Flicker * (.6f * Mathf.Sin(t * 11f) + .4f * Mathf.Sin(t * 17.3f)));
            }
        }

        private void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        private void OnDisable() => Active.Remove(this);
    }
}
