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

        internal void Initialize(int completionFlag)
        {
            // Same persistent bitmap used by IsaacStory; cache the key to avoid
            // building strings or allocating a flag backend in the animation loop.
            _questWordKey = "ad_town_retail_flag_word_" + completionFlag / 32;
            _questMask = 1 << (completionFlag % 32);
            _initialRotation = transform.localRotation;
        }

        private void Update()
        {
            if (_questWordKey == null) return;
            if ((PlayerPrefs.GetInt(_questWordKey, 0) & _questMask) == 0)
            {
                if (_wasRotating) transform.localRotation = _initialRotation;
                _wasRotating = false;
                return;
            }
            _wasRotating = true;
            // The front faces +Z: its top blade moves toward -X (screen-right
            // when viewed from that side), therefore clockwise.
            transform.Rotate(0f, 0f, _degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
