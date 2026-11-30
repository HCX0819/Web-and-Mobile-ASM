using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

public class BlockedSlot
{
    public int BlockedSlotId { get; set; }

    public DateOnly Date { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }

    [Required, MaxLength(200)]
    public string Reason { get; set; } = "";

    public int FacilityId { get; set; }
    public Facility Facility { get; set; } = null!;
}
