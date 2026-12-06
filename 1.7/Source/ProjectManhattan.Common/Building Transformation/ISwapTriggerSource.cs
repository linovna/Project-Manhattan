namespace ProjectManhattan
{
    /// <summary>
    /// Implemented by a comp of a building with <see cref="CompTriggerSwap"/> to drive its triggers.
    /// Without one, the trigger reads the ambient temperature and can always fire.
    /// </summary>
    public interface ISwapTriggerSource
    {
        /// <summary>Temperature compared to the temperature trigger's thresholds, instead of the ambient temperature.</summary>
        float TriggerTemperature { get; }

        /// <summary>Current change of <see cref="TriggerTemperature"/>, in °C per in-game hour (negative: falling).</summary>
        float TriggerTemperatureRatePerHour { get; }

        /// <summary>
        /// False: no trigger can fire right now (e.g. a reactor without fuel has no reaction to run away);
        /// the building is then damaged and destroyed as usual.
        /// </summary>
        bool CanTrigger { get; }
    }
}
