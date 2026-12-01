using Microsoft.EntityFrameworkCore;
using StartSch.Data;

namespace StartSch.Modules.CinemaCity;

public class CinemaCityInitializer(CinemaCityModule module, Db db) : IModuleInitializer
{
    public async Task Initialize()
    {
        Page page =
            (await db.Pages
                .Include(p => p.Categories)
                .FirstOrDefaultAsync(p => p.ExternalUrl == CinemaCityModule.Url)
            )
            ?? db.Pages.Add(
                new()
                {
                    Name = "Cinema City",
                    ExternalUrl = CinemaCityModule.Url,
                    Categories =
                    {
                        new()
                        {
                            Interests =
                            {
                                new ShowEventsInCategory(),
                            }
                        }
                    }
                }
            ).Entity;
        await db.SaveChangesAsync();
        module.DefaultCategoryId = page.Categories.Single().Id;
    }
}
