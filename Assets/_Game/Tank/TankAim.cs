using System;
using UnityEngine;

namespace TankGame.Tank
{
    public sealed class TankAim : MonoBehaviour
    {
        [SerializeField] private Transform aimPivot = null;
        [SerializeField, Range(0f, 90f)] private float minAimAngle;
        [SerializeField, Range(0f, 90f)] private float maxAimAngle = 90f;

        public float CurrentAimAngle { get; private set; }
        public float MinimumAimAngle => minAimAngle;
        public float MaximumAimAngle => maxAimAngle;

        /// <summary>Queries a local elevation without rotating the live turret.</summary>
        public Vector2 PreviewWorldDirection(float angle)
        {
            if (!float.IsFinite(angle)) throw new ArgumentOutOfRangeException(nameof(angle));
            float radians = Mathf.Clamp(angle, minAimAngle, maxAimAngle) * Mathf.Deg2Rad;
            Transform frame = aimPivot != null && aimPivot.parent != null ? aimPivot.parent : transform;
            return ((Vector2)frame.TransformVector(new Vector3(Mathf.Cos(radians), Mathf.Sin(radians)))).normalized;
        }

        private void Awake()
        {
            ValidateLimits();
            if (aimPivot == null) aimPivot = transform.Find("TurretPivot/BarrelPivot");
            SetAimAngle(aimPivot != null ? Mathf.DeltaAngle(0f, aimPivot.localEulerAngles.z) : CurrentAimAngle);
        }

        /// <summary>Sets the pivot's local Z angle in degrees, clamped to configured limits.</summary>
        public void SetAimAngle(float angle)
        {
            if (float.IsNaN(angle) || float.IsInfinity(angle))
                throw new ArgumentOutOfRangeException(nameof(angle));

            CurrentAimAngle = Mathf.Clamp(angle, minAimAngle, maxAimAngle);
            if (aimPivot != null)
                aimPivot.localRotation = Quaternion.Euler(0f, 0f, CurrentAimAngle);
        }

        public Vector2 WorldAimDirection => aimPivot != null
            ? ((Vector2)aimPivot.TransformVector(Vector3.right)).normalized
            : ((Vector2)transform.TransformVector(Quaternion.Euler(0, 0, CurrentAimAngle) * Vector3.right)).normalized;

        public void SetWorldAimDirection(Vector2 direction)
        {
            SetAimAngle(LocalAngle(direction));
        }

        private float LocalAngle(Vector2 direction)
        {
            if (!float.IsFinite(direction.x) || !float.IsFinite(direction.y) || !float.IsFinite(direction.sqrMagnitude)
                || direction.sqrMagnitude < 0.000001f)
                throw new ArgumentOutOfRangeException(nameof(direction));
            Transform reference = aimPivot != null && aimPivot.parent != null ? aimPivot.parent : transform;
            Vector2 local = reference.InverseTransformVector(direction);
            return Mathf.Clamp(Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg, minAimAngle, maxAimAngle);
        }

        /// <summary>Read-only queries use the authored pivot frame, including mirrored scale and body rotation.</summary>
        public Vector2 ConstrainWorldDirection(Vector2 direction)
        {
            float angle = LocalAngle(direction) * Mathf.Deg2Rad;
            Transform reference = aimPivot != null && aimPivot.parent != null ? aimPivot.parent : transform;
            return ((Vector2)reference.TransformVector(new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)))).normalized;
        }

        public Vector2 PreviewMuzzlePosition(Transform muzzle, Vector2 direction)
        {
            if (muzzle == null) throw new ArgumentNullException(nameof(muzzle));
            float angle = LocalAngle(direction);
            if (aimPivot == null || aimPivot.parent == null || !muzzle.IsChildOf(aimPivot)) return muzzle.position;
            Transform frame = aimPivot.parent;
            Vector3 offset = frame.InverseTransformPoint(muzzle.position) - aimPivot.localPosition;
            offset = Quaternion.Euler(0, 0, angle - aimPivot.localEulerAngles.z) * offset;
            return frame.TransformPoint(aimPivot.localPosition + offset);
        }

        private void OnValidate()
        {
            ValidateLimits();
            CurrentAimAngle = Mathf.Clamp(CurrentAimAngle, minAimAngle, maxAimAngle);
        }

        private void ValidateLimits()
        {
            if (float.IsNaN(minAimAngle) || float.IsInfinity(minAimAngle))
                minAimAngle = 0f;
            if (float.IsNaN(maxAimAngle) || float.IsInfinity(maxAimAngle))
                maxAimAngle = 90f;

            minAimAngle = Mathf.Clamp(minAimAngle, 0f, 90f);
            maxAimAngle = Mathf.Clamp(maxAimAngle, minAimAngle, 90f);
        }
    }
}
