using UnityEngine;

namespace AzureDreamsReimagined
{
    internal sealed class TownWindmillRotor : MonoBehaviour
    {
        [SerializeField] private float _degreesPerSecond = 22f;
        private string _questWordKey;
        private int _questMask;
        private Quaternion _initialRotation;
        private bool _wasRotating;
        private float _currentSpeed;
        private float _nextFlagCheck;
        private bool _questComplete;

        internal void Initialize(int completionFlag)
        {
            // Same persistent bitmap used by IsaacStory; cache the key to avoid
            // building strings or allocating a flag backend in the animation loop.
            _questWordKey = "retail_flag_word_" + completionFlag / 32;
            _questMask = 1 << (completionFlag % 32);
            _initialRotation = transform.localRotation;
            _currentSpeed = 0f;
            _nextFlagCheck = 0f;
        }

        private void Update()
        {
            if (_questWordKey == null) return;
            float now = Time.unscaledTime;
            if (now >= _nextFlagCheck)
            {
                _nextFlagCheck = now + 0.5f;
                _questComplete = (TownSaveVariables.GetInt(_questWordKey) & _questMask) != 0;
            }
            if (!_questComplete)
            {
                if (_wasRotating) transform.localRotation = _initialRotation;
                _wasRotating = false;
                _currentSpeed = 0f;
                return;
            }
            if (!Rendering.ActorVisualBudget.IsVisible(new Bounds(transform.position, Vector3.one * 6f))) return;
            _wasRotating = true;
            float targetSpeed = _degreesPerSecond;
            if (AssetMode.IsReimagined)
                targetSpeed *= 1f + 0.12f * Mathf.Sin(Time.time * 0.45f);
            _currentSpeed = AssetMode.IsReimagined
                ? Mathf.MoveTowards(_currentSpeed, targetSpeed, _degreesPerSecond * 0.65f * Time.deltaTime)
                : _degreesPerSecond;
            // The front faces +Z: its top blade moves toward -X (screen-right
            // when viewed from that side), therefore clockwise.
            transform.Rotate(0f, 0f, _currentSpeed * Time.deltaTime, Space.Self);
        }
    }
}
