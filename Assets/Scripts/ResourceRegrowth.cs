using System;

namespace DeerWolfSim
{
    /// <summary>One resource's stock and recovery history, measured in absolute simulation days.</summary>
    public sealed class ResourceRegrowth
    {
        public float Capacity { get; }
        public float Amount { get; private set; }
        public bool IsDepleted => Amount <= 0;
        public int NextRecoveryDays { get; private set; } = 1;
        public double RegrowAt { get; private set; } = double.NaN;

        private readonly bool canRegrow;
        private double lastTime;
        private double restAt;

        public ResourceRegrowth(float capacity, double now, bool canRegrow = true)
        {
            if (float.IsNaN(capacity) || float.IsInfinity(capacity) || capacity <= 0)
                throw new ArgumentOutOfRangeException(nameof(capacity));
            ValidateTime(now);
            this.canRegrow = canRegrow;
            Capacity = Amount = capacity;
            lastTime = now;
            restAt = now + 1;
        }

        public void Advance(double now)
        {
            ValidateTime(now);
            if (now < lastTime) throw new ArgumentOutOfRangeException(nameof(now), "Resource time cannot run backwards.");
            lastTime = now;
            if (IsDepleted)
            {
                if (!canRegrow || now < RegrowAt) return;
                Amount = Capacity;
                // Time spent empty never counts as rest. Large clock jumps still include
                // all the full available days AFTER the resource actually regrew.
                restAt = RegrowAt + 1;
                RegrowAt = double.NaN;
            }
            if (now >= restAt)
            {
                double restedDays = Math.Floor(now - restAt) + 1;
                NextRecoveryDays -= (int)Math.Min(NextRecoveryDays - 1, restedDays);
                restAt += restedDays;
            }
        }

        /// <summary>Returns the actual amount consumed. Calling while empty cannot extend the timer.</summary>
        public float Consume(float requested, double now)
        {
            if (float.IsNaN(requested) || float.IsInfinity(requested) || requested < 0)
                throw new ArgumentOutOfRangeException(nameof(requested));
            Advance(now);
            float consumed = Math.Min(requested, Amount);
            if (consumed <= 0) return 0;
            Amount -= consumed;
            // Even a small drink interrupts a full day without use, but only exhausting
            // the stock increases the next recovery delay.
            restAt = now + 1;
            if (IsDepleted)
            {
                RegrowAt = canRegrow ? now + NextRecoveryDays : double.PositiveInfinity;
                if (NextRecoveryDays < int.MaxValue) NextRecoveryDays++;
            }
            return consumed;
        }

        private static void ValidateTime(double now)
        {
            if (double.IsNaN(now) || double.IsInfinity(now) || now < 0)
                throw new ArgumentOutOfRangeException(nameof(now));
        }
    }
}
