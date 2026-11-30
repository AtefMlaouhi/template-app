namespace Egma.Template.Shared.Extensions;

public static class EnumsExtensions
{
    public static EnumTo? ConvertEnumFromTO<EnumFrom, EnumTo>(this EnumFrom? value)
    where EnumFrom : struct, Enum
    where EnumTo : struct, Enum
    {
        if (value is null)
        {
            return (EnumTo?)null;
        }

        return Enum.Parse<EnumTo>(value.Value.ToString()!);
    }

    public static EnumTo ConvertEnumFromTO<EnumFrom, EnumTo>(this EnumFrom value)
    where EnumFrom : struct, Enum
    where EnumTo : struct, Enum
    {
        return Enum.Parse<EnumTo>(value.ToString()!);
    }
}
