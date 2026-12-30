namespace QualityDesk.Domain;

/// <summary>One point of a calibration: what the reference said, and what the instrument said.</summary>
public sealed record CalibrationPoint(decimal Reference, decimal Reading)
{
    public decimal Error => Reading - Reference;
}

public enum DueState { Fine, Soon, Overdue }

public static class InstrumentRules
{
    public static bool Passes(IReadOnlyList<CalibrationPoint> points, decimal tolerance)
    {
        if (points.Count is 0 or > 50) throw new RuleException("instrument.points", 50);
        if (tolerance <= 0) throw new RuleException("instrument.tolerance");
        return points.All(p => Math.Abs(p.Error) <= tolerance);
    }

    public static DueState Due(DateOnly? on, DateOnly today, int soon = 30) => on is null ? DueState.Fine : on < today ? DueState.Overdue : on <= today.AddDays(soon) ? DueState.Soon : DueState.Fine;
}
