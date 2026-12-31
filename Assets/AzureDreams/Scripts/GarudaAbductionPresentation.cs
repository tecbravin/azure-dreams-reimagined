using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>Paired lift, flight, arrival and separation; never owns game state or input.</summary>
    internal sealed class GarudaAbductionPresentation
    {
        // garuda/update_garuda_paired_move.c: launch12, ascent16, arrival8, separation8 ticks.
        internal const int LaunchTicks = 12, AscentTicks = 16, ArrivalTicks = 8, SeparationTicks = 8;
        internal const int TotalTicks = LaunchTicks + AscentTicks + ArrivalTicks + SeparationTicks;
        internal const float Duration = TotalTicks / 30f;
        private readonly Transform _carrier, _passenger;
        private readonly Vector3 _carrierFrom, _passengerFrom, _carrierTo, _passengerTo;
        private bool _takeoffSound;
        internal bool Alive => _carrier && _passenger;
        internal bool ConsumeTakeoffSound(float progress)
        {
            if (_takeoffSound || progress * TotalTicks < LaunchTicks) return false;
            _takeoffSound = true;
            return Alive;
        }

        internal GarudaAbductionPresentation(Transform carrier, Transform passenger,
            Vector3 carrierTo, Vector3 passengerTo)
        {
            _carrier = carrier; _passenger = passenger;
            _carrierFrom = carrier.position; _passengerFrom = passenger.position;
            _carrierTo = carrierTo; _passengerTo = passengerTo;
        }

        internal void Sample(float progress)
        {
            if (!Alive) return;
            float tick = Mathf.Clamp01(progress) * TotalTicks;
            // Native vertical acceleration starts at -4 and changes by -2 per tick.
            // World lift is scaled to the remake's one-unit tiles;4u is a presentation adaptation.
            const float lift = 4f, grip = .55f;
            if (tick < LaunchTicks)
            {
                float t = tick / LaunchTicks;
                float eased = AssetMode.IsReimagined ? Mathf.Sin(t * Mathf.PI * 0.5f) : t;
                _carrier.position = Vector3.Lerp(_carrierFrom, _passengerFrom + Vector3.up * grip, eased);
                _passenger.position = _passengerFrom;
            }
            else if (tick < LaunchTicks + AscentTicks)
            {
                float t = (tick - LaunchTicks) / AscentTicks;
                var paired = _passengerFrom + Vector3.up * (lift * t * t);
                _passenger.position = paired;
                _carrier.position = paired + Vector3.up * grip;
            }
            else if (tick < LaunchTicks + AscentTicks + ArrivalTicks)
            {
                float t = (tick - LaunchTicks - AscentTicks) / ArrivalTicks;
                float drop = AssetMode.IsReimagined ? Mathf.SmoothStep(0f, 1f, t) : t;
                _passenger.position = _passengerTo + Vector3.up * (lift * (1f - drop));
                _carrier.position = _passenger.position + Vector3.up * (grip * (1f - drop));
            }
            else
            {
                float t = (tick - LaunchTicks - AscentTicks - ArrivalTicks) / SeparationTicks;
                float eased = AssetMode.IsReimagined ? Mathf.SmoothStep(0f, 1f, t) : t;
                _passenger.position = _passengerTo;
                _carrier.position = Vector3.Lerp(_passengerTo, _carrierTo, eased);
            }
        }

        internal void Cancel()
        {
            if (_carrier) _carrier.position = _carrierFrom;
            if (_passenger) _passenger.position = _passengerFrom;
        }
    }
}
