using System;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// People and monsters whose redesigned sheet is still being downloaded or decoded (browser and phones). Their
    /// original sprite used to stand in meanwhile; now they are not drawn until the sheet is ready, and doors keep the
    /// screen black a little longer for those about to be seen (TowerGameController.DoorTransition). Never used for
    /// enemies: in the Tower the original sprite is better than an invisible monster.
    /// </summary>
    internal static class StreamedArtWait
    {
        private const float MaxHiddenSeconds = 4f; // on screen: after this the original sprite is better than nobody

        private sealed class Entry
        {
            public Component View;
            public Renderer Renderer;
            public Func<bool> Missing;
            public float Seconds;
        }

        private static readonly List<Entry> Entries = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() => Entries.Clear();

        /// <summary>Hides the renderer while <paramref name="missing"/> says so. A view has one entry; a new call replaces it.</summary>
        internal static void Begin(Component view, Renderer renderer, Func<bool> missing)
        {
            End(view);
            if (!StreamedTextures.Async || !AssetMode.IsReimagined || !view || !renderer || !missing()) return;
            renderer.forceRenderingOff = true;
            Entries.Add(new Entry { View = view, Renderer = renderer, Missing = missing });
        }

        internal static void End(Component view)
        {
            for (int i = Entries.Count - 1; i >= 0; i--)
                if (Entries[i].View == view) Remove(i);
        }

        /// <summary>Once per frame, after the views took the art that has just arrived.</summary>
        internal static void Tick()
        {
            for (int i = Entries.Count - 1; i >= 0; i--)
            {
                var entry = Entries[i];
                if (entry.View && entry.Renderer)
                {
                    if (!LoadingWorkBudget.Covered && Visible(entry)) entry.Seconds += Mathf.Min(Time.unscaledDeltaTime, .1f);
                    if (entry.Seconds < MaxHiddenSeconds && AssetMode.IsReimagined && entry.Missing()) continue;
                }
                Remove(i);
            }
        }

        /// <summary>True while someone on screen, or this close to the point, is still waiting.</summary>
        internal static bool Pending(Vector3 near, float radius)
        {
            foreach (var entry in Entries)
                if (entry.View && entry.Renderer && entry.View.gameObject.activeInHierarchy &&
                    ((entry.View.transform.position - near).sqrMagnitude <= radius * radius || Visible(entry))) return true;
            return false;
        }

        private static bool Visible(Entry entry) =>
            Rendering.ActorVisualBudget.IsVisible(new Bounds(entry.View.transform.position, Vector3.one * 4f));

        private static void Remove(int index)
        {
            var renderer = Entries[index].Renderer;
            if (renderer) renderer.forceRenderingOff = false;
            Entries.RemoveAt(index);
        }
    }
}
