namespace Soma;

internal sealed record Driver(int CarIdx, string Name)
{
    public static Dictionary<int, Driver> FromInfo(SessionInfo info)
    {
        ArgumentNullException.ThrowIfNull(info);
        var drivers = new Dictionary<int, Driver>(info.Drivers.Count);
        foreach (DriverEntry entry in info.Drivers)
        {
            drivers[entry.CarIdx] = new Driver(entry.CarIdx, entry.UserName);
        }
        return drivers;
    }
}
