using System.Collections.Frozen;

using JiraMetrics.Helpers;
using JiraMetrics.Models;
using JiraMetrics.Models.Configuration;
using JiraMetrics.Models.ValueObjects;

using Microsoft.Extensions.Options;

namespace JiraMetrics.Logic;

/// <summary>
/// Default transition builder implementation.
/// </summary>
public sealed class TransitionBuilder
{
    /// <summary>
    /// Initializes a new instance of the <see cref="TransitionBuilder"/> class.
    /// </summary>
    /// <param name="options">Application settings options.</param>
    public TransitionBuilder(IOptions<AppSettings> options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var settings = options.Value;
        _excludeWeekend = settings.ExcludeWeekend;
        _excludedDays = new HashSet<DateOnly>(settings.ExcludedDays).ToFrozenSet();
    }

    /// <summary>
    /// Builds normalized transition events and their working durations.
    /// </summary>
    /// <param name="rawTransitions">Raw transition timestamps and status changes.</param>
    /// <param name="created">Issue creation timestamp used as the timeline start.</param>
    /// <returns>Chronologically ordered transition events.</returns>
    public IReadOnlyList<TransitionEvent> BuildTransitions(
        IReadOnlyList<(DateTimeOffset At, StatusName From, StatusName To)> rawTransitions,
        DateTimeOffset created) => BuildTransitions(rawTransitions, created, null);

    internal IReadOnlyList<TransitionEvent> BuildTransitions(
        IReadOnlyList<(DateTimeOffset At, StatusName From, StatusName To)> rawTransitions,
        DateTimeOffset created,
        TimeZoneInfo? calendarTimeZone)
    {
        ArgumentNullException.ThrowIfNull(rawTransitions);

        if (rawTransitions.Count == 0)
        {
            return [];
        }

        var ordered = rawTransitions
            .OrderBy(static item => item.At)
            .ToList();

        var transitions = new List<TransitionEvent>(ordered.Count);
        var previousAt = created;

        foreach (var (At, From, To) in ordered)
        {
            var at = At < created ? created : At;
            var sincePrevious = CalculateWorkingDuration(previousAt, at, calendarTimeZone);
            transitions.Add(new TransitionEvent(From, To, at, sincePrevious));
            previousAt = at;
        }

        return transitions;
    }

    private TimeSpan CalculateWorkingDuration(
        DateTimeOffset start,
        DateTimeOffset end,
        TimeZoneInfo? calendarTimeZone)
    {
        if (end <= start)
        {
            return TimeSpan.Zero;
        }

        if (!_excludeWeekend && _excludedDays.Count == 0)
        {
            return end - start;
        }

        var total = TimeSpan.Zero;
        var cursor = start;

        while (cursor < end)
        {
            var local = calendarTimeZone is null ? cursor : TimeZoneInfo.ConvertTime(cursor, calendarTimeZone);
            var date = DateOnly.FromDateTime(local.Date);
            var segmentEnd = end;
            if (date != DateOnly.MaxValue)
            {
                var tomorrow = date.AddDays(1);
                var nextDay = calendarTimeZone is null
                    ? new DateTimeOffset(tomorrow.ToDateTime(TimeOnly.MinValue), local.Offset)
                    : DateTimeOffsetHelpers.StartOfDay(tomorrow, calendarTimeZone);
                segmentEnd = end < nextDay ? end : nextDay;
            }

            var isWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            var isExcluded = _excludedDays.Contains(date);

            if ((!_excludeWeekend || !isWeekend) && !isExcluded)
            {
                total += segmentEnd - cursor;
            }

            cursor = segmentEnd;
        }

        return total;
    }

    private readonly bool _excludeWeekend;
    private readonly FrozenSet<DateOnly> _excludedDays;
}

