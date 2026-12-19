using System;
using System.Collections.Generic;

namespace TankGame.Projectiles
{
    /// <summary>Bounded lifetime of one authorized fire action, including its fragments.</summary>
    public sealed class ShotContext
    {
        private readonly HashSet<Projectile> members = new HashSet<Projectile>();
        public int OwnerPlayerIndex { get; }
        public string VisualId { get; set; } = "basic-shell";
        public int ActiveCount => members.Count;
        public bool IsCancelled { get; private set; }
        public bool IsComplete { get; private set; }
        public event Action<ShotContext> Completed;
        public ShotContext(int owner)
        { if (owner < 0) throw new ArgumentOutOfRangeException(nameof(owner)); OwnerPlayerIndex = owner; }
        internal void Add(Projectile projectile)
        {
            if (IsCancelled || IsComplete || members.Count >= 11) throw new InvalidOperationException("Shot is closed or full.");
            // Fragments overlap at creation; their own shot must never detonate itself.
            foreach (var member in members)
                if (member != null)
                    foreach (var own in projectile.GetComponentsInChildren<UnityEngine.Collider2D>())
                        foreach (var other in member.GetComponentsInChildren<UnityEngine.Collider2D>())
                            UnityEngine.Physics2D.IgnoreCollision(own,other,true);
            members.Add(projectile);
        }
        internal void Remove(Projectile projectile)
        {
            if (!members.Remove(projectile) || members.Count != 0 || IsComplete) return;
            IsComplete = true;
            Completed?.Invoke(this);
        }
        public void Cancel()
        {
            if (IsCancelled || IsComplete) return;
            IsCancelled = true;
            foreach (var member in new List<Projectile>(members)) if (member != null) member.CancelWithoutExplosion();
        }
    }
}
