using System.Globalization;
using System.Resources;

namespace Devity.Extensions
{
    public static class DateTimeExtensions
    {
        private const int SECONDS_IN_DAY = 24 * 60 * 60;
        private const int SECONDS_IN_MINUTE = 60;
        private const int SECONDS_IN_HOUR = 60 * SECONDS_IN_MINUTE;

        private static readonly ResourceManager TimeAgoResources = new(
            "Devity.Extensions.Resources.TimeAgo",
            typeof(DateTimeExtensions).Assembly
        );

        /// <summary>
        /// Will transform the DateTime date value to a string that can be used in HTML for setting values (also min, max, etc.).
        /// </summary>
        public static string ToHtmlDateString(this DateTime dateTime) =>
            dateTime.ToString("yyyy-MM-dd");

        /// <summary>
        /// Will transform the DateTime date value to a string that can be used in HTML for setting values with the time included (also min, max, etc.).
        /// </summary>
        public static string ToHtmlString(this DateTime dateTime) =>
            dateTime.ToString("yyyy-MM-ddTHH:mm");

        /// <summary>
        /// Will transform the DateTime date value to a readable string format.
        /// </summary>
        public static string ToReadableString(this DateTime dateTime) =>
            dateTime.ToString("d.M.yyyy");

        /// <summary>
        /// Will transform the DateTime date value to a readable string format with time.
        /// </summary>
        public static string ToReadableStringWithTime(this DateTime dateTime) =>
            dateTime.ToString("d.M.yyyy HH:mm");

        /// <summary>
        /// Will transform the DateTime value into a relative "X ago" string (e.g. "5 min ago"),
        /// localized for the calling thread's current UI culture via Resources/TimeAgo.resx
        /// (falls back to English for any culture without a translation - currently Slovak is the
        /// only one provided). Compares against DateTime.Now or DateTime.UtcNow depending on
        /// dateTime's Kind, so callers do not need to convert first.
        /// </summary>
        public static string ToTimeAgoString(this DateTime dateTime) =>
            dateTime.ToTimeAgoString(
                dateTime.Kind == DateTimeKind.Utc ? DateTime.UtcNow : DateTime.Now
            );

        /// <summary>
        /// Same as <see cref="ToTimeAgoString(DateTime)"/>, but measured against the supplied
        /// <paramref name="now"/> instead of the system clock. Use this when the caller has a clock
        /// of its own (a <see cref="TimeProvider"/>, a clock that is faked in tests) so the result
        /// follows that clock. No conversion is done: both values must be in the same time zone
        /// (both local or both UTC). A <paramref name="dateTime"/> later than <paramref name="now"/> reads as "just now".
        /// </summary>
        /// <param name="dateTime">The moment that something happened.</param>
        /// <param name="now">What should count as the present.</param>
        public static string ToTimeAgoString(this DateTime dateTime, DateTime now)
        {
            var span = now - dateTime;

            return span switch
            {
                { TotalSeconds: < 60 } => TimeAgoResources.GetString("JustNow")!,
                { TotalMinutes: < 60 } => string.Format(
                    TimeAgoResources.GetString("MinutesAgo")!,
                    (int)span.TotalMinutes
                ),
                { TotalHours: < 24 } => string.Format(
                    TimeAgoResources.GetString("HoursAgo")!,
                    (int)span.TotalHours
                ),
                _ when (int)span.TotalDays == 1 => string.Format(
                    TimeAgoResources.GetString("DayAgo")!,
                    1
                ),
                _ => string.Format(TimeAgoResources.GetString("DaysAgo")!, (int)span.TotalDays),
            };
        }

        /// <summary>
        /// Will return the remaining TimeSpan until the end of the current day.
        /// </summary>
        /// <param name="currentTime">The object representing the current time/time we want to use to measure until end of day.</param>
        /// <returns></returns>
        public static TimeSpan GetUntilEndOfDay(this DateTime currentTime) =>
            TimeSpan.FromSeconds(
                SECONDS_IN_DAY
                    - (
                        (currentTime.Hour * SECONDS_IN_HOUR)
                        + (currentTime.Minute * SECONDS_IN_MINUTE)
                        + currentTime.Second
                    )
            );

        /// <summary>
        /// Will return the remaining TimeSpan until the end of the current month.
        /// </summary>
        /// <param name="currentTime">The object representing the current time/time we want to use to measure until end of month.</param>
        /// <returns></returns>
        public static TimeSpan GetUntilEndOfMonth(this DateTime currentTime) =>
            TimeSpan.FromSeconds(
                ((DateTime.DaysInMonth(currentTime.Year, currentTime.Month) + 1) * SECONDS_IN_DAY)
                    - (
                        (currentTime.Day * SECONDS_IN_DAY)
                        + (currentTime.Hour * SECONDS_IN_HOUR)
                        + (currentTime.Minute * SECONDS_IN_MINUTE)
                        + currentTime.Second
                    )
            );

        /// <summary>
        /// Will return whether the provided DateTime is between the two other provided DateTimes.
        /// </summary>
        public static bool IsWithinRange(
            this DateTime target,
            DateTime rangeStart,
            DateTime rangeEnd
        ) => target >= rangeStart && target <= rangeEnd;

        /// <summary>
        /// Will return the date at the given time of day (HH:mm), replacing any time of day it already has.
        /// The result's Kind is Unspecified.
        /// </summary>
        public static DateTime AtTime(this DateTime date, string time) =>
            DateOnly
                .FromDateTime(date)
                .ToDateTime(TimeOnly.ParseExact(time, "HH:mm", CultureInfo.InvariantCulture));

        public static TimeSpan Sum(this IEnumerable<TimeSpan> times) =>
            times.Aggregate(TimeSpan.Zero, (t1, t2) => t1 + t2);
    }
}
