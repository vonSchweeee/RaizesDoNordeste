namespace RaizesDoNordeste.Domain.Units;

public static class OperatingHours
{
    public static bool IsOpen(TimeOnly openingTime, TimeOnly closingTime, TimeOnly localTime)
    {
        if (openingTime == closingTime)
        {
            return true;
        }

        if (openingTime < closingTime)
        {
            return localTime >= openingTime && localTime < closingTime;
        }

        return localTime >= openingTime || localTime < closingTime;
    }
}
