using UnityEngine;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Presentation only. The controller owns logical/root positions and the
    /// shared turn clock. Authored Animators receive locomotion parameters;
    /// static demo meshes use a small procedural walk, not retail PS1 clips.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ActorLocomotionView : MonoBehaviour
    {
        private static readonly int Speed = Animator.StringToHash("Speed");
        private static readonly int IsWalking = Animator.StringToHash("IsWalking");
        private static readonly int IsRunning = Animator.StringToHash("IsRunning");
        private Animator _animator;
        private CameraFacingSprite[] _monsterBillboards;
        private MonsterTurnSpriteView _monsterSprite;
        private Transform _visual;
        private KohSpriteView _kohSprite;
        private KewneSpriteView _kewneSprite;
        private NicoSpriteView _nicoSprite;
        private SilverSpriteView _silverSprite;
        private TownCharacterSpriteView _townCharacterSprite;
        private TownHumanoidView _townHumanoid;
        private RetailTownResidentSpriteView _retailTownSprite;
        private bool _criticalHit;
        private Vector3 _walkOffset, _hitDirection;
        private float _hitStartedAt = float.NegativeInfinity;
        private bool _shocked;
        internal const float HitDuration = 0.22f;
        internal float HitProgress => Mathf.Clamp01((Time.time - _hitStartedAt) / HitDuration);
        internal Vector3 HitOffset
        {
            get
            {
                float progress = HitProgress;
                if (progress >= 1f) return Vector3.zero;
                float amount = Mathf.Sin(Mathf.Sqrt(progress) * Mathf.PI);
                if (_shocked)
                    return (_hitDirection * (0.065f * Mathf.Sin(progress * 8f * Mathf.PI)) + Vector3.up * 0.06f) * amount;
                if (_criticalHit) return (_hitDirection * .32f + Vector3.up * .085f) * amount;
                return (_hitDirection * 0.17f + Vector3.up * 0.035f) * amount;
            }
        }

        internal void PresentHit(Vector3 away, bool shock = false, bool critical = false)
        {
            if (!critical && (_criticalHit || (!shock && _shocked)) && HitProgress < 1f) return;
            _criticalHit = critical;
            away.y = 0f;
            _hitDirection = away.sqrMagnitude > 0.0001f ? away.normalized : -transform.forward;
            _shocked = shock;
            _hitStartedAt = Time.time;
        }
        private bool _hasSpeed, _hasWalking, _hasRunning, _billboard, _initialized;
        public bool IsMoving { get; private set; }
        /// <summary>Stands in for the actor's own hidden sprite while it is a frog.</summary>
        internal MonsterTurnSpriteView FrogSprite;
        /// <summary>Stands in for Manoeva's own hidden sprite while transformed into another monster.</summary>
        internal MonsterTurnSpriteView CopiedSprite;
        internal KewneSpriteView CopiedKewne;

        // Keep the gait through short turn boundaries without extending the actual movement.
        private float _lastPartyStep = -1f;
        private float _partyStrideStart;
        internal bool PartyWalking => Time.time - _lastPartyStep < .11f;
        internal float PartyStride => Mathf.Repeat((Time.time - _partyStrideStart) / .55f, 1f);

        internal void PresentPartyStep(Vector3 direction, float progress, bool moving)
        {
            if (moving)
            {
                if (!PartyWalking) _partyStrideStart = Time.time;
                _lastPartyStep = Time.time;
            }
            if (direction.sqrMagnitude > 0.000001f)
            {
                if (FrogSprite) FrogSprite.FaceDirection(new Vector2(direction.x, direction.z));
                else if (CopiedSprite) CopiedSprite.FaceDirection(new Vector2(direction.x, direction.z));
                else if (CopiedKewne) CopiedKewne.PresentMovement(direction, moving);
                else if (_kewneSprite) _kewneSprite.PresentMovement(direction, moving);
                else if (_monsterSprite) _monsterSprite.FaceDirection(new Vector2(direction.x, direction.z));
            }
            Present(direction, progress, moving);
        }
        public bool IsRunningNow { get; private set; }

        public void UseRetailTownSprite(RetailTownResidentSpriteView view) => _retailTownSprite = view;

        private void Awake() => Initialize();

        private void Initialize()
        {
            if (_initialized) return;
            _initialized = true;
            var monster = GetComponentInChildren<MonsterTurnSpriteView>(true);
            if (monster) monster.BindLocomotion(this);
            _billboard = GetComponentInChildren<SpriteRenderer>() != null;
            _kohSprite = GetComponent<KohSpriteView>();
            _kewneSprite = GetComponent<KewneSpriteView>();
            _nicoSprite = GetComponent<NicoSpriteView>();
            _silverSprite = GetComponent<SilverSpriteView>();
            _townCharacterSprite = GetComponent<TownCharacterSpriteView>();
            _townHumanoid = GetComponent<TownHumanoidView>();
            _retailTownSprite = GetComponent<RetailTownResidentSpriteView>();
            if (_retailTownSprite) return;
            if (_townHumanoid) return;
            _animator = GetComponentInChildren<Animator>();
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                foreach (var parameter in _animator.parameters)
                {
                    _hasSpeed |= parameter.nameHash == Speed && parameter.type == AnimatorControllerParameterType.Float;
                    _hasWalking |= parameter.nameHash == IsWalking && parameter.type == AnimatorControllerParameterType.Bool;
                    _hasRunning |= parameter.nameHash == IsRunning && parameter.type == AnimatorControllerParameterType.Bool;
                }
                return; // Preserve authored hierarchy/animation bindings.
            }

            int childCount = transform.childCount;
            _visual = new GameObject("Locomotion Visual").transform;
            _visual.SetParent(transform, false);
            for (int i = 0; i < childCount; i++)
                transform.GetChild(0).SetParent(_visual, true);

            // A primitive actor has its mesh on the logical root. Mirror just
            // its rendering under the visual pivot; leave the collider in place.
            var filter = GetComponent<MeshFilter>();
            var renderer = GetComponent<MeshRenderer>();
            if (filter != null && renderer != null && renderer.enabled)
            {
                var mesh = new GameObject("Static Actor Mesh");
                mesh.transform.SetParent(_visual, false);
                mesh.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var copy = mesh.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                copy.shadowCastingMode = renderer.shadowCastingMode;
                copy.receiveShadows = renderer.receiveShadows;
                renderer.enabled = false;
            }
        }

        internal void EnableMonsterFacing()
        {
            // The extracted fallback monsters put their texture on a quad named Sprite.
            foreach (var mesh in GetComponentsInChildren<MeshRenderer>())
                if (mesh.gameObject.name == "Sprite" && !mesh.TryGetComponent<CameraFacingSprite>(out _))
                    mesh.gameObject.AddComponent<CameraFacingSprite>();

            foreach (var sprite in GetComponentsInChildren<SpriteRenderer>())
                if (!sprite.TryGetComponent<CameraFacingSprite>(out _))
                    sprite.gameObject.AddComponent<CameraFacingSprite>();

            _monsterBillboards = GetComponentsInChildren<CameraFacingSprite>();
            _monsterSprite = GetComponentInChildren<MonsterTurnSpriteView>();
            if (_monsterSprite) _monsterSprite.BindLocomotion(this);
            _billboard |= _monsterBillboards.Length > 0;
        }

        internal void FaceMonster(Vector3 direction)
        {
            if (_monsterBillboards == null) return;
            foreach (var billboard in _monsterBillboards) billboard.FaceMonster(direction);
        }

        public void Present(Vector3 direction, float cycle, bool moving) => Present(direction, cycle, moving, false);

        public void Present(Vector3 direction, float cycle, bool moving, bool running)
        {
            Initialize();
            // Story residents can acquire a dedicated view after their shared
            // source prefab has been spawned (Silver is one such resident).
            if (!_silverSprite) _silverSprite = GetComponent<SilverSpriteView>();
            if (!_townHumanoid) _townHumanoid = GetComponent<TownHumanoidView>();
            IsMoving = moving;
            IsRunningNow = moving && running;
            direction.y = 0f;
            if (FrogSprite) FrogSprite.PresentMovement(direction, cycle, moving, running);
            else if (CopiedSprite) CopiedSprite.PresentMovement(direction, cycle, moving, running);
            else if (CopiedKewne) CopiedKewne.PresentMovement(direction, moving);
            else if (_kewneSprite) _kewneSprite.PresentMovement(direction, moving);
            if (_retailTownSprite)
            {
                _retailTownSprite.Present(direction, moving, IsRunningNow, cycle);
                return;
            }
            if (_townHumanoid)
            {
                _townHumanoid.Present(direction, cycle, moving);
                return;
            }
            if (_monsterSprite) _monsterSprite.PresentMovement(direction, cycle, moving);
            if (_nicoSprite) _nicoSprite.PresentMovement(direction, moving);
            if (_silverSprite) _silverSprite.PresentMovement(direction, moving);
            if (_townCharacterSprite) _townCharacterSprite.PresentMovement(direction, moving);
            if (moving && direction.sqrMagnitude > 0.000001f)
            {
                if (_billboard) FaceMonster(direction);
                else transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            }
            if (_animator != null && _animator.runtimeAnimatorController != null)
            {
                if (_hasSpeed) _animator.SetFloat(Speed, IsRunningNow ? 2f : moving ? 1f : 0f);
                if (_hasRunning) _animator.SetBool(IsRunning, IsRunningNow);
                if (_hasWalking) _animator.SetBool(IsWalking, moving && (!_hasRunning || !IsRunningNow));
            }
            if (_visual == null) return;
            bool proceduralRun = IsRunningNow && (!_kohSprite || !_kohSprite.HasRetailRun);
            // Koh's own sprite plays a complete walk cycle; the generic per-tile bob and roll on top of it
            // (one bump per 0.16s step) made him shake while walking in the tower.
            bool ownGait = _kohSprite && !proceduralRun;
            float step = moving && !_monsterSprite && !ownGait && (!IsRunningNow || proceduralRun) ? Mathf.Sin(cycle * Mathf.PI * 2f) : 0f;
            _walkOffsetTarget = Vector3.up * (Mathf.Abs(step) * (proceduralRun ? 0.085f : 0.05f));
            _walkRotationTarget = Quaternion.Euler(proceduralRun ? 10f : 0f, 0f, step * (proceduralRun ? 5f : 3f));
        }

        private Vector3 _walkOffsetTarget;
        private Quaternion _walkRotationTarget = Quaternion.identity;

        private void LateUpdate()
        {
            if (!_visual) return;
            float blend = 1f - Mathf.Exp(-20f * Time.deltaTime);
            _walkOffset = Vector3.Lerp(_walkOffset, _walkOffsetTarget, blend);
            _visual.localRotation = Quaternion.Slerp(_visual.localRotation, _walkRotationTarget, blend);
            _visual.localPosition = _walkOffset + (_kewneSprite ? Vector3.zero : transform.InverseTransformVector(HitOffset));
        }

        private void OnDisable()
        {
            _hitStartedAt = float.NegativeInfinity;
            _walkOffset = _walkOffsetTarget = Vector3.zero;
            _walkRotationTarget = Quaternion.identity;
            IsMoving = false;
            IsRunningNow = false;
            if (_monsterSprite) _monsterSprite.PresentMovement(Vector3.zero, 0f, false);
            if (_visual == null) return;
            _visual.localPosition = Vector3.zero;
            _visual.localRotation = Quaternion.identity;
        }
    }
}
