using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace StartSch.Data;

public class Db(DbContextOptions options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<CachedIcsResponse> CachedIcsResponses => Set<CachedIcsResponse>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<CategoryInclude> CategoryIncludes => Set<CategoryInclude>();
    public DbSet<CinemaCityFilm> CinemaCityFilms => Set<CinemaCityFilm>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<InterestSubscription> InterestSubscriptions => Set<InterestSubscription>();
    public DbSet<Page> Pages => Set<Page>();
    public DbSet<PincerOpening> PincerOpenings => Set<PincerOpening>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<User> Users => Set<User>();
    
    public DbSet<Interest> Interests => Set<Interest>();
    public DbSet<CategoryInterest> CategoryInterests => Set<CategoryInterest>();
    public DbSet<EventInterest> EventInterests => Set<EventInterest>();
    public DbSet<CollaborationRequest> CollaborationRequests => Set<CollaborationRequest>();
    public DbSet<EventCollaborationRequest> EventCollaborationRequests => Set<EventCollaborationRequest>();
    public DbSet<PostCollaborationRequest> PostCollaborationRequests => Set<PostCollaborationRequest>();
    public DbSet<ShowEventsInCategory> ShowEventsInCategory => Set<ShowEventsInCategory>();
    public DbSet<ShowPostsForEvent> ShowPostsForEvent => Set<ShowPostsForEvent>();
    public DbSet<ShowPostsInCategory> ShowPostsInCategory => Set<ShowPostsInCategory>();
    public DbSet<EmailWhenOrderingStartedInCategory> EmailWhenOrderingStartedInCategory => Set<EmailWhenOrderingStartedInCategory>();
    public DbSet<EmailWhenPostPublishedForEvent> EmailWhenPostPublishedForEvent => Set<EmailWhenPostPublishedForEvent>();
    public DbSet<EmailWhenPostPublishedInCategory> EmailWhenPostPublishedInCategory => Set<EmailWhenPostPublishedInCategory>();
    public DbSet<EmailWhenTicketSalesStartedForEvent> EmailWhenTicketSalesStartedForEvent => Set<EmailWhenTicketSalesStartedForEvent>();
    public DbSet<PushWhenOrderingStartedInCategory> PushWhenOrderingStartedInCategory => Set<PushWhenOrderingStartedInCategory>();
    public DbSet<PushWhenPostPublishedForEvent> PushWhenPostPublishedForEvent => Set<PushWhenPostPublishedForEvent>();
    public DbSet<PushWhenPostPublishedInCategory> PushWhenPostPublishedInCategory => Set<PushWhenPostPublishedInCategory>();
    public DbSet<PushWhenTicketSalesStartedForEvent> PushWhenTicketSalesStartedForEvent => Set<PushWhenTicketSalesStartedForEvent>();
    
    public DbSet<BackgroundTask> BackgroundTasks => Set<BackgroundTask>();
    public DbSet<CreateOrderingStartedNotifications> CreateOrderingStartedNotifications => Set<CreateOrderingStartedNotifications>();
    public DbSet<CreatePostPublishedNotifications> CreatePostPublishedNotifications => Set<CreatePostPublishedNotifications>();
    public DbSet<CreateTicketSalesStartedNotifications> CreateTicketSalesStartedNotifications => Set<CreateTicketSalesStartedNotifications>();
    public DbSet<SendEmail> SendEmails => Set<SendEmail>();
    public DbSet<EmailMessage> EmailMessages => Set<EmailMessage>();
    public DbSet<SendPushNotification> SendPushNotifications => Set<SendPushNotification>();
    public DbSet<PushNotificationMessage> PushNotificationMessages => Set<PushNotificationMessage>();

    public DbSet<PersonalCalendar> PersonalCalendars => Set<PersonalCalendar>();
    public DbSet<ExternalPersonalCalendar> ExternalPersonalCalendars => Set<ExternalPersonalCalendar>();
    public DbSet<PersonalMoodleCalendar> PersonalMoodleCalendars => Set<PersonalMoodleCalendar>();
    public DbSet<PersonalNeptunCalendar> PersonalNeptunCalendars => Set<PersonalNeptunCalendar>();
    public DbSet<PersonalCalendarCategory> PersonalCalendarCategories => Set<PersonalCalendarCategory>();
    
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // https://learn.microsoft.com/en-us/ef/core/modeling/#applying-all-configurations-in-an-assembly
        modelBuilder.ApplyConfigurationsFromAssembly(GetType().Assembly);

        // https://learn.microsoft.com/en-us/ef/core/modeling/relationships/many-to-many#many-to-many-with-navigations-to-and-from-join-entity
        modelBuilder.Entity<User>()
            .HasMany(u => u.Interests)
            .WithMany(i => i.Subscribers)
            .UsingEntity<InterestSubscription>();

        PostgresDateTimeFix.Apply(modelBuilder);
    }

    /// Call before Db.SaveChanges
    public void SetCreatedAndUpdatedTimestamps(Func<ICreatedUpdated, TimestampUpdateFlags> getUpdateFlags)
    {
        var currentInstant = SystemClock.Instance.GetCurrentInstant();
        
        foreach (var entityEntry in ChangeTracker.Entries<ICreatedUpdated>())
        {
            var flags = getUpdateFlags(entityEntry.Entity);
            if ((flags & TimestampUpdateFlags.Created) != 0 && entityEntry.State is EntityState.Added)
                entityEntry.Entity.Created = currentInstant;
            if ((flags & TimestampUpdateFlags.Updated) != 0 && entityEntry.State is EntityState.Added or EntityState.Modified)
                entityEntry.Entity.Updated = currentInstant;
        }
    }
}
