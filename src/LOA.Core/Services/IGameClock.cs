namespace LOA.Services
{
    /// <summary>Campaign time as a day count, so time-based logic can be tested with a fake clock.</summary>
    public interface IGameClock
    {
        /// <summary>Days since the campaign calendar began, with fractions.</summary>
        double Now { get; }
    }
}
