using UnityEngine;

namespace AzureDreamsReimagined.Rendering
{
    /// <summary>Invalidates an actor's cached visual list when a sprite object is toggled or reparented.</summary>
    [DisallowMultipleComponent]
    internal sealed class ActorHierarchyDirtyRelay : MonoBehaviour
    {
        private ActorSpriteDepth _owner;

        private void Awake() => ResolveOwner();

        private void OnEnable() => NotifyOwner();

        private void OnDisable() => NotifyOwner();

        private void OnTransformParentChanged() => NotifyOwner();

        private void ResolveOwner()
        {
            _owner = GetComponentInParent<ActorSpriteDepth>(true);
        }

        private void NotifyOwner()
        {
            var current = GetComponentInParent<ActorSpriteDepth>(true);
            if (_owner && _owner != current) _owner.MarkHierarchyDirty();
            _owner = current;
            if (_owner) _owner.MarkHierarchyDirty();
        }
    }
}
