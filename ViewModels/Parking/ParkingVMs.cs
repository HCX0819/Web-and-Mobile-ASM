using System.ComponentModel.DataAnnotations;
using CondoCare.Validation;

namespace CondoCare.ViewModels.Parking;

public class ParkingLotVM
{
    public int ParkingLotId { get; set; }

    [Required, MaxLength(10), RegularExpression(@"^[A-Za-z0-9-]+$", ErrorMessage = "Lot number may contain letters, digits and dashes only.")]
    [Display(Name = "Lot number")]
    public string LotNo { get; set; } = "";

    [Required, MaxLength(10), RegularExpression(@"^[A-Za-z0-9]+$", ErrorMessage = "Zone may contain letters and digits only.")]
    public string Zone { get; set; } = "";

    [Required, RegularExpression("^(Resident|Visitor)$", ErrorMessage = "Choose Resident or Visitor.")]
    public string Type { get; set; } = "Resident";

    [Required, RegularExpression("^(Available|Assigned|UnderMaintenance)$", ErrorMessage = "Choose a valid status.")]
    public string Status { get; set; } = "Available";

    [Display(Name = "Assigned unit")]
    public int? UnitId { get; set; }
}

public class ParkingOfferVM
{
    public int ParkingLotId { get; set; }

    [Required, Range(1, 1000, ErrorMessage = "Monthly price must be between RM 1 and RM 1000.")]
    [Display(Name = "Monthly price (RM)")]
    public decimal? MonthlyPrice { get; set; }
}

public class RentalRequestVM
{
    public int ParkingLotId { get; set; }

    [Required, FutureDate, Display(Name = "Start date")]
    public DateOnly? StartDate { get; set; }

    [Required, Display(Name = "End date")]
    [GreaterThan(nameof(StartDate), ErrorMessage = "End date must be after the start date.")]
    public DateOnly? EndDate { get; set; }
}

public class RentPageVM
{
    public Models.ParkingLot Lot { get; set; } = null!;
    public List<Models.ParkingRental> Booked { get; set; } = [];
    public RentalRequestVM Form { get; set; } = new();
}
