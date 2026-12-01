using StartSch.Services;

namespace StartSch.Modules.CinemaCity;

public class CinemaCityModule : IModule
{
    public static string Id => nameof(CinemaCityModule);

    public const string Url = "https://www.cinemacity.hu";

    public int DefaultCategoryId { get; set; }

    public static void Register(IServiceCollection services)
    {
        services.AddScoped<CinemaCityPollJob>();
        services.RegisterModuleInitializer<CinemaCityInitializer>();
    }

    public void RegisterPollJobs(PollJobService pollJobService)
    {
        pollJobService.Register<CinemaCityPollJob>()
            .SetInterval(TimeSpan.FromMinutes(15));
    }
}
