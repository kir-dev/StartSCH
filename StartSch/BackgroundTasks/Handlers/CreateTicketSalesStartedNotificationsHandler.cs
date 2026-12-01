using System.Text.Json;
using Lib.Net.Http.WebPush;
using Microsoft.EntityFrameworkCore;
using StartSch.Components.EmailTemplates;
using StartSch.Data;
using StartSch.Services;

// ReSharper disable EntityFramework.NPlusOne.IncompleteDataQuery
// ReSharper disable EntityFramework.NPlusOne.IncompleteDataUsage

namespace StartSch.BackgroundTasks.Handlers;

public class CreateTicketSalesStartedNotificationsHandler(
    Db db,
    InterestService interestService,
    BlazorTemplateRenderer templateRenderer,
    BackgroundTaskManager backgroundTaskManager
)
    : IBackgroundTaskHandler<CreateTicketSalesStartedNotifications>
{
    public async Task Handle(List<CreateTicketSalesStartedNotifications> batch, CancellationToken cancellationToken)
    {
        var request = batch.Single();

        await interestService.LoadIndex;

        var film = await db.CinemaCityFilms
            .Include(x => x.EventCategories)
            .Include(x => x.Interests)
            .FirstAsync(x => x.Id == request.CinemaCityFilmId, cancellationToken);

        var pushInterestIds = film.Interests
            .OfType<PushWhenTicketSalesStartedForEvent>()
            .Select(i => i.Id)
            .ToList();
        var emailInterestIds = film.Interests
            .OfType<EmailWhenTicketSalesStartedForEvent>()
            .Select(i => i.Id)
            .ToList();

        List<int> pushUserIds = pushInterestIds.Count > 0
            ? await db.Interests
                .Where(i => pushInterestIds.Contains(i.Id))
                .SelectMany(i => i.Subscribers)
                .Select(u => u.Id)
                .Distinct()
                .ToListAsync(cancellationToken)
            : [];

        List<int> emailUserIds = emailInterestIds.Count > 0
            ? await db.Interests
                .Where(i => emailInterestIds.Contains(i.Id))
                .SelectMany(i => i.Subscribers)
                .Select(u => u.Id)
                .Distinct()
                .ToListAsync(cancellationToken)
            : [];

        Page page = film.Categories[0].Page;
        string title = "Megnyílt a jegyvásárlás: " + film.Title;

        Instant instant = SystemClock.Instance.GetCurrentInstant();

        if (pushUserIds.Count > 0)
        {
            PushNotificationMessage pushNotificationMessage = new()
            {
                Payload = JsonSerializer.Serialize(new PushNotificationDto(
                    title,
                    page.GetName(),
                    $"/events/{film.Id}",
                    null
                ), Utils.JsonSerializerOptions),
                Topic = $"ticketSalesStarted{film.Id}",
                Urgency = PushMessageUrgency.High,
                ValidUntil = film.Start > instant ? film.Start : null,
            };

            db.BackgroundTasks.AddRange(pushUserIds.Select(i =>
                new SendPushNotification { UserId = i, Message = pushNotificationMessage, Created = instant }));
        }

        if (emailUserIds.Count > 0)
        {
            string emailContent = await templateRenderer.Render<TicketSalesStartedEmailTemplate>(new()
            {
                { nameof(TicketSalesStartedEmailTemplate.Film), film }
            });
            EmailMessage emailMessage = new()
            {
                FromName = page.GetName(),
                ContentHtml = emailContent,
                Subject = title,
            };

            db.BackgroundTasks.AddRange(emailUserIds.Select(i =>
                new SendEmail { UserId = i, Message = emailMessage, Created = instant }));
        }

        db.BackgroundTasks.Remove(request);
        await db.SaveChangesAsync(cancellationToken);

        backgroundTaskManager.Notify();
    }
}
