using System.Globalization;
using System.Runtime.InteropServices;
using System.ServiceModel.Syndication;
using System.Xml;
using AngleSharp;
using AngleSharp.Dom;
using AngleSharp.Html;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;
using AngleSharp.Io.Network;
using Ganss.Xss;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NodaTime.Extensions;
using StartSch.BackgroundTasks;
using StartSch.Data;
using StartSch.Services;

namespace StartSch.Modules.EtkBmeHu;

public class EtkBmeHuPollJob(
    HttpClient httpClient,
    Db db,
    IMemoryCache cache,
    BackgroundTaskManager backgroundTaskManager
) : IPollJobExecutor
{
    private readonly AngleSharp.IConfiguration _angleSharpConfig = Configuration.Default
        .With(new HttpClientRequester(httpClient))
        .WithDefaultLoader();

    public async Task Execute(CancellationToken cancellationToken)
    {
        Page page = (await db.Pages
                        .Include(p => p.Categories)
                        .ThenInclude(c => c.Interests)
                        .FirstOrDefaultAsync(p => (p.ExternalUrl == EtkBmeHuModule.Url || p.ExternalUrl == "https://www.kth.bme.hu"), cancellationToken))
                    ?? db.Pages.Add(new()
                    {
                        Name = "ETK",
                        ExternalUrl = EtkBmeHuModule.Url,
                        Categories =
                        {
                            new()
                            {
                                Interests =
                                {
                                    new ShowPostsInCategory(),
                                    new EmailWhenPostPublishedInCategory(),
                                    new PushWhenPostPublishedInCategory(),
                                }
                            }
                        }
                    }).Entity;
        if (page.Name == "KTH")
        {
            page.Name = "ETK";
            page.ExternalUrl = EtkBmeHuModule.Url;
        }
        Category defaultCategory = page.Categories.Single();

        int updates = await db.SaveChangesAsync(cancellationToken);
        if (updates > 0)
            cache.Remove(InterestService.CacheKey);

        HtmlSanitizer sanitizer = new();
        MinifyMarkupFormatter formatter = new();

        // Posts
        bool sendNotifications = false;
        {
            Stream stream = await httpClient.GetStreamAsync(EtkBmeHuModule.RssUrl, cancellationToken);
            XmlReader xmlReader = XmlReader.Create(stream);
            SyndicationFeed syndicationFeed = SyndicationFeed.Load(xmlReader);
            var externalIdToRssItem = syndicationFeed.Items.ToDictionary(i =>
            {
                string url = i.Links[0].Uri.OriginalString;
                var id = url.RemoveFromStart(EtkBmeHuModule.CurrentPostUrlPrefix).RemoveFromEnd('/');
                return int.Parse(id);
            });

            List<Post> externalPosts = new(externalIdToRssItem.Count);
            foreach (var (_, syndicationItem) in externalIdToRssItem)
            {
                var url = syndicationItem.Links[0].Uri.OriginalString; // https://etk.bme.hu/hirek/aktualis/2333/
                int externalId =
                    int.Parse(url.RemoveFromStart(EtkBmeHuModule.CurrentPostUrlPrefix).RemoveFromEnd('/'));

                var detailsContext = BrowsingContext.New(_angleSharpConfig);
                var detailsDocument = await detailsContext.OpenAsync(url, cancellationToken);

                string content = detailsDocument.QuerySelector<IHtmlDivElement>(".news-body")!.InnerHtml;
                string sanitizedContent = sanitizer.Sanitize(content, "", formatter);

                string excerpt = syndicationItem.Summary.Text;
                string sanitizedExcerpt = sanitizer.Sanitize(excerpt, "", formatter);

                externalPosts.Add(new()
                {
                    Title = syndicationItem.Title.Text,
                    ExcerptMarkdown = sanitizedExcerpt,
                    ContentMarkdown = sanitizedContent,
                    ExternalUrl = url,
                    ExternalIdInt = externalId,
                });
            }

            Dictionary<int, Post> externalIdToExternalPost = externalPosts
                .ToDictionary(p => p.ExternalIdInt!.Value);
            var externalIds = externalIdToExternalPost.Keys.ToList();
            Dictionary<int, Post> externalIdToInternalPost = await db.Posts
                .Where(p => p.Categories.Any(c => c.Page == page) && externalIds.Contains(p.ExternalIdInt!.Value))
                .ToDictionaryAsync(p => p.ExternalIdInt!.Value, cancellationToken);

            List<Post> newPosts = [];
            foreach ((int externalId, Post externalPost) in externalIdToExternalPost)
            {
                Instant publishDate = externalIdToRssItem[externalId].PublishDate.ToInstant();

                if (externalIdToInternalPost.TryGetValue(externalId, out Post? internalPost))
                {
                    internalPost.Title = externalPost.Title;
                    internalPost.ExcerptMarkdown = externalPost.ExcerptMarkdown;
                    internalPost.ContentMarkdown = externalPost.ContentMarkdown;
                    internalPost.ExternalUrl = externalPost.ExternalUrl;
                }
                else
                {
                    internalPost = externalPost;
                    defaultCategory.Posts.Add(externalPost);
                    newPosts.Add(internalPost);

                    internalPost.Created = publishDate;
                }

                internalPost.Updated = publishDate;
                internalPost.Published = publishDate;
            }

            if (newPosts.Count is 1 or 2 or 3)
            {
                Instant currentInstant = SystemClock.Instance.GetCurrentInstant();
                sendNotifications = true;
                db.CreatePostPublishedNotifications.AddRange(
                    newPosts.Select(p => new CreatePostPublishedNotifications() { Created = currentInstant, Post = p })
                );
            }
        }

        // Events
        {
            Dictionary<int, Event> externalIdToExternalEvent = [];
            Instant currentInstant = SystemClock.Instance.GetCurrentInstant();
            LocalDate currentDateHu = currentInstant.InZone(SharedUtils.HungarianTimeZone).Date;
            LocalDate currentMonth = new(currentDateHu.Year, currentDateHu.Month, 1);
            LocalDate startMonth = currentMonth.PlusMonths(-2);
            LocalDate endMonth = currentMonth.PlusMonths(7);
            LocalDate firstDate = SharedUtils.GetMondayOfWeekOf(startMonth);
            LocalDate lastDate = SharedUtils.GetSundayOfWeekOf(
                new(
                    endMonth.Year,
                    endMonth.Month,
                    DateTime.DaysInMonth(endMonth.Year, endMonth.Month)
                )
            );

            for (LocalDate date = currentMonth.PlusMonths(-2);
                 date <= currentMonth.PlusMonths(7);
                 date = date.PlusMonths(1))
            {
                var response = await httpClient.PostAsync(
                    EtkBmeHuModule.CalendarEndpoint,
                    new FormUrlEncodedContent([
                        new("year", date.Year.ToString(CultureInfo.InvariantCulture)),
                        new("month", date.Month.ToString(CultureInfo.InvariantCulture)),
                        new("lang", "hu"),
                    ]),
                    cancellationToken
                );

                var html = await new HtmlParser()
                    .ParseDocumentAsync(await response.Content.ReadAsStreamAsync(cancellationToken));

                foreach (var dateContainer in html.GetElementsByClassName("calendar_day_events"))
                {
                    var hintDate = DateOnly.ParseExact(
                        dateContainer.Id.RemoveFromStart("calendar_day_events_"),
                        "yyyy-MM-dd"
                    ).ToLocalDate();

                    // take every other element, starting from the first (index 0)
                    foreach (var eventContainer in dateContainer.Children.Even())
                    {
                        var a = (IHtmlAnchorElement)eventContainer.FirstElementChild!;
                        int externalId = int.Parse(
                            a.GetAttribute("href")!
                                .RemoveFromStart(EtkBmeHuModule.CurrentEventPathPrefix)
                                .RemoveFromEnd('/')
                        );
                        ref var entry = ref CollectionsMarshal.GetValueRefOrAddDefault(
                            externalIdToExternalEvent,
                            externalId,
                            out bool _
                        );
                        entry ??= new()
                        {
                            ExternalUrl = EtkBmeHuModule.CurrentEventUrlPrefix + externalId,
                            ExternalIdInt = externalId,
                            Start = hintDate
                                .AtMidnight()
                                .InZoneLeniently(SharedUtils.HungarianTimeZone)
                                .ToInstant(),
                            Title = a.TextContent.Trim(),
                            AllDay = true,
                        };

                        entry.End = hintDate
                            .At(Utils.EndOfDay)
                            .InZoneLeniently(SharedUtils.HungarianTimeZone)
                            .ToInstant();
                    }
                }
            }

            // remove events that might have dates outside the retrieved dates
            externalIdToExternalEvent = externalIdToExternalEvent
                .Where(pair =>
                    pair.Value.Start!.Value.InZone(SharedUtils.HungarianTimeZone).Date != firstDate &&
                    pair.Value.End!.Value.InZone(SharedUtils.HungarianTimeZone).Date != lastDate)
                .ToDictionary();

            var externalIds = externalIdToExternalEvent.Keys.ToList();
            Dictionary<int, Event> externalIdToInternalEvent = await db.Events
                .Where(e => e.Categories.Any(c => c.Page == page) && externalIds.Contains(e.ExternalIdInt!.Value))
                .ToDictionaryAsync(e => e.ExternalIdInt!.Value, cancellationToken);

            foreach ((int externalId, Event externalEvent) in externalIdToExternalEvent)
            {
                if (externalIdToInternalEvent.TryGetValue(externalId, out Event? internalEvent))
                {
                    internalEvent.Title = externalEvent.Title;
                    internalEvent.DescriptionMarkdown = externalEvent.DescriptionMarkdown;
                    internalEvent.Start = externalEvent.Start;
                    internalEvent.End = externalEvent.End;
                    internalEvent.ExternalUrl = externalEvent.ExternalUrl;

                    // [MIGRATION]
                    internalEvent.AllDay = true;
                }
                else
                {
                    defaultCategory.Events.Add(externalEvent);
                }
            }
        }

        db.SetCreatedAndUpdatedTimestamps(e => e switch
        {
            Event => TimestampUpdateFlags.CreatedUpdated,
            _ => TimestampUpdateFlags.None,
        });
        
        await db.SaveChangesAsync(cancellationToken);

        if (sendNotifications)
            backgroundTaskManager.Notify();
    }
}
