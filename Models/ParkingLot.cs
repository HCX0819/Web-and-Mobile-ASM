using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

// Type: Resident, Visitor. Status: Available, Assigned, UnderMaintenance.
// IsForRent and MonthlyPrice replace the old ParkingListing table.
[Index(nameof(Zone), nameof(LotNo), IsUnique = true)]
public class ParkingLot
{
    public int ParkingLotId { get; set; }

    [Required, MaxLength(10)]
    public string LotNo { get; set; } = "";

    [Required, MaxLength(10)]
    public string Zone { get; set; } = "";

    [Required, MaxLength(20)]
    public string Type { get; set; } = "";

    [Required, MaxLength(20)]
    public string Status { get; set; } = "";

    // Set by the unit owner to offer the lot for monthly rent.
    public bool IsForRent { get; set; }

    [Precision(10, 2)]
    public decimal? MonthlyPrice { get; set; }

    // A lot belongs to one unit at a time (BR-16).
    public int? UnitId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public Unit? Unit { get; set; }

    public List<ParkingRental> Rentals { get; set; } = [];
}
