using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace CondoCare.Models;

[Index(nameof(Block), nameof(UnitNo), IsUnique = true)]
[Index(nameof(RegistrationCode), IsUnique = true)]
public class Unit
{
    public int UnitId { get; set; }

    [Required, MaxLength(10)]
    public string Block { get; set; } = "";

    public int Floor { get; set; }

    [Required, MaxLength(10)]
    public string UnitNo { get; set; } = "";

    // Issued by the admin, required for resident self-registration (BR-11).
    [Required, MaxLength(20)]
    public string RegistrationCode { get; set; } = "";

    public List<User> Users { get; set; } = [];
    public List<ParkingLot> ParkingLots { get; set; } = [];
    public List<Invoice> Invoices { get; set; } = [];
}
