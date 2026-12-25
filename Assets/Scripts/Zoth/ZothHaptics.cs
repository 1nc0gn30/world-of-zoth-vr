using UnityEngine;
using UnityEngine.XR;

namespace Zoth
{
    // =====================================================================
    // ZothHaptics — Lightweight zero-allocation Quest 3S haptic feedback.
    // =====================================================================
    public static class ZothHaptics
    {
        static InputDevice devL, devR;
        static float lastRefresh = -10f;

        static void Ensure()
        {
            if (Time.time - lastRefresh < 2.0f && devL.isValid && devR.isValid) return;
            lastRefresh = Time.time;
            devL = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            devR = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        }

        public static void PulseLeft(float amplitude, float duration)
        {
            Ensure();
            if (devL.isValid) devL.SendHapticImpulse(0u, Mathf.Clamp01(amplitude), Mathf.Clamp(duration, 0.01f, 0.5f));
        }

        public static void PulseRight(float amplitude, float duration)
        {
            Ensure();
            if (devR.isValid) devR.SendHapticImpulse(0u, Mathf.Clamp01(amplitude), Mathf.Clamp(duration, 0.01f, 0.5f));
        }

        public static void PulseBoth(float amplitude, float duration)
        {
            Ensure();
            float amp = Mathf.Clamp01(amplitude);
            float dur = Mathf.Clamp(duration, 0.01f, 0.5f);
            if (devL.isValid) devL.SendHapticImpulse(0u, amp, dur);
            if (devR.isValid) devR.SendHapticImpulse(0u, amp, dur);
        }
    }
}
