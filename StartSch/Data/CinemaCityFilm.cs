using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace StartSch.Data;

[Index(nameof(FilmId), IsUnique = true)]
public class CinemaCityFilm : Event
{
    [MaxLength(50)] public required string FilmId { get; init; }
    public bool TicketsAvailable { get; set; }
    public bool ScreeningTimeFetched { get; set; }
}
