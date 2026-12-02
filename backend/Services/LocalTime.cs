namespace backend.Services
{
    /// <summary>Dia local da loja (Brasilia, sem horario de verao desde 2019). Ajustavel em App:UtcOffsetHours.</summary>
    public static class LocalTime
    {
        public static TimeSpan Offset(IConfiguration config) => TimeSpan.FromHours(config.GetValue("App:UtcOffsetHours", -3));

        public static DateOnly Day(DateTime utc, TimeSpan offset) => DateOnly.FromDateTime(utc.Add(offset));

        /// <summary>Instante (UTC) em que comeca o dia local que contem <paramref name="utc"/>.</summary>
        public static DateTime DayStartUtc(DateTime utc, TimeSpan offset) =>
            DateTime.SpecifyKind(utc.Add(offset).Date.Subtract(offset), DateTimeKind.Utc);
    }
}
