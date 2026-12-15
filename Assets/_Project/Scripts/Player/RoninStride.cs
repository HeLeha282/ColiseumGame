using UnityEngine;

namespace ColiseumGame
{
    // Шаг связан с пройденным расстоянием. Правая рука остаётся у оружия.
    public sealed class RoninStride : MonoBehaviour
    {
        private Transform left, right, arm, torso;
        private CharacterController motor;
        private float phase, stride;

        private void Awake()
        {
            motor = GetComponentInParent<CharacterController>();
            left = transform.Find("LeftLeg");
            right = transform.Find("RightLeg");
            torso = transform.Find("Coat");
            arm = torso.Find("LeftArm");
        }

        private void LateUpdate()
        {
            if (!motor.enabled) return;
            Vector3 v = motor.velocity;
            v.y = 0;
            float speed = v.magnitude;
            stride = Mathf.MoveTowards(stride, Mathf.Clamp01(speed / 4), Time.deltaTime * 8);
            phase += Mathf.Min(speed, 8) * Time.deltaTime * 2.8f;
            float swing = motor.isGrounded ? Mathf.Sin(phase) * stride : .55f;
            left.localRotation = Quaternion.Euler(32 * swing, 0, 0);
            right.localRotation = Quaternion.Euler(-32 * swing, 0, 0);
            arm.localRotation = Quaternion.Euler(-25 * swing, 0, 0);
            torso.localPosition = Vector3.up * (.86f + .035f * Mathf.Abs(swing));
        }
    }
}
