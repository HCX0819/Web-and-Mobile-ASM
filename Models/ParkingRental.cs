using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

// Status: Pending, Approved, Rejected, Active, Ended.
public class ParkingRental
{
    public int ParkingRentalId { get; set; }

    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }

    [Required, MaxLength(20)]
    public string Status { get; set; } = "";

    public int ParkingLotId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    public ParkingLot ParkingLot { get; set; } = null!;

    public int RenterId { get; set; }
    [DeleteBehavior(DeleteBehavior.Restrict)]
    [InverseProperty(nameof(User.ParkingRentals))]
    public User Renter { get; set; } = null!;

    public List<Invoice> Invoices { get; set; } = [];
}
