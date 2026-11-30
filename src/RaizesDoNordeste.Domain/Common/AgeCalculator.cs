namespace RaizesDoNordeste.Domain.Common;

public static class AgeCalculator
{
    public static int AgeOn(DateOnly birthDate, DateOnly referenceDate)
    {
        var age = referenceDate.Year - birthDate.Year;
        if (birthDate > referenceDate.AddYears(-age))
        {
            age--;
        }

        return age;
    }
}
