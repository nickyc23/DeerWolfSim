using System;

namespace DeerWolfSim
{
    /// <summary>A calendar independent of rendering. Day 1 begins at absolute game day 0.</summary>
    public sealed class SimulationClock
    {
        private readonly double startDays;
        public double TotalDays { get; private set; }
        public double ElapsedDays => TotalDays - startDays;
        public long DayNumber => (long)Math.Floor(TotalDays) + 1;
        public double Hour => (TotalDays - Math.Floor(TotalDays)) * 24;

        /// <summary>Emits each crossed midnight, with the new day number, even on large steps.</summary>
        public event Action<long> DayChanged;

        public SimulationClock(int startingDay = 1, double startingHour = 8)
        {
            if (startingDay < 1) throw new ArgumentOutOfRangeException(nameof(startingDay));
            if (!Finite(startingHour) || startingHour < 0 || startingHour >= 24)
                throw new ArgumentOutOfRangeException(nameof(startingHour));
            TotalDays = startDays = startingDay - 1 + startingHour / 24;
        }

        /// <summary>Pass scaled simulation seconds; changing day length never resets the calendar.</summary>
        public void Advance(double simulationSeconds, double secondsPerDay)
        {
            if (!Finite(simulationSeconds) || simulationSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(simulationSeconds));
            if (!Finite(secondsPerDay) || secondsPerDay <= 0)
                throw new ArgumentOutOfRangeException(nameof(secondsPerDay));
            double target = TotalDays + simulationSeconds / secondsPerDay;
            if (!Finite(target) || target >= long.MaxValue - 1.0)
                throw new ArgumentOutOfRangeException(nameof(simulationSeconds));
            long previousDay = DayNumber;
            TotalDays = target;
            for (long day = previousDay + 1; day <= DayNumber; day++) DayChanged?.Invoke(day);
        }

        private static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
