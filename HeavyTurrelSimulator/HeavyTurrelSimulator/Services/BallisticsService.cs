namespace HeavyTurrelSimulator.Services;

public sealed record BallisticCalculation(
    double DistanceKm,
    int Charges,
    double ElevationDegrees,
    bool IsPossible,
    string Message);

public interface IBallisticsService
{
    BallisticCalculation CalculateElevation(double distanceKm, int charges);
    double CalculateDistance(double elevationDegrees, int charges);
    int GetRecommendedCharges(double distanceKm);
}

public sealed class BallisticsService : IBallisticsService
{
    public const int MaximumCharges = 6;
    public const double MaximumElevation = 60.0;

    public BallisticCalculation CalculateElevation(double distanceKm, int charges)
    {
        if (distanceKm <= 0)
        {
            return new(distanceKm, charges, 0, false, "Введите расстояние больше нуля");
        }

        if (charges is < 1 or > MaximumCharges)
        {
            return new(distanceKm, charges, 0, false, "Допустимо от 1 до 6 брикетов");
        }

        var elevation = 12.0 * distanceKm / charges;
        if (elevation > MaximumElevation)
        {
            return new(
                distanceKm,
                charges,
                elevation,
                false,
                $"Недостаточный заряд: требуется угол {elevation:0.00}° (> 60°)");
        }

        return new(distanceKm, charges, elevation, true, $"Решение: {elevation:0.00}°");
    }

    public double CalculateDistance(double elevationDegrees, int charges) =>
        charges <= 0 ? 0 : charges * Math.Clamp(elevationDegrees, 0, MaximumElevation) / 12.0;

    public int GetRecommendedCharges(double distanceKm)
    {
        if (distanceKm <= 0)
        {
            return 1;
        }

        return Math.Clamp((int)Math.Ceiling(distanceKm / 5.0), 1, MaximumCharges);
    }
}
