using System.Text;
using System.Text.Json.Serialization;
using JetBrains.Annotations;
using Microsoft.EntityFrameworkCore;
using NodaTime.Text;
using StartSch.BackgroundTasks;
using StartSch.Data;
using StartSch.Services;
using StartSch.Wasm;

namespace StartSch.Modules.CinemaCity;

public class CinemaCityPollJob(
    CinemaCityModule module,
    Db db,
    BackgroundTaskManager backgroundTaskManager,
    HttpClient httpClient,
    ILogger<CinemaCityPollJob> logger)
    : IPollJobExecutor
{
    private const string FilmsAllUrl = "https://www.cinemacity.hu/hu/data-api-service/v1/10102/films/all";
    private const string QuickbookBaseUrl = "https://www.cinemacity.hu/hu/data-api-service/v1/quickbook/10102";

    // Budapest cinemas: Allee, Arena, Campona, Duna Pláza, Mammut I-II., Westend
    private static readonly string[] BudapestCinemaIds = ["1133", "1132", "1139", "1141", "1144", "1137"];

    private readonly Instant _currentInstant = SystemClock.Instance.GetCurrentInstant();

    public async Task Execute(CancellationToken cancellationToken)
    {
        FilmsAllResponse? response = await httpClient
            .GetFromJsonAsync<FilmsAllResponse>(FilmsAllUrl, Utils.JsonSerializerOptions, cancellationToken)
            .HandleHttpExceptions();

        if (response?.Body is not { Count: > 0 } incomingFilms)
            return;

        Category defaultCategory = await db.Categories
            .FirstAsync(c => c.Id == module.DefaultCategoryId, cancellationToken);

        List<CinemaCityFilm> existingFilms = await db.CinemaCityFilms
            .ToListAsync(cancellationToken);
        Dictionary<string, CinemaCityFilm> filmIdToEntity = existingFilms
            .ToDictionary(f => f.FilmId, StringComparer.OrdinalIgnoreCase);

        LocalDate todayHu = _currentInstant.InZone(SharedUtils.HungarianTimeZone).Date;
        List<(CinemaCityFilm Film, int? LengthMinutes)> filmsNeedingScreeningTime = [];
        bool notificationsQueued = false;

        foreach (FilmDto incoming in incomingFilms)
        {
            string? filmId = incoming.Key?.Key?.Trim();
            if (string.IsNullOrEmpty(filmId))
                continue;

            bool isShowing = string.Equals(incoming.ShowingType, "SHOWING", StringComparison.OrdinalIgnoreCase);
            bool isFuture = string.Equals(incoming.ShowingType, "FUTURE", StringComparison.OrdinalIgnoreCase);

            // Ignore PAST films unless we already track them
            if (!isShowing && !isFuture && !filmIdToEntity.ContainsKey(filmId))
                continue;

            string title = (incoming.FirstLanguageName.IfNotEmpty()
                            ?? incoming.OriginalTitle.IfNotEmpty()
                            ?? filmId).Trim(300);
            string? description = BuildDescriptionMarkdown(incoming, title)?.Trim(50000);
            string? externalUrl = incoming.Link.IfNotEmpty()?.Trim(1000);

            LocalDate? releaseDate = ParseDate(incoming.DateStarted);
            Instant? releaseInstant = releaseDate?.AtMidnight()
                .InZoneLeniently(SharedUtils.HungarianTimeZone)
                .ToInstant();

            if (!filmIdToEntity.TryGetValue(filmId, out CinemaCityFilm? local))
            {
                local = new CinemaCityFilm
                {
                    FilmId = filmId,
                    Title = title,
                    DescriptionMarkdown = description,
                    ExternalUrl = externalUrl,
                    Start = releaseInstant,
                    AllDay = releaseInstant.HasValue,
                    TicketsAvailable = isShowing,
                    // For films that already premiered before today, keep their release date as-is
                    ScreeningTimeFetched = isShowing && releaseDate.HasValue && releaseDate.Value < todayHu,
                    Interests =
                    {
                        new PushWhenTicketSalesStartedForEvent(),
                        new EmailWhenTicketSalesStartedForEvent(),
                    },
                };
                defaultCategory.Events.Add(local);
                filmIdToEntity[filmId] = local;

                if (isShowing && !local.ScreeningTimeFetched)
                    filmsNeedingScreeningTime.Add((local, incoming.Length));
            }
            else
            {
                local.Title = title;
                local.DescriptionMarkdown = description;
                local.ExternalUrl = externalUrl;

                if (!local.ScreeningTimeFetched && releaseInstant.HasValue)
                {
                    local.Start = releaseInstant;
                    local.AllDay = true;
                }

                if (!local.TicketsAvailable && isShowing)
                {
                    local.TicketsAvailable = true;
                    db.CreateTicketSalesStartedNotifications.Add(new()
                    {
                        Created = _currentInstant,
                        CinemaCityFilm = local,
                    });
                    notificationsQueued = true;
                }

                if (local.TicketsAvailable && !local.ScreeningTimeFetched)
                    filmsNeedingScreeningTime.Add((local, incoming.Length));
            }
        }

        // Fetch exact earliest Budapest screening time once per newly-available film
        string untilDate = LocalDatePattern.Iso.Format(todayHu.PlusYears(1));
        foreach (var (film, lengthMinutes) in filmsNeedingScreeningTime)
        {
            try
            {
                Instant? firstScreening = await TryGetEarliestBudapestScreening(film.FilmId, untilDate, cancellationToken);
                if (firstScreening.HasValue)
                {
                    film.Start = firstScreening.Value;
                    film.End = lengthMinutes is > 0
                        ? firstScreening.Value + Duration.FromMinutes(lengthMinutes.Value)
                        : null;
                    film.AllDay = false;
                }

                film.ScreeningTimeFetched = true;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning(e, "Failed to fetch earliest Budapest screening time for Cinema City film {FilmId}", film.FilmId);
            }
        }

        db.SetCreatedAndUpdatedTimestamps(e => e switch
        {
            CinemaCityFilm => TimestampUpdateFlags.CreatedUpdated,
            _ => TimestampUpdateFlags.None,
        });
        await db.SaveChangesAsync(cancellationToken);

        if (notificationsQueued)
            backgroundTaskManager.Notify();
    }

    private async Task<Instant?> TryGetEarliestBudapestScreening(
        string filmId,
        string untilDate,
        CancellationToken cancellationToken)
    {
        string datesUrl = $"{QuickbookBaseUrl}/dates/in-group/budapest/with-film/{Uri.EscapeDataString(filmId)}/until/{untilDate}";
        QuickbookResponse<DatesBody>? datesResponse = await httpClient
            .GetFromJsonAsync<QuickbookResponse<DatesBody>>(datesUrl, Utils.JsonSerializerOptions, cancellationToken);

        List<string>? dates = datesResponse?.Body?.Dates;
        if (dates is not { Count: > 0 })
            return null;

        string earliestDate = dates.Min(StringComparer.Ordinal)!;

        Task<QuickbookResponse<FilmEventsBody>?>[] cinemaTasks = BudapestCinemaIds
            .Select(cinemaId => FetchCinemaEvents(cinemaId, earliestDate, cancellationToken))
            .ToArray();
        QuickbookResponse<FilmEventsBody>?[] responses = await Task.WhenAll(cinemaTasks);

        LocalDateTime? earliest = null;
        foreach (QuickbookResponse<FilmEventsBody>? resp in responses)
        {
            if (resp?.Body?.Events is not { Count: > 0 } events)
                continue;

            foreach (ScreeningEventDto ev in events)
            {
                if (!string.Equals(ev.FilmId, filmId, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (string.IsNullOrWhiteSpace(ev.EventDateTime))
                    continue;

                var parsed = LocalDateTimePattern.ExtendedIso.Parse(ev.EventDateTime);
                if (!parsed.Success)
                    continue;

                if (earliest == null || parsed.Value < earliest.Value)
                    earliest = parsed.Value;
            }
        }

        return earliest?.InZoneLeniently(SharedUtils.HungarianTimeZone).ToInstant();
    }

    private async Task<QuickbookResponse<FilmEventsBody>?> FetchCinemaEvents(
        string cinemaId,
        string date,
        CancellationToken cancellationToken)
    {
        string url = $"{QuickbookBaseUrl}/film-events/in-cinema/{cinemaId}/at-date/{date}";
        try
        {
            return await httpClient.GetFromJsonAsync<QuickbookResponse<FilmEventsBody>>(
                url,
                Utils.JsonSerializerOptions,
                cancellationToken);
        }
        catch (HttpRequestException e)
        {
            logger.LogDebug(e, "Failed to fetch Cinema City events for cinema {CinemaId} on {Date}", cinemaId, date);
            return null;
        }
    }

    private static LocalDate? ParseDate(string? dateStarted)
    {
        if (string.IsNullOrWhiteSpace(dateStarted))
            return null;

        var dtResult = LocalDateTimePattern.ExtendedIso.Parse(dateStarted);
        if (dtResult.Success)
            return dtResult.Value.Date;

        var dResult = LocalDatePattern.Iso.Parse(dateStarted);
        return dResult.Success ? dResult.Value : null;
    }

    private static string? BuildDescriptionMarkdown(FilmDto film, string displayTitle)
    {
        StringBuilder sb = new();

        string? secondTitle = film.SecondLanguageName.IfNotEmpty();
        if (secondTitle != null && !string.Equals(secondTitle, displayTitle, StringComparison.OrdinalIgnoreCase))
        {
            sb.Append('*').Append(secondTitle).AppendLine("*").AppendLine();
        }

        string? synopsis = film.FirstLanguageSynopsis.IfNotEmpty();
        if (synopsis != null && !string.Equals(synopsis.Trim(), "Hamarosan", StringComparison.OrdinalIgnoreCase))
        {
            sb.AppendLine(synopsis.Trim()).AppendLine();
        }

        List<string> meta = [];
        if (film.Length is > 0)
            meta.Add($"**Hossz:** {film.Length} perc");
        if (film.FirstLanguageDirectors.IfNotEmpty() is { } directors)
            meta.Add($"**Rendező:** {directors.Trim()}");
        if (film.FirstLanguageCast.IfNotEmpty() is { } cast)
            meta.Add($"**Szereplők:** {cast.Trim()}");
        if (film.VideoLink.IfNotEmpty() is { } videoLink)
            meta.Add($"[Előzetes]({videoLink.Trim()})");

        if (meta.Count > 0)
            sb.AppendJoin("  \n", meta);

        string result = sb.ToString().Trim();
        return result.Length > 0 ? result : null;
    }

    [UsedImplicitly(ImplicitUseKindFlags.Assign)]
    private sealed record FilmsAllResponse(List<FilmDto>? Body);

    [UsedImplicitly(ImplicitUseKindFlags.Assign)]
    private sealed record FilmKeyDto(string? Key);

    [UsedImplicitly(ImplicitUseKindFlags.Assign)]
    private sealed record FilmDto(
        FilmKeyDto? Key,
        string? ShowingType,
        string? Link,
        string? DateStarted,
        string? OriginalTitle,
        string? FirstLanguageName,
        string? SecondLanguageName,
        string? FirstLanguageSynopsis,
        string? FirstLanguageDirectors,
        string? FirstLanguageCast,
        string? VideoLink,
        int? Length
    );

    [UsedImplicitly(ImplicitUseKindFlags.Assign)]
    private sealed record QuickbookResponse<T>(T? Body);

    [UsedImplicitly(ImplicitUseKindFlags.Assign)]
    private sealed record DatesBody(List<string>? Dates);

    [UsedImplicitly(ImplicitUseKindFlags.Assign)]
    private sealed record FilmEventsBody(List<ScreeningEventDto>? Events);

    [UsedImplicitly(ImplicitUseKindFlags.Assign)]
    private sealed record ScreeningEventDto(
        string? FilmId,
        string? EventDateTime
    );
}
