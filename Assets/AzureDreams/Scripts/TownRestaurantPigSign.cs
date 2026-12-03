using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Spin of the restaurant's pig head. advance_object_state_angle adds 0x20 of a
    /// 0x1000 turn on every 30 Hz Town update (2.8125 degrees, one turn in about 4.3 s).
    /// Positive PS1 Z rotation maps to negative Unity yaw in the Town mesh coordinates.
    /// </summary>
    public sealed class TownRestaurantPigSign : MonoBehaviour
    {
        private const float DegreesPerSecond = 0x20 * 360f / 0x1000 * 30f;

        private void Update() => transform.Rotate(0f, -DegreesPerSecond * Time.deltaTime, 0f, Space.Self);
    }
}
