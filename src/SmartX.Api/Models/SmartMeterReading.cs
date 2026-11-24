namespace SmartX.Api.Models;

/// <summary>
/// Purposeful operator-overloading example for aggregate and delta comparisons
/// between smart power meters.
/// </summary>
public readonly record struct SmartMeterReading(string Label, int Watts)
{
    public static SmartMeterReading operator +(SmartMeterReading left, SmartMeterReading right)
        => new($"{left.Label} + {right.Label}", checked(left.Watts + right.Watts));

    public static SmartMeterReading operator -(SmartMeterReading left, SmartMeterReading right)
        => new($"{left.Label} - {right.Label}", checked(left.Watts - right.Watts));

    public static bool operator >(SmartMeterReading left, SmartMeterReading right)
        => left.Watts > right.Watts;

    public static bool operator <(SmartMeterReading left, SmartMeterReading right)
        => left.Watts < right.Watts;

    public static bool operator >=(SmartMeterReading left, SmartMeterReading right)
        => left.Watts >= right.Watts;

    public static bool operator <=(SmartMeterReading left, SmartMeterReading right)
        => left.Watts <= right.Watts;
}

public sealed record MeterOperatorDemoRequest(int Meter1Watts, int Meter2Watts);
