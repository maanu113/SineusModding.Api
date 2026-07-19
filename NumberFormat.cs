namespace SineusModding.Api
{
    /// <summary>Compact display formatting for large numbers: 999 -> "999", 1234 -> "1.2k", 1500000 -> "1.5M".</summary>
    public static class NumberFormat
    {
        public static string Abbreviate(float value)
        {
            float abs = value < 0f ? -value : value;
            if (abs >= 1000000f)
            {
                return $"{value / 1000000f:0.#}M";
            }
            if (abs >= 1000f)
            {
                return $"{value / 1000f:0.#}k";
            }
            return $"{value:0.#}";
        }
    }
}
